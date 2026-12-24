using System.Text;

namespace JaEntityName.Tests;

public class BranchRulesTests {
    [Fact]
    public void Words_HaveNoVariantChars() {
        // 照合する側だけ字を揃えるので、語に異体字があると一致しなくなる
        foreach (var word in BranchRules.Default.Words) {
            Assert.Equal(word, VariantChars.Default.FoldForMatching(word));
            Assert.Equal(word, word.Normalize(NormalizationForm.FormKC));
        }
    }

    [Theory]
    [InlineData("支 店")]
    [InlineData("支店")]
    [InlineData("- 支店")]
    [InlineData("本店")]
    [InlineData("株式会社支店")]
    [InlineData("山田 支 店")]
    public void Normalize_WithoutHeadOrClearBoundary_DoesNotSplit(string name) {
        Assert.Null(EntityNameNormalizer.Normalize(name).BranchName);
    }

    [Theory]
    [InlineData("""{"words": [{"text": "", "afterSpace": true, "standalone": false}], "notBranch": []}""")]
    [InlineData("""{"words": [{"text": "支店", "afterSpace": true, "standalone": false}, {"text": "支店", "afterSpace": true, "standalone": false}], "notBranch": []}""")]
    [InlineData("""{"words": [], "notBranch": [""]}""")]
    public void Load_RejectsInvalidRules(string json) {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        Assert.Throws<InvalidOperationException>(() => BranchRules.Load(stream));
    }
}
