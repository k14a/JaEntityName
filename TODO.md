# TODO

完了済みの TODO は [TODO_ARCHIVE.md](TODO_ARCHIVE.md) に移動する。

## TODO: v0.6（別名辞書を読み込む仕組み）（2026-12-25）

### 背景

- NTT と日本電信電話、日立造船とカナデビアのように、正規化では揃わない名前を同じ会社として扱えるようにする。
- 別名のデータは、社名変更や M&A のたびに更新が要る。ライブラリは読み込む手段だけを用意し、データは利用者が用意する（2026-12-25 k14a 決定）。

### 方針

- `Key` には混ぜず、`AliasDictionary.Find` で会社（`Id` と `Name`）を返す。辞書を直しても、保存済みの `Key` は変わらない。
- 照合は `Key` と `CorporateType`。法人格はどちらかになければ一致とする。複数の会社が一致すれば、すべて返す。
- `id` は任意の文字列（法人番号がおすすめ）。省略もできる。

### 対応内容

- [x] C# 版と Python 版に別名辞書を追加する（PR #33、2026-12-25 マージ済み）
  - スキーマは `schemas/entity-aliases.schema.json`、共通テストは `tests/fixtures/alias-cases.json`
- [x] `ja-entity-name-dict` に `--alias` を追加する（PR #33、2026-12-25 マージ済み）
- [ ] v0.6.0 をリリースする（バージョンと CHANGELOG を更新）
  - 残り：develop を main にマージし、`v0.6.0` のタグを付ける

## 今後の候補（未着手・やるかは未定）

- NuGet・PyPI へ公開する。現時点ではリポジトリは private のまま
