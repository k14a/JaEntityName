"""法人格の辞書。規則の意味は data/corporate-types.json の "semantics" を参照。"""

from __future__ import annotations

from collections.abc import Iterable
from functools import cache
from typing import NamedTuple

from ja_entity_name._data import read_json
from ja_entity_name._models import CorporateTypePosition
from ja_entity_name._text import ascii_lower, is_inside_ascii_word

# 本体と法人格の間の区切り。本体から除く（ABC,Inc. → ABC、エービーシー・インク → エービーシー）
_SEPARATORS = "・,"


class CorporateTypeEntry(NamedTuple):
    """表記 1 つ分。"""

    notation: str
    """表記。"""

    name: str
    """正規形。"""

    suffix_only: bool
    """末尾でだけ探す（type の position が suffix）。"""

    word_boundary: bool
    """本体との境目で語が切れていることを求める（type の wordBoundary）。"""


class CorporateTypeMatch(NamedTuple):
    """法人格を取り出した結果。"""

    corporate_type: str | None
    position: CorporateTypePosition
    core_name: str


class _Index:
    """表記の一部（英字表記か、それ以外）を、長い順に探せるようにしたもの。"""

    def __init__(self, entries: dict[str, CorporateTypeEntry]) -> None:
        self._entries = entries
        self._lengths = sorted({len(key) for key in entries}, reverse=True)

    def find(self, text: str, match_key: str, word_breaks: frozenset[int]) -> CorporateTypeMatch | None:
        for length in self._lengths:
            entry = self._entries.get(match_key[:length]) if length <= len(text) else None
            if entry and not entry.suffix_only and _is_boundary(entry, text, length, word_breaks):
                rest = text[length:]
                if not rest:
                    return _no_match(text)

                return CorporateTypeMatch(entry.name, CorporateTypePosition.PREFIX, rest.lstrip(_SEPARATORS) or rest)

        for length in self._lengths:
            start = len(text) - length
            entry = self._entries.get(match_key[start:]) if start >= 0 else None
            if entry and _is_boundary(entry, text, start, word_breaks):
                rest = text[:start]
                # 末尾でだけ探す表記は、先頭の探索で全体と一致していないので、ここで残りが空になりうる
                if not rest:
                    return _no_match(text)

                return CorporateTypeMatch(entry.name, CorporateTypePosition.SUFFIX, rest.rstrip(_SEPARATORS) or rest)

        return None


class CorporateTypeDictionary:
    def __init__(self, entries: Iterable[CorporateTypeEntry]) -> None:
        # 比較で ASCII の英字の大文字・小文字を区別しないよう、小文字にした表記をキーにする
        self.entries = {ascii_lower(e.notation): e for e in entries}
        # 英字だけの表記（K.K.・LLC・Inc. など）は、それ以外の表記が先頭にも末尾にもないときだけ使う。
        # Ｙ．Ｋ．Ｄｅｓｉｇｎ株式会社 の Y.K. のように、名前の一部の英字が先に一致するのを防ぐ
        self._indexes = (
            _Index({k: e for k, e in self.entries.items() if not k.isascii()}),
            _Index({k: e for k, e in self.entries.items() if k.isascii()}),
        )

    def without(self, notations: Iterable[str]) -> CorporateTypeDictionary:
        """表記（正規化した後の形）を取り除いた辞書を作る。"""
        removed = {ascii_lower(n) for n in notations}
        return CorporateTypeDictionary(e for k, e in self.entries.items() if k not in removed)

    def override(self, entries: Iterable[CorporateTypeEntry]) -> CorporateTypeDictionary:
        """表記を足した辞書を作る。同じ表記がすでにあれば、足すほうに置き換える。"""
        return CorporateTypeDictionary([*self.entries.values(), *entries])

    def find_name(self, notation: str) -> str | None:
        """表記（正規化した後の形）に対応する正規形。"""
        entry = self.entries.get(ascii_lower(notation))
        return entry.name if entry else None

    def is_notation(self, text: str) -> bool:
        """文字列の全体が法人格の表記か。"""
        return ascii_lower(text) in self.entries

    def extract(
        self, text: str, word_breaks: frozenset[int] = frozenset(), match_text: str | None = None
    ) -> CorporateTypeMatch:
        """先頭、なければ末尾の法人格を最長一致で取り出す。

        text は下ごしらえをした後の企業名、word_breaks は空白を除いた位置
        （i があれば、元の名前では text[i - 1] と text[i] の間に空白があった）。
        match_text は照合に使う文字列（旧字体を揃えたもの）で、長さは text と同じ。本体は text から切り出す。
        """
        match_key = ascii_lower(text if match_text is None else match_text)
        for index in self._indexes:
            if match := index.find(text, match_key, word_breaks):
                return match

        return _no_match(text)


def _is_boundary(entry: CorporateTypeEntry, text: str, index: int, word_breaks: frozenset[int]) -> bool:
    # 両側が ASCII の英数字で、元の名前でその間に空白がなければ、語の途中とみなす
    # （Unlimited の Limited を取り出さないため）。
    # カタカナは語を続けて書くのがふつう（ジャパンリミテッド）なので切れ目を求めない
    return (
        not entry.word_boundary
        or not 0 < index < len(text)
        or index in word_breaks
        or not is_inside_ascii_word(text, index)
    )


def _no_match(text: str) -> CorporateTypeMatch:
    return CorporateTypeMatch(None, CorporateTypePosition.NONE, text)


def zengin_notations(abbreviation: str) -> tuple[str, str, str]:
    """全銀形式の略語 a から、先頭用 a)、末尾用 (a、途中用 (a) の 3 つの表記を作る。"""
    return f"{abbreviation})", f"({abbreviation}", f"({abbreviation})"


@cache
def built_in_corporate_types() -> CorporateTypeDictionary:
    entries = []
    names = set()
    for rule in read_json("corporate-types.json")["types"]:
        name = rule["name"]
        # 同じ name の type が前にあれば、name はその type の表記として加えてある
        notations = [] if name in names else [name]
        names.add(name)
        notations += rule["aliases"]
        for abbreviation in rule.get("zengin", ()):
            notations += zengin_notations(abbreviation)

        suffix_only = rule.get("position") == "suffix"
        word_boundary = rule.get("wordBoundary", False)
        entries += [CorporateTypeEntry(n, name, suffix_only, word_boundary) for n in notations]

    return CorporateTypeDictionary(entries)
