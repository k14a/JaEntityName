using System.Text;

namespace JaEntityName.DictionaryTool;

/// <summary>CSV/TSV の 1 件。</summary>
/// <param name="Line">始まりの行番号（1 から）。セルの中に改行があると、件数とはずれる。</param>
/// <param name="Cells">セルの値。</param>
internal sealed record DelimitedRecord(int Line, IReadOnlyList<string> Cells);

/// <summary>CSV/TSV（RFC 4180 の引用符の書き方）を読む。</summary>
internal static class DelimitedText {
    /// <exception cref="FormatException">引用符の書き方に誤りがある場合。</exception>
    public static List<DelimitedRecord> Parse(string text, char delimiter) {
        var records = new List<DelimitedRecord>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var line = 1;
        var recordLine = 1;
        var i = 0;
        while (i < text.Length) {
            // セルの先頭
            if (text[i] == '"') {
                var quoteLine = line;
                i++;
                while (true) {
                    if (i >= text.Length) {
                        throw new FormatException($"{quoteLine} 行目: 引用符 \" が閉じていません。");
                    }

                    if (text[i] == '"') {
                        if (i + 1 < text.Length && text[i + 1] == '"') {
                            i++;
                        } else {
                            i++;
                            break;
                        }
                    } else if (IsLineEnd(text, i)) {
                        line++;
                    }

                    cell.Append(text[i++]);
                }

                if (i < text.Length && text[i] != delimiter && text[i] is not ('\r' or '\n')) {
                    throw new FormatException($"{line} 行目: 引用符 \" で閉じたセルの後に文字があります。");
                }
            } else {
                while (i < text.Length && text[i] != delimiter && text[i] is not ('\r' or '\n')) {
                    cell.Append(text[i++]);
                }
            }

            cells.Add(cell.ToString());
            cell.Clear();
            if (i < text.Length && text[i] == delimiter) {
                i++;
                if (i < text.Length) {
                    continue;
                }

                // 区切り文字で終わるファイルの、最後の空のセル
                cells.Add(string.Empty);
            }

            records.Add(new DelimitedRecord(recordLine, cells));
            cells = [];
            if (i < text.Length) {
                i += text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
            }

            recordLine = ++line;
        }

        return records;
    }

    // CRLF は LF のほうで 1 回だけ数える
    private static bool IsLineEnd(string text, int i) =>
        text[i] == '\n' || (text[i] == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n'));
}
