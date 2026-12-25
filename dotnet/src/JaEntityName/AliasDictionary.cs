using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace JaEntityName;

/// <summary>
/// 利用者が用意する別名辞書。略称や旧社名など、正規化では揃わない名前から会社を探す（例：NTT → 日本電信電話株式会社）。
/// </summary>
/// <remarks>
/// <para>辞書は JSON（schemas/entity-aliases.schema.json）。ライブラリにデータは入っていない。</para>
/// <para>
/// <see cref="EntityName.Key"/> には影響しない。社名変更などで辞書を直しても、保存済みの Key はそのまま使える。
/// </para>
/// <para>読み込みに時間がかかるので、名前ごとに作らず、1 度作ったものを使い回す。スレッドセーフ。</para>
/// </remarks>
[SuppressMessage("Naming", "CA1711", Justification = "コレクションではなく、利用者が用意する言葉の辞書という意味の名前。")]
public sealed class AliasDictionary {
    private readonly EntityNameOptions _options;

    // 比較用キー → その名前を持つ会社（辞書に書かれた順）
    private readonly Dictionary<string, List<Notation>> _notations = new(StringComparer.Ordinal);

    private AliasDictionary(EntityNameOptions options) {
        this._options = options;
    }

    /// <summary>ファイル（UTF-8 の JSON）から読み込む。</summary>
    /// <param name="path">別名辞書のパス。</param>
    /// <param name="options">辞書の名前と、探す名前の両方に使う正規化のオプション。省略すると既定のオプション。</param>
    /// <returns>読み込んだ辞書。</returns>
    /// <exception cref="InvalidDataException">ファイルの内容に誤りがある場合。</exception>
    public static AliasDictionary Load(string path, EntityNameOptions? options = null) {
        ArgumentNullException.ThrowIfNull(path);
        return Create(DictionaryJson.ReadFile(path), path, options);
    }

    /// <summary>文字列から読み込む。書式は <see cref="Load"/> で読むファイルと同じ。</summary>
    /// <param name="json">別名辞書（JSON）。</param>
    /// <param name="options">辞書の名前と、探す名前の両方に使う正規化のオプション。省略すると既定のオプション。</param>
    /// <returns>読み込んだ辞書。</returns>
    /// <exception cref="InvalidDataException">内容に誤りがある場合。</exception>
    public static AliasDictionary Parse(string json, EntityNameOptions? options = null) {
        ArgumentNullException.ThrowIfNull(json);
        return Create(json, "aliases", options);
    }

    /// <summary>代表の名前か別名が一致する会社を探す。</summary>
    /// <param name="name">企業名（正規化していないもの）。</param>
    /// <returns>見つかった会社（辞書に書かれた順）。なければ空。同じ名前を持つ会社が複数あれば、すべて返す。</returns>
    /// <remarks>
    /// <see cref="EntityName.Key"/> が同じで、<see cref="EntityName.CorporateType"/> が食い違わないものを一致とする。
    /// 法人格がどちらかにしかなければ、食い違いとはみなさない。
    /// </remarks>
    public IReadOnlyList<AliasEntity> Find(string name) {
        var target = EntityNameNormalizer.Normalize(name, this._options);
        if (!this._notations.TryGetValue(target.Key, out var notations)) {
            return [];
        }

        var result = new List<AliasEntity>();
        foreach (var (entity, corporateType) in notations) {
            // 1 つの会社の名前は続けて並ぶので、直前のものとだけ比べればよい
            if ((corporateType is null || target.CorporateType is null || corporateType == target.CorporateType)
                && (result.Count == 0 || !ReferenceEquals(result[^1], entity))) {
                result.Add(entity);
            }
        }

        return result;
    }

    private static AliasDictionary Create(string json, string source, EntityNameOptions? options) {
        var dictionary = new AliasDictionary(options ?? EntityNameOptions.Default);
        var reader = new DictionaryJson(source);
        using var doc = DictionaryJson.Parse(json, source);

        var entities = new HashSet<AliasEntity>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var item in reader.ReadRoot(doc.RootElement, "entities").EnumerateArray()) {
            var where = $"entities[{index++}]";
            var (entity, aliases) = ReadEntity(reader, item, where);

            // 同じ会社を 2 か所に書くと、片方だけを直す間違いが起きやすい
            if (entity.Id is not null && !ids.Add(entity.Id)) {
                throw reader.Error($"{where}.id の '{entity.Id}' は、前にもあります。1 つにまとめてください。");
            }

            if (!entities.Add(entity)) {
                throw reader.Error($"{where}.name の '{entity.Name}' は、前にもあります。1 つにまとめるか、id で区別してください。");
            }

            dictionary.Add(reader, entity, entity.Name, $"{where}.name");
            foreach (var alias in aliases) {
                dictionary.Add(reader, entity, alias, $"{where}.aliases");
            }
        }

        return dictionary;
    }

    private static (AliasEntity Entity, List<string> Aliases) ReadEntity(DictionaryJson reader, JsonElement value, string where) {
        reader.Require(value, JsonValueKind.Object, where);
        string? id = null;
        string? name = null;
        var aliases = new List<string>();
        foreach (var property in value.EnumerateObject()) {
            var propertyWhere = $"{where}.{property.Name}";
            switch (property.Name) {
                case "id":
                    id = reader.ReadString(property.Value, propertyWhere);
                    if (id.Length == 0) {
                        throw reader.Error($"{propertyWhere} が空です。使わないなら id を書かないでください。");
                    }

                    break;
                case "name":
                    name = reader.ReadString(property.Value, propertyWhere);
                    break;
                case "aliases":
                    reader.ReadStrings(property.Value, propertyWhere, aliases);
                    break;
                default:
                    throw reader.Error($"{where} に知らないプロパティ '{property.Name}' があります。");
            }
        }

        return name is null ? throw reader.Error($"{where} に name がありません。") : (new AliasEntity(id, name), aliases);
    }

    private void Add(DictionaryJson reader, AliasEntity entity, string name, string where) {
        var normalized = EntityNameNormalizer.Normalize(name, this._options);
        if (normalized.Key.Length == 0) {
            throw reader.Error($"{where} の '{name}' は、比較用キーが空になるので使えません。");
        }

        if (!this._notations.TryGetValue(normalized.Key, out var notations)) {
            this._notations.Add(normalized.Key, notations = []);
        }

        notations.Add(new Notation(entity, normalized.CorporateType));
    }

    private readonly record struct Notation(AliasEntity Entity, string? CorporateType);
}
