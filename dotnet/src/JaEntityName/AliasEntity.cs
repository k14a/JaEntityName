namespace JaEntityName;

/// <summary>別名辞書に書かれた会社。</summary>
/// <param name="Id">利用者が付けた ID（法人番号など）。なければ <see langword="null"/>。</param>
/// <param name="Name">代表の名前。辞書に書かれたまま。</param>
public sealed record AliasEntity(string? Id, string Name);
