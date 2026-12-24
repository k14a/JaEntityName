"""ユーザー辞書の読み込み。正規化の結果は cases.json の userdict-* で確かめる。"""

from pathlib import Path

import pytest

from ja_entity_name import EntityNameOptions, UserDictionary, UserDictionaryError, normalize
from ja_entity_name._corporate_types import built_in_corporate_types
from ja_entity_name._data import read_text

COMMITTEE = '{"types": [{"name": "委員会", "position": "suffix"}]}'


def test_default_options_are_not_affected() -> None:
    UserDictionary.parse(COMMITTEE, "株式会社")

    assert normalize("山田委員会").corporate_type is None
    assert normalize("山田株式会社").corporate_type == "株式会社"


@pytest.mark.parametrize("include", [None, read_text("corporate-types.json")], ids=["nothing", "built-in"])
def test_parse_same_as_built_in(include: str | None) -> None:
    # 追加辞書は組み込みの辞書と同じ形式なので、組み込みの辞書もそのまま読めて結果も変わらない
    assert UserDictionary.parse(include)._corporate_types.entries == built_in_corporate_types().entries


@pytest.mark.parametrize(
    "exclude", ["インク\nリミテッド\n", "\r\n# コメント\r\n  インク  \r\n\r\nリミテッド", "ｲﾝｸ\nリミテッド\nインク"]
)
def test_exclude_skips_blank_and_comment_lines(exclude: str) -> None:
    dictionary = UserDictionary.parse(exclude_text=exclude)._corporate_types

    assert built_in_corporate_types().entries.keys() - dictionary.entries.keys() == {"インク", "リミテッド"}


def test_same_notation_after_normalization_is_allowed() -> None:
    dictionary = UserDictionary.parse('{"types": [{"name": "協会", "aliases": ["(協)", "（協）", "協 会"]}]}')

    assert [e.notation for e in dictionary._corporate_types.entries.values() if e.name == "協会"] == ["協会", "(協)"]


def test_unknown_exclusion_reports_line() -> None:
    with pytest.raises(UserDictionaryError, match=r"^exclude: 2 行目の '株式会杜'"):
        UserDictionary.parse(exclude_text="インク\n株式会杜")


@pytest.mark.parametrize(
    ("include", "expected"),
    [
        ("{", "JSON"),
        ('{"version": NaN, "types": []}', "JSON"),
        ("[]", "全体"),
        ("{}", "types"),
        ('{"version": 2, "types": []}', "version"),
        ('{"version": true, "types": []}', "version"),
        ('{"type": []}', "'type'"),
        ('{"types": {}}', "types"),
        ('{"types": ["委員会"]}', "types[0]"),
        ('{"types": [{"aliases": ["委員会"]}]}', "name"),
        ('{"types": [{"name": null}]}', "types[0].name"),
        ('{"types": [{"name": "　"}]}', "types[0].name"),
        ('{"types": [{"name": "委員会", "aliases": "委"}]}', "types[0].aliases"),
        ('{"types": [{"name": "委員会", "aliases": [""]}]}', "types[0].aliases"),
        ('{"types": [{"name": "委員会", "position": "prefix"}]}', "types[0].position"),
        ('{"types": [{"name": "委員会", "wordBoundary": "true"}]}', "types[0].wordBoundary"),
        ('{"types": [{"name": "委員会", "wordboundary": true}]}', "'wordboundary'"),
        ('{"types": [{"name": "委員会"}, {"name": "協会", "aliases": ["委員会"]}]}', "'委員会' と '協会'"),
    ],
)
def test_invalid_include_raises(include: str, expected: str) -> None:
    with pytest.raises(UserDictionaryError) as e:
        UserDictionary.parse(include)

    assert str(e.value).startswith("include: ")
    assert expected in str(e.value)


@pytest.mark.parametrize("encoding", ["utf-8", "utf-8-sig"])
def test_load_reads_utf8_files(tmp_path: Path, encoding: str) -> None:
    include = tmp_path / "include.json"
    exclude = tmp_path / "exclude.txt"
    include.write_text(COMMITTEE, encoding=encoding)
    exclude.write_text("インク\n", encoding=encoding)
    options = EntityNameOptions(user_dictionary=UserDictionary.load(include, str(exclude)))

    assert normalize("山田委員会", options).corporate_type == "委員会"
    assert normalize("山田インク", options).corporate_type is None


def test_load_not_utf8_raises_with_path(tmp_path: Path) -> None:
    path = tmp_path / "exclude.txt"
    path.write_text("委員会", encoding="shift_jis")

    with pytest.raises(UserDictionaryError) as e:
        UserDictionary.load(exclude_path=path)

    assert str(e.value).startswith(str(path))
