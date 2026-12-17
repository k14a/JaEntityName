# JaEntityName

日本の企業名・法人名を、照合や名寄せのための比較用キーに正規化するライブラリです。
住所正規化ライブラリ JaAddress の姉妹編で、住所で候補を絞り込んだ後の企業名比較に使うことを想定しています。

範囲は「正規化」に限ります。類似度の計算は既存のライブラリに任せてください。

> 開発中です。現状は骨組みのみで、NFKC 正規化と空白の除去だけを行います。

## 使い方（C#）

```csharp
using JaEntityName;

var result = EntityNameNormalizer.Normalize("ＡＢＣ　商事");
// result.Key == "ABC商事"
```

`EntityName` の各フィールド：

| フィールド | 内容 |
| --- | --- |
| `Original` | 入力そのまま |
| `Key` | 比較用キー |
| `CoreName` | 法人格・支店名などを除いた本体 |
| `CorporateType` | 正規形の法人格（なければ `null`） |
| `Position` | 法人格の位置（`None` / `Prefix` / `Suffix`） |
| `BranchName` | 支店・営業所など（なければ `null`） |

Unicode 正規化に ICU を使うため、`InvariantGlobalization` が有効な環境では `PlatformNotSupportedException` を投げます。

## 構成

```text
data/              両言語で共有する正規化ルールの JSON
tests/fixtures/    両言語で共有するテストケース（cases.json）
dotnet/            C# 版（net8.0 / net10.0）
python/            Python 版（予定）
```

## 開発

.NET 10 SDK が必要です。

```sh
dotnet build dotnet/JaEntityName.slnx
dotnet test --solution dotnet/JaEntityName.slnx
```

テストは net8.0 と net10.0 の両方で走ります（ローカルでは .NET 8 ランタイムも必要です）。

## ロードマップ

- v0.1：NFKC、法人格、カナの統一
- v0.2：異体字、支店名の切り離し
- v0.3 以降：別名辞書

## ライセンス

MIT
