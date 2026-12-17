using System.Text.Json;

namespace JaEntityName.Tests;

/// <summary>両言語共通のテストケース（tests/fixtures/cases.json）を回す。</summary>
public class SharedCasesTests
{
    public static TheoryData<string> CaseIds => SharedCases.Ids();

    [Theory]
    [MemberData(nameof(CaseIds))]
    public void Normalize_MatchesSharedCase(string id)
    {
        var c = SharedCases.All[id];
        if (c.Skip is not null)
        {
            Assert.Skip(c.Skip);
        }

        var actual = EntityNameNormalizer.Normalize(c.Input);

        Assert.Equal(c.Input, actual.Original);

        // expected に書かれたフィールドだけを比べる（省略したものは検証しない）
        foreach (var prop in c.Expected.EnumerateObject())
        {
            switch (prop.Name)
            {
                case "key":
                    Assert.Equal(prop.Value.GetString(), actual.Key);
                    break;
                case "coreName":
                    Assert.Equal(prop.Value.GetString(), actual.CoreName);
                    break;
                case "corporateType":
                    Assert.Equal(StringOrNull(prop.Value), actual.CorporateType);
                    break;
                case "position":
                    Assert.Equal(ParsePosition(prop.Value.GetString()), actual.Position);
                    break;
                case "branchName":
                    Assert.Equal(StringOrNull(prop.Value), actual.BranchName);
                    break;
                default:
                    Assert.Fail($"Unknown expected field '{prop.Name}' in case '{id}'.");
                    break;
            }
        }
    }

    private static string? StringOrNull(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : value.GetString();

    private static CorporateTypePosition ParsePosition(string? value) => value switch
    {
        "none" => CorporateTypePosition.None,
        "prefix" => CorporateTypePosition.Prefix,
        "suffix" => CorporateTypePosition.Suffix,
        _ => throw new InvalidOperationException($"Unknown position '{value}'."),
    };
}
