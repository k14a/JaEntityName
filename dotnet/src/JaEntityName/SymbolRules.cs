using System.Text;
using System.Text.Json;

namespace JaEntityName;

/// <summary>
/// 記号のルール。data/symbol-rules.json（埋め込みリソース）から読む。
/// 規則の意味は JSON の "semantics" を参照（Python 版も同じ意味で実装する）。
/// </summary>
internal sealed class SymbolRules {
    private static readonly Lazy<SymbolRules> s_default = new(() => {
        using var stream = DataResources.Open("symbol-rules.json");
        return Load(stream);
    });

    /// <summary>埋め込みの symbol-rules.json から作ったインスタンス。</summary>
    public static SymbolRules Default => s_default.Value;

    private readonly Dictionary<char, char> _unify;
    private readonly HashSet<char> _remove;

    private SymbolRules(Dictionary<char, char> unify, HashSet<char> remove) {
        this._unify = unify;
        this._remove = remove;
    }

    /// <summary>記号の異体を揃える対応（異体 → 揃えた形）。</summary>
    public IReadOnlyDictionary<char, char> UnifyMap => this._unify;

    /// <summary>比較キーから消す記号。</summary>
    public IReadOnlySet<char> RemoveSet => this._remove;

    internal static SymbolRules Load(Stream json) {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var unify = new Dictionary<char, char>();
        foreach (var rule in root.GetProperty("unify").EnumerateArray()) {
            var to = ReadChar(rule.GetProperty("to"), "unify の to");
            foreach (var from in rule.GetProperty("from").EnumerateArray()) {
                if (!unify.TryAdd(ReadChar(from, "unify の from"), to)) {
                    throw new InvalidOperationException($"symbol-rules.json: unify の from '{from.GetString()}' が重複しています。");
                }
            }
        }

        var remove = new HashSet<char>();
        foreach (var c in root.GetProperty("remove").EnumerateArray()) {
            var ch = ReadChar(c, "remove");
            if (!remove.Add(ch) || unify.ContainsKey(ch)) {
                throw new InvalidOperationException($"symbol-rules.json: remove の '{ch}' が重複しているか、unify の from にあります。");
            }
        }

        return new SymbolRules(unify, remove);
    }

    // 記号はすべて BMP の1文字として書く決まり（サロゲートペアは使わない）
    private static char ReadChar(JsonElement element, string what) {
        var s = element.GetString();
        if (s is not { Length: 1 } || char.IsSurrogate(s[0])) {
            throw new InvalidOperationException($"symbol-rules.json: {what} は BMP の1文字にしてください（'{s}'）。");
        }

        return s[0];
    }

    /// <summary>記号の異体を揃える（CoreName と Key の両方に効く）。</summary>
    public string Unify(string text) {
        StringBuilder? sb = null;
        for (var i = 0; i < text.Length; i++) {
            if (this._unify.TryGetValue(text[i], out var to)) {
                sb ??= new StringBuilder(text, 0, i, text.Length);
                sb.Append(to);
            } else {
                sb?.Append(text[i]);
            }
        }

        return sb?.ToString() ?? text;
    }

    /// <summary>比較キーから記号を消す。</summary>
    public string Remove(string text) {
        StringBuilder? sb = null;
        for (var i = 0; i < text.Length; i++) {
            if (this._remove.Contains(text[i])) {
                sb ??= new StringBuilder(text, 0, i, text.Length);
            } else {
                sb?.Append(text[i]);
            }
        }

        return sb?.ToString() ?? text;
    }
}
