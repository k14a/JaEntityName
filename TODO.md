# TODO

完了済みの TODO は [TODO_ARCHIVE.md](TODO_ARCHIVE.md) に移動する。

## TODO: v0.5（CSV/TSV からユーザー辞書を作るツール）（2026-12-25）

### 背景

- 追加辞書の JSON を手で書かず、Excel などの表で管理できるようにする（2026-12-24 k14a 案、2026-12-25 着手を決定）。
- 用意した表のレイアウト（列順）が正しいかを調べる方法と、雛形を取得する仕組みも用意する（2026-12-25 k14a）。

### 方針

- ライブラリは JSON だけを読む形のままにし、変換は独立したコマンド `ja-entity-name-dict`（.NET ツール）にする。作った JSON は Python 版でも使える。
- 列は `name`・`aliases`・`position`・`wordBoundary`・`zengin` の順で固定し、見出しの行を必須にする。1 つのセルに複数の値を書くときは `|` で区切る。
- 内容の検査には、ライブラリの `UserDictionary` をそのまま使う。

### 対応内容

- [x] `template`（雛形）・`check`（検査）・`convert`（変換）を実装する（PR #30、2026-12-25 マージ済み）
- [x] `release.yml` で、ツールの `.nupkg` も GitHub Release に添付する（PR #30、2026-12-25 マージ済み）
  - バージョンなど配布物に共通の情報は `dotnet/src/Directory.Build.props` に移した
- [ ] v0.5.0 をリリースする（バージョンと CHANGELOG を更新）
  - 残り：develop を main にマージし、`v0.5.0` のタグを付ける

## 今後の候補（未着手・やるかは未定）

- 別名辞書（NTT と日本電信電話 など）
- NuGet・PyPI へ公開する。現時点ではリポジトリは private のまま
