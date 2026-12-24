"""記号のルール。規則の意味は data/symbol-rules.json の "semantics" を参照。"""

from functools import cache

from ja_entity_name._data import read_json


class SymbolRules:
    def __init__(self, unify: dict[str, str], remove: list[str]) -> None:
        self._unify = str.maketrans(unify)
        self._remove = str.maketrans("", "", "".join(remove))

    def unify(self, text: str) -> str:
        """記号の異体を揃える（core_name と key の両方に効く）。文字数は変わらない。"""
        return text.translate(self._unify)

    def remove(self, text: str) -> str:
        """比較キーから記号を消す。"""
        return text.translate(self._remove)


@cache
def symbol_rules() -> SymbolRules:
    rules = read_json("symbol-rules.json")
    return SymbolRules({c: rule["to"] for rule in rules["unify"] for c in rule["from"]}, rules["remove"])
