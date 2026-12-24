using System.Text.Json;

namespace JaEntityName;

/// <summary>
/// 支店名のルール。data/branch-rules.json（埋め込みリソース）から読む。
/// 規則の意味は JSON の "semantics" を参照（Python 版も同じ意味で実装する）。
/// </summary>
internal sealed class BranchRules {
    private static readonly Lazy<BranchRules> s_default = new(() => {
        using var stream = DataResources.Open("branch-rules.json");
        return Load(stream);
    });

    /// <summary>埋め込みの branch-rules.json から作ったインスタンス。</summary>
    public static BranchRules Default => s_default.Value;

    private readonly Word[] _words;
    private readonly string[] _notBranch;

    /// <summary>支店などを表す語 1 つ分。</summary>
    /// <param name="Text">語。</param>
    /// <param name="AfterSpace">途中の法人格がなくても、空白を切れ目として切り離すか。</param>
    /// <param name="Standalone">空白の後が語そのものでも、そこを切れ目とするか。</param>
    private readonly record struct Word(string Text, bool AfterSpace, bool Standalone);

    private BranchRules(Word[] words, string[] notBranch) {
        this._words = words;
        this._notBranch = notBranch;
    }

    /// <summary>支店などを表す語の一覧。</summary>
    public IReadOnlyList<string> Words => this._words.Select(w => w.Text).ToArray();

    internal static BranchRules Load(Stream json) {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var words = new List<Word>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in root.GetProperty("words").EnumerateArray()) {
            var text = word.GetProperty("text").GetString();
            if (string.IsNullOrEmpty(text) || !seen.Add(text)) {
                throw new InvalidOperationException($"branch-rules.json: words の text '{text}' が空か、重複しています。");
            }

            words.Add(new Word(text, word.GetProperty("afterSpace").GetBoolean(), word.GetProperty("standalone").GetBoolean()));
        }

        var notBranch = new List<string>();
        foreach (var element in root.GetProperty("notBranch").EnumerateArray()) {
            var text = element.GetString();
            if (string.IsNullOrEmpty(text)) {
                throw new InvalidOperationException("branch-rules.json: notBranch に空の値があります。");
            }

            notBranch.Add(text);
        }

        return new BranchRules(words.ToArray(), notBranch.ToArray());
    }

    /// <summary>支店名の切れ目を探す。</summary>
    /// <param name="text">空白の除去と記号の異体の統一をした後の企業名。</param>
    /// <param name="wordBreaks">空白を除いた位置。長さは <c>text.Length + 1</c>。</param>
    /// <param name="matchText">照合に使う文字列（旧字体を揃えたもの）。長さは <paramref name="text"/> と同じ。</param>
    /// <param name="corporateTypes">法人格の辞書。</param>
    /// <returns>本体と法人格の部分の長さと、支店名の始まる位置。切り離さないなら <see langword="null"/>。</returns>
    public (int HeadLength, int BranchStart)? FindSplit(
        string text, bool[] wordBreaks, string matchText, CorporateTypeDictionary corporateTypes) {
        // 支店などの語で終わらない名前（大半）は、ここで終わる
        if (!this._words.Any(w => matchText.EndsWith(w.Text, StringComparison.Ordinal))
            || this._notBranch.Any(n => matchText.EndsWith(n, StringComparison.Ordinal))) {
            return null;
        }

        return this.FindAfterCorporateType(text, wordBreaks, matchText, corporateTypes)
            ?? this.FindAfterSpace(text, wordBreaks, matchText, corporateTypes);
    }

    private (int HeadLength, int BranchStart)? FindAfterCorporateType(
        string text, bool[] wordBreaks, string matchText, CorporateTypeDictionary corporateTypes) {
        // 後ろの部分に残す語がいちばん短いときの位置から、前へ順に見る
        var shortest = this._words.Where(w => matchText.EndsWith(w.Text, StringComparison.Ordinal)).Min(w => w.Text.Length);
        for (var p = text.Length - shortest; p > 0; p--) {
            var head = text[..p];
            var match = corporateTypes.Extract(head, wordBreaks[..(p + 1)], matchText[..p]);
            if (match.Position == CorporateTypePosition.Suffix && HasBalancedParentheses(head.AsSpan(match.CoreName.Length))) {
                return (p, SkipSeparators(text, p));
            }
        }

        return null;
    }

    private (int HeadLength, int BranchStart)? FindAfterSpace(
        string text, bool[] wordBreaks, string matchText, CorporateTypeDictionary corporateTypes) {
        var words = this._words.Where(w => w.AfterSpace && matchText.EndsWith(w.Text, StringComparison.Ordinal)).ToArray();
        if (words.Length == 0) {
            return null;
        }

        var p = PreviousBreak(text, wordBreaks, text.Length);
        // 東京 支店 のように語だけが離れているときは、その前の語までを支店名とする
        if (p > 0 && words.Any(w => !w.Standalone && w.Text.Length == text.Length - SkipSeparators(text, p))) {
            p = PreviousBreak(text, wordBreaks, p);
        }

        if (p <= 0) {
            return null;
        }

        var branchStart = SkipSeparators(text, p);
        // 語の途中で空白が入っているもの（支 店）は切れ目がわからない
        if (!words.Any(w => w.Text.Length <= text.Length - branchStart)) {
            return null;
        }

        var headLength = p;
        while (headLength > 0 && IsSeparator(text[headLength - 1])) {
            headLength--;
        }

        return headLength == 0 || corporateTypes.IsNotation(matchText[..headLength]) ? null : (headLength, branchStart);
    }

    // end より前で、最後に空白があった位置。なければ 0。
    // 英語の語の間の空白（ABC International）は、本体と支店名の切れ目とみなさない
    private static int PreviousBreak(string text, bool[] wordBreaks, int end) {
        for (var i = end - 1; i > 0; i--) {
            if (wordBreaks[i] && !(char.IsAsciiLetterOrDigit(text[i - 1]) && char.IsAsciiLetterOrDigit(text[i]))) {
                return i;
            }
        }

        return 0;
    }

    private static int SkipSeparators(string text, int start) {
        while (start < text.Length && IsSeparator(text[start])) {
            start++;
        }

        return start;
    }

    private static bool IsSeparator(char c) => c is '・' or ',' or '‐' or '/';

    private static bool HasBalancedParentheses(ReadOnlySpan<char> notation) => notation.Count('(') == notation.Count(')');
}
