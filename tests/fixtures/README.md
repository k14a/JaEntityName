# tests/fixtures/

C# 版（xUnit）と Python 版（pytest）が共通で読み込むテストケースです。

## cases.json

```json
{
  "cases": [
    {
      "id": "corp-001",
      "input": "㈱山田商店",
      "expected": {
        "key": "ヤマダショウテン",
        "coreName": "山田商店",
        "corporateType": "株式会社",
        "position": "prefix",
        "branchName": null
      },
      "tags": ["corporate-type"],
      "note": "囲み文字の㈱",
      "skip": "未実装のため（任意）"
    }
  ]
}
```

| フィールド | 必須 | 説明 |
| --- | --- | --- |
| `id` | ○ | 一意な ID。`<分類>-<連番>` の形（例：`corp-001`、`kana-012`）。 |
| `input` | ○ | 正規化する文字列。 |
| `expected` | ○ | 期待値。**書いたフィールドだけ比較し、省略したものは検証しません。** `null` を書くと「値がないこと」を検証します。 |
| `expected.key` | | 比較用キー（`Key`）。 |
| `expected.coreName` | | 法人格・支店名を除いた本体（`CoreName`）。 |
| `expected.corporateType` | | 正規形の法人格（`CorporateType`）。なしは `null`。 |
| `expected.position` | | `"none"`、`"prefix"`、`"suffix"` のいずれか。 |
| `expected.branchName` | | 支店・営業所など（`BranchName`）。なしは `null`。 |
| `options` | | 正規化のオプション。省略したものは既定の値です。知らないオプション名があると失敗します。 |
| `options.hiraganaToKatakana` | | `true` で比較キーのひらがなをカタカナに揃えます（既定は `false`。C# は `EntityNameOptions.HiraganaToKatakana`）。 |
| `options.removeProlongedSoundMarks` | | `false` で比較キーに長音記号を残します（既定は `true`。C# は `EntityNameOptions.RemoveProlongedSoundMarks`）。 |
| `options.removeSymbols` | | `false` で比較キーに記号を残します（既定は `true`。C# は `EntityNameOptions.RemoveSymbols`）。 |
| `options.unifyNameVariants` | | `true` で比較キーの、使い分けられることのある異体字（嶋→島 など）も揃えます（既定は `false`。C# は `EntityNameOptions.UnifyNameVariants`）。 |
| `options.userDictionary` | | ユーザー辞書（C# は `EntityNameOptions.UserDictionary`）。`include` は追加辞書の JSON そのもの、`exclude` は除外する表記の配列（除外リストの 1 行が 1 要素）です。どちらも省略できます。 |
| `tags` | | 分類用のタグ。 |
| `note` | | 補足。 |
| `skip` | | 文字列があればその理由でスキップします（未実装の段階のケースを先に書いておく用途）。 |

`expected` に知らないフィールドがあるとテストは失敗します（綴り間違いを見逃さないため）。
`id` が重複していても失敗します。

## alias-cases.json

別名辞書（C# は `AliasDictionary.Find`、Python は `AliasDictionary.find`）の共通のテストケースです。
`dictionary` に別名辞書の JSON そのものを 1 つ書き、すべてのケースで使います。

| フィールド | 必須 | 説明 |
| --- | --- | --- |
| `id` | ○ | 一意な ID。 |
| `input` | ○ | 探す名前。 |
| `options` | | `cases.json` の `options` と同じ。辞書の名前にも使います。 |
| `expected` | ○ | 見つかる会社の `name` の配列（順番も比べます）。 |
| `note` | | 補足。 |

## 法人名の出典

`cases.json` には、作った名前のほかに実在の法人名も使っています。
出典：国税庁法人番号公表サイト（国税庁）（<https://www.houjin-bangou.nta.go.jp/>）を加工して作成。
国税庁がこのテストケースを作成・保証しているものではありません。

個人名を含む法人名（相続財産法人など）は、架空の名前に置き換えて書きます。

## 言語による名前の違い

Python 版のオプションとフィールドの名前は、同じ語をスネークケースにしたものです（`removeSymbols` → `remove_symbols`）。
