namespace JaEntityName;

/// <summary>法人格が企業名のどこに付いていたか。</summary>
public enum CorporateTypePosition {
    /// <summary>法人格なし。</summary>
    None = 0,

    /// <summary>前株など、本体の前に付いていた（例：株式会社山田商店）。</summary>
    Prefix = 1,

    /// <summary>後株など、本体の後ろに付いていた（例：山田商店株式会社）。</summary>
    Suffix = 2,
}
