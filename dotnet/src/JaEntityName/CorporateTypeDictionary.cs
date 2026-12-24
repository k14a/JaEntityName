using System.Text.Json;

namespace JaEntityName;

/// <summary>法人格を取り出した結果。</summary>
/// <param name="CorporateType">正規形の法人格（例：株式会社）。取り出さなかった場合は <see langword="null"/>。</param>
/// <param name="Position">法人格の位置。</param>
/// <param name="CoreName">法人格を取り除いた残り。</param>
internal readonly record struct CorporateTypeMatch(
    string? CorporateType,
    CorporateTypePosition Position,
    string CoreName);

/// <summary>
/// 法人格の辞書。data/corporate-types.json（埋め込みリソース）から読む。
/// 規則の意味は JSON の "semantics" を参照（Python 版も同じ意味で実装する）。
/// </summary>
internal sealed class CorporateTypeDictionary {
    private static readonly Lazy<CorporateTypeDictionary> s_default = new(() => {
        using var stream = DataResources.Open("corporate-types.json");
        return Load(stream);
    });

    /// <summary>埋め込みの corporate-types.json から作ったインスタンス。</summary>
    public static CorporateTypeDictionary Default => s_default.Value;

    // 表記 → 正規形。表記の長い順（同じ長さなら序数順）に並べる
    private readonly Entry[] _entries;

    // _entries を、ASCII だけでできた表記（英字表記）とそれ以外に分けたもの。並びは _entries と同じ
    private readonly Entry[] _asciiEntries;
    private readonly Entry[] _nonAsciiEntries;

    /// <summary>表記 1 つ分。</summary>
    /// <param name="Notation">表記。</param>
    /// <param name="Name">正規形。</param>
    /// <param name="SuffixOnly">末尾でだけ探す（type の position が suffix）。</param>
    /// <param name="WordBoundary">本体との境目で語が切れていることを求める（type の wordBoundary）。</param>
    internal readonly record struct Entry(string Notation, string Name, bool SuffixOnly, bool WordBoundary);

    private CorporateTypeDictionary(Entry[] entries) {
        this._entries = entries
            .OrderByDescending(e => e.Notation.Length)
            .ThenBy(e => ToAsciiLower(e.Notation), StringComparer.Ordinal)
            .ToArray();
        this._asciiEntries = this._entries.Where(e => IsAscii(e.Notation)).ToArray();
        this._nonAsciiEntries = this._entries.Where(e => !IsAscii(e.Notation)).ToArray();
    }

    private static bool IsAscii(string s) => s.All(c => c <= '\u007F');

    /// <summary>辞書にあるすべての表記（正規形と別表記）と、その正規形。</summary>
    public IReadOnlyList<(string Notation, string Name)> Entries => this._entries.Select(e => (e.Notation, e.Name)).ToArray();

    internal static CorporateTypeDictionary Load(Stream json) {
        using var doc = JsonDocument.Parse(json);

        var entries = new List<Entry>();
        // ASCII の英字だけ大文字・小文字を区別せずに重複を判定する
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in doc.RootElement.GetProperty("types").EnumerateArray()) {
            var name = type.GetProperty("name").GetString();
            if (string.IsNullOrEmpty(name)) {
                throw new InvalidOperationException("corporate-types.json: name は空にできません。");
            }

            var suffixOnly = false;
            if (type.TryGetProperty("position", out var position)) {
                suffixOnly = position.GetString() switch {
                    "suffix" => true,
                    "any" => false,
                    var other => throw new InvalidOperationException($"corporate-types.json: '{name}' の position '{other}' は suffix か any にしてください。"),
                };
            }

            var wordBoundary = type.TryGetProperty("wordBoundary", out var wb) && wb.GetBoolean();

            // 同じ name の type が前にあれば、name はその type の表記として加えてある
            if (names.Add(name)) {
                Add(name, name);
            }

            foreach (var alias in type.GetProperty("aliases").EnumerateArray()) {
                var notation = alias.GetString();
                if (string.IsNullOrEmpty(notation)) {
                    throw new InvalidOperationException($"corporate-types.json: '{name}' の aliases に空の値があります。");
                }

                Add(notation, name);
            }

            if (type.TryGetProperty("zengin", out var zengin)) {
                foreach (var abbreviation in zengin.EnumerateArray()) {
                    var a = abbreviation.GetString();
                    if (string.IsNullOrEmpty(a)) {
                        throw new InvalidOperationException($"corporate-types.json: '{name}' の zengin に空の値があります。");
                    }

                    foreach (var notation in ZenginNotations(a)) {
                        Add(notation, name);
                    }
                }
            }

            void Add(string notation, string name) {
                if (!seen.Add(ToAsciiLower(notation))) {
                    throw new InvalidOperationException($"corporate-types.json: 表記 '{notation}' が重複しています。");
                }

                entries.Add(new Entry(notation, name, suffixOnly, wordBoundary));
            }
        }

