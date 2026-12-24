using System.Diagnostics;
using System.Globalization;
using System.Text;
using JaEntityName;
using JaEntityName.Evaluation;
using static JaEntityName.Evaluation.Evaluator;

// 使い方: dotnet run --project dotnet/tools/JaEntityName.Evaluation -c Release -- <全件データの zip か CSV> <出力先フォルダ>
if (args.Length != 2) {
    Console.Error.WriteLine("usage: JaEntityName.Evaluation <00_zenkoku_all_YYYYMMDD.zip|.csv> <output-dir>");
    return 2;
}

var input = args[0];
var outDir = args[1];
Directory.CreateDirectory(Path.Combine(outDir, "samples"));

var sw = Stopwatch.StartNew();
var evaluator = new Evaluator();
evaluator.Load(HoujinCsvReader.Read(input), n => Console.Error.WriteLine($"{n:N0} 件 {sw.Elapsed:mm\\:ss}"));
Console.Error.WriteLine($"読み込みと正規化: {evaluator.Entities.Count:N0} 件 {sw.Elapsed:mm\\:ss}");

var all = evaluator.Entities;
var active = all.Where(e => !e.Record.IsClosed).ToList();
var report = new StringBuilder();
const int SampleRows = 30;

string Pct(long n, long d) => d == 0 ? "-" : (100.0 * n / d).ToString("0.0", CultureInfo.InvariantCulture) + "%";
string N(long n) => n.ToString("N0", CultureInfo.InvariantCulture);
string KindLabel(string kind) => KindNames.TryGetValue(kind, out var name) ? $"{kind} {name}" : kind;
string Cell(string? s) => string.IsNullOrEmpty(s) ? "（なし）" : s.Replace("|", "\\|", StringComparison.Ordinal);
string Pos(CorporateTypePosition p) => p switch {
    CorporateTypePosition.Prefix => "前",
    CorporateTypePosition.Suffix => "後",
    _ => "なし",
};

void Table(string[] header, IEnumerable<string[]> rows) {
    report.AppendLine("| " + string.Join(" | ", header) + " |");
    report.AppendLine("|" + string.Concat(header.Select(h => " --- |")));
    foreach (var row in rows) {
        report.AppendLine("| " + string.Join(" | ", row) + " |");
    }

    report.AppendLine();
}

void Tsv(string file, string[] header, IEnumerable<string[]> rows) {
    using var w = new StreamWriter(Path.Combine(outDir, "samples", file), false, new UTF8Encoding(false));
    w.WriteLine(string.Join('\t', header));
    foreach (var row in rows) {
        w.WriteLine(string.Join('\t', row));
    }
}

string[] EntityRow(EvaluatedEntity e) => [
    e.Record.CorporateNumber, KindLabel(e.Record.Kind), e.Record.Prefecture + e.Record.City, e.Record.Name,
    e.Result.CorporateType ?? string.Empty, Pos(e.Result.Position), e.Result.CoreName, e.Result.Key,
];
string[] entityHeader = ["法人番号", "法人種別", "所在地", "商号又は名称", "CorporateType", "位置", "CoreName", "Key"];

// ---- 1. 概要 ----
report.AppendLine("## 1. 概要").AppendLine();
report.AppendLine($"- 行数 {N(all.Count)}（法人番号の重複 {N(evaluator.DuplicateNumbers)}）");
report.AppendLine($"- 閉鎖していない法人 {N(active.Count)}、閉鎖した法人 {N(all.Count - active.Count)}");
report.AppendLine("- 以下は特に断らない限り、閉鎖していない法人で数える").AppendLine();
Table(
    ["法人種別", "件数", "法人格を取り出せた", "取り出せなかった"],
    active.GroupBy(e => e.Record.Kind).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => {
        var hit = g.Count(e => e.Result.CorporateType != null);
        return new[] { KindLabel(g.Key), N(g.Count()), $"{N(hit)}（{Pct(hit, g.Count())}）", N(g.Count() - hit) };
    }));

