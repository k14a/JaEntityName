using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JaEntityName.DictionaryTool;

/// <summary>追加辞書の 1 件。JSON の types の要素になる。</summary>
internal sealed record DictionaryType(
    string Name,
    IReadOnlyList<string>? Aliases,
    string? Position,
    bool? WordBoundary,
    IReadOnlyList<string>? Zengin);

/// <summary>追加辞書を表す CSV/TSV。1 行目は見出しで、列の並びは <see cref="Columns"/> のとおり。</summary>
internal static class DictionaryTable {
    /// <summary>列の名前と並び。名前は追加辞書の JSON のプロパティと同じ。</summary>
    public static readonly IReadOnlyList<string> Columns = ["name", "aliases", "position", "wordBoundary", "zengin"];

    private static readonly char[] s_valueSeparators = ['|', '｜'];

    private static readonly JsonSerializerOptions s_jsonOptions = new() {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    // # で始まる行は読み飛ばすので、例は消さなくてもよい
    private static readonly string[][] s_templateRows = [
        [.. Columns],
        ["# 先頭が # の行は読み飛ばします。以下は記入例です（# を消すと有効になります）", "", "", "", ""],
        ["#委員会", "", "suffix", "", ""],
        ["#協会", "(協)|（協会）", "suffix", "", ""],
        ["#株式会社", "カブシキガイシャ", "", "", ""],
        ["#Foundation", "Fdn.", "suffix", "true", ""],
        ["#信用金庫", "(信金)", "", "", "シンキン"],
    ];

    /// <summary>見出しと記入例だけの雛形を作る。</summary>
    public static string CreateTemplate(char delimiter) =>
        string.Concat(s_templateRows.Select(row => string.Join(delimiter, row) + "\r\n"));

    /// <summary>CSV/TSV を読み、レイアウトと内容を調べる。</summary>
    /// <returns>読めた行と、見つかった誤り（行の順）。誤りがなければ、そのまま辞書にできる。</returns>
    public static (IReadOnlyList<DictionaryType> Types, IReadOnlyList<string> Errors) Read(string text, char delimiter) {
        List<DelimitedRecord> records;
        try {
            records = DelimitedText.Parse(text, delimiter);
        } catch (FormatException e) {
            return ([], [e.Message]);
        }

        records.RemoveAll(IsSkipped);
        if (records.Count == 0) {
            return ([], [$"見出しの行がありません。1 行目を {string.Join(delimiter, Columns)} にしてください。"]);
        }

        // 見出しが違えば、どの列に何が入っているかわからないので、行の中身は見ない
        var headerErrors = CheckHeader(records[0], delimiter);
        if (headerErrors.Count > 0) {
            return ([], headerErrors);
        }

        var errors = new List<(int Line, string Message)>();
        var rows = new List<(int Line, DictionaryType Type)>();
        foreach (var record in records.Skip(1)) {
            var before = errors.Count;
            var type = ReadRow(record, message => errors.Add((record.Line, message)));
            if (errors.Count == before) {
                rows.Add((record.Line, type));
            }
        }

        if (records.Count == 1) {
            errors.Add((records[0].Line, "見出しの下に、辞書に足す行がありません。"));
        }

        CheckAsDictionary(rows, errors);
        return (
            rows.ConvertAll(r => r.Type),
            errors.OrderBy(e => e.Line).Select(e => $"{e.Line} 行目: {e.Message}").ToList());
    }

    /// <summary>追加辞書の JSON にする。</summary>
    public static string ToJson(IEnumerable<DictionaryType> types) =>
        JsonSerializer.Serialize(new { Types = types }, s_jsonOptions).ReplaceLineEndings("\n") + "\n";

    // 空の行（表計算ソフトが書く ,,,, を含む）と、# で始まる行
    private static bool IsSkipped(DelimitedRecord record) =>
        record.Cells.All(string.IsNullOrWhiteSpace) || record.Cells[0].TrimStart().StartsWith('#');

    // 表計算ソフトが右側に付ける空のセルは、列に数えない
    private static List<string> TrimExtraCells(DelimitedRecord record) {
        var cells = record.Cells.Select(c => c.Trim()).ToList();
        while (cells.Count > Columns.Count && cells[^1].Length == 0) {
            cells.RemoveAt(cells.Count - 1);
        }

        return cells;
    }

    private static List<string> CheckHeader(DelimitedRecord header, char delimiter) {
        var cells = TrimExtraCells(header);
        var errors = new List<string>();
        var otherDelimiter = delimiter == ',' ? '\t' : ',';
        if (cells.Count == 1 && cells[0].Contains(otherDelimiter, StringComparison.Ordinal)) {
            var (expected, actual) = delimiter == ',' ? ("コンマ", "タブ") : ("タブ", "コンマ");
            errors.Add($"{header.Line} 行目: 区切り文字が{actual}のようです。拡張子に合わせて{expected}で区切ってください（.csv はコンマ、.tsv はタブ）。");
            return errors;
        }

        for (var i = 0; i < Math.Max(cells.Count, Columns.Count); i++) {
            var expected = i < Columns.Count ? Columns[i] : null;
            var actual = i < cells.Count ? cells[i] : null;
            if (expected == actual) {
                continue;
            }

            errors.Add($"{header.Line} 行目: 見出しの {i + 1} 列目" + (expected, actual) switch {
                (null, _) => $" '{actual}' は余分です。",
                (_, null) => $" '{expected}' がありません。",
                _ => $"は '{expected}' にしてください（今は '{actual}'）。",
            });
        }

        if (errors.Count > 0) {
            errors.Add($"正しい列の並び: {string.Join(", ", Columns)}");
        }

        return errors;
    }

    private static DictionaryType ReadRow(DelimitedRecord record, Action<string> addError) {
        var cells = TrimExtraCells(record);
        if (cells.Count != Columns.Count) {
            addError($"列が {cells.Count} 個あります。{Columns.Count} 個にしてください。");
            return new DictionaryType(string.Empty, null, null, null, null);
        }

        var name = cells[0];
        if (name.Length == 0) {
            addError("name が空です。");
        } else if (name.IndexOfAny(s_valueSeparators) >= 0) {
            addError("name には値を 1 つだけ書いてください。別表記は aliases に書きます。");
        }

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

    private static string[]? SplitValues(string cell) {
        var values = cell.Split(s_valueSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return values.Length == 0 ? null : values;
    }

    /// <summary>ライブラリで実際に読み込み、表記の重なりなど、行をまたぐ誤りを調べる。</summary>
    private static void CheckAsDictionary(List<(int Line, DictionaryType Type)> rows, List<(int Line, string Message)> errors) {
        // ライブラリは最初の誤りで止まる。読める行の数を二分探索して誤りの行を求め、その行を除いて続きを調べる
        var remaining = rows.ToList();
        while (Validate(remaining, remaining.Count) is not null) {
            var valid = 0;
            var invalid = remaining.Count;
            while (invalid - valid > 1) {
                var middle = (valid + invalid) / 2;
                if (Validate(remaining, middle) is null) {
                    valid = middle;
                } else {
                    invalid = middle;
                }
            }

            errors.Add((remaining[invalid - 1].Line, Validate(remaining, invalid)!));
            remaining.RemoveAt(invalid - 1);
        }
    }

    private static string? Validate(List<(int Line, DictionaryType Type)> rows, int count) {
        try {
            UserDictionary.Parse(ToJson(rows.Take(count).Select(r => r.Type)));
            return null;
        } catch (InvalidDataException e) {
            const string Source = "include: ";
            return e.Message.StartsWith(Source, StringComparison.Ordinal) ? e.Message[Source.Length..] : e.Message;
        }
    }
}
