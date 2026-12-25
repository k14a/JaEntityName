using System.Text;
using JaEntityName.DictionaryTool;

namespace JaEntityName.Tests;

/// <summary>CSV/TSV から追加辞書を作るコマンド（ja-entity-name-dict）。</summary>
public sealed class DictionaryToolTests : IDisposable {
    private const string Header = "name,aliases,position,wordBoundary,zengin\n";

    private readonly string _directory = Directory.CreateTempSubdirectory("ja-entity-name-dict-").FullName;

    public void Dispose() => Directory.Delete(this._directory, recursive: true);

    private string PathOf(string name) => Path.Combine(this._directory, name);

    private string WriteFile(string name, string text, Encoding? encoding = null) {
        var path = this.PathOf(name);
        File.WriteAllText(path, text, encoding ?? new UTF8Encoding(false));
        return path;
    }

    private static (int ExitCode, string Output, string Error) Run(params string[] args) {
        using var output = new StringWriter();
        using var error = new StringWriter();
        return (Cli.Run(args, output, error), output.ToString(), error.ToString());
    }

    private static EntityName Normalize(string name, string includePath) =>
        EntityNameNormalizer.Normalize(name, new EntityNameOptions { UserDictionary = UserDictionary.Load(includePath) });

    [Fact]
    public void Convert_CreatesJsonThatLibraryCanLoad() {
        var csv = this.WriteFile("in.csv", Header + "協会,(協)｜協会連合会,suffix,,\nテスト公社,,,,テス\n\"Foo,Bar.\",Foo|FooBar,SUFFIX,TRUE,\n");
        var json = this.PathOf("out.json");

        Assert.Equal((Cli.Success, ""), (Run("convert", csv, json).ExitCode, Run("check", csv).Error));

        Assert.Equal("協会", Normalize("山田(協)", json).CorporateType);
        Assert.Equal("協会", Normalize("山田協会連合会", json).CorporateType);
        Assert.Null(Normalize("協会山田", json).CorporateType);
        Assert.Equal("テスト公社", Normalize("テス)ヤマダ", json).CorporateType);
        Assert.Equal("Foo,Bar.", Normalize("ABC Foo", json).CorporateType);
        Assert.Null(Normalize("ABCFoo", json).CorporateType);
    }