// ---- 2. 法人格の表記と位置の分布 ----
report.AppendLine("## 2. 法人格の表記と位置の分布").AppendLine();
Table(
    ["CorporateType", "前", "後", "計", "前の割合"],
    active.Where(e => e.Result.CorporateType != null)
        .GroupBy(e => e.Result.CorporateType!)
        .OrderByDescending(g => g.Count())
        .Select(g => {
            var pre = g.Count(e => e.Result.Position == CorporateTypePosition.Prefix);
            return new[] { g.Key, N(pre), N(g.Count() - pre), N(g.Count()), Pct(pre, g.Count()) };
        }));

report.AppendLine("取り出した表記（NFKC・空白除去の後）の上位 40。").AppendLine();
Table(
    ["表記", "位置", "CorporateType", "件数"],
    active.Where(e => e.Result.CorporateType != null)
        .GroupBy(e => (e.Notation, e.Result.Position, e.Result.CorporateType))
        .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Notation, StringComparer.Ordinal)
        .Take(40)
        .Select(g => new[] { Cell(g.Key.Notation), Pos(g.Key.Position), g.Key.CorporateType!, N(g.Count()) }));

var nonCanonical = active.Where(e => e.Result.CorporateType != null && e.Notation != e.Result.CorporateType).ToList();
report.AppendLine($"正規形と違う表記（略記・全銀形式・英語表記など）で取り出したのは {N(nonCanonical.Count)} 件。").AppendLine();
Tsv("notation-noncanonical.tsv", [.. entityHeader, "表記"], nonCanonical.Select(e => (string[])[.. EntityRow(e), e.Notation]));

// ---- 3. 会社（法人種別 301〜305）での取り出し ----
report.AppendLine("## 3. 会社（法人種別 301〜305）での取り出し").AppendLine();
report.AppendLine("法人種別から決まる法人格と、名前から取り出した法人格を比べる。").AppendLine();
var companies = active.Where(e => ExpectedCorporateTypes.ContainsKey(e.Record.Kind)).ToList();
Table(
    ["法人種別", "件数", "一致", "別の法人格", "取り出せなかった"],
    companies.GroupBy(e => e.Record.Kind).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => {
        var expected = ExpectedCorporateTypes[g.Key];
        var ok = g.Count(e => e.Result.CorporateType == expected);
        var none = g.Count(e => e.Result.CorporateType == null);
        var other = g.Count() - ok - none;
        return new[] { KindLabel(g.Key), N(g.Count()), $"{N(ok)}（{Pct(ok, g.Count())}）", N(other), N(none) };
    }));

var companyMisses = companies.Where(e => e.Result.CorporateType != ExpectedCorporateTypes[e.Record.Kind]).ToList();
string MissReason(EvaluatedEntity e) {
    var expected = ExpectedCorporateTypes[e.Record.Kind];
    if (e.Result.CorporateType != null) {
        return $"別の法人格（{e.Result.CorporateType}）";
    }

    return e.Text.Contains(expected, StringComparison.Ordinal) ? "途中にある" : "名前に法人格の文字がない";
}

report.AppendLine("一致しなかったものの内訳。").AppendLine();
Table(
    ["理由", "件数"],
    companyMisses.GroupBy(MissReason).OrderByDescending(g => g.Count()).Take(20).Select(g => new[] { g.Key, N(g.Count()) }));
report.AppendLine($"例（先頭 {SampleRows} 件）。全件は `samples/company-mismatch.tsv`。").AppendLine();
Table(["法人種別", "商号又は名称", "取り出し", "理由"], companyMisses.Take(SampleRows).Select(e =>
    new[] { KindLabel(e.Record.Kind), Cell(e.Record.Name), Cell(e.Result.CorporateType), MissReason(e) }));
