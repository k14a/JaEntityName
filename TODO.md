# TODO

完了済みの TODO は [TODO_ARCHIVE.md](TODO_ARCHIVE.md) に移動する。

## TODO: v0.1（NFKC・法人格・カナの統一）を C# 版で作る（2026-12-17）

### 背景

- 日本の企業名・法人名を、照合や名寄せのための比較用キーに正規化するライブラリ。範囲は「正規化」に限り、類似度の計算は既存のライブラリに任せる。
- 先に C# 版で v0.1 を作り、ルールとテストが固まってから Python 版に移植する。
- ターゲットは net8.0 と net10.0 のマルチターゲット。開発は .NET 10。netstandard2.0 は当面対象外（2026-12-17 決定）。
- ブランチ運用：feature ブランチから develop へ PR でマージする。develop → main の PR 運用は開発が進んでから。

### 方針

- ルールは `data/*.json` に置き、C# と Python で共有する。テストケースは `tests/fixtures/cases.json` に置き、xUnit と pytest の両方から読む。
- 正規化の段階：NFKC と空白・記号の整理 → 法人格の取り出し → 支店名の切り離し → 比較キー用のカナ変換 → 異体字の統一。v0.1 はこのうち NFKC・法人格・カナまで。

### 対応内容

- [x] モノレポの骨組み（`dotnet/`・`data/`・`tests/fixtures/`・`python/`、CI）を追加する（PR #1、2026-12-17 マージ）
  - `InvariantGlobalization` が有効だと Linux で `string.Normalize` が何もしないため、その環境では `PlatformNotSupportedException` を投げる
- [x] 比較キー用のカナ統一を追加する（PR #2、2026-12-17 マージ）
  - ヴ系の統一、ヂ→ジ・ヅ→ズ、小書き→大書き、長音の除去。ルールは `data/kana-rules.json`
- [ ] ひらがな→カタカナの統一を利用者が選べるオプションにする（PR #7、レビュー待ち）
  - `EntityNameOptions.HiraganaToKatakana`（既定は無効）。比較キーにだけ適用し、`CoreName` は変えない
  - ルールは `data/kana-rules.json` の `hiraganaToKatakana`。`cases.json` の各ケースに `options` を書けるようにした
- [ ] カナ統一の未決事項を決める
  - ヰ→イ、ヱ→エ（ヱビス など）
  - 単独の濁点 `゛` の扱い（NFKC で空白＋結合濁点になる）
- [x] 法人格の辞書と取り出し（最長一致。㈱、(株)、株式会社、医療法人社団 など）を追加する（PR #4、2026-12-17 マージ）
  - 辞書は `data/corporate-types.json`。表記は NFKC・空白除去の後の形で書く（㈱ と（株）は NFKC で (株) になる）
  - 先頭を最長一致で探し、なければ末尾。取り出すのは1つだけ。残りが空になる（法人格だけの）場合は取り出さない
  - `Key` は法人格を除いた本体から作るので、株式会社山田 と 山田(株) は同じキーになる
- [ ] 法人格の辞書の未決事項を決める
  - 協同組合系（〇〇事業協同組合、農業協同組合 など）を法人格として取り出すか（名前の一部として使われることが多く、v0.1 では入れていない）
  - 全銀形式の略記（ｶ)、(ｶ、ﾕ) など）や英語表記（Co.,Ltd.、K.K.）を扱うか
  - 途中にある法人格（山田(株)東京支店）は v0.2 の支店名の切り離しと合わせて扱う（cases.json の corp-030 をスキップ中）
- [ ] NFKC の後の空白・記号の整理のルールを決める
- [ ] v0.1 として README に使い方を書く

## TODO: 整形ルールを k14a/HoujinBangou と揃える（2026-12-17）

### 背景

- C#・Markdown の書き方を k14a/HoujinBangou と同じにして、2 つのリポジトリを行き来しても迷わないようにする。

### 対応内容

- [ ] `.markdownlint.json` と `.editorconfig` を HoujinBangou からコピーし、既存のソースを整形する（PR #6、レビュー待ち）
  - `.editorconfig` は HoujinBangou のものに、JaEntityName 固有の設定（csproj などの 2 スペース、テストでの CA1707 無効化）を足した
  - C# は中括弧を行末に置く形、フィールドなどに `this.` を付ける形に変えた（`dotnet format`）。動作は変えていない
  - Markdown は markdownlint-cli2 で指摘ゼロにした

## TODO: v0.2（異体字の統一・支店名の切り離し）（2026-12-17）

### 対応内容

- [ ] 異体字の対応表（髙→高 など）を `data/` に追加し、比較キーに適用する
- [ ] 支店・営業所などの切り離し（`BranchName`）を追加する

## TODO: 国税庁の法人番号公表サイトの全件データで評価する（2026-12-17）

### 背景

- 実際の表記の分布を確かめ、ルールの過不足を見つける。
- 正規化しすぎの指標として、同じ市区町村で別法人が同じキーになる件数を測る。
- 全件データの形式は k14a/HoujinBangou で確認済み（Unicode 版 CSV を正とする）。読み込みには HoujinBangou の `CorporationFile.ReadAsync` が使える。

### 対応内容

- [ ] 評価の手順とスクリプトを用意する（リポジトリに入れる範囲は未定）
- [ ] 法人格・カナ統一の後で、実際の表記の分布と同じキーになる件数を測る

## TODO: Python 版に移植する（2026-12-17）

### 背景

- C# 版のルールとテストが固まってから移植する。`data/*.json` と `tests/fixtures/cases.json` を共有する。
- 公開名は PyPI `ja-entity-name`（import 名 `ja_entity_name`）。空き状況は未確認。

### 言語間でずれやすい点

- Unicode のバージョンによる NFKC の差
- UTF-16 とサロゲートペア（C# は `Rune` を使う）
- 正規表現の `\d` や `\s`（`[0-9]` のように明示的に書く）

### 対応内容

- [ ] PyPI の `ja-entity-name` と NuGet の `JaEntityName` の空き状況を確認する
- [ ] `python/` にパッケージの骨組みと pytest（`cases.json` を読む）を用意する
- [ ] v0.1 のルールを移植し、C# 版と同じ結果になることを確かめる

## 今後の候補（未着手・やるかは未定）

- v0.3 以降：別名辞書（NTT と日本電信電話 など）
- NuGet・PyPI へ公開する。現時点ではリポジトリは private のまま
