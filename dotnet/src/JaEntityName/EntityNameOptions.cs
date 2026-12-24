namespace JaEntityName;

/// <summary>正規化のオプション。</summary>
public sealed record EntityNameOptions {
    /// <summary>既定のオプション。</summary>
    public static EntityNameOptions Default { get; } = new();

    /// <summary>
    /// 比較キーでひらがなをカタカナに揃えるか（例：みずほ と ミズホ を同じキーにする）。既定は <see langword="false"/>。
    /// </summary>
    /// <remarks><see cref="EntityName.Key"/> にだけ適用し、<see cref="EntityName.CoreName"/> は変えない。</remarks>
    public bool HiraganaToKatakana { get; init; }

    /// <summary>
    /// 比較キーから長音記号（ー）と、かなの後の長音の代わりの記号（- や 〜 など）を除くか（例：マサール と マサル を同じキーにする）。
    /// 既定は <see langword="true"/>。
    /// </summary>
    /// <remarks>
    /// 表記揺れを吸収できる一方、同じ地域の別法人が同じキーになりやすい（国税庁の全件データで、同じ市区町村の別法人が
    /// 長音の除去だけで同じキーになったのは約 8,000 件）。区別したい場合は <see langword="false"/> にする。
    /// <see cref="EntityName.Key"/> にだけ適用し、<see cref="EntityName.CoreName"/> は変えない。
    /// </remarks>
    public bool RemoveProlongedSoundMarks { get; init; } = true;

    /// <summary>
    /// 比較キーから記号（&amp; ' , ‐ . ・ ( ) など）を除くか（例：A・B と A&amp;B と AB を同じキーにする）。既定は <see langword="true"/>。
    /// </summary>
    /// <remarks>
    /// 記号の異体（ハイフン・中黒・括弧など）を揃える処理はこのオプションにかかわらず行い、<see cref="EntityName.CoreName"/> にも効く。
    /// このオプションは <see cref="EntityName.Key"/> から記号を消すかだけを決める。対象は data/symbol-rules.json の remove。
    /// </remarks>
    public bool RemoveSymbols { get; init; } = true;

    /// <summary>
    /// 比較キーで、人名・社名では別の字として使い分けられることのある異体字も揃えるか（例：中嶋 と 中島、大舘 と 大館 を同じキーにする）。
    /// 既定は <see langword="false"/>。
    /// </summary>
    /// <remarks>
    /// 旧字体（會→会）や字形の違い（髙→高、﨑→崎）は、このオプションにかかわらず常に揃える。
    /// 対象は data/variant-chars.json の optional。
    /// <see cref="EntityName.Key"/> にだけ適用し、<see cref="EntityName.CoreName"/> は変えない。
    /// </remarks>
    public bool UnifyNameVariants { get; init; }

    /// <summary>
    /// 利用者が用意した法人格の辞書（独自の表記の追加と、組み込みの表記の除外）。
    /// 既定は <see langword="null"/>（組み込みの辞書だけを使う）。
    /// </summary>
    /// <remarks>
    /// ほかのオプションと違い、<see cref="EntityName.CorporateType"/>・<see cref="EntityName.Position"/>・<see cref="EntityName.CoreName"/>・
    /// <see cref="EntityName.BranchName"/> にも効く。
    /// 突き合わせる名前には、どちらも同じ辞書を使う。
    /// </remarks>
    public UserDictionary? UserDictionary { get; init; }
}
