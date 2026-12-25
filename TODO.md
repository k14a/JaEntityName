# TODO

完了済みの TODO は [TODO_ARCHIVE.md](TODO_ARCHIVE.md) に移動する。

## TODO: v0.4（Python 版に移植する）（2026-12-17）

### 背景

- C# 版のルールとテストが固まってから移植する。`data/*.json` と `tests/fixtures/cases.json` を共有する。
- 公開名は PyPI `ja-entity-name`（import 名 `ja_entity_name`）。

### 言語間でずれやすい点

- Unicode のバージョンによる NFKC の差
- UTF-16 とサロゲートペア（C# は `Rune` を使う）
- 正規表現の `\d` や `\s`（`[0-9]` のように明示的に書く）

### 対応内容

- [x] PyPI の `ja-entity-name` と NuGet の `JaEntityName` の空き状況を確認する（2026-12-24）
  - どちらも未登録（公開の API が 404 を返す）。予約はしていない
- [x] `python/` にパッケージの骨組みと pytest（`cases.json` を読む）を用意する（PR #27、2026-12-24 マージ済み）
  - 対応は Python 3.11 以降。ビルドは hatchling で、`data/` と `schemas/` をビルドのときにパッケージへ入れる
  - CI（`.github/workflows/python.yml`）は、作った wheel を入れて Python 3.11〜3.15 でテストする
- [x] C# 版のルール（v0.3 のユーザー辞書まで）を移植し、C# 版と同じ結果になることを確かめる（PR #27、2026-12-24 マージ済み）
  - 国税庁の全件データ（2026-11-30）の商号とフリガナ、重複を除いて 6,215,300 件で、C# 版との違いは 0 件。5 件に 1 件はオプションとユーザー辞書を変えた場合も比べた
  - ルールの語や異体字などを組み合わせて作った約 116 万件でも、Python 3.12〜3.14 は違いが 0 件。3.11 は Unicode 15 で加わったキリル文字の修飾文字 62 字だけ違う
- [ ] v0.4.0 をリリースする（PR #28 でバージョンと CHANGELOG を更新）
  - バージョンは C# 版と揃える。`release.yml` で wheel と sdist も GitHub Release に添付する
  - 残り：develop を main にマージし、`v0.4.0` のタグを付ける

## 今後の候補（未着手・やるかは未定）

- 別名辞書（NTT と日本電信電話 など）
- CSV/TSV からユーザー辞書の追加辞書（JSON）を作るツール。入れる版は未定（2026-12-24 k14a 案）
- NuGet・PyPI へ公開する。現時点ではリポジトリは private のまま
