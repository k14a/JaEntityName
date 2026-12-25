"""別名辞書。照合の結果は、両言語共通の tests/fixtures/alias-cases.json で確かめる。"""

import json
from pathlib import Path
from typing import Any

import pytest
from test_shared_cases import parse_options

from ja_entity_name import AliasDictionary, AliasDictionaryError, AliasEntity

FIXTURE: dict[str, Any] = json.loads(
    Path(__file__).parents[2].joinpath("tests", "fixtures", "alias-cases.json").read_text(encoding="utf-8")
)
NTT = '{"entities": [{"id": "1", "name": "日本電信電話", "aliases": ["NTT"]}]}'


@pytest.mark.parametrize("case", FIXTURE["cases"], ids=lambda c: c["id"])
def test_find_matches_shared_case(case: dict[str, Any]) -> None:
    text = json.dumps(FIXTURE["dictionary"], ensure_ascii=False)
    dictionary = AliasDictionary.parse(text, parse_options(case.get("options", {})))

    assert [entity.name for entity in dictionary.find(case["input"])] == case["expected"]


def test_find_returns_id_and_name() -> None:
    dictionary = AliasDictionary.parse('{"version": 1, "entities": [{"id": "1", "name": "A"}, {"name": "A"}]}')

    assert dictionary.find("A") == (AliasEntity("1", "A"), AliasEntity(None, "A"))


@pytest.mark.parametrize(
    ("text", "expected"),
    [
        ("{", "JSON"),
        ("[]", "全体"),
        ("{}", "entities"),
        ('{"version": 2, "entities": []}', "version"),
        ('{"types": []}', "'types'"),
        ('{"entities": {}}', "entities"),
        ('{"entities": ["A"]}', "entities[0]"),
        ('{"entities": [{"aliases": ["A"]}]}', "name"),
        ('{"entities": [{"name": "A", "aliases": "B"}]}', "entities[0].aliases"),
        ('{"entities": [{"name": "A", "alias": ["B"]}]}', "'alias'"),
        ('{"entities": [{"id": 1, "name": "A"}]}', "entities[0].id"),
        ('{"entities": [{"id": "", "name": "A"}]}', "entities[0].id"),
        ('{"entities": [{"name": "　"}]}', "entities[0].name"),
        ('{"entities": [{"name": "A", "aliases": ["・"]}]}', "entities[0].aliases の '・'"),
        ('{"entities": [{"id": "1", "name": "A"}, {"id": "1", "name": "B"}]}', "entities[1].id の '1'"),
        ('{"entities": [{"name": "A"}, {"name": "A"}]}', "entities[1].name の 'A'"),
    ],
)
def test_invalid_dictionary_raises(text: str, expected: str) -> None:
    with pytest.raises(AliasDictionaryError) as e:
        AliasDictionary.parse(text)

    assert str(e.value).startswith("aliases: ")
    assert expected in str(e.value)


@pytest.mark.parametrize("encoding", ["utf-8", "utf-8-sig"])
def test_load_reads_utf8_file(tmp_path: Path, encoding: str) -> None:
    path = tmp_path / "aliases.json"
    path.write_text(NTT, encoding=encoding)

    assert AliasDictionary.load(path).find("NTT") == (AliasEntity("1", "日本電信電話"),)


def test_load_not_utf8_raises_with_path(tmp_path: Path) -> None:
    path = tmp_path / "aliases.json"
    path.write_text(NTT, encoding="shift_jis")

    with pytest.raises(AliasDictionaryError) as e:
        AliasDictionary.load(path)

    assert str(e.value).startswith(str(path))
