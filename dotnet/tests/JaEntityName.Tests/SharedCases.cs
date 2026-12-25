using System.Text.Json;

namespace JaEntityName.Tests;

/// <summary>tests/fixtures/cases.json の 1 件。</summary>
internal sealed record SharedCase(
    string Id,
    string Input,
    JsonElement Expected,
    EntityNameOptions Options,
    string? Skip,
    string? Note);

/// <summary>tests/fixtures/cases.json を読み込む。</summary>
internal static class SharedCases {
    private static readonly Lazy<IReadOnlyDictionary<string, SharedCase>> Cases = new(Load);

    public static IReadOnlyDictionary<string, SharedCase> All => Cases.Value;

    public static TheoryData<string> Ids() {
        var data = new TheoryData<string>();
        foreach (var id in All.Keys.Order(StringComparer.Ordinal)) {
            data.Add(id);
        }

        return data;
    }

    private static Dictionary<string, SharedCase> Load() {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "cases.json");
        using var stream = File.OpenRead(path);
        using var doc = JsonDocument.Parse(stream);

        var result = new Dictionary<string, SharedCase>(StringComparer.Ordinal);
        foreach (var item in doc.RootElement.GetProperty("cases").EnumerateArray()) {
            var c = new SharedCase(
                Id: item.GetProperty("id").GetString()!,
                Input: item.GetProperty("input").GetString()!,
                Expected: item.GetProperty("expected").Clone(),
                Options: item.TryGetProperty("options", out var options) ? ParseOptions(options) : EntityNameOptions.Default,
                Skip: item.TryGetProperty("skip", out var skip) ? skip.GetString() : null,
                Note: item.TryGetProperty("note", out var note) ? note.GetString() : null);

            if (!result.TryAdd(c.Id, c)) {
                throw new InvalidOperationException($"Duplicate case id '{c.Id}' in cases.json.");
            }
        }

        return result;
    }

    internal static EntityNameOptions ParseOptions(JsonElement options) {
        var result = EntityNameOptions.Default;
        foreach (var prop in options.EnumerateObject()) {
            result = prop.Name switch {
                "hiraganaToKatakana" => result with { HiraganaToKatakana = prop.Value.GetBoolean() },
                "removeProlongedSoundMarks" => result with { RemoveProlongedSoundMarks = prop.Value.GetBoolean() },
                "removeSymbols" => result with { RemoveSymbols = prop.Value.GetBoolean() },
                "unifyNameVariants" => result with { UnifyNameVariants = prop.Value.GetBoolean() },
                "userDictionary" => result with { UserDictionary = ParseUserDictionary(prop.Value) },
                _ => throw new InvalidOperationException($"Unknown option '{prop.Name}' in cases.json."),
            };
        }

        return result;
    }

    private static UserDictionary ParseUserDictionary(JsonElement value) {
        string? include = null;
        string? exclude = null;
        foreach (var prop in value.EnumerateObject()) {
            switch (prop.Name) {
                case "include":
                    include = prop.Value.GetRawText();
                    break;
                case "exclude":
                    exclude = string.Join('\n', prop.Value.EnumerateArray().Select(e => e.GetString()));
                    break;
                default:
                    throw new InvalidOperationException($"Unknown userDictionary field '{prop.Name}' in cases.json.");
            }
        }

        return UserDictionary.Parse(include, exclude);
    }
}
