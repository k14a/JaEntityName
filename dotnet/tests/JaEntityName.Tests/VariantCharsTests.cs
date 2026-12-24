using System.Text;

namespace JaEntityName.Tests;

public class VariantCharsTests {
    [Fact]
    public void AllCharacters_AreStableUnderNfkc() {
        // NFKC で変わる字（互換漢字など）を from に書いても、正規化の後なので一致しない
        foreach (var (from, to) in VariantChars.Default.Standard.Concat(VariantChars.Default.Optional)) {
            Assert.Equal(from.ToString(), from.ToString().Normalize(NormalizationForm.FormKC));
            Assert.Equal(to.ToString(), to.ToString().Normalize(NormalizationForm.FormKC));
        }
    }

    [Fact]
    public void CorporateTypeNotations_HaveNoVariantChars() {
        // 照合する側だけ字を揃えるので、辞書の表記に from の字があると一致しなくなる
        foreach (var (notation, _) in CorporateTypeDictionary.Default.Entries) {
            Assert.Equal(notation, VariantChars.Default.FoldForMatching(notation));
        }
    }

    [Theory]
    [InlineData("𠮷會", "𠮷会")]
    [InlineData("山田", "山田")]
    [InlineData("中嶋", "中嶋")]
    public void FoldForMatching_KeepsLength(string input, string expected) {
        Assert.Equal(expected, VariantChars.Default.FoldForMatching(input));
    }

    [Fact]
    public void Fold_KeepsUnpairedSurrogate() {
        Assert.Equal("高\uD842", VariantChars.Default.Fold("髙\uD842", includeOptional: false));
    }

    [Theory]
    [InlineData("""{"standard": [{"to": "会", "from": ["會"]}], "optional": [{"to": "合", "from": ["會"]}]}""")]
    [InlineData("""{"standard": [{"to": "会", "from": ["會", "會"]}], "optional": []}""")]
    [InlineData("""{"standard": [{"to": "会", "from": ["會"]}], "optional": [{"to": "會", "from": ["合"]}]}""")]
    [InlineData("""{"standard": [{"to": "会", "from": ["會社"]}], "optional": []}""")]
    [InlineData("""{"standard": [{"to": "会", "from": [""]}], "optional": []}""")]
    [InlineData("""{"standard": [{"to": "𠮷", "from": ["吉"]}], "optional": []}""")]
    public void Load_RejectsInvalidRules(string json) {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        Assert.Throws<InvalidOperationException>(() => VariantChars.Load(stream));
    }
}
