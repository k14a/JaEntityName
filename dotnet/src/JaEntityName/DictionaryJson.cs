using System.Text;
using System.Text.Json;

namespace JaEntityName;

/// <summary>利用者が用意する辞書（JSON）を読むときの、共通の検査。誤りは <paramref name="source"/> を付けて知らせる。</summary>
/// <param name="source">誤りの前に付ける、ファイルのパスなど。</param>
internal sealed class DictionaryJson(string source) {
    private static readonly UTF8Encoding s_strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static string ReadFile(string path) {
        try {
            return File.ReadAllText(path, s_strictUtf8);
        } catch (DecoderFallbackException e) {
            throw new InvalidDataException($"{path}: UTF-8 で保存してください。", e);
        }
    }

    public static JsonDocument Parse(string json, string source) {
        try {
            return JsonDocument.Parse(json);
        } catch (JsonException e) {
            throw new InvalidDataException($"{source}: JSON として読めません。{e.Message}", e);
        }
    }

    /// <summary>全体を調べ、本体の配列を返す。</summary>
    /// <param name="root">JSON 全体。</param>
    /// <param name="arrayName">本体の配列のプロパティ名。</param>
    /// <param name="ignored">読み飛ばすプロパティ名（$schema と description のほか）。</param>
    public JsonElement ReadRoot(JsonElement root, string arrayName, params string[] ignored) {
        this.Require(root, JsonValueKind.Object, "全体");
        JsonElement? result = null;
        foreach (var property in root.EnumerateObject()) {
            if (property.Name == arrayName) {
                result = property.Value;
            } else if (property.Name == "version") {
                if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out var version) || version != 1) {
                    throw this.Error("version は 1 にしてください。");
                }
            } else if (property.Name is not ("$schema" or "description") && !ignored.Contains(property.Name)) {
                throw this.Error($"知らないプロパティ '{property.Name}' があります。");
            }
        }

        if (result is not { } array) {
            throw this.Error($"{arrayName} がありません。");
        }

        this.Require(array, JsonValueKind.Array, arrayName);
        return array;
    }

    public string ReadString(JsonElement value, string where) {
        this.Require(value, JsonValueKind.String, where);
        return value.GetString()!;
    }

    public void ReadStrings(JsonElement value, string where, List<string> result) {
        this.Require(value, JsonValueKind.Array, where);
        foreach (var item in value.EnumerateArray()) {
            result.Add(this.ReadString(item, where));
        }
    }

    public void Require(JsonElement value, JsonValueKind kind, string where) {
        if (value.ValueKind != kind) {
            var expected = kind switch {
                JsonValueKind.Object => "オブジェクト",
                JsonValueKind.Array => "配列",
                _ => "文字列",
            };
            throw this.Error($"{where} は{expected}にしてください。");
        }
    }

    public InvalidDataException Error(string message) => new($"{source}: {message}");
}
