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
    private readonly (string Notation, string Name)[] _entries;

    // _entries を、ASCII だけでできた表記（英字表記）とそれ以外に分けたもの。並びは _entries と同じ
    private readonly (string Notation, string Name)[] _asciiEntries;
    private readonly (string Notation, string Name)[] _nonAsciiEntries;

    private CorporateTypeDictionary((string Notation, string Name)[] entries) {
        this._entries = entries
            .OrderByDescending(e => e.Notation.Length)
            .ThenBy(e => ToAsciiLower(e.Notation), StringComparer.Ordinal)
            .ToArray();
        this._asciiEntries = this._entries.Where(e => IsAscii(e.Notation)).ToArray();
        this._nonAsciiEntries = this._entries.Where(e => !IsAscii(e.Notation)).ToArray();
    }

    private static bool IsAscii(string s) => s.All(c => c <= '\u007F');

    /// <summary>辞書にあるすべての表記（正規形と別表記）と、その正規形。</summary>
    public IReadOnlyList<(string Notation, string Name)> Entries => this._entries;

    internal static CorporateTypeDictionary Load(Stream json) {
        using var doc = JsonDocument.Parse(json);

        var entries = new List<(string, string)>();
        // ASCII の英字だけ大文字・小文字を区別せずに重複を判定する
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in doc.RootElement.GetProperty("types").EnumerateArray()) {
            var name = type.GetProperty("name").GetString();
            if (string.IsNullOrEmpty(name)) {
                throw new InvalidOperationException("corporate-types.json: name は空にできません。");
            }

            Add(name, name);
            foreach (var alias in type.GetProperty("aliases").EnumerateArray()) {
                var notation = alias.GetString();
                if (string.IsNullOrEmpty(notation)) {
                    throw new InvalidOperationException($"corporate-types.json: '{name}' の aliases に空の値があります。");
                }

                Add(notation, name);
            }

            // 全銀形式の略語 a から、先頭用 a)、末尾用 (a、途中用 (a) の3つを作る
            if (type.TryGetProperty("zengin", out var zengin)) {
                foreach (var abbreviation in zengin.EnumerateArray()) {
                    var a = abbreviation.GetString();
                    if (string.IsNullOrEmpty(a)) {
                        throw new InvalidOperationException($"corporate-types.json: '{name}' の zengin に空の値があります。");
                    }

                    Add(a + ")", name);
                    Add("(" + a, name);
                    Add("(" + a + ")", name);
                }
            }
        }

        return new CorporateTypeDictionary(entries.ToArray());

        void Add(string notation, string name) {
            if (!seen.Add(ToAsciiLower(notation))) {
                throw new InvalidOperationException($"corporate-types.json: 表記 '{notation}' が重複しています。");
            }

            entries.Add((notation, name));
        }
    }

    /// <summary>
    /// 先頭、なければ末尾の法人格を最長一致で取り出す。
    /// </summary>
    /// <param name="text">NFKC 正規化と空白の除去をした後の企業名。</param>
    public CorporateTypeMatch Extract(string text) {
        ArgumentNullException.ThrowIfNull(text);

        // 英字だけの表記（K.K.・LLC・Inc. など）は、それ以外の表記が先頭にも末尾にもないときだけ使う。
        // Ｙ．Ｋ．Ｄｅｓｉｇｎ株式会社 の Y.K. のように、名前の一部の英字が先に一致するのを防ぐ。
        return Find(text, this._nonAsciiEntries)
            ?? Find(text, this._asciiEntries)
            ?? None(text);
    }

    private static CorporateTypeMatch? Find(string text, (string Notation, string Name)[] entries) {
        // 表記はどれも完全なコードポイント列なので、前方・後方一致で
        // サロゲートペアの途中で切れることはない。
        foreach (var (notation, name) in entries) {
            if (notation.Length <= text.Length && AsciiCaseInsensitiveEquals(text, 0, notation)) {
                return text.Length == notation.Length
                    ? None(text)
                    : new CorporateTypeMatch(name, CorporateTypePosition.Prefix, text[notation.Length..]);
            }
        }

        foreach (var (notation, name) in entries) {
            if (notation.Length <= text.Length && AsciiCaseInsensitiveEquals(text, text.Length - notation.Length, notation)) {
                // 先頭で見つからなかったので、ここで残りが空になることはない
                return new CorporateTypeMatch(name, CorporateTypePosition.Suffix, text[..^notation.Length]);
            }
        }

        return null;
    }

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

    private static string ToAsciiLower(string s) => string.Create(s.Length, s, static (span, source) => {
        for (var i = 0; i < source.Length; i++) {
            span[i] = ToAsciiLower(source[i]);
        }
    });

    private static CorporateTypeMatch None(string text) =>
        new(null, CorporateTypePosition.None, text);
}
