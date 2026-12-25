# JaEntityName.DictionaryTool

[JaEntityName](https://github.com/k14a/JaEntityName) のユーザー辞書（追加辞書の JSON）と別名辞書（JSON）を、CSV/TSV から作るコマンドです。
作った JSON は C# 版でも Python 版でも読めます。

## インストール

.NET 10 以降が必要です。[GitHub Release](https://github.com/k14a/JaEntityName/releases) から `JaEntityName.DictionaryTool.<バージョン>.nupkg` をダウンロードし、そのフォルダを指定して入れます。

```sh
dotnet tool install --global JaEntityName.DictionaryTool --add-source <ダウンロードしたフォルダ>
```

## 使い方

```sh
# 1. 雛形を作り、Excel などで記入する（拡張子を .tsv にするとタブ区切り）
ja-entity-name-dict template include.csv

# 2. 列の並びと内容を調べる
ja-entity-name-dict check include.csv

# 3. 追加辞書の JSON を作る（ここでも同じ検査をし、誤りがあれば作らない）
ja-entity-name-dict convert include.csv include.json
```

検査では、見つかった誤りを行番号付きですべて表示します。

```text
include.csv: 1 行目: 見出しの 2 列目は 'aliases' にしてください（今は 'position'）。
```

終了コードは、成功が 0、内容の誤りが 1、使い方の誤りやファイルを読み書きできないときが 2 です。

別名辞書を作るときは、どのコマンドにも `--alias` を付けます。

```sh
ja-entity-name-dict template aliases.csv --alias
ja-entity-name-dict convert aliases.csv aliases.json --alias
```

## 表の書き方

1 行目は見出しで、列は次の順に並べます。並びが違うと誤りになります。

### 法人格の追加辞書

| 列 | 必須 | 内容 |
| --- | --- | --- |
| `name` | ○ | 正規形。`CorporateType` に入る値 |
| `aliases` | | 別表記。複数なら `\|` で区切る（例：`(協)\|協会連合会`） |
| `position` | | `suffix` なら末尾だけ、`any`（既定）なら先頭と末尾を探す |
| `wordBoundary` | | `true` なら英単語の途中では一致としない |
| `zengin` | | 全銀形式の略語。複数なら `\|` で区切る |

### 別名辞書（`--alias`）

| 列 | 必須 | 内容 |
| --- | --- | --- |
| `id` | | 会社を区別する ID（法人番号など）。同じ値は 2 回書けない |
| `name` | ○ | 代表の名前 |
| `aliases` | | 別名。複数なら `\|` で区切る（例：`日立造船\|Hitachi Zosen`） |

Excel は 13 桁の法人番号を `1.23457E+12` のように保存し、元の番号が失われます。番号を入れる前に、`id` の列の書式を「文字列」にしてください。この形になった `id` は、検査で誤りとして知らせます。

### 共通の決まり

- 任意の列も、見出しと区切り文字は省略できません。値だけを空にします。
- 空の行と、`#` で始まる行は読み飛ばします。
- `Co.,Ltd.` のようにコンマを含む値は、CSV では `"` で囲みます（Excel は自動で囲みます）。
- 既にあるファイルには書き込みません。上書きするときは `--force` を付けます。

## 文字コード

UTF-8 で保存してください（Excel では「CSV UTF-8 (コンマ区切り)」）。Excel の「CSV (コンマ区切り)」で保存したファイルは Shift_JIS なので、`--encoding shift_jis` を付けます。BOM のある UTF-16 はそのまま読めます。
