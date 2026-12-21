using System.Text.Json;

namespace JaEntityName.Tests;

public class KanaFolderTests {
    [Theory]
    [InlineData("", "")]
    [InlineData("キャノン", "キヤノン")]
    [InlineData("ヴァイオリン", "バイオリン")]
    [InlineData("ヴュ", "ビユ")]
    [InlineData("ゔぁ", "ば")]
    [InlineData("ㇰ", "ク")]
    [InlineData("コーー", "コ")]
    [InlineData("ー", "")]
    [InlineData("A-B", "A-B")]
    [InlineData("カ-", "カ")]
    [InlineData("カ・-", "カ・-")]
    [InlineData("𠮷野家ー", "𠮷野家")]
    public void Fold_ReturnsExpected(string input, string expected) {
        Assert.Equal(expected, KanaFolder.Default.Fold(input));
    }

    [Theory]
    [InlineData("みずほ", "みずほ", false)]
    [InlineData("みずほ", "ミズホ", true)]
    [InlineData("ぁゖゝゞ", "アケヽヾ", true)]
    [InlineData("ゕ", "カ", true)]
    [InlineData("ゟ", "ゟ", true)]
    [InlineData("ABC漢字ア", "ABC漢字ア", true)]
    public void Fold_HiraganaToKatakana(string input, string expected, bool hiraganaToKatakana) {
        Assert.Equal(expected, KanaFolder.Default.Fold(input, hiraganaToKatakana));
    }

    [Theory]
    [InlineData("マサール", "マサル", true)]
    [InlineData("マサール", "マサール", false)]
    [InlineData("ラーメン", "ラーメン", false)]
    [InlineData("サ〜ビス", "サ〜ビス", false)]
    [InlineData("ヴォーカル", "ボーカル", false)]
    [InlineData("A-B", "A-B", true)]
    public void Fold_RemoveProlongedSoundMarks(string input, string expected, bool removeProlongedSoundMarks) {
        Assert.Equal(expected, KanaFolder.Default.Fold(input, removeProlongedSoundMarks: removeProlongedSoundMarks));
    }

    [Fact]
    public void Fold_IsIdempotent_ForEveryRule() {
        foreach (var (from, _) in ReadReplacements()) {
            var once = KanaFolder.Default.Fold(from);
            Assert.Equal(once, KanaFolder.Default.Fold(once));
        }
    }

    [Fact]
    public void Rules_ToValuesAreAlreadyFolded() {
        // 置換結果は再走査しないため、to に置換対象が残っていてはいけない
        foreach (var (from, to) in ReadReplacements()) {
            Assert.True(KanaFolder.Default.Fold(to) == to, $"'{from}' -> '{to}' の to がさらに変換されます。");
        }
    }

    [Fact]
    public void Rules_FromValuesAreUnique() {
        var froms = ReadReplacements().Select(r => r.From).ToList();
        Assert.Equal(froms.Count, froms.Distinct(StringComparer.Ordinal).Count());
    }

    private static List<(string From, string To)> ReadReplacements() {
        using var stream = DataResources.Open("kana-rules.json");
        using var doc = JsonDocument.Parse(stream);
        return doc.RootElement.GetProperty("replacements").EnumerateArray()
            .Select(e => (e.GetProperty("from").GetString()!, e.GetProperty("to").GetString()!))
            .ToList();
    }
}