    [Theory]
    [InlineData("t.csv", ',')]
    [InlineData("t.TSV", '\t')]
    public void Template_HasHeaderAndExamplesThatBecomeValid(string name, char delimiter) {
        var path = this.PathOf(name);
        Assert.Equal(Cli.Success, Run("template", path).ExitCode);

        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), File.ReadAllBytes(path)[..3]);
        var text = File.ReadAllText(path);
        Assert.StartsWith(string.Join(delimiter, CorporateTypeTable.Instance.Columns) + "\r\n", text, StringComparison.Ordinal);

        // 記入する前は、足す行がない
        var (exitCode, _, error) = Run("check", path);
        Assert.Equal(Cli.InvalidContent, exitCode);
        Assert.Contains("辞書に足す行がありません", error, StringComparison.Ordinal);

        // 記入例は、# を消せばそのまま使える
        var (types, errors) = CorporateTypeTable.Instance.Read(text.Replace("\n#", "\n", StringComparison.Ordinal).Replace("\n ", "\n# ", StringComparison.Ordinal), delimiter);
        Assert.Empty(errors);
        Assert.Equal(5, types.Count);
    }

    [Theory]
    [InlineData("name,position,aliases,wordBoundary,zengin\n", "2 列目は 'aliases' にしてください（今は 'position'）", "3 列目は 'position' にしてください（今は 'aliases'）")]
    [InlineData("name,aliases,position,wordBoundary\n", "5 列目 'zengin' がありません", "正しい列の並び")]
    [InlineData("name,aliases,position,wordBoundary,zengin,memo\n", "6 列目 'memo' は余分です", "正しい列の並び")]
    [InlineData("委員会,,suffix,,\n", "1 列目は 'name' にしてください（今は '委員会'）", "正しい列の並び")]
    [InlineData("name\taliases\tposition\twordBoundary\tzengin\n", "区切り文字がタブのようです", "")]
    [InlineData("", "見出しの行がありません", "")]
    public void Check_WrongLayout_IsReported(string text, params string[] expected) {
        var (exitCode, _, error) = Run("check", this.WriteFile("in.csv", text));

        Assert.Equal(Cli.InvalidContent, exitCode);
        Assert.All(expected, e => Assert.Contains(e, error, StringComparison.Ordinal));
    }

    [Fact]
    public void Read_ReportsAllErrorsWithLineNumbers() {
        var (_, errors) = CorporateTypeTable.Instance.Read(
            Header
            + "委員会,\"複数行の\r\nセル\",suffix,,\r\n" // 2〜3 行目
            + "協会,(協)\n" // 4
            + ",(空),,,\n" // 5
            + "協議会,(議),prefix,yes,\n" // 6
            + "\n#コメント\n" // 7〜8
            + "連盟,委員会|(連),,,\n" // 9
            + "連合,（連）,,,\n" // 10：9 行目は誤りとして除くので、重ならない
            + "同盟,連合,,,\n", // 11
            ',');

        Assert.Equal(
            [
                "4 行目: 列が 2 個あります。5 個にしてください。",
                "5 行目: name が空です。",
                "6 行目: position は suffix か any（省略可）にしてください（今は 'prefix'）。",
                "6 行目: wordBoundary は true か false（省略可）にしてください（今は 'yes'）。",
                "9 行目: 表記 '委員会' が '委員会' と '連盟' の両方にあります。",
                "11 行目: 表記 '連合' が '連合' と '同盟' の両方にあります。",
            ],
            errors);
    }

    [Theory]
    [InlineData("委員会,\"(委),suffix,,\n", "2 行目: 引用符 \" が閉じていません。")]
    [InlineData("委員会,\"(委)\"x,suffix,,\n", "2 行目: 引用符 \" で閉じたセルの後に文字があります。")]
    public void Read_BrokenQuotes_AreReported(string row, string expected) {
        Assert.Equal([expected], CorporateTypeTable.Instance.Read(Header + row, ',').Errors);
    }

    [Fact]
    public void Read_IgnoresEmptyCellsAndRowsAddedBySpreadsheets() {
        var (types, errors) = CorporateTypeTable.Instance.Read("name,aliases,position,wordBoundary,zengin,,\n委員会,\"a \"\"b\"\"\",,,,,\n,,,,,,\n協会,,,,", ',');

        Assert.Empty(errors);
        Assert.Equal(["委員会", "協会"], types.Select(t => t.Name));
        Assert.Equal(["a \"b\""], types[0].Aliases!);
    }

    [Fact]
    public void Encoding_ShiftJisNeedsOption_Utf16IsDetected() {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var sjis = this.WriteFile("sjis.csv", Header + "委員会,㈱委,suffix,,\n", Encoding.GetEncoding(932));
        var utf16 = this.WriteFile("utf16.tsv", (Header + "委員会,,suffix,,\n").Replace(',', '\t'), Encoding.Unicode);

        var (exitCode, _, error) = Run("check", sjis);
        Assert.Equal(Cli.InvalidContent, exitCode);
        Assert.Contains("--encoding shift_jis", error, StringComparison.Ordinal);
        Assert.Equal(Cli.Success, Run("check", sjis, "--encoding", "shift_jis").ExitCode);
        Assert.Equal(Cli.Success, Run("check", utf16).ExitCode);
    }

    [Fact]
    public void ExistingFile_IsNotOverwrittenWithoutForce() {
        var csv = this.WriteFile("in.csv", Header + "委員会,,suffix,,\n");
        var json = this.WriteFile("out.json", "元の内容");

        Assert.Equal(Cli.UsageError, Run("convert", csv, json).ExitCode);
        Assert.Equal(Cli.UsageError, Run("template", csv).ExitCode);
        Assert.Equal("元の内容", File.ReadAllText(json));

        Assert.Equal(Cli.Success, Run("convert", csv, json, "--force").ExitCode);
        Assert.Contains("委員会", File.ReadAllText(json), StringComparison.Ordinal);
    }

    [Fact]
    public void Convert_InvalidTable_DoesNotCreateJson() {
        var csv = this.WriteFile("in.csv", Header + "委員会,,prefix,,\n");

        Assert.Equal(Cli.InvalidContent, Run("convert", csv, this.PathOf("out.json")).ExitCode);
        Assert.False(File.Exists(this.PathOf("out.json")));
    }

    [Theory]
    [InlineData]
    [InlineData("unknown")]
    [InlineData("check")]
    [InlineData("check", "a.txt")]
    [InlineData("check", "missing.csv")]
    [InlineData("check", "a.csv", "--force")]
    [InlineData("check", "a.csv", "--encoding")]
    [InlineData("check", "a.csv", "--encoding", "euc-jp")]
    [InlineData("convert", "a.csv", "b.csv")]
    [InlineData("template", "a.csv", "--unknown")]
    public void WrongUsage_ReturnsUsageError(params string[] args) {
        var (exitCode, _, error) = Run(args);

        Assert.Equal(Cli.UsageError, exitCode);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Alias_Convert_CreatesJsonThatLibraryCanLoad() {
        var csv = this.WriteFile("in.csv", "id,name,aliases\n1234567890123,カナデビア株式会社,\"日立造船｜Kanadevia Co.,Ltd.\"\n,青葉銀行,\n");
        var json = this.PathOf("out.json");
        Assert.Equal(Cli.Success, Run("convert", csv, json, "--alias").ExitCode);

        var dictionary = AliasDictionary.Load(json);
        Assert.Equal([new AliasEntity("1234567890123", "カナデビア株式会社")], dictionary.Find("日立造船(株)"));
        Assert.Equal([new AliasEntity("1234567890123", "カナデビア株式会社")], dictionary.Find("KanadeviaCo.,Ltd."));
        Assert.Equal([new AliasEntity(null, "青葉銀行")], dictionary.Find("青葉銀行"));
    }

    [Theory]
    [InlineData("t.csv", ',')]
    [InlineData("t.tsv", '\t')]
    public void Alias_Template_ExamplesBecomeValid(string name, char delimiter) {
        var path = this.PathOf(name);
        Assert.Equal(Cli.Success, Run("template", path, "--alias").ExitCode);

        var text = File.ReadAllText(path);
        Assert.StartsWith(string.Join(delimiter, "id", "name", "aliases") + "\r\n", text, StringComparison.Ordinal);
        var (rows, errors) = AliasTable.Instance.Read(text.Replace("\n#", "\n", StringComparison.Ordinal).Replace("\n ", "\n# ", StringComparison.Ordinal), delimiter);
        Assert.Empty(errors);
        Assert.Equal(["1234567890123", "A-001", null], rows.Select(r => r.Id));
    }

    [Fact]
    public void Alias_Read_ReportsAllErrorsWithLineNumbers() {
        var (_, errors) = AliasTable.Instance.Read(
            "id,name,aliases\n"
            + "1,青葉,\n" // 2
            + "1,若葉,\n" // 3
            + "1.23457E+12,紅葉,\n" // 4
            + ",双葉,・\n" // 5
            + ",双葉,\n" // 6
            + "2,,\n", // 7
            ',');

        Assert.Equal(
            [
                "3 行目: id '1' は、2 行目にもあります。1 行にまとめてください。",
                "4 行目: id が '1.23457E+12' になっています。表計算ソフトで列の書式を「文字列」にしてから、番号を入れ直してください。",
                "5 行目: aliases の '・' は、比較用キーが空になるので使えません。",
                "6 行目: name '双葉' は、5 行目にもあります。1 行にまとめるか、id で区別してください。",
                "7 行目: name が空です。",
            ],
            errors);
    }

    [Fact]
    public void WrongKindOfTable_SuggestsOption() {
        var alias = this.WriteFile("alias.csv", "id,name,aliases\n1,青葉,\n");
        var types = this.WriteFile("types.csv", Header + "委員会,,suffix,,\n");

        Assert.Contains("--alias を付けて", Run("check", alias).Error, StringComparison.Ordinal);
        Assert.Contains("--alias を外して", Run("check", types, "--alias").Error, StringComparison.Ordinal);
    }
}
