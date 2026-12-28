# JaEntityName

日本の企業名・法人名を、照合や名寄せのための比較用キーに正規化するライブラリです。
類似度の計算は行いません。比較用キーを既存の文字列類似度ライブラリに渡して使ってください。

NFKC 正規化、空白の除去、記号の整理、法人格の取り出し、カナの統一を行います。
v0.2 からは異体字の統一（`髙`→`高`、`會`→`会` など）と、支店名の切り離し（`山田(株)東京支店` など、切れ目が確かなときだけ）も行います。

## インストール

```sh
dotnet add package JaEntityName
```

## 使い方

```csharp
using JaEntityName;

var result = EntityNameNormalizer.Normalize("株式会社エー・ビー・シー");
// result.Key           == "エビシ"（記号と長音を除いた比較用キー）
// result.CoreName      == "エー・ビー・シー"
// result.CorporateType == "株式会社"
// result.Position      == CorporateTypePosition.Prefix
```

`株式会社山田`・`山田(株)`・`㈱山田` は、どれも法人格を除いた同じ比較用キー `山田` になります。
`Key` には法人格を含めないので、別の法人を区別したいときは `CorporateType` も合わせて比べてください。

オプション（`EntityNameOptions`）で、記号の除去・長音の除去・ひらがなとカタカナの統一・使い分けられる異体字（`嶋`→`島` など）の統一を選べます。

v0.3 からは、ユーザー辞書（`EntityNameOptions.UserDictionary`）で、法人格の辞書に独自の表記（`委員会` など）を足したり、組み込みの表記を除外したりできます。

```csharp
var options = new EntityNameOptions { UserDictionary = UserDictionary.Load("include.json", "exclude.txt") };
```

別名辞書（`AliasDictionary`）を用意すると、略称や旧社名から会社を探せます。データはライブラリに入っていません。

```csharp
var aliases = AliasDictionary.Load("aliases.json");
var found = aliases.Find("日立造船(株)"); // 見つかった会社の Id と Name
```

詳しくは [リポジトリの README](https://github.com/k14a/JaEntityName#readme) を見てください。

## 動作環境

- .NET 10 以降
- Unicode 正規化に ICU を使うため、`InvariantGlobalization` が有効な環境では `PlatformNotSupportedException` を投げます。

## ライセンス

MIT
