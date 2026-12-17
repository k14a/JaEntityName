using System.Text;
using System.Text.Json;

namespace JaEntityName;

/// <summary>
/// 比較キー用のカナ統一。ルールは data/kana-rules.json（埋め込みリソース）から読む。
/// 規則の意味は JSON の "semantics" を参照（Python 版も同じ意味で実装する）。
/// </summary>
internal sealed class KanaFolder
{
    private static readonly Lazy<KanaFolder> s_default = new(() =>
    {
        using var stream = DataResources.Open("kana-rules.json");
        return Load(stream);
    });

    /// <summary>埋め込みの kana-rules.json から作ったインスタンス。</summary>
    public static KanaFolder Default => s_default.Value;

    // 先頭文字 → その文字で始まる置換規則（from の長い順）
    private readonly Dictionary<char, (string From, string To)[]> _replacements;
    private readonly HashSet<string> _alwaysRemove;
    private readonly HashSet<string> _removeAfterKana;

    private KanaFolder(
        IEnumerable<(string From, string To)> replacements,
        IEnumerable<string> alwaysRemove,
        IEnumerable<string> removeAfterKana)
    {
        _replacements = replacements
            .GroupBy(r => r.From[0])
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.From.Length).ToArray());
        _alwaysRemove = new HashSet<string>(alwaysRemove, StringComparer.Ordinal);
        _removeAfterKana = new HashSet<string>(removeAfterKana, StringComparer.Ordinal);
    }

    internal static KanaFolder Load(System.IO.Stream json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var replacements = new List<(string, string)>();
        foreach (var r in root.GetProperty("replacements").EnumerateArray())
        {
            var from = r.GetProperty("from").GetString();
            var to = r.GetProperty("to").GetString();
            if (string.IsNullOrEmpty(from) || to is null)
            {
                throw new InvalidOperationException("kana-rules.json: replacements の from は空にできません。");
            }
            replacements.Add((from, to));
        }

        var marks = root.GetProperty("prolongedSoundMarks");
        return new KanaFolder(
            replacements,
            ReadStrings(marks.GetProperty("always")),
            ReadStrings(marks.GetProperty("afterKana")));
    }

    private static string[] ReadStrings(JsonElement array) =>
        array.EnumerateArray().Select(e => e.GetString() ?? string.Empty).Where(s => s.Length > 0).ToArray();

    /// <summary>カナを比較キー用に統一する。</summary>
    public string Fold(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input ?? string.Empty;
        }

        var sb = new StringBuilder(input.Length);
        // 直前の入力文字（置換前）がかなか、afterKana で削除された文字か
        var previousAllowsMarkRemoval = false;
        var i = 0;
        while (i < input.Length)
        {
            if (TryMatchReplacement(input, i, out var from, out var to))
            {
                sb.Append(to);
                i += from.Length;
                previousAllowsMarkRemoval = IsKana(from[from.Length - 1]);
                continue;
            }

            // 1 コードポイント（サロゲートペアなら 2 char）
            var length = char.IsHighSurrogate(input[i]) && i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]) ? 2 : 1;
            var current = input.Substring(i, length);

            if (_alwaysRemove.Contains(current))
            {
                previousAllowsMarkRemoval = length == 1 && IsKana(input[i]);
            }
            else if (previousAllowsMarkRemoval && _removeAfterKana.Contains(current))
            {
                // 削除。連続する長音記号も続けて削除できるよう true のまま
            }
            else
            {
                sb.Append(current);
                previousAllowsMarkRemoval = length == 1 && IsKana(input[i]);
            }

            i += length;
        }

        return sb.ToString();
    }

    private bool TryMatchReplacement(string input, int index, out string from, out string to)
    {
        if (_replacements.TryGetValue(input[index], out var candidates))
        {
            foreach (var (f, t) in candidates)
            {
                if (index + f.Length <= input.Length && string.CompareOrdinal(input, index, f, 0, f.Length) == 0)
                {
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
