# TODO

完了済みの TODO は [TODO_ARCHIVE.md](TODO_ARCHIVE.md) に移動する。

## TODO: リポジトリを public にする（2026-12-25）

### 背景

- GitHub リポジトリを private から public にする。NuGet・PyPI への公開は含めない。

### 方針

- コミット履歴と PR はそのまま公開する（2026-12-25 k14a 決定）。
- 個人名を含む法人名は、今あるファイルからは除く。

### 対応内容

- [ ] 公開前にファイルを直す（PR #36、レビュー待ち）
  - テストケースと評価の文書にあった個人名を架空の名前に替えた
  - SECURITY.md・CONTRIBUTING.md を追加し、テストケースの法人名の出典を書いた
- [ ] develop を main にマージする
- [x] Actions のログに公開して困るものがないか確かめる（2026-12-25）
  - 103 回の実行（217 ジョブ）のログを、認証情報・メールアドレス・個人名で検索し、見つからなかった
- [ ] リポジトリの説明文に Python を足し、topics を付ける
- [ ] public にする
- [ ] main と develop のブランチ保護と、脆弱性の非公開の報告（Private vulnerability reporting）を有効にする

## 今後の候補（未着手・やるかは未定）

- NuGet・PyPI へ公開する。今は GitHub Release への添付だけ
