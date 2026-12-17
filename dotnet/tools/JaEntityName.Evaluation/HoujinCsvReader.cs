using System.IO.Compression;
using System.Text;

namespace JaEntityName.Evaluation;

/// <summary>全件データの1行のうち、評価に使う列。</summary>
/// <param name="CorporateNumber">法人番号（2列目）。</param>
/// <param name="Name">商号又は名称（7列目）。</param>
/// <param name="Kind">法人種別（9列目。301 株式会社、302 有限会社 など）。</param>
/// <param name="Prefecture">国内所在地（都道府県）（10列目）。</param>
/// <param name="City">国内所在地（市区町村）（11列目）。</param>
/// <param name="CityCode">都道府県コード＋市区町村コード（14・15列目）。国外などで空のときは空文字。</param>
/// <param name="CloseDate">登記記録の閉鎖等年月日（19列目）。閉鎖していなければ空文字。</param>
/// <param name="Furigana">フリガナ（29列目）。</param>
internal sealed record HoujinRecord(
    string CorporateNumber,
    string Name,
    string Kind,
    string Prefecture,
    string City,
    string CityCode,
    string CloseDate,
    string Furigana) {
    public bool IsClosed => this.CloseDate.Length > 0;
}

/// <summary>
/// 法人番号公表サイトの全件データ（Unicode 版、UTF-8、ヘッダなし、30列の CSV）を読む。
/// zip のままでも、展開した CSV でもよい。
/// </summary>
internal static class HoujinCsvReader {
    private const int ColumnCount = 30;

    public static IEnumerable<HoujinRecord> Read(string path) {
        if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) {
            using var zip = ZipFile.OpenRead(path);
            var entry = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException($"{path} に CSV がありません。");
            using var stream = entry.Open();
            foreach (var record in Read(stream)) {
                yield return record;
            }
        } else {
            using var stream = File.OpenRead(path);
            foreach (var record in Read(stream)) {
                yield return record;
            }
        }
    }

    private static IEnumerable<HoujinRecord> Read(Stream stream) {
        using var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, bufferSize: 1 << 20);
        var fields = new List<string>(ColumnCount);
        var lineNumber = 0;
        string? line;
        while ((line = reader.ReadLine()) != null) {
            lineNumber++;
            // 引用符の中の改行に備えて、引用符が閉じるまで次の行をつなぐ
            while (!TrySplit(line, fields)) {
                var next = reader.ReadLine()
                    ?? throw new InvalidDataException($"{lineNumber} 行目：引用符が閉じていません。");
                line += "\n" + next;
            }

            if (fields.Count != ColumnCount) {
                throw new InvalidDataException($"{lineNumber} 行目：列の数が {fields.Count} です（{ColumnCount} のはず）。");
            }

            yield return new HoujinRecord(
                CorporateNumber: fields[1],
                Name: fields[6],
                Kind: fields[8],
                Prefecture: fields[9],
                City: fields[10],
                CityCode: fields[13].Length > 0 && fields[14].Length > 0 ? fields[13] + fields[14] : string.Empty,
                CloseDate: fields[18],
                Furigana: fields[28]);
        }
    }

    // RFC 4180 の形。引用符の中の "" は " を表す。引用符が閉じていなければ false。
    private static bool TrySplit(string line, List<string> fields) {
        fields.Clear();
        var sb = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++) {
            var c = line[i];
            if (inQuotes) {
                if (c == '"') {
                    if (i + 1 < line.Length && line[i + 1] == '"') {
                        sb.Append('"');
                        i++;
                    } else {
                        inQuotes = false;
                    }
                } else {
                    sb.Append(c);
                }
            } else if (c == '"') {
                inQuotes = true;
            } else if (c == ',') {
                fields.Add(sb.ToString());
                sb.Clear();
            } else {
                sb.Append(c);
            }
        }

        if (inQuotes) {
            return false;
        }

        fields.Add(sb.ToString());
        return true;
    }
}
