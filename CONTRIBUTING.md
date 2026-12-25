# 開発に参加する

不具合の報告や提案は [Issue](https://github.com/k14a/JaEntityName/issues) に書いてください。
個人で開発しているため、返信に時間がかかることや、提案を取り入れられないことがあります。
脆弱性は Issue に書かず、[SECURITY.md](SECURITY.md) の方法で知らせてください。

## 不具合の報告

次のことを書いてください。取引先の名前や個人名など、公開できない情報は架空の名前に置き換えてください。

- 使っている版（C# 版か Python 版か、バージョン）と、変えているオプション
- 入力した名前
- 実際の結果と、期待する結果

## 変更の提案

大きな変更は、先に Issue で相談してください。PR は `develop` に向けて作ります。

- 範囲は「正規化」に限ります。類似度の計算は扱いません。
- 既定値はおすすめの設定にします。別の法人まで同じキーになりやすい変換は、既定で無効のオプションにします。
- ルールは `data/` の JSON に書き、C# 版と Python 版で共有します。書き方は [data/README.md](data/README.md) を見てください。
- ルールや動作を変えるときは、[共通のテストケース](tests/fixtures/README.md)を足し、両方の版が同じ結果になるようにします。
- 外部のデータを取り込むときは、出典とライセンスを書きます。MIT と両立しないデータは入れられません。
- 利用者に関わる変更は、[CHANGELOG.md](CHANGELOG.md) の「未リリース」に書きます。

ビルドとテストの方法は [README の「開発」](README.md#開発)にあります。PR の前に、次の整形の確認も通してください。

```sh
dotnet format dotnet/JaEntityName.slnx --verify-no-changes
npx markdownlint-cli2 "**/*.md"
```
