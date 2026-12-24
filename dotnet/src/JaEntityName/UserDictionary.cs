using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace JaEntityName;

/// <summary>
/// 利用者が用意する法人格の辞書。組み込みの法人格の辞書から表記を取り除き（除外リスト）、独自の表記を足す（追加辞書）。
/// <see cref="EntityNameOptions.UserDictionary"/> に指定して使う。
/// </summary>
/// <remarks>
/// <para>追加辞書は data/corporate-types.json と同じ形式の JSON（schemas/corporate-types.schema.json）、除外リストは 1 行に 1 表記のテキスト。</para>
/// <para>
/// 先に除外し、その後で足す。足す表記が組み込みの辞書にあれば、利用者のものを使う。
/// 表記は企業名と同じように正規化してから照合するので、㈱ や（株）のようにそのまま書いてよい。
/// </para>
/// <para>読み込みに時間がかかるので、名前ごとに作らず、1 度作ったものを使い回す。スレッドセーフ。</para>
/// </remarks>
[SuppressMessage("Naming", "CA1711", Justification = "コレクションではなく、利用者が用意する言葉の辞書という意味の名前。")]
public sealed class UserDictionary {
    private static readonly UTF8Encoding s_strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private UserDictionary(CorporateTypeDictionary corporateTypes) {
        this.CorporateTypes = corporateTypes;
    }

    /// <summary>組み込みの辞書に除外と追加を反映した、法人格の辞書。</summary>
    internal CorporateTypeDictionary CorporateTypes { get; }

    /// <summary>ファイル（UTF-8）から読み込む。</summary>
    /// <param name="includePath">追加辞書（JSON）のパス。使わないなら <see langword="null"/>。</param>
    /// <param name="excludePath">除外リスト（テキスト）のパス。使わないなら <see langword="null"/>。</param>
    /// <returns>読み込んだ辞書。</returns>
    /// <exception cref="InvalidDataException">ファイルの内容に誤りがある場合。</exception>
    public static UserDictionary Load(string? includePath = null, string? excludePath = null) =>
        Create(
            includePath is null ? null : ReadFile(includePath),
            excludePath is null ? null : ReadFile(excludePath),
            includePath ?? "include",
            excludePath ?? "exclude");

    /// <summary>文字列から読み込む。書式は <see cref="Load"/> で読むファイルと同じ。</summary>
    /// <param name="includeJson">追加辞書（JSON）。使わないなら <see langword="null"/>。</param>
    /// <param name="excludeText">除外リスト（1 行に 1 表記）。使わないなら <see langword="null"/>。</param>
    /// <returns>読み込んだ辞書。</returns>
    /// <exception cref="InvalidDataException">内容に誤りがある場合。</exception>
    public static UserDictionary Parse(string? includeJson = null, string? excludeText = null) =>
        Create(includeJson, excludeText, "include", "exclude");

    private static UserDictionary Create(string? includeJson, string? excludeText, string includeSource, string excludeSource) {
        EntityNameNormalizer.EnsureNormalizationAvailable();

        var dictionary = CorporateTypeDictionary.Default;
        if (excludeText is not null) {
            dictionary = Exclude(dictionary, excludeText, excludeSource);
        }

        if (includeJson is not null) {
            dictionary = dictionary.Override(ParseInclude(includeJson, includeSource, dictionary));
        }

        return new UserDictionary(dictionary);
    }

    private static string ReadFile(string path) {
        try {
            return File.ReadAllText(path, s_strictUtf8);
        } catch (DecoderFallbackException e) {
            throw new InvalidDataException($"{path}: UTF-8 で保存してください。", e);
        }
    }

    // 1 行に 1 表記。空行と、# で始まる行は読み飛ばす
    private static CorporateTypeDictionary Exclude(CorporateTypeDictionary dictionary, string text, string source) {
        var notations = new List<string>();
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++) {
            var notation = EntityNameNormalizer.NormalizeNotation(lines[i]);
            if (notation.Length == 0 || notation[0] == '#') {
                continue;
            }

            // 書き間違いに気づけるよう、何も除外しない行は誤りとする
            if (!dictionary.IsNotation(notation)) {
                throw new InvalidDataException($"{source}: {i + 1} 行目の '{lines[i].Trim()}' は、組み込みの法人格の辞書にない表記です。");
            }

            notations.Add(notation);
        }

