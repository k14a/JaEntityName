using System.Text;
using System.Text.Json;

namespace JaEntityName;

/// <summary>
/// 異体字の対応表。data/variant-chars.json（埋め込みリソース）から読む。
/// 規則の意味は JSON の "semantics" を参照（Python 版も同じ意味で実装する）。
/// </summary>
internal sealed class VariantChars {
    private static readonly Lazy<VariantChars> s_default = new(() => {
        using var stream = DataResources.Open("variant-chars.json");
        return Load(stream);
    });

    /// <summary>埋め込みの variant-chars.json から作ったインスタンス。</summary>
    public static VariantChars Default => s_default.Value;

    private readonly Dictionary<Rune, char> _standard;
    private readonly Dictionary<Rune, char> _optional;

    private VariantChars(Dictionary<Rune, char> standard, Dictionary<Rune, char> optional) {
        this._standard = standard;
        this._optional = optional;
    }

    /// <summary>常に揃える対応（異体字 → 揃えた字）。</summary>
    public IReadOnlyDictionary<Rune, char> Standard => this._standard;

    /// <summary>オプションが有効なときだけ揃える対応（異体字 → 揃えた字）。</summary>
    public IReadOnlyDictionary<Rune, char> Optional => this._optional;

    internal static VariantChars Load(Stream json) {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var standard = ReadRules(root.GetProperty("standard"));
        var optional = ReadRules(root.GetProperty("optional"));

        foreach (var from in optional.Keys) {
            if (standard.ContainsKey(from)) {
                throw new InvalidOperationException($"variant-chars.json: from の '{from}' が standard と optional の両方にあります。");
            }
        }

        // 置き換えは 1 回だけなので、to がさらに別の字に置き換わる組があると揃わない
        foreach (var to in standard.Values.Concat(optional.Values)) {
            if (standard.ContainsKey(new Rune(to)) || optional.ContainsKey(new Rune(to))) {
                throw new InvalidOperationException($"variant-chars.json: to の '{to}' が from にもあります。");
            }
        }

        return new VariantChars(standard, optional);
    }

    private static Dictionary<Rune, char> ReadRules(JsonElement rules) {
        var result = new Dictionary<Rune, char>();
        foreach (var rule in rules.EnumerateArray()) {
            var to = rule.GetProperty("to").GetString();
            if (to is not { Length: 1 } || char.IsSurrogate(to[0])) {
                throw new InvalidOperationException($"variant-chars.json: to は BMP の1文字にしてください（'{to}'）。");
            }

            foreach (var element in rule.GetProperty("from").EnumerateArray()) {
                var from = element.GetString() ?? string.Empty;
                if (!Rune.TryGetRuneAt(from + "\0", 0, out var rune) || rune.Utf16SequenceLength != from.Length) {
                    throw new InvalidOperationException($"variant-chars.json: from は1文字にしてください（'{from}'）。");
                }

                if (!result.TryAdd(rune, to[0])) {
                    throw new InvalidOperationException($"variant-chars.json: from の '{from}' が重複しています。");
                }
            }
        }

        return result;
    }

    /// <summary>比較キー用に異体字を揃え、異体字セレクタを除く。</summary>
    /// <param name="text">対象の文字列。</param>
    /// <param name="includeOptional">人名・社名で使い分けられることのある字（optional）も揃えるか。</param>
    public string Fold(string text, bool includeOptional) {
        var sb = new StringBuilder(text.Length);
        // 対になっていないサロゲートも落とさずそのまま残すため、EnumerateRunes は使わない
        for (var i = 0; i < text.Length; i++) {
            if (!Rune.TryGetRuneAt(text, i, out var rune)) {
                sb.Append(text[i]);
                continue;
            }

            if (this._standard.TryGetValue(rune, out var to) || (includeOptional && this._optional.TryGetValue(rune, out to))) {
                sb.Append(to);
            } else if (!IsVariationSelector(rune)) {
                sb.Append(text, i, rune.Utf16SequenceLength);
            }

            i += rune.Utf16SequenceLength - 1;
        }

        return sb.ToString();
    }

    /// <summary>
    /// 法人格の照合用に、常に揃える字のうち BMP の字だけを揃える（株式會社 → 株式会社）。文字数と位置は変わらない。
    /// </summary>
    public string FoldForMatching(string text) {
        StringBuilder? sb = null;
        for (var i = 0; i < text.Length; i++) {
            if (Rune.TryCreate(text[i], out var rune) && this._standard.TryGetValue(rune, out var to)) {
                sb ??= new StringBuilder(text);
                sb[i] = to;
            }
        }

        return sb?.ToString() ?? text;
    }

    private static bool IsVariationSelector(Rune rune) => rune.Value is >= 0xFE00 and <= 0xFE0F or >= 0xE0100 and <= 0xE01EF;
}
