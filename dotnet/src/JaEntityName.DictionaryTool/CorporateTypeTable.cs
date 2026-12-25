namespace JaEntityName.DictionaryTool;

/// <summary>追加辞書の 1 件。JSON の types の要素になる。</summary>
internal sealed record DictionaryType(
    string Name,
    IReadOnlyList<string>? Aliases,
    string? Position,
    bool? WordBoundary,
    IReadOnlyList<string>? Zengin);

/// <summary>法人格の追加辞書（<see cref="UserDictionary"/>）を表す CSV/TSV。</summary>
internal sealed class CorporateTypeTable : DictionaryTable<DictionaryType> {
    public static readonly CorporateTypeTable Instance = new();

    private CorporateTypeTable() {
    }

    public override IReadOnlyList<string> Columns { get; } = ["name", "aliases", "position", "wordBoundary", "zengin"];

    protected override IReadOnlyList<string[]> Examples { get; } = [
        ["#委員会", "", "suffix", "", ""],
        ["#協会", "(協)|（協会）", "suffix", "", ""],
        ["#株式会社", "カブシキガイシャ", "", "", ""],
        ["#Foundation", "Fdn.", "suffix", "true", ""],
        ["#信用金庫", "(信金)", "", "", "シンキン"],
    ];

    public override string ToJson(IEnumerable<DictionaryType> rows) => Serialize(new { Types = rows });

    protected override DictionaryType ReadRow(IReadOnlyList<string> cells, Action<string> addError) {
        var name = cells[0];
        CheckName(name, addError);

        // 表計算ソフトが TRUE に変えるので、大文字と小文字を区別しない
        var position = cells[2].ToLowerInvariant();
        if (position is not ("" or "any" or "suffix")) {
            addError($"position は suffix か any（省略可）にしてください（今は '{cells[2]}'）。");
        }

        var wordBoundary = cells[3].ToLowerInvariant();
        if (wordBoundary is not ("" or "true" or "false")) {
            addError($"wordBoundary は true か false（省略可）にしてください（今は '{cells[3]}'）。");
        }

        return new DictionaryType(
            name,
            SplitValues(cells[1]),
            position.Length == 0 ? null : position,
            wordBoundary.Length == 0 ? null : wordBoundary == "true",
            SplitValues(cells[4]));
    }

    /// <summary>ライブラリで実際に読み込み、表記の重なりなど、行をまたぐ誤りを調べる。</summary>
    protected override void CheckRows(IReadOnlyList<(int Line, DictionaryType Row)> rows, List<(int Line, string Message)> errors) {
        // ライブラリは最初の誤りで止まる。読める行の数を二分探索して誤りの行を求め、その行を除いて続きを調べる
        var remaining = rows.ToList();
        while (this.Validate(remaining, remaining.Count) is not null) {
            var valid = 0;
            var invalid = remaining.Count;
            while (invalid - valid > 1) {
                var middle = (valid + invalid) / 2;
                if (this.Validate(remaining, middle) is null) {
                    valid = middle;
                } else {
                    invalid = middle;
                }
            }

            errors.Add((remaining[invalid - 1].Line, this.Validate(remaining, invalid)!));
            remaining.RemoveAt(invalid - 1);
        }
    }

    private string? Validate(List<(int Line, DictionaryType Row)> rows, int count) {
        try {
            UserDictionary.Parse(this.ToJson(rows.Take(count).Select(r => r.Row)));
            return null;
        } catch (InvalidDataException e) {
            const string Source = "include: ";
            return e.Message.StartsWith(Source, StringComparison.Ordinal) ? e.Message[Source.Length..] : e.Message;
        }
    }
}
