namespace JaEntityName.Tests;

public class SymbolRulesTests {
    [Fact]
    public void UnifiedForms_AreAllRemovedFromKey() {
        // 揃えた後の形が remove にないと、異体だけが Key に残ってしまう
        foreach (var to in SymbolRules.Default.UnifyMap.Values.Distinct()) {
            Assert.Contains(to, SymbolRules.Default.RemoveSet);
        }
    }

    [Fact]
    public void ProlongedSoundMark_IsNotASymbol() {
        Assert.False(SymbolRules.Default.UnifyMap.ContainsKey('ー'));
        Assert.DoesNotContain('ー', SymbolRules.Default.RemoveSet);
    }

    [Theory]
    [InlineData("A－B", "A－B")]
    [InlineData("A-B", "A‐B")]
    [InlineData("A―B", "A‐B")]
    [InlineData("A·B", "A・B")]
    [InlineData("【株】", "(株)")]
    [InlineData("T’s", "T's")]
    [InlineData("山田", "山田")]
    public void Unify(string input, string expected) {
        Assert.Equal(expected, SymbolRules.Default.Unify(input));
    }

    [Theory]
    [InlineData("A&B", "AB")]
    [InlineData("A‐B・C.D", "ABCD")]
    [InlineData("二○○一", "二○○一")]
    [InlineData("山田", "山田")]
    public void Remove(string input, string expected) {
        Assert.Equal(expected, SymbolRules.Default.Remove(input));
    }

    [Fact]
    public void Load_RejectsCharInBothUnifyAndRemove() {
        var json = """{"unify": [{"to": "‐", "from": ["-"]}], "remove": ["-"]}""";
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
        Assert.Throws<InvalidOperationException>(() => SymbolRules.Load(stream));
    }
}
