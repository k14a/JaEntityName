namespace JaEntityName;

/// <summary>企業名を正規化した結果。</summary>
/// <param name="Original">入力された文字列そのまま。</param>
/// <param name="Key">照合・名寄せに使う比較用キー。</param>
/// <param name="CoreName">法人格・支店名などを除いた本体の名前（カナ統一前の表示向けの形）。</param>
/// <param name="CorporateType">正規形の法人格（例：株式会社）。なければ <see langword="null"/>。</param>
/// <param name="Position">法人格の位置。支店名を切り離した場合は、残りの部分での位置（山田(株)東京支店 は末尾）。</param>
/// <param name="BranchName">切り離した支店・営業所などの名前。なければ <see langword="null"/>。</param>
public sealed record EntityName(
    string Original,
    string Key,
    string CoreName,
    string? CorporateType,
    CorporateTypePosition Position,
    string? BranchName);
