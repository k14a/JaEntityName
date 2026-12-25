using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JaEntityName.DictionaryTool;

/// <summary>辞書を表す CSV/TSV。1 行目は見出しで、列の並びは <see cref="Columns"/> のとおり。</summary>
internal interface IDictionaryTable {
    /// <summary>列の名前と並び。名前は辞書の JSON のプロパティと同じ。</summary>
    IReadOnlyList<string> Columns { get; }

    /// <summary>見出しと記入例だけの雛形を作る。</summary>
    string CreateTemplate(char delimiter);

    /// <summary>CSV/TSV を調べ、辞書の JSON にする。</summary>
    /// <returns>辞書に入る件数と JSON、見つかった誤り（行の順）。誤りがあれば、JSON は使えない。</returns>
    (int Count, string Json, IReadOnlyList<string> Errors) Convert(string text, char delimiter);
}

/// <summary>辞書を表す CSV/TSV の、辞書の種類によらない部分。</summary>
/// <typeparam name="T">1 行の内容。JSON の配列の要素になる。</typeparam>
internal abstract class DictionaryTable<T> : IDictionaryTable {
    private static readonly char[] s_valueSeparators = ['|', '｜'];

    private static readonly JsonSerializerOptions s_jsonOptions = new() {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    public abstract IReadOnlyList<string> Columns { get; }

    /// <summary>雛形に入れる記入例。# で始まる行は読み飛ばすので、例は消さなくてもよい。</summary>
    protected abstract IReadOnlyList<string[]> Examples { get; }

    public string CreateTemplate(char delimiter) {
        string[] note = ["# 先頭が # の行は読み飛ばします。以下は記入例です（# を消すと有効になります）", .. Enumerable.Repeat(string.Empty, this.Columns.Count - 1)];
        return string.Concat(new[] { [.. this.Columns], note }.Concat(this.Examples).Select(row => string.Join(delimiter, row) + "\r\n"));
    }

    public (int Count, string Json, IReadOnlyList<string> Errors) Convert(string text, char delimiter) {
        var (rows, errors) = this.Read(text, delimiter);
        return (rows.Count, this.ToJson(rows), errors);
    }

    /// <summary>CSV/TSV を読み、レイアウトと内容を調べる。</summary>
    /// <returns>読めた行と、見つかった誤り（行の順）。誤りがなければ、そのまま辞書にできる。</returns>
    public (IReadOnlyList<T> Rows, IReadOnlyList<string> Errors) Read(string text, char delimiter) {
        List<DelimitedRecord> records;
        try {
            records = DelimitedText.Parse(text, delimiter);
        } catch (FormatException e) {
            return ([], [e.Message]);
        }

        records.RemoveAll(IsSkipped);
        if (records.Count == 0) {
            return ([], [$"見出しの行がありません。1 行目を {string.Join(delimiter, this.Columns)} にしてください。"]);
        }

        // 見出しが違えば、どの列に何が入っているかわからないので、行の中身は見ない
        var headerErrors = this.CheckHeader(records[0], delimiter);
        if (headerErrors.Count > 0) {
            return ([], headerErrors);
        }

        var errors = new List<(int Line, string Message)>();
        var rows = new List<(int Line, T Row)>();
        foreach (var record in records.Skip(1)) {
            var before = errors.Count;
            var cells = this.TrimExtraCells(record);
            if (cells.Count != this.Columns.Count) {
                errors.Add((record.Line, $"列が {cells.Count} 個あります。{this.Columns.Count} 個にしてください。"));
                continue;
            }

            var row = this.ReadRow(cells, message => errors.Add((record.Line, message)));
            if (errors.Count == before) {
                rows.Add((record.Line, row));
            }
        }

        if (records.Count == 1) {
            errors.Add((records[0].Line, "見出しの下に、辞書に足す行がありません。"));
        }

        this.CheckRows(rows, errors);
        return (
            rows.ConvertAll(r => r.Row),
            errors.OrderBy(e => e.Line).Select(e => $"{e.Line} 行目: {e.Message}").ToList());
    }

    /// <summary>辞書の JSON にする。</summary>
    public abstract string ToJson(IEnumerable<T> rows);

    /// <summary>1 行を読む。セルの数は <see cref="Columns"/> と同じ。</summary>
    protected abstract T ReadRow(IReadOnlyList<string> cells, Action<string> addError);

    /// <summary>行をまたぐ誤りなど、辞書にしたときの誤りを調べる。</summary>
    protected abstract void CheckRows(IReadOnlyList<(int Line, T Row)> rows, List<(int Line, string Message)> errors);

    protected static string Serialize(object value) =>
        JsonSerializer.Serialize(value, s_jsonOptions).ReplaceLineEndings("\n") + "\n";

    protected static void CheckName(string name, Action<string> addError) {
        if (name.Length == 0) {
            addError("name が空です。");
        } else if (name.IndexOfAny(s_valueSeparators) >= 0) {
            addError("name には値を 1 つだけ書いてください。別表記は aliases に書きます。");
        }
    }

    protected static string[]? SplitValues(string cell) {
        var values = cell.Split(s_valueSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return values.Length == 0 ? null : values;
    }

    // 空の行（表計算ソフトが書く ,,,, を含む）と、# で始まる行
    private static bool IsSkipped(DelimitedRecord record) =>
        record.Cells.All(string.IsNullOrWhiteSpace) || record.Cells[0].TrimStart().StartsWith('#');

    // 表計算ソフトが右側に付ける空のセルは、列に数えない
    private List<string> TrimExtraCells(DelimitedRecord record) {
        var cells = record.Cells.Select(c => c.Trim()).ToList();
        while (cells.Count > this.Columns.Count && cells[^1].Length == 0) {
            cells.RemoveAt(cells.Count - 1);
        }

        return cells;
    }

    private List<string> CheckHeader(DelimitedRecord header, char delimiter) {
        var cells = this.TrimExtraCells(header);
        var errors = new List<string>();
        var otherDelimiter = delimiter == ',' ? '\t' : ',';
        if (cells.Count == 1 && cells[0].Contains(otherDelimiter, StringComparison.Ordinal)) {
            var (expected, actual) = delimiter == ',' ? ("コンマ", "タブ") : ("タブ", "コンマ");
            errors.Add($"{header.Line} 行目: 区切り文字が{actual}のようです。拡張子に合わせて{expected}で区切ってください（.csv はコンマ、.tsv はタブ）。");
            return errors;
        }

        for (var i = 0; i < Math.Max(cells.Count, this.Columns.Count); i++) {
            var expected = i < this.Columns.Count ? this.Columns[i] : null;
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
            errors.Add($"正しい列の並び: {string.Join(", ", this.Columns)}");
        }

        return errors;
    }
}