        return new CorporateTypeDictionary(entries.ToArray());
    }

    /// <summary>全銀形式の略語 a から、先頭用 a)、末尾用 (a、途中用 (a) の 3 つの表記を作る。</summary>
    internal static string[] ZenginNotations(string a) => [a + ")", "(" + a, "(" + a + ")"];

    /// <summary>表記を取り除いた辞書を作る。</summary>
    /// <param name="notations">取り除く表記（正規化した後の形）。</param>
    internal CorporateTypeDictionary Without(IEnumerable<string> notations) {
        var removed = notations.Select(ToAsciiLower).ToHashSet(StringComparer.Ordinal);
        return new CorporateTypeDictionary(this._entries.Where(e => !removed.Contains(ToAsciiLower(e.Notation))).ToArray());
    }

    /// <summary>表記を足した辞書を作る。同じ表記がすでにあれば、足すほうに置き換える。</summary>
    /// <param name="entries">足す表記（正規化した後の形で、互いに重複しないもの）。</param>
    internal CorporateTypeDictionary Override(IReadOnlyCollection<Entry> entries) =>
        new([.. this.Without(entries.Select(e => e.Notation))._entries, .. entries]);

    /// <summary>表記に対応する正規形。なければ <see langword="null"/>。</summary>
    /// <param name="notation">正規化した後の表記。</param>
    internal string? FindName(string notation) =>
        this._entries.FirstOrDefault(e => e.Notation.Length == notation.Length && AsciiCaseInsensitiveEquals(notation, 0, e.Notation)).Name;

    /// <summary>文字列の全体が法人格の表記かどうか。</summary>
    /// <param name="text">NFKC 正規化と空白の除去をした後の文字列。</param>
    public bool IsNotation(string text) =>
        this._entries.Any(e => e.Notation.Length == text.Length && AsciiCaseInsensitiveEquals(text, 0, e.Notation));

    /// <summary>
    /// 先頭、なければ末尾の法人格を最長一致で取り出す。
    /// </summary>
    /// <param name="text">NFKC 正規化と空白の除去をした後の企業名。</param>
    /// <param name="wordBreaks">
    /// 空白を除いた位置。<c>wordBreaks[i]</c> が <see langword="true"/> なら、元の名前では <c>text[i - 1]</c> と <c>text[i]</c> の間に空白があった。
    /// 長さは <c>text.Length + 1</c>。<see langword="null"/> なら空白はなかったものとする。
    /// </param>
    /// <param name="matchText">
    /// 照合に使う文字列（旧字体を揃えたものなど）。長さは <paramref name="text"/> と同じ。本体は <paramref name="text"/> から切り出す。
    /// <see langword="null"/> なら <paramref name="text"/> で照合する。
    /// </param>
    public CorporateTypeMatch Extract(string text, IReadOnlyList<bool>? wordBreaks = null, string? matchText = null) {
        ArgumentNullException.ThrowIfNull(text);
        if (wordBreaks is not null && wordBreaks.Count != text.Length + 1) {
            throw new ArgumentException("wordBreaks の長さは text.Length + 1 にしてください。", nameof(wordBreaks));
        }

        matchText ??= text;
        if (matchText.Length != text.Length) {
            throw new ArgumentException("matchText の長さは text と同じにしてください。", nameof(matchText));
        }

        // 英字だけの表記（K.K.・LLC・Inc. など）は、それ以外の表記が先頭にも末尾にもないときだけ使う。
        // Ｙ．Ｋ．Ｄｅｓｉｇｎ株式会社 の Y.K. のように、名前の一部の英字が先に一致するのを防ぐ。
        return Find(text, matchText, wordBreaks, this._nonAsciiEntries)
            ?? Find(text, matchText, wordBreaks, this._asciiEntries)
            ?? None(text);
    }

    private static CorporateTypeMatch? Find(string text, string matchText, IReadOnlyList<bool>? wordBreaks, Entry[] entries) {
        // 表記はどれも完全なコードポイント列なので、前方・後方一致で
        // サロゲートペアの途中で切れることはない。
        foreach (var e in entries) {
            if (!e.SuffixOnly
                && e.Notation.Length <= text.Length
                && AsciiCaseInsensitiveEquals(matchText, 0, e.Notation)
                && (!e.WordBoundary || IsWordBoundary(text, wordBreaks, e.Notation.Length))) {
                if (text.Length == e.Notation.Length) {
                    return None(text);
                }

                var core = TrimSeparators(text[e.Notation.Length..], fromStart: true);
                return new CorporateTypeMatch(e.Name, CorporateTypePosition.Prefix, core.Length == 0 ? text[e.Notation.Length..] : core);
            }
        }

        foreach (var e in entries) {
            var start = text.Length - e.Notation.Length;
            if (e.Notation.Length <= text.Length
                && AsciiCaseInsensitiveEquals(matchText, start, e.Notation)
                && (!e.WordBoundary || IsWordBoundary(text, wordBreaks, start))) {
                // 末尾でだけ探す表記は、先頭の探索で全体と一致していないので、ここで残りが空になりうる
                if (start == 0) {
                    return None(text);
                }

                var core = TrimSeparators(text[..start], fromStart: false);
                return new CorporateTypeMatch(e.Name, CorporateTypePosition.Suffix, core.Length == 0 ? text[..start] : core);
            }
        }

        return null;
    }

    // text[index - 1] と text[index] の間で語が切れているか。
    // 両側が ASCII の英数字で、元の名前でその間に空白がなければ、語の途中とみなす（Unlimited の Limited を取り出さないため）。
    // カタカナは語を続けて書くのがふつう（ジャパンリミテッド）なので切れ目を求めない。
    private static bool IsWordBoundary(string text, IReadOnlyList<bool>? wordBreaks, int index) {
        if (index <= 0 || index >= text.Length) {
            return true;
        }

        if (wordBreaks is not null && wordBreaks[index]) {
            return true;
        }

        return !(IsAsciiLetterOrDigit(text[index - 1]) && IsAsciiLetterOrDigit(text[index]));
    }

    private static bool IsAsciiLetterOrDigit(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9';

    // 本体と法人格の間の区切り（中黒・カンマ）を本体から除く（ABC,Inc. → ABC、エービーシー・インク → エービーシー）
    private static string TrimSeparators(string core, bool fromStart) =>
        fromStart ? core.TrimStart(Separators) : core.TrimEnd(Separators);

    private static readonly char[] Separators = ['・', ','];

    // 比較はコードポイント単位の完全一致。ただし ASCII の英字だけは大文字・小文字を区別しない。
    // char.ToLowerInvariant などはカルチャや Unicode の版で範囲が変わりうるため、A-Z に限って自前で畳む。
    private static bool AsciiCaseInsensitiveEquals(string text, int start, string notation) {
        for (var i = 0; i < notation.Length; i++) {
            if (ToAsciiLower(text[start + i]) != ToAsciiLower(notation[i])) {
                return false;
            }
        }

        return true;
    }

    private static char ToAsciiLower(char c) => c is >= 'A' and <= 'Z' ? (char)(c + ('a' - 'A')) : c;

    internal static string ToAsciiLower(string s) => string.Create(s.Length, s, static (span, source) => {
        for (var i = 0; i < source.Length; i++) {
            span[i] = ToAsciiLower(source[i]);
        }
    });

    private static CorporateTypeMatch None(string text) =>
        new(null, CorporateTypePosition.None, text);
}
