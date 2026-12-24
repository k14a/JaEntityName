using System.Text.Json;

namespace JaEntityName.Evaluation;

/// <summary>
/// カナ・異体字の統一や記号の除去で同じ Key になった名前が、どの規則のグループ（data/kana-rules.json の group、
/// data/symbol-rules.json の remove は "symbol"、data/variant-chars.json の standard は "variant"）で同じになったかを調べる。
/// 評価の内訳を出すための近似で、各グループの置換を単純な文字列置換として当てる（長音の削除は直前の文字を見ない）。
/// </summary>
internal sealed class KanaRuleClassifier {
    private readonly List<(string Group, Func<string, string> Apply)> _groups = [];

    public KanaRuleClassifier() {
        using var stream = typeof(KanaRuleClassifier).Assembly.GetManifestResourceStream("kana-rules.json")
            ?? throw new InvalidOperationException("kana-rules.json が埋め込まれていません。");
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;

        var replacements = root.GetProperty("replacements").EnumerateArray()
            .Select(r => (From: r.GetProperty("from").GetString()!, To: r.GetProperty("to").GetString()!, Group: r.GetProperty("group").GetString()!))
            .ToList();
        foreach (var group in replacements.GroupBy(r => r.Group)) {
            var pairs = group.OrderByDescending(r => r.From.Length).Select(r => (r.From, r.To)).ToList();
            this._groups.Add((group.Key, s => ReplaceAll(s, pairs)));
        }

        var marks = root.GetProperty("prolongedSoundMarks");
        var prolonged = marks.GetProperty("always").EnumerateArray()
            .Concat(marks.GetProperty("afterKana").EnumerateArray())
            .Select(m => (m.GetString()!, string.Empty))
            .ToList();
        this._groups.Add(("prolonged-sound-mark", s => ReplaceAll(s, prolonged)));

        using var symbolStream = typeof(KanaRuleClassifier).Assembly.GetManifestResourceStream("symbol-rules.json")
            ?? throw new InvalidOperationException("symbol-rules.json が埋め込まれていません。");
        using var symbolDoc = JsonDocument.Parse(symbolStream);
        var symbols = symbolDoc.RootElement.GetProperty("remove").EnumerateArray()
            .Select(m => (m.GetString()!, string.Empty))
            .ToList();
        this._groups.Add(("symbol", s => ReplaceAll(s, symbols)));

        using var variantStream = typeof(KanaRuleClassifier).Assembly.GetManifestResourceStream("variant-chars.json")
            ?? throw new InvalidOperationException("variant-chars.json が埋め込まれていません。");
        using var variantDoc = JsonDocument.Parse(variantStream);
        var variants = variantDoc.RootElement.GetProperty("standard").EnumerateArray()
            .SelectMany(r => r.GetProperty("from").EnumerateArray().Select(f => (f.GetString()!, r.GetProperty("to").GetString()!)))
            .ToList();
        this._groups.Add(("variant", s => ReplaceAll(s, variants)));
    }

    private static string ReplaceAll(string s, List<(string From, string To)> pairs) {
        foreach (var (from, to) in pairs) {
            s = s.Replace(from, to, StringComparison.Ordinal);
        }

        return s;
    }

    /// <summary>1つのグループだけで全員が同じになるならそのグループ名、そうでなければ "multiple"。</summary>
    public string Classify(IEnumerable<string> coreNames) {
        var names = coreNames.Distinct(StringComparer.Ordinal).ToList();
        foreach (var (group, apply) in this._groups) {
            if (names.Select(apply).Distinct(StringComparer.Ordinal).Count() == 1) {
                return group;
            }
        }

        return "multiple";
    }
}
