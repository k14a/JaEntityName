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
    /// 現状は NFKC 正規化、空白の除去（その後 NFC で濁点・半濁点を結合）、記号の異体の統一、支店名の切り離し（切れ目が確かなときだけ）、
    /// 法人格の取り出し（先頭か末尾を辞書の最長一致で）、
    /// 比較キー用の異体字・カナの統一と記号の除去（<see cref="EntityName.Key"/> にだけ適用）を行う。
    /// </remarks>
    public static EntityName Normalize(string name, EntityNameOptions options) {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(options);
        EnsureNormalizationAvailable();

        // 単独の濁点・半濁点（゛゜）は NFKC で「空白＋結合濁点」になり、空白を除くと直前のかなと並ぶ。
        // NFC をかけ直して ハ゛ス → バス のように結合する（結合できないものは残る）。
        var (text, wordBreaks) = RemoveWhitespace(name.Normalize(NormalizationForm.FormKC));
        // 記号の異体（ハイフン・中黒・括弧など）を揃えてから法人格を探す（【株】 → (株) など）。1 文字ずつの置き換えなので位置は変わらない
        text = SymbolRules.Default.Unify(text);
        // 旧字体の法人格（株式會社 など）も見つかるよう、照合には異体字を揃えた文字列を使う（文字数は同じ）
        var matchText = VariantChars.Default.FoldForMatching(text);

        var corporateTypes = options.UserDictionary?.CorporateTypes ?? CorporateTypeDictionary.Default;
        string? branchName = null;
        if (BranchRules.Default.FindSplit(text, wordBreaks, matchText, corporateTypes) is var (headLength, branchStart)) {
            branchName = text[branchStart..];
            text = text[..headLength];
            matchText = matchText[..headLength];
            wordBreaks = wordBreaks[..(headLength + 1)];
        }

        // 外国会社の Limited などは、空白を除いた位置を使って語の途中（Unlimited）と区別する
        var corporateType = corporateTypes.Extract(text, wordBreaks, matchText);
        var coreName = corporateType.CoreName;
        var key = VariantChars.Default.Fold(coreName, options.UnifyNameVariants);
        // 長音の代わりのハイフンはカナのルールで扱うので、記号はカナの統一の後で消す
        key = KanaFolder.Default.Fold(key, options.HiraganaToKatakana, options.RemoveProlongedSoundMarks);
        if (options.RemoveSymbols) {
            key = SymbolRules.Default.Remove(key);
        }

        return new EntityName(
            Original: name,
            Key: key,
            CoreName: coreName,
            CorporateType: corporateType.CorporateType,
            Position: corporateType.Position,
            BranchName: branchName);
    }

    // 法人格の表記を、Normalize が照合に使う文字列と同じ形にする（㈱ → (株)、株式會社 → 株式会社）
    internal static string NormalizeNotation(string notation) {
        var (text, _) = RemoveWhitespace(notation.Normalize(NormalizationForm.FormKC));
        return VariantChars.Default.FoldForMatching(SymbolRules.Default.Unify(text));
    }

    // InvariantGlobalization が有効な環境（Linux で ICU なしなど）では
    // string.Normalize が何もせず入力を返すため、黙って誤ったキーを作らないよう検出して止める。
    private static readonly bool NormalizationAvailable =
        "\uFF21".Normalize(NormalizationForm.FormKC) == "A";

    internal static void EnsureNormalizationAvailable() {
        if (!NormalizationAvailable) {
            throw new PlatformNotSupportedException(
                "Unicode NFKC normalization is not available. " +
                "JaEntityName requires ICU; disable InvariantGlobalization (DOTNET_SYSTEM_GLOBALIZATION_INVARIANT).");
        }
    }

    // 空白を除いてから NFC をかけ、空白を除いた位置（NFC の後の位置）を返す。
    // \s や char.IsWhiteSpace は言語間で範囲がずれるため、対象を明示する。
    // NFKC 後は全角スペース（U+3000）も U+0020 になる。
    private static (string Text, bool[] WordBreaks) RemoveWhitespace(string text) {
        var sb = new StringBuilder(text.Length);
        List<int>? breaks = null;
        var pendingBreak = false;
        foreach (var c in text) {
            if (c is ' ' or '\t' or '\n' or '\r' or '\f' or '\v' or '\u00A0' or '\u3000') {
                pendingBreak = sb.Length > 0;
                continue;
            }

            if (pendingBreak) {
                (breaks ??= []).Add(sb.Length);
                pendingBreak = false;
            }

            sb.Append(c);
        }

        var joined = sb.ToString();
        var result = joined.Normalize(NormalizationForm.FormC);
        var wordBreaks = new bool[result.Length + 1];
        if (breaks is null) {
            return (result, wordBreaks);
        }

        if (ReferenceEquals(result, joined) || result == joined) {
            foreach (var b in breaks) {
                wordBreaks[b] = true;
            }

            return (result, wordBreaks);
        }

        // NFC で文字数が変わった（ハ゛ス → バス など）。空白の手前までを NFC にした長さを位置とする。
        // 結合が空白をまたぐ（空白の直後が結合文字）位置は、語の切れ目として使わない。
        foreach (var b in breaks) {
            var prefix = joined[..b].Normalize(NormalizationForm.FormC);
            if (prefix.Length < result.Length && result.StartsWith(prefix, StringComparison.Ordinal)) {
                wordBreaks[prefix.Length] = true;
            }
        }

        return (result, wordBreaks);
    }
}
