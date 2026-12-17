namespace JaEntityName.Tests;

public class EntityNameNormalizerTests {
    [Fact]
    public void Normalize_Null_Throws() {
        Assert.Throws<ArgumentNullException>(() => EntityNameNormalizer.Normalize(null!));
    }

    [Fact]
    public void Normalize_NullOptions_Throws() {
        Assert.Throws<ArgumentNullException>(() => EntityNameNormalizer.Normalize("みずほ", null!));
    }

    [Fact]
    public void Normalize_DefaultOptions_KeepsHiragana() {
        Assert.Equal(EntityNameNormalizer.Normalize("みずほ", EntityNameOptions.Default).Key, EntityNameNormalizer.Normalize("みずほ").Key);
        Assert.False(EntityNameOptions.Default.HiraganaToKatakana);
    }

    [Fact]
    public void Normalize_KeepsOriginal() {
        const string input = "ＡＢＣ　商事";

        var result = EntityNameNormalizer.Normalize(input);

        Assert.Equal(input, result.Original);
    }

    [Fact]
    public void Normalize_EmptyString_ReturnsEmptyKey() {
        var result = EntityNameNormalizer.Normalize(string.Empty);

        Assert.Equal(string.Empty, result.Key);
        Assert.Equal(CorporateTypePosition.None, result.Position);
    }
}
