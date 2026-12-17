namespace JaEntityName;

/// <summary>リポジトリの data/ から埋め込んだルール JSON を読み出す。</summary>
internal static class DataResources
{
    private const string Prefix = "JaEntityName.Data.";

    /// <summary>埋め込まれているデータファイル名の一覧（例：corporate-types.json）。</summary>
    public static IReadOnlyList<string> Names { get; } =
        typeof(DataResources).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(n => n[Prefix.Length..])
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

    /// <summary>data/ のファイルを開く。</summary>
    /// <param name="fileName">data/ 直下のファイル名（例：corporate-types.json）。</param>
    /// <exception cref="FileNotFoundException">埋め込まれていない場合。</exception>
    public static Stream Open(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);

        return typeof(DataResources).Assembly.GetManifestResourceStream(Prefix + fileName)
            ?? throw new FileNotFoundException($"Embedded data '{fileName}' was not found.", fileName);
    }
}
