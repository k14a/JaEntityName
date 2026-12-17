# data/

C# 版と Python 版で共有する正規化ルールの JSON を置く場所です。

| ファイル | 内容 | 段階 |
| --- | --- | --- |
| `corporate-types.json` | 法人格の辞書（㈱、(株)、株式会社、医療法人社団 など） | v0.1 |
| `kana-rules.json` | 比較キー用のカナ変換ルール | v0.1 |
| `symbol-rules.json` | 記号の異体の統一と、比較キーから消す記号 | v0.1 |
| `variant-chars.json` | 異体字の対応表（髙→高 など） | v0.2 |

## 決まりごと

- UTF-8（BOM なし）、LF。
- ファイル名は小文字のケバブケース。
- C# 版は `data/*.json` をすべて埋め込みリソースにします（リソース名 `JaEntityName.Data.<ファイル名>`）。
  ライブラリ内からは `DataResources.Open("corporate-types.json")` で読みます。
- Python 版はパッケージデータとして同じファイルを同梱する予定です。
- 言語によって解釈が変わらないよう、正規表現は使うなら `\d` や `\s` ではなく `[0-9]` のように明示的に書きます。
