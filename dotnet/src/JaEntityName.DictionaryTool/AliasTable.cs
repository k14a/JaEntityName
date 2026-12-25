using System.Text.RegularExpressions;

namespace JaEntityName.DictionaryTool;

/// <summary>別名辞書の 1 件。JSON の entities の要素になる。</summary>
internal sealed record AliasRow(string? Id, string Name, IReadOnlyList<string>? Aliases);

/// <summary>別名辞書（<see cref="AliasDictionary"/>）を表す CSV/TSV。</summary>
internal sealed partial class AliasTable : DictionaryTable<AliasRow> {
    public static readonly AliasTable Instance = new();

    private AliasTable() {
    }

    public override IReadOnlyList<string> Columns { get; } = ["id", "name", "aliases"];

    protected override IReadOnlyList<string[]> Examples { get; } = [
        ["#1234567890123", "株式会社青空製作所", "青空|アオゾラ製作所"],
        ["#A-001", "みどり商事株式会社", "みどり物産株式会社|ミドリ"],
        ["#", "山川銀行", "山銀"],
    ];

    public override string ToJson(IEnumerable<AliasRow> rows) => Serialize(new { Entities = rows });

    protected override AliasRow ReadRow(IReadOnlyList<string> cells, Action<string> addError) {
        var id = cells[0];
        // 表計算ソフトは 13 桁の法人番号を 1.23457E+12 のように書き出し、元の番号が失われる
        if (ScientificNotation().IsMatch(id)) {
            addError($"id が '{id}' になっています。表計算ソフトで列の書式を「文字列」にしてから、番号を入れ直してください。");
        }

        CheckName(cells[1], addError);
        return new AliasRow(id.Length == 0 ? null : id, cells[1], SplitValues(cells[2]));
    }

    protected override void CheckRows(IReadOnlyList<(int Line, AliasRow Row)> rows, List<(int Line, string Message)> errors) {
        // 件数が多くなりうるので、1 行ずつライブラリで読み、行をまたぐ重なりはここで調べる
        var lines = new Dictionary<(string? Id, string? Name), int>();
        foreach (var (line, row) in rows) {
            var key = row.Id is null ? (null, row.Name) : (row.Id, (string?)null);
            if (!lines.TryAdd(key, line)) {
                errors.Add((line, row.Id is null
                    ? $"name '{row.Name}' は、{lines[key]} 行目にもあります。1 行にまとめるか、id で区別してください。"
                    : $"id '{row.Id}' は、{lines[key]} 行目にもあります。1 行にまとめてください。"));
            }

            try {
                AliasDictionary.Parse(this.ToJson([row]));
            } catch (InvalidDataException e) {
                errors.Add((line, e.Message.Replace("aliases: entities[0].", string.Empty, StringComparison.Ordinal)));
            }
        }
    }

    [GeneratedRegex(@"^[0-9](\.[0-9]+)?[Ee]\+[0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex ScientificNotation();
}
