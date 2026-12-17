using System.Text;

namespace JaEntityName;

/// <summary>企業名を比較用キーに正規化する入口。</summary>
public static class EntityNameNormalizer {
    /// <summary>企業名を既定のオプションで正規化する。</summary>
    /// <param name="name">企業名。</param>
    /// <returns>正規化の結果。</returns>
    public static EntityName Normalize(string name) => Normalize(name, EntityNameOptions.Default);

    /// <summary>企業名を正規化する。</summary>
    /// <param name="name">企業名。</param>
    /// <param name="options">オプション。</param>
    /// <returns>正規化の結果。</returns>
    /// <remarks>
    /// 現状は NFKC 正規化、空白の除去（その後 NFC で濁点・半濁点を結合）、記号の異体の統一、法人格の取り出し（先頭か末尾を辞書の最長一致で）、
    /// 比較キー用のカナ統一と記号の除去（<see cref="EntityName.Key"/> にだけ適用）を行う。
    /// 支店名の切り離し、異体字の統一は今後の段階で追加する。
    /// </remarks>
    public static EntityName Normalize(string name, EntityNameOptions options) {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(options);
        EnsureNormalizationAvailable();

        // 単独の濁点・半濁点（゛゜）は NFKC で「空白＋結合濁点」になり、空白を除くと直前のかなと並ぶ。
        // NFC をかけ直して ハ゛ス → バス のように結合する（結合できないものは残る）。
        var text = RemoveWhitespace(name.Normalize(NormalizationForm.FormKC)).Normalize(NormalizationForm.FormC);
        // 記号の異体（ハイフン・中黒・括弧など）を揃えてから法人格を探す（【株】 → (株) など）
        text = SymbolRules.Default.Unify(text);
        var corporateType = CorporateTypeDictionary.Default.Extract(text);
        var coreName = corporateType.CoreName;
        // 長音の代わりのハイフンはカナのルールで扱うので、記号はカナの統一の後で消す
        var key = KanaFolder.Default.Fold(coreName, options.HiraganaToKatakana, options.RemoveProlongedSoundMarks);
        if (options.RemoveSymbols) {
            key = SymbolRules.Default.Remove(key);
        }

        return new EntityName(
            Original: name,
            Key: key,
            CoreName: coreName,
            CorporateType: corporateType.CorporateType,
            Position: corporateType.Position,
            BranchName: null);
    }

    // InvariantGlobalization が有効な環境（Linux で ICU なしなど）では
    // string.Normalize が何もせず入力を返すため、黙って誤ったキーを作らないよう検出して止める。
    private static readonly bool NormalizationAvailable =
        "\uFF21".Normalize(NormalizationForm.FormKC) == "A";

    private static void EnsureNormalizationAvailable() {
        if (!NormalizationAvailable) {
            throw new PlatformNotSupportedException(
                "Unicode NFKC normalization is not available. " +
                "JaEntityName requires ICU; disable InvariantGlobalization (DOTNET_SYSTEM_GLOBALIZATION_INVARIANT).");
        }
    }

    // \s や char.IsWhiteSpace は言語間で範囲がずれるため、対象を明示する。
    // NFKC 後は全角スペース（U+3000）も U+0020 になる。
    private static string RemoveWhitespace(string text) {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text) {
            if (c is ' ' or '\t' or '\n' or '\r' or '\f' or '\v' or '\u00A0' or '\u3000') {
                continue;
            }

            sb.Append(c);
        }

        return sb.ToString();
    }
}
