"""異体字の対応表。規則の意味は data/variant-chars.json の "semantics" を参照。"""

from functools import cache

from ja_entity_name._data import read_json

_VARIATION_SELECTORS = (*range(0xFE00, 0xFE10), *range(0xE0100, 0xE01F0))


class VariantChars:
    def __init__(self, standard: dict[str, str], optional: dict[str, str]) -> None:
        selectors = dict.fromkeys(_VARIATION_SELECTORS)
        self._standard = selectors | str.maketrans(standard)
        self._all = self._standard | str.maketrans(optional)
        # C# 版（UTF-16）で文字数が変わらないよう、BMP の字だけにする決まり
        self._matching = str.maketrans({c: to for c, to in standard.items() if ord(c) <= 0xFFFF})

    def fold(self, text: str, *, include_optional: bool) -> str:
        """比較キー用に異体字を揃え、異体字セレクタを除く。"""
        return text.translate(self._all if include_optional else self._standard)

    def fold_for_matching(self, text: str) -> str:
        """法人格の照合用に、常に揃える字のうち BMP の字だけを揃える（株式會社 → 株式会社）。文字数は変わらない。"""
        return text.translate(self._matching)


@cache
def variant_chars() -> VariantChars:
    rules = read_json("variant-chars.json")
    standard, optional = (
        {c: rule["to"] for rule in rules[name] for c in rule["from"]} for name in ("standard", "optional")
    )
    return VariantChars(standard, optional)
