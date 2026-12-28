# 変更履歴

書式は [Keep a Changelog](https://keepachangelog.com/ja/1.1.0/) に、バージョンは [Semantic Versioning](https://semver.org/lang/ja/) に従います。
1.0 になるまでは、マイナーバージョンが上がるときに比較用キーの値が変わることがあります。

## [未リリース]

## [0.7.0] - 2026-12-29

比較用キーの値は v0.6.0 と同じ。

### 追加

- C# 版 `JaEntityName` と辞書ツール `JaEntityName.DictionaryTool` を nuget.org で公開する。`dotnet add package JaEntityName` と `dotnet tool install --global JaEntityName.DictionaryTool` で入れられる。v0.6.0 以前の版は nuget.org にはない

### 削除

- C# 版と `ja-entity-name-dict` の .NET 8 対応。対象は .NET 10 以降になる（.NET 8 は 2026-11-10 に Microsoft のサポートが終了）。.NET 8 で使う場合は v0.6.0 を使う

## [0.6.0] - 2026-12-25

比較用キーの値は v0.5.0 と同じ。

### 追加

- 別名辞書（C# 版は `AliasDictionary`、Python 版も同じ名前）：利用者が用意した JSON から、略称や旧社名で会社を探す。データは同梱しない。`Key` など正規化の結果は変えない
- 別名辞書の JSON スキーマ `schemas/entity-aliases.schema.json`（パッケージにも同梱）
- `ja-entity-name-dict` に `--alias` を追加。別名辞書を CSV/TSV から作れる

## [0.5.0] - 2026-12-25

ライブラリの動作は、C# 版・Python 版とも v0.4.0 と同じ。

### 追加

- CSV/TSV からユーザー辞書の追加辞書（JSON）を作るコマンド `ja-entity-name-dict`（.NET ツール `JaEntityName.DictionaryTool`）。雛形の作成（`template`）、列の並びと内容の検査（`check`）、変換（`convert`）ができる

## [0.4.0] - 2026-12-25

C# 版の動作は v0.3.0 と同じ。

### 追加

- Python 版（`ja-entity-name`、import 名 `ja_entity_name`、Python 3.11 以降）。C# 版 v0.3.0 と同じルールで、同じ結果を返す。wheel と sdist を GitHub Release に添付する

## [0.3.0] - 2026-12-24

### 追加

- ユーザー辞書（`UserDictionary`、`EntityNameOptions.UserDictionary`）：組み込みの法人格の辞書に独自の表記を足し、使わない表記を除外する
- 法人格の辞書の JSON スキーマ `schemas/corporate-types.schema.json`（パッケージにも同梱）

## [0.2.0] - 2026-12-24

### 追加

- 比較用キーの異体字の統一（`會`→`会`、`髙`→`高`、`﨑`→`崎` など）。異体字セレクタも除く。ルールは `data/variant-chars.json`
- オプション `EntityNameOptions.UnifyNameVariants`（既定 `false`）：使い分けられることのある異体字（`嶋`→`島`、`舘`→`館`、`龍`→`竜` など）も揃える
- 旧字体の法人格（`株式會社`・`合名會社` など）の取り出し
- 支店・営業所などの切り離し（`BranchName`）と、その前にある途中の法人格の取り出し（`山田(株)東京支店`）。途中の法人格か空白で切れ目がわかるときだけ切り離す。ルールは `data/branch-rules.json`
- 法人格の前に付く 農業生産法人・農地所有適格法人・農業法人 を、法人格と一緒に取り除く（`農業生産法人株式会社…`）

### 変更

- 旧字体や異体字を含む名前と、支店名を切り離した名前は、`Key` の値が v0.1.0 と変わる

## [0.1.0] - 2026-12-21

最初のリリース（C# 版、net8.0 / net10.0）。

### 追加

- `EntityNameNormalizer.Normalize` で企業名を `EntityName`（`Original`・`Key`・`CoreName`・`CorporateType`・`Position`・`BranchName`）に正規化する
- NFKC 正規化と空白の除去。単独の濁点・半濁点（`ハ゛ス`）は前のかなと結合する
- 記号の異体（ハイフン類・中黒類・引用符・括弧類など）の統一。ルールは `data/symbol-rules.json`
- 法人格の取り出し（先頭、なければ末尾の最長一致）。辞書は `data/corporate-types.json`
  - `㈱`・`(株)`・`【株】` などの略記、全銀形式の略語（`カ)`・`(カ` など）、英語表記（`K.K.`・`LLC`・`Co.,Ltd.` など）
  - 外国会社の表記（`Limited`・`GmbH`・`有限公司`・`リミテッド` など）は末尾でだけ探す
  - 協同組合系は取り出さず、名前の一部として残す
- 比較用キーのカナ統一（ヴ系、ヂ→ジ・ヅ→ズ、小書き→大書き、ヰ・ヱ、長音の除去）。ルールは `data/kana-rules.json`
- オプション `EntityNameOptions`：`RemoveSymbols`（既定 `true`）、`RemoveProlongedSoundMarks`（既定 `true`）、`HiraganaToKatakana`（既定 `false`）

### 未対応（v0.2 以降）

- 支店・営業所などの切り離し（`BranchName` は常に `null`）と、名前の途中にある法人格（`山田(株)東京支店`）
- 異体字の統一（`髙`→`高` など）
- Python 版

[未リリース]: https://github.com/k14a/JaEntityName/compare/v0.7.0...HEAD
[0.7.0]: https://github.com/k14a/JaEntityName/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/k14a/JaEntityName/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/k14a/JaEntityName/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/k14a/JaEntityName/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/k14a/JaEntityName/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/k14a/JaEntityName/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/k14a/JaEntityName/releases/tag/v0.1.0