Tsv("company-mismatch.tsv", [.. entityHeader, "理由"], companyMisses.Select(e => (string[])[.. EntityRow(e), MissReason(e)]));

// ---- 4. 法人格を取り出せなかった名前の傾向 ----
report.AppendLine("## 4. 法人格を取り出せなかった名前の傾向").AppendLine();
var misses = active.Where(e => e.Result.CorporateType == null).ToList();
report.AppendLine($"取り出せなかったのは {N(misses.Count)} 件。法人種別ごとの件数は 1. の表を参照。").AppendLine();

void Endings(string title, IEnumerable<EvaluatedEntity> source, int length, bool head, int take) {
    report.AppendLine(title).AppendLine();
    Table(
        [head ? "先頭" : "末尾", "件数", "例"],
        source.Where(e => e.Text.Length > length)
            .GroupBy(e => head ? e.Text[..length] : e.Text[^length..])
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Take(take)
            .Select(g => new[] { Cell(g.Key), N(g.Count()), Cell(g.First().Record.Name) }));
}

// 「〇〇法人」で始まる・終わるもの（辞書にない法人格の候補）
static string? HoujinAffix(string text, bool head) {
    var i = head ? text.IndexOf("法人", StringComparison.Ordinal) : text.LastIndexOf("法人", StringComparison.Ordinal);
    if (i < 0) {
        return null;
    }

    if (head) {
        return i + 2 <= 12 && i + 2 < text.Length ? text[..(i + 2)] : null;
    }

    return i + 2 == text.Length && i > 0 ? text[Math.Max(0, i - 10)..] : null;
}

