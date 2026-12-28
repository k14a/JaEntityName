# TODO

完了済みの TODO は [TODO_ARCHIVE.md](TODO_ARCHIVE.md) に移動する。

## TODO: リポジトリを public にする（2026-12-25）

### 背景

- GitHub リポジトリを private から public にする。NuGet・PyPI への公開は含めない。

### 方針

- コミット履歴と PR はそのまま公開する（2026-12-25 k14a 決定）。
- 個人名を含む法人名は、今あるファイルからは除く。

### 対応内容

- [x] 公開前にファイルを直す（PR #36、2026-12-25 マージ済み）
  - テストケースと評価の文書にあった個人名を架空の名前に替えた
  - SECURITY.md・CONTRIBUTING.md を追加し、テストケースの法人名の出典を書いた
- [x] develop を main にマージする（PR #37、2026-12-25 マージ済み）
- [x] Actions のログに公開して困るものがないか確かめる（2026-12-25）
  - 103 回の実行（217 ジョブ）のログを、認証情報・メールアドレス・個人名で検索し、見つからなかった
- [ ] .NET 8 のサポートを外し、main に反映する（次の TODO）
- [ ] リポジトリの説明文に Python を足し、topics を付ける
- [ ] public にする
- [ ] main と develop のブランチ保護と、脆弱性の非公開の報告（Private vulnerability reporting）を有効にする

## TODO: .NET 8 のサポートを外す（2026-12-25）

### 背景

- .NET 8 は 2026-11-10 にサポートが終わった。k14a/HoujinBangou と方針を揃え、public にする前に済ませる。

### 方針

- ビルドは .NET 10、テストは .NET 10 と .NET 11、コマンドは新しい版の .NET でも起動できる設定にする（2026-12-25 k14a 決定）。
- テストは net10.0 向けのビルドを .NET 11 ランタイムでも動かす。利用者が .NET 11 で使うときと同じ組み合わせになり、.NET 11 SDK でのビルドは要らない。

### 対応内容

- [ ] ターゲットを net10.0 だけにし、CI とリリースのテストを .NET 10 と .NET 11 にする（PR #38、レビュー待ち）
  - `ja-entity-name-dict` の `RollForward=Major` は設定済みだったので、そのまま残した
- [ ] develop を main にマージする

## TODO: v0.7（nuget.org に公開する）（2026-12-28）

### 背景

- 次のリリースから、C# 版を nuget.org で配布する（2026-12-28 k14a 決定）。

### 方針

- JaAddress と同じ形にする。GitHub Actions から Trusted Publishing で公開し、API キーは保存しない。
- ライブラリと一緒に、辞書ツール `JaEntityName.DictionaryTool` も公開する。Python 版は GitHub Release への添付だけのままにする。
- 公開した版は削除できないので、テストとバージョンの確認がすべて通ってから公開する。

### 対応内容

- [ ] `release.yml` に nuget.org への公開を足し、バージョンを 0.7.0 にする
- [ ] nuget.org に Trusted Publishing のポリシーを、GitHub に環境 `nuget` と変数 `NUGET_USER` を登録する
- [ ] develop を main にマージし、`v0.7.0` のタグを push する

## 今後の候補（未着手・やるかは未定）

- PyPI へ公開する。今は GitHub Release への添付だけ
