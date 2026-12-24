"""支店名のルール。規則の意味は data/branch-rules.json の "semantics" を参照。"""

from functools import cache
from typing import NamedTuple

from ja_entity_name._corporate_types import CorporateTypeDictionary
from ja_entity_name._data import read_json
from ja_entity_name._models import CorporateTypePosition
from ja_entity_name._text import is_inside_ascii_word

# 切れ目の両側の端から除く区切り
_SEPARATORS = "・,‐/"


class BranchWord(NamedTuple):
    """支店などを表す語 1 つ分。"""

    text: str
    """語。"""

    after_space: bool
    """途中の法人格がなくても、空白を切れ目として切り離すか。"""

    standalone: bool
    """空白の後が語そのものでも、そこを切れ目とするか。"""


class BranchRules:
    def __init__(self, words: list[BranchWord], not_branch: list[str]) -> None:
        self._words = words
        self._word_texts = tuple(w.text for w in words)
        self._not_branch = tuple(not_branch)

    def find_split(
        self, text: str, word_breaks: frozenset[int], match_text: str, corporate_types: CorporateTypeDictionary
    ) -> tuple[int, int] | None:
        """支店名の切れ目を探し、本体と法人格の部分の長さと、支店名の始まる位置を返す。切り離さないなら None。"""
        # 支店などの語で終わらない名前（大半）は、ここで終わる
        if not match_text.endswith(self._word_texts) or match_text.endswith(self._not_branch):
            return None

        words = [w for w in self._words if match_text.endswith(w.text)]
        return _find_after_corporate_type(text, word_breaks, match_text, corporate_types, words) or _find_after_space(
            text, word_breaks, match_text, corporate_types, [w for w in words if w.after_space]
        )


def _find_after_corporate_type(
    text: str,
    word_breaks: frozenset[int],
    match_text: str,
    corporate_types: CorporateTypeDictionary,
    words: list[BranchWord],
) -> tuple[int, int] | None:
    # 後ろの部分に残す語がいちばん短いときの位置から、前へ順に見る
    for p in range(len(text) - min(len(w.text) for w in words), 0, -1):
        match = corporate_types.extract(text[:p], word_breaks, match_text[:p])
        if match.position is CorporateTypePosition.SUFFIX:
            notation = text[len(match.core_name) : p]
            if notation.count("(") == notation.count(")"):
                return p, _skip_separators(text, p)

    return None


def _find_after_space(
    text: str,
    word_breaks: frozenset[int],
    match_text: str,
    corporate_types: CorporateTypeDictionary,
    words: list[BranchWord],
) -> tuple[int, int] | None:
    if not words:
        return None

    p = _previous_break(text, word_breaks, len(text))
    # 東京 支店 のように語だけが離れているときは、その前の語までを支店名とする
    rest_length = len(text) - _skip_separators(text, p)
    if p > 0 and any(not w.standalone and len(w.text) == rest_length for w in words):
        p = _previous_break(text, word_breaks, p)

    if p <= 0:
        return None

    branch_start = _skip_separators(text, p)
    # 語の途中で空白が入っているもの（支 店）は切れ目がわからない
    if not any(len(w.text) <= len(text) - branch_start for w in words):
        return None

    head_length = len(text[:p].rstrip(_SEPARATORS))
    if head_length == 0 or corporate_types.is_notation(match_text[:head_length]):
        return None

    return head_length, branch_start


def _previous_break(text: str, word_breaks: frozenset[int], end: int) -> int:
    """end より前で、最後に空白があった位置。なければ 0。

    英語の語の間の空白（ABC International）は、本体と支店名の切れ目とみなさない。
    """
    return max((b for b in word_breaks if 0 < b < end and not is_inside_ascii_word(text, b)), default=0)


def _skip_separators(text: str, start: int) -> int:
    return len(text) - len(text[start:].lstrip(_SEPARATORS))


@cache
def branch_rules() -> BranchRules:
    rules = read_json("branch-rules.json")
    return BranchRules(
        [BranchWord(w["text"], w["afterSpace"], w["standalone"]) for w in rules["words"]], rules["notBranch"]
    )
