using System.Text;

namespace JaEntityName.Tests;

public class CorporateTypeDictionaryTests
{
    [Theory]
    [InlineData("株式会社山田", "株式会社", CorporateTypePosition.Prefix, "山田")]
    [InlineData("山田株式会社", "株式会社", CorporateTypePosition.Suffix, "山田")]
    [InlineData("(株)山田", "株式会社", CorporateTypePosition.Prefix, "山田")]
    [InlineData("医療法人社団山田会", "医療法人社団", CorporateTypePosition.Prefix, "山田会")]
    [InlineData("山田会医療法人社団", "医療法人社団", CorporateTypePosition.Suffix, "山田会")]
    [InlineData("株式会社", null, CorporateTypePosition.None, "株式会社")]
    [InlineData("医療法人社団", null, CorporateTypePosition.None, "医療法人社団")]
    [InlineData("", null, CorporateTypePosition.None, "")]
    [InlineData("山田", null, CorporateTypePosition.None, "山田")]
    public void Extract_ReturnsExpected(string text, string? type, CorporateTypePosition position, string core)
    {
        var match = CorporateTypeDictionary.Default.Extract(text);

        Assert.Equal(type, match.CorporateType);
        Assert.Equal(position, match.Position);
        Assert.Equal(core, match.CoreName);
    }

    [Fact]
    public void Extract_LongestNotation_IsNotShortenedWhenRemainderIsEmpty()
    {
        // 最長一致で残りが空なら取り出さない。短い表記（医療法人）に切り替えて「社団」を本体にしない。
        var match = CorporateTypeDictionary.Default.Extract("医療法人社団");

        Assert.Null(match.CorporateType);
    }

    [Fact]
    public void Entries_AreAlreadyNormalized()
    {
        // 表記は NFKC と空白除去の後の形で書く（照合はその後の文字列に対して行うため）
        foreach (var (notation, _) in CorporateTypeDictionary.Default.Entries)
        {
            Assert.True(
                notation == notation.Normalize(NormalizationForm.FormKC) && !notation.Contains(' ', StringComparison.Ordinal),
                $"表記 '{notation}' が NFKC・空白除去の後の形ではありません。");
        }
    }

    [Fact]
    public void Entries_AreSortedLongestFirst()
    {
        var lengths = CorporateTypeDictionary.Default.Entries.Select(e => e.Notation.Length).ToList();
        Assert.Equal(lengths.OrderByDescending(l => l), lengths);
    }

    [Fact]
    public void Load_DuplicateNotation_Throws()
    {
        const string json = """
            {"types": [
              {"name": "株式会社", "aliases": ["(株)"]},
              {"name": "有限会社", "aliases": ["(株)"]}
            ]}
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        Assert.Throws<InvalidOperationException>(() => CorporateTypeDictionary.Load(stream));
    }
}