report.AppendLine("「〇〇法人」で始まる名前（先頭から最初の「法人」まで、12 文字以内）。辞書にない法人格の候補。").AppendLine();
Table(
    ["先頭", "件数", "例"],
    misses.Select(e => (Affix: HoujinAffix(e.Text, head: true), e)).Where(x => x.Affix != null)
        .GroupBy(x => x.Affix!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(30)
        .Select(g => new[] { Cell(g.Key), N(g.Count()), Cell(g.First().e.Record.Name) }));

Endings("末尾 2 文字の上位 30。", misses, 2, head: false, take: 30);
Endings("末尾 4 文字の上位 30。", misses, 4, head: false, take: 30);
Endings("法人種別 399（その他の設立登記法人）の末尾 4 文字の上位 20。", misses.Where(e => e.Record.Kind == "399"), 4, head: false, take: 20);
Endings("法人種別 499（その他）の末尾 4 文字の上位 20。", misses.Where(e => e.Record.Kind == "499"), 4, head: false, take: 20);
Endings("法人種別 401（外国会社等）の末尾 4 文字の上位 20。", misses.Where(e => e.Record.Kind == "401"), 4, head: false, take: 20);
Tsv("no-corporate-type.tsv", entityHeader, misses.Where(e => e.Record.Kind is not ("101" or "201")).Select(EntityRow));

// ---- 5. 同じ市区町村で同じ Key ----
report.AppendLine("## 5. 同じ市区町村で別法人が同じ Key になる件数").AppendLine();
report.AppendLine("閉鎖していない法人を、市区町村コードが同じもの同士で比べる（国外など市区町村コードがないものは除く）。");
report.AppendLine("「元の名前」は NFKC・空白除去の後の名前、「法人格＋Key」は CorporateType と Key の組。").AppendLine();
var byText = evaluator.FindCollisions(e => e.Text);
var byTypeKey = evaluator.FindCollisions(e => (e.Result.CorporateType ?? string.Empty) + "\u0001" + e.Result.Key);
var byKey = evaluator.FindCollisions(e => e.Result.Key);
Table(
    ["比べるもの", "まとまりの数", "含まれる法人の数"],
    new[] { ("元の名前", byText), ("法人格＋Key", byTypeKey), ("Key", byKey) }
        .Select(x => new[] { x.Item1, N(x.Item2.Count), N(x.Item2.Sum(g => g.Members.Count)) }));

report.AppendLine("Key が同じになったまとまりを、同じになった理由で分ける（上の理由を優先）。").AppendLine();
string CauseLabel(CollisionCause c) => c switch {
    CollisionCause.KanaFolding => "カナの統一・記号の除去で同じになった（CoreName が違う）",
    CollisionCause.CorporateTypeDiffers => "法人格だけ違う（株式会社山田 と 有限会社山田）",
    CollisionCause.NotationOrPosition => "法人格の表記・位置だけ違う（株式会社山田 と 山田株式会社）",
    _ => "元から同じ名前",
};
var byCause = byKey.GroupBy(g => g.Cause).OrderBy(g => g.Key).ToList();
Table(
    ["理由", "まとまりの数", "含まれる法人の数"],
    byCause.Select(g => new[] { CauseLabel(g.Key), N(g.Count()), N(g.Sum(x => x.Members.Count)) }));

var classifier = new KanaRuleClassifier();
var kanaGroups = byKey.Where(g => g.Cause == CollisionCause.KanaFolding)
    .Select(g => (Rule: classifier.Classify(g.Members.Select(m => m.Result.CoreName)), Group: g))
    .ToList();
report.AppendLine("「カナの統一・記号の除去で同じになった」まとまり（異体字の統一を含む）を、どの規則（`data/kana-rules.json` の group、記号の除去は `symbol`、異体字の統一は `variant`）だけで同じになるかで分ける。`multiple` は 1 つの規則では同じにならないもの。").AppendLine();
Table(
    ["規則", "まとまりの数", "含まれる法人の数", "例"],
    kanaGroups.GroupBy(x => x.Rule).OrderByDescending(g => g.Count()).Select(g => new[] {
        g.Key, N(g.Count()), N(g.Sum(x => x.Group.Members.Count)),
        string.Join(" / ", g.First().Group.Members.Select(m => m.Result.CoreName).Distinct(StringComparer.Ordinal).Take(3).Select(Cell)),
    }));

foreach (var cause in new[] { CollisionCause.KanaFolding, CollisionCause.CorporateTypeDiffers, CollisionCause.NotationOrPosition }) {
    var groups = byKey.Where(g => g.Cause == cause)
        .OrderBy(g => g.CityCode, StringComparer.Ordinal).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
    var file = cause switch {
        CollisionCause.KanaFolding => "collision-kana.tsv",
        CollisionCause.CorporateTypeDiffers => "collision-corporate-type.tsv",
        _ => "collision-notation.tsv",
    };
    report.AppendLine($"「{CauseLabel(cause)}」の例（{N(groups.Count)} まとまりのうち、間隔をあけて {Math.Min(SampleRows, groups.Count)} 件）。全件は `samples/{file}`。").AppendLine();
    var step = Math.Max(1, groups.Count / SampleRows);
    Table(
        ["所在地", "Key", "名前"],
        groups.Where((_, i) => i % step == 0).Take(SampleRows).Select(g => new[] {
            g.Members[0].Record.Prefecture + g.Members[0].Record.City,
            Cell(g.Key),
            string.Join(" / ", g.Members.Select(m => m.Record.Name).Distinct(StringComparer.Ordinal).Take(4).Select(Cell)),
        }));
    Tsv(file, ["グループ", .. entityHeader], groups.SelectMany((g, i) => g.Members.Select(m => (string[])[(i + 1).ToString(CultureInfo.InvariantCulture), .. EntityRow(m)])));
}

// Key が短いもの（同じになりやすい）
var shortKeys = active.Where(e => e.Result.Key.Length <= 1).ToList();
report.AppendLine($"Key が 1 文字以下の法人は {N(shortKeys.Count)} 件（空 {N(shortKeys.Count(e => e.Result.Key.Length == 0))} 件）。").AppendLine();

// ---- 6. 支店名の切り離し ----
report.AppendLine("## 6. 支店名の切り離し").AppendLine();
var branches = active.Where(e => e.Result.BranchName != null).ToList();
report.AppendLine($"支店名を切り離したのは {N(branches.Count)} 件。登記された法人名なので、国内の会社（301〜305）では社名の一部を誤って切ったものが混ざりうる。").AppendLine();

// 途中の法人格の後で切ったか、空白で切ったか
static string Boundary(EvaluatedEntity e) => e.Result.Position == CorporateTypePosition.Suffix ? "途中の法人格" : "空白";
Table(
    ["法人種別", "切れ目", "件数", "例"],
    branches.GroupBy(e => (e.Record.Kind, Boundary: Boundary(e)))
        .OrderBy(g => g.Key.Kind, StringComparer.Ordinal).ThenBy(g => g.Key.Boundary, StringComparer.Ordinal)
        .Select(g => new[] { KindLabel(g.Key.Kind), g.Key.Boundary, N(g.Count()), Cell(g.First().Record.Name) }));
Table(
    ["BranchName の末尾 2 文字", "切れ目", "件数", "例"],
    branches.GroupBy(e => (Tail: e.Result.BranchName![^Math.Min(2, e.Result.BranchName!.Length)..], Boundary: Boundary(e)))
        .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Tail, StringComparer.Ordinal)
        .Select(g => new[] { Cell(g.Key.Tail), g.Key.Boundary, N(g.Count()), string.Join(" / ", g.Take(3).Select(e => Cell(e.Record.Name))) }));
