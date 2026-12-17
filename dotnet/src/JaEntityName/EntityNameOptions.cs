namespace JaEntityName;

/// <summary>正規化のオプション。</summary>
public sealed record EntityNameOptions {
    /// <summary>既定のオプション（すべて無効）。</summary>
    public static EntityNameOptions Default { get; } = new();

    /// <summary>
    /// 比較キーでひらがなをカタカナに揃えるか（例：みずほ と ミズホ を同じキーにする）。既定は <see langword="false"/>。
    /// </summary>
    /// <remarks><see cref="EntityName.Key"/> にだけ適用し、<see cref="EntityName.CoreName"/> は変えない。</remarks>
    public bool HiraganaToKatakana { get; init; }
}
