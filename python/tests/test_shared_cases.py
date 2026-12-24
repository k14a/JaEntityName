"""両言語共通のテストケース（tests/fixtures/cases.json）を回す。"""

import json
from collections import Counter
from pathlib import Path
from typing import Any

import pytest

from ja_entity_name import EntityNameOptions, UserDictionary, normalize

CASES: list[dict[str, Any]] = json.loads(
    Path(__file__).parents[2].joinpath("tests", "fixtures", "cases.json").read_text(encoding="utf-8")
)["cases"]

OPTION_NAMES = {
    "hiraganaToKatakana": "hiragana_to_katakana",
    "removeProlongedSoundMarks": "remove_prolonged_sound_marks",
    "removeSymbols": "remove_symbols",
    "unifyNameVariants": "unify_name_variants",
}

FIELD_NAMES = {
    "key": "key",
    "coreName": "core_name",
    "corporateType": "corporate_type",
    "position": "position",
    "branchName": "branch_name",
}


def parse_options(options: dict[str, Any]) -> EntityNameOptions:
    values = dict(options)
    arguments: dict[str, Any] = {}
    if "userDictionary" in values:
        arguments["user_dictionary"] = parse_user_dictionary(**values.pop("userDictionary"))

    # 知らないオプション名は KeyError で失敗させる
    return EntityNameOptions(**arguments, **{OPTION_NAMES[name]: value for name, value in values.items()})


def parse_user_dictionary(include: Any = None, exclude: list[str] | None = None) -> UserDictionary:
    return UserDictionary.parse(
        None if include is None else json.dumps(include, ensure_ascii=False),
        None if exclude is None else "\n".join(exclude),
    )


def test_case_ids_are_unique() -> None:
    assert [i for i, count in Counter(c["id"] for c in CASES).items() if count > 1] == []


@pytest.mark.parametrize("case", CASES, ids=lambda c: c["id"])
def test_normalize_matches_shared_case(case: dict[str, Any]) -> None:
    if skip := case.get("skip"):
        pytest.skip(skip)

    actual = normalize(case["input"], parse_options(case.get("options", {})))

    assert actual.original == case["input"]
    # expected に書かれたフィールドだけを比べる（省略したものは検証しない）。知らないフィールドは KeyError で失敗させる
    expected = case["expected"]
    assert {name: getattr(actual, FIELD_NAMES[name]) for name in expected} == expected
