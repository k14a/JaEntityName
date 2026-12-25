"""data/ のルールが、読み込む側の前提を満たすこと。書式の検査は C# 版の読み込みとテストでも行う。"""

import unicodedata

import pytest

from ja_entity_name._corporate_types import CorporateTypeEntry, built_in_corporate_types
from ja_entity_name._data import read_json
from ja_entity_name._user_dictionary import _normalize_notation


@pytest.mark.parametrize("entry", built_in_corporate_types().entries.values(), ids=lambda e: e.notation)
def test_corporate_type_notation_is_normalized(entry: CorporateTypeEntry) -> None:
    assert _normalize_notation(entry.notation) == entry.notation


@pytest.mark.parametrize("name", ["standard", "optional"])
def test_variant_chars_are_single_nfkc_characters(name: str) -> None:
    # Python の Unicode の版によって NFKC の結果が変わると、対応表の字が照合されなくなる
    chars = [c for rule in read_json("variant-chars.json")[name] for c in (*rule["from"], rule["to"])]

    assert [c for c in chars if len(c) != 1 or unicodedata.normalize("NFKC", c) != c] == []