        return dictionary.Without(notations);
    }

    private static List<CorporateTypeDictionary.Entry> ParseInclude(string json, string source, CorporateTypeDictionary dictionary) {
        JsonDocument doc;
        try {
            doc = JsonDocument.Parse(json);
        } catch (JsonException e) {
            throw new InvalidDataException($"{source}: JSON として読めません。{e.Message}", e);
        }

        using (doc) {
            return new IncludeReader(source, dictionary).Read(doc.RootElement);
        }
    }

    /// <summary>追加辞書の JSON を読む。綴り間違いに気づけるよう、知らないプロパティは誤りとする。</summary>
    private sealed class IncludeReader(string source, CorporateTypeDictionary dictionary) {
        private readonly List<CorporateTypeDictionary.Entry> _entries = [];

        // 正規化した表記（ASCII の英字は小文字） → それを書いた type の name
        private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);

        public List<CorporateTypeDictionary.Entry> Read(JsonElement root) {
            this.Require(root, JsonValueKind.Object, "全体");
            JsonElement? types = null;
            foreach (var property in root.EnumerateObject()) {
                switch (property.Name) {
                    case "types":
                        types = property.Value;
                        break;
                    case "version":
                        if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out var version) || version != 1) {
                            throw this.Error("version は 1 にしてください。");
                        }

                        break;
                    case "$schema" or "description" or "semantics":
                        break;
                    default:
                        throw this.Error($"知らないプロパティ '{property.Name}' があります。");
                }
            }

            if (types is not { } array) {
                throw this.Error("types がありません。");
            }

            this.Require(array, JsonValueKind.Array, "types");
            var index = 0;
            foreach (var type in array.EnumerateArray()) {
                this.ReadType(type, $"types[{index++}]");
            }

            return this._entries;
        }

        private void ReadType(JsonElement type, string where) {
            this.Require(type, JsonValueKind.Object, where);
            string? name = null;
            var aliases = new List<string>();
            var zengin = new List<string>();
            var suffixOnly = false;
            var wordBoundary = false;
            foreach (var property in type.EnumerateObject()) {
                var value = property.Value;
                var valueWhere = $"{where}.{property.Name}";
                switch (property.Name) {
                    case "name":
                        name = this.ReadString(value, valueWhere);
                        break;
                    case "aliases":
                        this.ReadStrings(value, valueWhere, aliases);
                        break;
                    case "zengin":
                        this.ReadStrings(value, valueWhere, zengin);
                        break;
                    case "position":
                        suffixOnly = this.ReadString(value, valueWhere) switch {
                            "suffix" => true,
                            "any" => false,
                            _ => throw this.Error($"{valueWhere} は suffix か any にしてください。"),
                        };
                        break;
                    case "wordBoundary":
                        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) {
                            throw this.Error($"{valueWhere} は true か false にしてください。");
                        }

                        wordBoundary = value.GetBoolean();
                        break;
                    case "group":
                        break;
                    default:
                        throw this.Error($"{where} に知らないプロパティ '{property.Name}' があります。");
                }
            }

            if (name is null) {
                throw this.Error($"{where} に name がありません。");
            }

            // 今ある法人格に別表記を足すだけなら、正規形そのものの規則（position など）は変えない
            var nameNotation = this.Normalize(name, $"{where}.name");
            if (dictionary.FindName(nameNotation) != name) {
                Add(nameNotation);
            }

            foreach (var alias in aliases) {
                Add(this.Normalize(alias, $"{where}.aliases"));
            }

            foreach (var abbreviation in zengin) {
                foreach (var notation in CorporateTypeDictionary.ZenginNotations(this.Normalize(abbreviation, $"{where}.zengin"))) {
                    Add(notation);
                }
            }

            void Add(string notation) {
                // ㈱ と (株) のように、正規化すると同じになる表記を並べて書いてもよい
                var key = CorporateTypeDictionary.ToAsciiLower(notation);
                if (this._names.TryGetValue(key, out var other)) {
                    if (other != name) {
                        throw this.Error($"表記 '{notation}' が '{other}' と '{name}' の両方にあります。");
                    }

                    return;
                }

                this._names.Add(key, name);
                this._entries.Add(new CorporateTypeDictionary.Entry(notation, name, suffixOnly, wordBoundary));
            }
        }

        private string Normalize(string notation, string where) {
            var result = EntityNameNormalizer.NormalizeNotation(notation);
            return result.Length > 0 ? result : throw this.Error($"{where} に空の値があります。");
        }

        private string ReadString(JsonElement value, string where) {
            this.Require(value, JsonValueKind.String, where);
            return value.GetString()!;
        }

        private void ReadStrings(JsonElement value, string where, List<string> result) {
            this.Require(value, JsonValueKind.Array, where);
            foreach (var item in value.EnumerateArray()) {
                result.Add(this.ReadString(item, where));
            }
        }

        private void Require(JsonElement value, JsonValueKind kind, string where) {
            if (value.ValueKind != kind) {
                var expected = kind switch {
                    JsonValueKind.Object => "オブジェクト",
                    JsonValueKind.Array => "配列",
                    _ => "文字列",
                };
                throw this.Error($"{where} は{expected}にしてください。");
            }
        }

        private InvalidDataException Error(string message) => new($"{source}: {message}");
    }
}