report.AppendLine("全件は `samples/branch.tsv`。").AppendLine();
Tsv("branch.tsv", [.. entityHeader, "BranchName", "切れ目"], branches.Select(e => (string[])[.. EntityRow(e), e.Result.BranchName!, Boundary(e)]));

// ---- 7. 使い分けられることのある異体字も揃えた場合 ----
report.AppendLine("## 7. 使い分けられることのある異体字も揃えた場合（UnifyNameVariants）").AppendLine();
var nameVariantOptions = new EntityNameOptions { UnifyNameVariants = true };
var byVariantKey = evaluator.FindCollisions(e => EntityNameNormalizer.Normalize(e.Record.Name, nameVariantOptions).Key);
var variantGroups = byVariantKey
    .Where(g => g.Members.Select(m => m.Result.Key).Distinct(StringComparer.Ordinal).Count() > 1)
    .OrderBy(g => g.CityCode, StringComparer.Ordinal).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
report.AppendLine($"同じ市区町村で同じ `Key` になる法人は {N(byVariantKey.Sum(g => g.Members.Count))} 件。既定の設定では違う `Key` だったものが同じになったのは {N(variantGroups.Count)} まとまり・{N(variantGroups.Sum(g => g.Members.Count))} 件。").AppendLine();
Table(
    ["所在地", "Key", "名前"],
    variantGroups.Where((_, i) => i % Math.Max(1, variantGroups.Count / SampleRows) == 0).Take(SampleRows).Select(g => new[] {
        g.Members[0].Record.Prefecture + g.Members[0].Record.City,
        Cell(g.Key),
        string.Join(" / ", g.Members.Select(m => m.Record.Name).Distinct(StringComparer.Ordinal).Take(4).Select(Cell)),
    }));
Tsv("collision-name-variant.tsv", ["グループ", .. entityHeader], variantGroups.SelectMany((g, i) => g.Members.Select(m => (string[])[(i + 1).ToString(CultureInfo.InvariantCulture), .. EntityRow(m)])));

var path = Path.Combine(outDir, "report.md");
File.WriteAllText(path, report.ToString().TrimEnd() + "\n", new UTF8Encoding(false));
Console.Error.WriteLine($"{path} に書き出した（{sw.Elapsed:mm\\:ss}）");
return 0;
