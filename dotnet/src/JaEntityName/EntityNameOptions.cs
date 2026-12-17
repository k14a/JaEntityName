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
}
