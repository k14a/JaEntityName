using System.Text;
using System.Text.Json;

namespace JaEntityName.Tests;

/// <summary>別名辞書。照合の結果は、両言語共通の tests/fixtures/alias-cases.json で確かめる。</summary>
public class AliasDictionaryTests {
    private const string Ntt = """{"entities": [{"id": "1", "name": "日本電信電話", "aliases": ["NTT"]}]}""";

    private static readonly JsonElement s_fixture = JsonDocument.Parse(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "alias-cases.json"))).RootElement;

    public static TheoryData<string> CaseIds =>
        new(s_fixture.GetProperty("cases").EnumerateArray().Select(c => c.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(CaseIds))]
    public void Find_MatchesSharedCase(string id) {
        var c = s_fixture.GetProperty("cases").EnumerateArray().Single(c => c.GetProperty("id").GetString() == id);
        var options = c.TryGetProperty("options", out var value) ? SharedCases.ParseOptions(value) : null;
        var dictionary = AliasDictionary.Parse(s_fixture.GetProperty("dictionary").GetRawText(), options);

        var actual = dictionary.Find(c.GetProperty("input").GetString()!);

        Assert.Equal(c.GetProperty("expected").EnumerateArray().Select(e => e.GetString()), actual.Select(e => e.Name));
    }

    [Fact]
    public void Find_ReturnsIdAndName() {
        var dictionary = AliasDictionary.Parse("""{"version": 1, "entities": [{"id": "1", "name": "A"}, {"name": "A"}]}""");

        Assert.Equal([new AliasEntity("1", "A"), new AliasEntity(null, "A")], dictionary.Find("A"));
    }

    [Theory]
    [InlineData("""{""", "JSON")]
    [InlineData("""[]""", "全体")]
    [InlineData("""{}""", "entities")]
    [InlineData("""{"version": 2, "entities": []}""", "version")]
    [InlineData("""{"types": []}""", "'types'")]
    [InlineData("""{"entities": {}}""", "entities")]
    [InlineData("""{"entities": ["A"]}""", "entities[0]")]
    [InlineData("""{"entities": [{"aliases": ["A"]}]}""", "name")]
    [InlineData("""{"entities": [{"name": "A", "aliases": "B"}]}""", "entities[0].aliases")]
    [InlineData("""{"entities": [{"name": "A", "alias": ["B"]}]}""", "'alias'")]
    [InlineData("""{"entities": [{"id": 1, "name": "A"}]}""", "entities[0].id")]
    [InlineData("""{"entities": [{"id": "", "name": "A"}]}""", "entities[0].id")]
    [InlineData("""{"entities": [{"name": "　"}]}""", "entities[0].name")]
    [InlineData("""{"entities": [{"name": "A", "aliases": ["・"]}]}""", "entities[0].aliases の '・'")]
    [InlineData("""{"entities": [{"id": "1", "name": "A"}, {"id": "1", "name": "B"}]}""", "entities[1].id の '1'")]
    [InlineData("""{"entities": [{"name": "A"}, {"name": "A"}]}""", "entities[1].name の 'A'")]
    public void Parse_Invalid_Throws(string json, string expected) {
        var e = Assert.Throws<InvalidDataException>(() => AliasDictionary.Parse(json));

        Assert.StartsWith("aliases: ", e.Message, StringComparison.Ordinal);
        Assert.Contains(expected, e.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_ReadsUtf8File(bool withBom) {
        var path = Path.GetTempFileName();
        try {
            File.WriteAllText(path, Ntt, new UTF8Encoding(withBom));

            Assert.Equal([new AliasEntity("1", "日本電信電話")], AliasDictionary.Load(path).Find("NTT"));
        } finally {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_NotUtf8_ThrowsWithPath() {
        var path = Path.GetTempFileName();
        try {
            // Shift_JIS の「委員会」
            File.WriteAllBytes(path, [0x88, 0xCF, 0x88, 0xF5, 0x89, 0xEF]);

            var e = Assert.Throws<InvalidDataException>(() => AliasDictionary.Load(path));

            Assert.StartsWith(path, e.Message, StringComparison.Ordinal);
        } finally {
            File.Delete(path);
        }
    }
}
