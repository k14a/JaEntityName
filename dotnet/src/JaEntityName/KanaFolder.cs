using System.Text;
using System.Text.Json;

namespace JaEntityName;

/// <summary>
/// 比較キー用のカナ統一。ルールは data/kana-rules.json（埋め込みリソース）から読む。
/// 規則の意味は JSON の "semantics" を参照（Python 版も同じ意味で実装する）。
/// </summary>
internal sealed class KanaFolder {
    private static readonly Lazy<KanaFolder> s_default = new(() => {
        using var stream = DataResources.Open("kana-rules.json");
        return Load(stream);
    });

    /// <summary>埋め込みの kana-rules.json から作ったインスタンス。</summary>
    public static KanaFolder Default => s_default.Value;

    // 先頭文字 → その文字で始まる置換規則（from の長い順）
    private readonly Dictionary<char, (string From, string To)[]> _replacements;
    private readonly HashSet<string> _alwaysRemove;
    private readonly HashSet<string> _removeAfterKana;
    private readonly (char First, char Last, int Offset)[] _hiraganaToKatakana;

    private KanaFolder(
        IEnumerable<(string From, string To)> replacements,
        IEnumerable<string> alwaysRemove,
        IEnumerable<string> removeAfterKana,
        IEnumerable<(char First, char Last, int Offset)> hiraganaToKatakana) {
        this._replacements = replacements
            .GroupBy(r => r.From[0])
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.From.Length).ToArray());
        this._alwaysRemove = new HashSet<string>(alwaysRemove, StringComparer.Ordinal);
        this._removeAfterKana = new HashSet<string>(removeAfterKana, StringComparer.Ordinal);
        this._hiraganaToKatakana = hiraganaToKatakana.ToArray();
    }

    internal static KanaFolder Load(System.IO.Stream json) {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var replacements = new List<(string, string)>();
        foreach (var r in root.GetProperty("replacements").EnumerateArray()) {
            var from = r.GetProperty("from").GetString();
            var to = r.GetProperty("to").GetString();
            if (string.IsNullOrEmpty(from) || to is null) {
                throw new InvalidOperationException("kana-rules.json: replacements の from は空にできません。");
            }
            replacements.Add((from, to));
        }

        var marks = root.GetProperty("prolongedSoundMarks");
        return new KanaFolder(
            replacements,
            ReadStrings(marks.GetProperty("always")),
            ReadStrings(marks.GetProperty("afterKana")),
            ReadRanges(root.GetProperty("hiraganaToKatakana").GetProperty("ranges")));
    }

    private static List<(char First, char Last, int Offset)> ReadRanges(JsonElement array) {
        var ranges = new List<(char, char, int)>();
        foreach (var r in array.EnumerateArray()) {
            var first = r.GetProperty("first").GetString();
            var last = r.GetProperty("last").GetString();
            if (first is not { Length: 1 } || last is not { Length: 1 } || first[0] > last[0]) {
                throw new InvalidOperationException("kana-rules.json: hiraganaToKatakana の first と last は BMP の1文字で、first <= last にしてください。");
            }

            ranges.Add((first[0], last[0], r.GetProperty("offset").GetInt32()));
        }

        return ranges;
    }

    private static string[] ReadStrings(JsonElement array) =>
        array.EnumerateArray().Select(e => e.GetString() ?? string.Empty).Where(s => s.Length > 0).ToArray();

    /// <summary>カナを比較キー用に統一する。</summary>
    /// <param name="input">統一する文字列。</param>
    /// <param name="hiraganaToKatakana">ひらがなをカタカナに揃えるか。</param>
    /// <param name="removeProlongedSoundMarks">長音記号（と長音の代わりの記号）を除くか。</param>
    public string Fold(string input, bool hiraganaToKatakana = false, bool removeProlongedSoundMarks = true) {
        var folded = this.FoldCore(input, removeProlongedSoundMarks);
        return hiraganaToKatakana ? this.ToKatakana(folded) : folded;
    }

    private string ToKatakana(string input) {
        var chars = input.ToCharArray();
        for (var i = 0; i < chars.Length; i++) {
            foreach (var (first, last, offset) in this._hiraganaToKatakana) {
                if (chars[i] >= first && chars[i] <= last) {
                    chars[i] = (char)(chars[i] + offset);
                    break;
                }
            }
        }

        return new string(chars);
    }

    private string FoldCore(string input, bool removeProlongedSoundMarks) {
        if (string.IsNullOrEmpty(input)) {
            return input ?? string.Empty;
        }

        var sb = new StringBuilder(input.Length);
        // 直前の入力文字（置換前）がかなか、afterKana で削除された文字か
        var previousAllowsMarkRemoval = false;
        var i = 0;
        while (i < input.Length) {
            if (this.TryMatchReplacement(input, i, out var from, out var to)) {
                sb.Append(to);
                i += from.Length;
                previousAllowsMarkRemoval = IsKana(from[from.Length - 1]);
                continue;
            }

            // 1 コードポイント（サロゲートペアなら 2 char）
            var length = char.IsHighSurrogate(input[i]) && i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]) ? 2 : 1;
            var current = input.Substring(i, length);

            if (!removeProlongedSoundMarks) {
                sb.Append(current);
            } else if (this._alwaysRemove.Contains(current)) {
                previousAllowsMarkRemoval = length == 1 && IsKana(input[i]);
            } else if (previousAllowsMarkRemoval && this._removeAfterKana.Contains(current)) {
                // 削除。連続する長音記号も続けて削除できるよう true のまま
            } else {
                sb.Append(current);
                previousAllowsMarkRemoval = length == 1 && IsKana(input[i]);
            }

            i += length;
        }

        return sb.ToString();
    }

    private bool TryMatchReplacement(string input, int index, out string from, out string to) {
        if (this._replacements.TryGetValue(input[index], out var candidates)) {
            foreach (var (f, t) in candidates) {
                if (index + f.Length <= input.Length && string.CompareOrdinal(input, index, f, 0, f.Length) == 0) {
                    from = f;
                    to = t;
                    return true;
                }
            }
        }

        from = string.Empty;
        to = string.Empty;
        return false;
    }

    /// <summary>ひらがな U+3041-309F、カタカナ U+30A1-30FA と U+30FC-30FF、片仮名拡張 U+31F0-31FF。中黒 U+30FB は除く。</summary>
    internal static bool IsKana(char c) =>
        (c >= '\u3041' && c <= '\u309F')
        || (c >= '\u30A1' && c <= '\u30FA')
        || (c >= '\u30FC' && c <= '\u30FF')
        || (c >= '\u31F0' && c <= '\u31FF');
}
