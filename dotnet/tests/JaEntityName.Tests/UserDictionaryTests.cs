using System.Text;

namespace JaEntityName.Tests;

/// <summary>ユーザー辞書の読み込み。正規化の結果は cases.json の userdict-* で確かめる。</summary>
public class UserDictionaryTests {
    private const string Committee = """{"types": [{"name": "委員会", "position": "suffix"}]}""";

    [Fact]
    public void Normalize_DefaultOptions_AreNotAffectedByUserDictionary() {
        _ = UserDictionary.Parse(Committee, "株式会社");

        Assert.Null(EntityNameNormalizer.Normalize("山田委員会").CorporateType);
        Assert.Equal("株式会社", EntityNameNormalizer.Normalize("山田株式会社").CorporateType);
    }

    [Fact]
    public void Parse_Nothing_IsSameAsBuiltIn() {
        Assert.Equal(CorporateTypeDictionary.Default.Entries, UserDictionary.Parse().CorporateTypes.Entries);
    }

    [Fact]
    public void Parse_BuiltInJson_CanBeUsedAsInclude() {
        // 追加辞書は組み込みの辞書と同じ形式なので、そのまま読めて結果も変わらない
        using var reader = new StreamReader(DataResources.Open("corporate-types.json"));

        var dictionary = UserDictionary.Parse(reader.ReadToEnd());

        Assert.Equal(CorporateTypeDictionary.Default.Entries, dictionary.CorporateTypes.Entries);
    }

    [Theory]
    [InlineData("インク\nリミテッド\n")]
    [InlineData("\r\n# コメント\r\n  インク  \r\n\r\nリミテッド")]
    [InlineData("ｲﾝｸ\nリミテッド\nインク")]
    public void Parse_Exclude_SkipsBlankAndCommentLines(string exclude) {
        var removed = CorporateTypeDictionary.Default.Entries.Except(UserDictionary.Parse(excludeText: exclude).CorporateTypes.Entries);

        Assert.Equal(["インク", "リミテッド"], removed.Select(e => e.Notation).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Parse_SameNotationAfterNormalization_IsAllowed() {
        var dictionary = UserDictionary.Parse("""{"types": [{"name": "協会", "aliases": ["(協)", "（協）", "協 会"]}]}""");

        Assert.Equal(2, dictionary.CorporateTypes.Entries.Count(e => e.Name == "協会"));
    }

    [Fact]
    public void Parse_UnknownExclusion_ReportsLine() {
        var e = Assert.Throws<InvalidDataException>(() => UserDictionary.Parse(excludeText: "インク\n株式会杜"));

        Assert.Contains("2 行目の '株式会杜'", e.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{", "JSON")]
    [InlineData("[]", "全体")]
    [InlineData("{}", "types")]
    [InlineData("""{"version": 2, "types": []}""", "version")]
    [InlineData("""{"type": []}""", "'type'")]
    [InlineData("""{"types": {}}""", "types")]
    [InlineData("""{"types": ["委員会"]}""", "types[0]")]
    [InlineData("""{"types": [{"aliases": ["委員会"]}]}""", "name")]
    [InlineData("""{"types": [{"name": null}]}""", "types[0].name")]
    [InlineData("""{"types": [{"name": "　"}]}""", "types[0].name")]
    [InlineData("""{"types": [{"name": "委員会", "aliases": "委"}]}""", "types[0].aliases")]
    [InlineData("""{"types": [{"name": "委員会", "aliases": [""]}]}""", "types[0].aliases")]
    [InlineData("""{"types": [{"name": "委員会", "position": "prefix"}]}""", "types[0].position")]
    [InlineData("""{"types": [{"name": "委員会", "wordBoundary": "true"}]}""", "types[0].wordBoundary")]
    [InlineData("""{"types": [{"name": "委員会", "wordboundary": true}]}""", "'wordboundary'")]
    [InlineData("""{"types": [{"name": "委員会"}, {"name": "協会", "aliases": ["委員会"]}]}""", "'委員会' と '協会'")]
    public void Parse_InvalidInclude_Throws(string json, string expected) {
        var e = Assert.Throws<InvalidDataException>(() => UserDictionary.Parse(json));

        Assert.StartsWith("include: ", e.Message, StringComparison.Ordinal);
        Assert.Contains(expected, e.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_ReadsUtf8Files(bool withBom) {
        var directory = Directory.CreateTempSubdirectory();
        try {
            var encoding = new UTF8Encoding(withBom);
            var include = Path.Combine(directory.FullName, "include.json");
            var exclude = Path.Combine(directory.FullName, "exclude.txt");
            File.WriteAllText(include, Committee, encoding);
            File.WriteAllText(exclude, "インク\n", encoding);
            var options = new EntityNameOptions { UserDictionary = UserDictionary.Load(include, exclude) };

            Assert.Equal("委員会", EntityNameNormalizer.Normalize("山田委員会", options).CorporateType);
            Assert.Null(EntityNameNormalizer.Normalize("山田インク", options).CorporateType);
        } finally {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Load_NotUtf8_ThrowsWithPath() {
        var path = Path.GetTempFileName();
        try {
            // Shift_JIS の「委員会」
            File.WriteAllBytes(path, [0x88, 0xCF, 0x88, 0xF5, 0x89, 0xEF]);

            var e = Assert.Throws<InvalidDataException>(() => UserDictionary.Load(excludePath: path));

            Assert.StartsWith(path, e.Message, StringComparison.Ordinal);
        } finally {
            File.Delete(path);
        }
    }
}
