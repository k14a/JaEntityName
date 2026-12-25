using System.Text;

namespace JaEntityName.DictionaryTool;

/// <summary>コマンドの引数の解釈と、ファイルの読み書き。</summary>
internal static class Cli {
    /// <summary>成功。</summary>
    public const int Success = 0;

    /// <summary>CSV/TSV の内容に誤りがある。</summary>
    public const int InvalidContent = 1;

    /// <summary>使い方の誤りか、ファイルを読み書きできない。</summary>
    public const int UsageError = 2;

    private const string Usage = """
        CSV/TSV から、JaEntityName で使う辞書の JSON を作ります。
        何も付けなければ法人格の追加辞書（UserDictionary）、--alias を付けると別名辞書（AliasDictionary）です。

        使い方:
          ja-entity-name-dict template <雛形.csv|.tsv> [--alias] [--force]
              見出しと記入例の入った雛形を作る
          ja-entity-name-dict check <表.csv|.tsv> [--alias] [--encoding <文字コード>]
              列の並びと内容を調べる（ファイルは作らない）
          ja-entity-name-dict convert <表.csv|.tsv> <辞書.json> [--alias] [--encoding <文字コード>] [--force]
              調べてから、辞書の JSON を作る

        オプション:
          --alias      別名辞書を扱う
          --encoding   utf-8（既定）か shift_jis。UTF-16 は BOM があれば自動で読む
          --force      出力先のファイルがあれば上書きする

        終了コード: 0 = 成功、1 = 内容に誤りがある、2 = 使い方の誤りか、ファイルを読み書きできない
        """;

    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error) {
        if (args.Count == 0 || args.Any(a => a is "--help" or "-h")) {
            (args.Count == 0 ? error : output).WriteLine(Usage);
            return args.Count == 0 ? UsageError : Success;
        }

        try {
            var arguments = Arguments.Parse(args);
            return arguments.Command switch {
                "template" => Template(arguments, output),
                "check" => Check(arguments, output, error),
                "convert" => Convert(arguments, output, error),
                _ => throw new UsageException($"知らないコマンド '{arguments.Command}' です。"),
            };
        } catch (UsageException e) {
            error.WriteLine(e.Message);
            error.WriteLine("使い方は --help で見られます。");
            return UsageError;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            error.WriteLine(e.Message);
            return UsageError;
        }
    }

    private static int Template(Arguments arguments, TextWriter output) {
        arguments.Expect(1, allowEncoding: false, allowForce: true);
        var path = arguments.Paths[0];
        var template = arguments.Table.CreateTemplate(DelimiterOf(path));

        // Excel が UTF-8 と判断できるよう BOM を付ける
        Write(path, template, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), arguments.Force);
        output.WriteLine($"{path}: 雛形を作りました。");
        return Success;
    }

    private static int Check(Arguments arguments, TextWriter output, TextWriter error) {
        arguments.Expect(1, allowEncoding: true, allowForce: false);
        if (ReadTable(arguments, error) is not var (count, json)) {
            return InvalidContent;
        }

        output.WriteLine($"{arguments.Paths[0]}: 誤りはありません（{count} 件）。");
        return Success;
    }

    private static int Convert(Arguments arguments, TextWriter output, TextWriter error) {
        arguments.Expect(2, allowEncoding: true, allowForce: true);
        var path = arguments.Paths[1];
        // 引数の順を間違えて、元の表を上書きしないようにする
        if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) {
            throw new UsageException($"{path}: 出力先の拡張子は .json にしてください。");
        }

        if (ReadTable(arguments, error) is not var (count, json)) {
            return InvalidContent;
        }

        Write(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), arguments.Force);
        output.WriteLine($"{path}: 辞書を作りました（{count} 件）。");
        return Success;
    }

    /// <summary>表を読む。誤りがあればすべて書き出し、<see langword="null"/> を返す。</summary>
    private static (int Count, string Json)? ReadTable(Arguments arguments, TextWriter error) {
        var path = arguments.Paths[0];
        var delimiter = DelimiterOf(path);
        string text;
        try {
            // BOM があれば、指定にかかわらず BOM のとおりに読む
            using var reader = new StreamReader(path, arguments.Encoding, detectEncodingFromByteOrderMarks: true);
            text = reader.ReadToEnd();
        } catch (DecoderFallbackException) {
            error.WriteLine($"{path}: {arguments.Encoding.WebName} として読めません。UTF-8 で保存するか、Shift_JIS のファイルなら --encoding shift_jis を付けてください。");
            return null;
        }

        var (count, json, errors) = arguments.Table.Convert(text, delimiter);
        if (errors.Count == 0) {
            return (count, json);
        }

        foreach (var message in errors) {
            error.WriteLine($"{path}: {message}");
        }

        IDictionaryTable other = arguments.Alias ? CorporateTypeTable.Instance : AliasTable.Instance;
        if (text.StartsWith(string.Join(delimiter, other.Columns), StringComparison.Ordinal)) {
            error.WriteLine(arguments.Alias
                ? "法人格の追加辞書の表のようです。--alias を外してください。"
                : "別名辞書の表のようです。--alias を付けてください。");
        }

        return null;
    }

    private static char DelimiterOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch {
        ".csv" => ',',
        ".tsv" => '\t',
        _ => throw new UsageException($"{path}: 拡張子は .csv（コンマ区切り）か .tsv（タブ区切り）にしてください。"),
    };

    private static void Write(string path, string text, Encoding encoding, bool force) {
        if (!force && File.Exists(path)) {
            throw new UsageException($"{path}: すでにファイルがあります。上書きするなら --force を付けてください。");
        }

        File.WriteAllText(path, text, encoding);
    }

    private sealed class UsageException(string message) : Exception(message);

    private sealed record Arguments(string Command, IReadOnlyList<string> Paths, Encoding Encoding, bool HasEncoding, bool Force, bool Alias) {
        /// <summary>扱う辞書の種類に応じた表。</summary>
        public IDictionaryTable Table => this.Alias ? AliasTable.Instance : CorporateTypeTable.Instance;

        public static Arguments Parse(IReadOnlyList<string> args) {
            var paths = new List<string>();
            var encoding = GetEncoding("utf-8");
            var hasEncoding = false;
            var force = false;
            var alias = false;
            for (var i = 1; i < args.Count; i++) {
                switch (args[i]) {
                    case "--force":
                        force = true;
                        break;
                    case "--alias":
                        alias = true;
                        break;
                    case "--encoding":
                        if (++i >= args.Count) {
                            throw new UsageException("--encoding の後に文字コードを書いてください。");
                        }

                        encoding = GetEncoding(args[i]);
                        hasEncoding = true;
                        break;
                    case var option when option.StartsWith('-'):
                        throw new UsageException($"知らないオプション '{option}' です。");
                    default:
                        paths.Add(args[i]);
                        break;
                }
            }

            return new Arguments(args[0], paths, encoding, hasEncoding, force, alias);
        }

        public void Expect(int paths, bool allowEncoding, bool allowForce) {
            if (this.Paths.Count != paths) {
                throw new UsageException($"{this.Command} にはファイルを {paths} 個指定してください。");
            }

            if (this.HasEncoding && !allowEncoding) {
                throw new UsageException($"{this.Command} では --encoding を使えません。");
            }

            if (this.Force && !allowForce) {
                throw new UsageException($"{this.Command} では --force を使えません。");
            }
        }

        private static Encoding GetEncoding(string name) {
            switch (name.ToLowerInvariant()) {
                case "utf-8" or "utf8":
                    return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
                case "shift_jis" or "sjis" or "cp932":
                    // Excel の「CSV (コンマ区切り)」の文字コード（㈱ などの機種依存文字を含む）
                    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                    return Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                default:
                    throw new UsageException($"文字コード '{name}' は使えません。utf-8 か shift_jis にしてください。");
            }
        }
    }
}
