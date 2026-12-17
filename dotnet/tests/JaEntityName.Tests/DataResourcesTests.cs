namespace JaEntityName.Tests;

public class DataResourcesTests
{
    [Fact]
    public void Open_Missing_ThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => DataResources.Open("no-such-file.json"));
    }

    [Fact]
    public void Names_AreReadableJson()
    {
        foreach (var name in DataResources.Names)
        {
            using var stream = DataResources.Open(name);
            using var doc = System.Text.Json.JsonDocument.Parse(stream);
            Assert.NotNull(doc);
        }
    }
}
