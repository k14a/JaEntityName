# JaEntityName

日本の企業名・法人名を、照合や名寄せのための比較用キーに正規化するライブラリです。
住所正規化ライブラリ [JaAddress](https://github.com/k14a/JaAddress) の姉妹編で、住所で候補を絞り込んだ後の企業名比較に使うことを想定しています。

範囲は「正規化」に限ります。類似度の計算は既存のライブラリに任せてください。

> NFKC 正規化、空白の除去、記号の整理、法人格の取り出し、支店名の切り離し、カナと異体字の統一を行います。
> C# 版と Python 版（v0.4 で追加）があり、同じルールで同じ結果を返します。変更点は [CHANGELOG.md](CHANGELOG.md) を見てください。

## インストール（C#）

NuGet.org には公開していません。[GitHub Release](https://github.com/k14a/JaEntityName/releases) に添付した `JaEntityName.<バージョン>.nupkg` を使います。

1. Release から `.nupkg`（デバッグ用に `.snupkg` も）をダウンロードし、手元のフォルダ（例：`~/nuget-local`）に置く
2. 使う側のプロジェクトで、そのフォルダをパッケージソースに加えて参照する

```sh
dotnet nuget add source ~/nuget-local --name local
dotnet add package JaEntityName --version 0.6.0
```

対象は .NET 10 以降です（v0.6.0 までは .NET 8 にも対応）。

## 使い方（C#）

```csharp
using JaEntityName;

var result = EntityNameNormalizer.Normalize("株式会社エー・ビー・シー");
// result.Key           == "エビシ"（記号と長音を除いた比較用キー）
// result.CoreName      == "エー・ビー・シー"
// result.CorporateType == "株式会社"
// result.Position      == CorporateTypePosition.Prefix
```

`EntityName` の各フィールド：

| フィールド | 内容 |
| --- | --- |
| `Original` | 入力そのまま |
| `Key` | 比較用キー |
| `CoreName` | 法人格・支店名などを除いた本体。記号の異体（ハイフン・中黒・括弧など）は揃えるが、消さない |
| `CorporateType` | 正規形の法人格（なければ `null`） |
| `Position` | 法人格の位置（`None` / `Prefix` / `Suffix`） |
| `BranchName` | 支店・営業所など（なければ `null`） |

### 支店名の切り離し

末尾が支店・営業所などの語で終わり、本体との切れ目が確かなときだけ `BranchName` に切り離します。切れ目とみなすのは、途中の法人格と空白です。

| 入力 | `CoreName` | `BranchName` |
| --- | --- | --- |
| `山田(株)東京支店` | `山田` | `東京支店` |
| `株式会社山田 東京支店` | `山田` | `東京支店` |
| `株式会社山田東京支店` | `山田東京支店` | `null`（切れ目がわからない） |

対象の語は `data/branch-rules.json` にあります。支部・本部は、組合や団体では別の法人であることが多いので切り離しません。

### オプション

既定値はおすすめの設定です。こだわりたい部分だけ `EntityNameOptions` で変えてください。次のオプションは `Key` にだけ効き、`CoreName` は変えません。

| オプション | 既定（おすすめ） | 内容 |
| --- | --- | --- |
| `RemoveSymbols` | `true` | 記号（`&` `'` `,` `‐` `.` `・` `(` `)` など）を `Key` から除く。`A・B`・`A&B`・`AB` が同じキーになる |
| `RemoveProlongedSoundMarks` | `true` | 長音記号 `ー` と、かなの後の長音の代わりの記号を除く。`マサール` と `マサル` が同じキーになる |
| `UnifyNameVariants` | `false` | 使い分けられることのある異体字も揃える。`中嶋` と `中島`、`大舘` と `大館`、`龍` と `竜` が同じキーになる |
| `HiraganaToKatakana` | `false` | ひらがなをカタカナに揃える。`みずほ` と `ミズホ` が同じキーになる |

```csharp
var options = new EntityNameOptions { RemoveSymbols = false };
var result = EntityNameNormalizer.Normalize("株式会社エー・ビー・シー", options);
// result.Key == "エ・ビ・シ"
```

旧字体や字形の違い（`會`→`会`、`髙`→`高`、`﨑`→`崎`、`邊`→`辺` など）は、オプションにかかわらず `Key` で常に揃えます。対象の字は `data/variant-chars.json` にあります。

### ユーザー辞書

法人格の辞書に、〇〇委員会・△△協会 のような独自の表記を足したり、組み込みの表記を除外したりできます。

追加辞書（例：`include.json`）は、組み込みの `data/corporate-types.json` と同じ形式の JSON です。

```json
{
  "$schema": "./corporate-types.schema.json",
  "types": [
    {"name": "委員会", "position": "suffix"},
    {"name": "協会", "aliases": ["(協)"], "position": "suffix"},
    {"name": "株式会社", "aliases": ["カブシキガイシャ"]}
  ]
}
```

| プロパティ | 必須 | 内容 |
| --- | --- | --- |
| `name` | ○ | 正規形。`CorporateType` に入る値で、それ自体も探す。組み込みと同じ名前なら、その法人格に別表記を足す |
| `aliases` | | 別表記 |
| `position` | | `suffix` なら末尾だけ、`any`（既定）なら先頭と末尾を探す。`協会けんぽ` のように名前の先頭に来る語は `suffix` にする |
| `wordBoundary` | | `true` なら英単語の途中（`Unlimited` の `Limited`）では一致としない。英字の表記ではおすすめ |
| `zengin` | | 全銀形式の略語。`カ` と書くと `カ)`・`(カ`・`(カ)` を足す |

除外リスト（例：`exclude.txt`）は、除外する表記を 1 行に 1 つ書きます。

```text
# 社名の一部のことが多いので除外する
インク
AB
```

```csharp
// 読み込みは 1 度だけにして、使い回す
var options = new EntityNameOptions { UserDictionary = UserDictionary.Load("include.json", "exclude.txt") };
var result = EntityNameNormalizer.Normalize("山田商店街委員会", options);
// result.CoreName      == "山田商店街"
// result.CorporateType == "委員会"
```

- 片方だけでも使えます（`UserDictionary.Load(excludePath: "exclude.txt")`）。文字列から読むときは `UserDictionary.Parse` を使います。
- ファイルは UTF-8 で保存してください。表記は `㈱` や `（協）` のようにそのまま書けます。
- 除外は書いた表記だけに効きます。`インク` を除外しても `Inc.` は取り出します。
- 先に除外し、その後で足します。足す表記が組み込みと重なれば、追加辞書のものを使います。
- 書き間違い（知らないプロパティ、組み込みにない除外表記など）があると `InvalidDataException` を投げます。
- `CoreName` と `Key` が変わるので、突き合わせる名前にはどちらも同じ辞書を使ってください。
- JSON スキーマは [schemas/corporate-types.schema.json](schemas/corporate-types.schema.json) です。パッケージの `schemas/` にも入っています。追加辞書の隣に置いて `$schema` に書くと、エディターで補完と検証ができます（`$schema` は省略できます）。

### 別名辞書

`NTT` と `日本電信電話`、`日立造船` と `カナデビア` のように、正規化では揃わない略称や旧社名は、別名辞書で同じ会社とわかるようにします。
辞書のデータはライブラリに入っていません。必要な会社だけを、利用者が用意します。

別名辞書（例：`aliases.json`）は次の形の JSON です（`id` は架空の番号）。

```json
{
  "$schema": "./entity-aliases.schema.json",
  "entities": [
    {"id": "1234567890123", "name": "カナデビア株式会社", "aliases": ["日立造船"]},
    {"name": "日本電信電話株式会社", "aliases": ["NTT", "エヌ・ティ・ティ"]}
  ]
}
```

| プロパティ | 必須 | 内容 |
| --- | --- | --- |
| `id` | | 会社を区別する ID。社名が変わっても変わらない法人番号がおすすめ。同じ `id` は 2 回書けない |
| `name` | ○ | 代表の名前。それ自体も探す |
| `aliases` | | 略称・旧社名などの別名 |

```csharp
// 読み込みは 1 度だけにして、使い回す
var aliases = AliasDictionary.Load("aliases.json");
var found = aliases.Find("日立造船(株)");
// found[0].Id   == "1234567890123"
// found[0].Name == "カナデビア株式会社"
```

- `Find` は、`Key` が同じで `CorporateType` が食い違わない会社を返します。どちらかに法人格がなければ、食い違いとはみなしません。別名を法人格なしで書けば、`日立造船(株)` のような表記もまとめて見つかります。
- 見つからなければ空、同じ名前の会社が複数あれば、辞書に書いた順にすべて返します。どれかに絞るときは、住所などと合わせて判断してください。
- 正規化のオプションを変えているときは、同じものを渡します（`AliasDictionary.Load("aliases.json", options)`）。辞書の名前と、探す名前の両方に使います。
- 書き間違い（知らないプロパティ、`id` の重なりなど）があると `InvalidDataException` を投げます。
- JSON スキーマは [schemas/entity-aliases.schema.json](schemas/entity-aliases.schema.json) です。

別名辞書は `Normalize` の結果を変えません。辞書を直しても、保存済みの `Key` はそのまま使えます。
社名が変わったときは、`id` をそのままにして `name` を新しい社名にし、古い社名を `aliases` に足します。合併で消えた会社を存続会社と同じに扱うかは用途によるので、扱う場合だけ `aliases` に足してください。

### 辞書を CSV/TSV から作る

ユーザー辞書の追加辞書と別名辞書は、Excel などで作った CSV/TSV から `ja-entity-name-dict` コマンドで作ることもできます。作った JSON は Python 版でも使えます。

```sh
# GitHub Release の JaEntityName.DictionaryTool.<バージョン>.nupkg をダウンロードしたフォルダを指定する（.NET 10 以降）
dotnet tool install --global JaEntityName.DictionaryTool --add-source ~/nuget-local

ja-entity-name-dict template include.csv              # 見出しと記入例の入った雛形を作る
ja-entity-name-dict check include.csv                 # 列の並びと内容を調べる
ja-entity-name-dict convert include.csv include.json  # 調べてから、辞書の JSON を作る
```

追加辞書の列は `name`・`aliases`・`position`・`wordBoundary`・`zengin` の順です。
別名辞書では、どのコマンドにも `--alias` を付けます。列は `id`・`name`・`aliases` の順です。
書き方は [ツールの README](dotnet/src/JaEntityName.DictionaryTool/README.md) を見てください。

`Key` には法人格を含めません。別の法人を区別したいときは `CorporateType` も合わせて比べてください（株式会社山田 と 有限会社山田 は同じ `Key` になります）。

Unicode 正規化に ICU を使うため、`InvariantGlobalization` が有効な環境では `PlatformNotSupportedException` を投げます。

## Python 版

Python 3.11 以降で動きます。PyPI には公開していません。[GitHub Release](https://github.com/k14a/JaEntityName/releases) から `ja_entity_name-<バージョン>-py3-none-any.whl` をダウンロードして入れます。

```sh
python -m pip install ./ja_entity_name-0.6.0-py3-none-any.whl
```

使い方は [python/README.md](python/README.md) を見てください。

```python
from ja_entity_name import normalize

result = normalize("株式会社エー・ビー・シー")
# result.key == "エビシ"、result.corporate_type == "株式会社"
```

## 構成

```text
data/              両言語で共有する正規化ルールの JSON
schemas/           法人格の辞書（ユーザー辞書を含む）と別名辞書の JSON スキーマ
tests/fixtures/    両言語で共有するテストケース（cases.json、alias-cases.json）
dotnet/            C# 版（net10.0）と、CSV/TSV からユーザー辞書と別名辞書を作るコマンド
python/            Python 版（3.11 以降）
```

## 開発

不具合の報告や変更の提案は [CONTRIBUTING.md](CONTRIBUTING.md) を、脆弱性の報告は [SECURITY.md](SECURITY.md) を見てください。

.NET 10 SDK が必要です。

```sh
dotnet build dotnet/JaEntityName.slnx
dotnet test --solution dotnet/JaEntityName.slnx
```

CI では、同じビルドを .NET 11 ランタイムでもテストします。手元で試すときは、.NET 11 ランタイムを入れて次のように動かします。

```sh
dotnet build dotnet/JaEntityName.slnx --configuration Release
dotnet --roll-forward LatestMajor dotnet/tests/JaEntityName.Tests/bin/Release/net10.0/JaEntityName.Tests.dll
```

Python 版は `python/` で次のように動かします（仮想環境の中で、pip 25.1 以降）。`data/` を直すと両方の版に効くので、両方のテストを走らせてください。

```sh
cd python
python -m pip install --editable . --group dev
pytest
ruff check . && ruff format --check . && mypy
```

### リリース

1. `dotnet/src/Directory.Build.props` の `Version`、`python/pyproject.toml` の `version`、`CHANGELOG.md` を更新し（両方の版を同じ番号にする）、develop から main にマージする
2. main に `v<バージョン>` のタグ（例：`v0.1.0`）を付けて push する
3. GitHub Actions（`.github/workflows/release.yml`）がテストとパックを行い、`.nupkg`（ライブラリと辞書ツール）・`.snupkg`・`.whl`・`.tar.gz` を添付した Release を作る。タグとどちらかの版のバージョンが違うと失敗する

## ロードマップ

- v0.1：NFKC、法人格、カナの統一
- v0.2：異体字、支店名の切り離し
- v0.3：ユーザー辞書（法人格の表記の追加と除外）
- v0.4：Python 版
- v0.5：CSV/TSV からユーザー辞書を作るコマンド
- v0.6：別名辞書を読み込む仕組み（データは利用者が用意する）

## ライセンス

[MIT](LICENSE)
