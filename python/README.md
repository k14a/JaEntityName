# ja-entity-name

日本の企業名・法人名を、照合や名寄せのための比較用キーに正規化するライブラリです。
C# 版 [JaEntityName](https://github.com/k14a/JaEntityName) と同じルール（JSON）を使い、同じ結果を返します。

- Python 3.11 以降。依存パッケージはありません。型ヒント付きです。
- 範囲は「正規化」に限ります。類似度の計算は既存のライブラリに任せてください。

## 使い方

```python
from ja_entity_name import normalize

result = normalize("株式会社エー・ビー・シー")
result.key  # "エビシ"（記号と長音を除いた比較用キー）
result.core_name  # "エー・ビー・シー"
result.corporate_type  # "株式会社"
result.position  # CorporateTypePosition.PREFIX（文字列 "prefix" としても比べられる）
result.branch_name  # None（山田(株)東京支店 なら "東京支店"）
```

オプションは `EntityNameOptions` で変えます。

```python
from ja_entity_name import EntityNameOptions, normalize

options = EntityNameOptions(remove_symbols=False)
normalize("株式会社エー・ビー・シー", options).key  # "エ・ビ・シ"
```

| オプション | 既定（おすすめ） | 内容 |
| --- | --- | --- |
| `remove_symbols` | `True` | 記号を `key` から除く。`A・B`・`A&B`・`AB` が同じキーになる |
| `remove_prolonged_sound_marks` | `True` | 長音記号 `ー` と、かなの後の長音の代わりの記号を除く。`マサール` と `マサル` が同じキーになる |
| `unify_name_variants` | `False` | 使い分けられることのある異体字も揃える。`中嶋` と `中島` が同じキーになる |
| `hiragana_to_katakana` | `False` | ひらがなをカタカナに揃える。`みずほ` と `ミズホ` が同じキーになる |
| `user_dictionary` | `None` | 法人格の辞書に表記を足したり、除外したりする |

## ユーザー辞書

```python
from ja_entity_name import EntityNameOptions, UserDictionary, normalize

# 読み込みは 1 度だけにして、使い回す
options = EntityNameOptions(user_dictionary=UserDictionary.load("include.json", "exclude.txt"))
result = normalize("山田商店街委員会", options)
```

片方だけでも使えます（`UserDictionary.load(exclude_path="exclude.txt")`）。文字列から読むときは `UserDictionary.parse` を使います。
内容に誤りがあれば `UserDictionaryError`（`ValueError` の一種）を投げます。
ファイルの書き方は C# 版と同じで、[リポジトリの README](https://github.com/k14a/JaEntityName#ユーザー辞書) にあります。

## 別名辞書

略称や旧社名など、正規化では揃わない名前から会社を探します。データはライブラリに入っていないので、必要な会社だけを用意します。

```python
from ja_entity_name import AliasDictionary

# 読み込みは 1 度だけにして、使い回す
aliases = AliasDictionary.load("aliases.json")
aliases.find("日立造船(株)")  # (AliasEntity(id="1234567890123", name="カナデビア株式会社"),)
```

見つからなければ空のタプル、同じ名前の会社が複数あればすべて返します。`normalize` の結果は変えません。
正規化のオプションを変えているときは、同じものを `load` に渡します。文字列から読むときは `AliasDictionary.parse` を使います。
内容に誤りがあれば `AliasDictionaryError`（`ValueError` の一種）を投げます。
ファイルの書き方は[リポジトリの README](https://github.com/k14a/JaEntityName#別名辞書) にあります。

ユーザー辞書と別名辞書は、CSV/TSV から作るコマンド（.NET ツール `ja-entity-name-dict`）もあります。

## C# 版との違い

- 名前は Python の書き方に合わせています（`CoreName` → `core_name`、`EntityNameNormalizer.Normalize` → `normalize`）。
- NFKC 正規化には Python に入っている Unicode のデータを使います。Python 3.11 は Unicode 14 なので、Unicode 15 で加わったキリル文字の修飾文字（U+1E030〜U+1E06D）だけ結果が変わります。日本の企業名では問題になりません。
