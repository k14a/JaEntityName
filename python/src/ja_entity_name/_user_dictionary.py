"""利用者が用意する法人格の辞書。言語共通の決まりは data/README.md の「ユーザー辞書」を参照。"""

from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Any, NoReturn

from ja_entity_name._corporate_types import (
    CorporateTypeDictionary,
    CorporateTypeEntry,
    built_in_corporate_types,
    zengin_notations,
)
from ja_entity_name._symbol_rules import symbol_rules
from ja_entity_name._text import ascii_lower, nfkc_without_whitespace
from ja_entity_name._variant_chars import variant_chars


class UserDictionaryError(ValueError):
    """ユーザー辞書の内容に誤りがある。"""


class UserDictionary:
    """組み込みの法人格の辞書から表記を取り除き（除外リスト）、独自の表記を足した（追加辞書）辞書。

    load か parse で作り、EntityNameOptions の user_dictionary に指定する。
    読み込みに時間がかかるので、名前ごとに作らず、1 度作ったものを使い回す。

    追加辞書は data/corporate-types.json と同じ形式の JSON、除外リストは 1 行に 1 表記のテキスト。
    先に除外し、その後で足す。足す表記が組み込みの辞書にあれば、利用者のものを使う。
    表記は企業名と同じように正規化してから照合するので、㈱ や（株）のようにそのまま書いてよい。
    """

    __slots__ = ("_corporate_types",)

    def __init__(self, _corporate_types: CorporateTypeDictionary) -> None:
        self._corporate_types = _corporate_types

    @classmethod
    def load(
        cls,
        include_path: str | os.PathLike[str] | None = None,
        exclude_path: str | os.PathLike[str] | None = None,
    ) -> UserDictionary:
        """追加辞書（JSON）と除外リスト（テキスト）のファイル（UTF-8）から読み込む。

        内容に誤りがあれば UserDictionaryError を投げる。
        """
        return cls._create(
            None if include_path is None else _read_file(include_path),
            None if exclude_path is None else _read_file(exclude_path),
            "include" if include_path is None else os.fspath(include_path),
            "exclude" if exclude_path is None else os.fspath(exclude_path),
        )

    @classmethod
    def parse(cls, include_json: str | None = None, exclude_text: str | None = None) -> UserDictionary:
        """文字列から読み込む。書式は load で読むファイルと同じ。

        内容に誤りがあれば UserDictionaryError を投げる。
        """
        return cls._create(include_json, exclude_text, "include", "exclude")

    @classmethod
    def _create(
        cls, include_json: str | None, exclude_text: str | None, include_source: str, exclude_source: str
    ) -> UserDictionary:
        dictionary = built_in_corporate_types()
        if exclude_text is not None:
            dictionary = _exclude(dictionary, exclude_text, exclude_source)

        if include_json is not None:
            dictionary = dictionary.override(_IncludeReader(include_source, dictionary).read(include_json))

        return cls(dictionary)


def _read_file(path: str | os.PathLike[str]) -> str:
    try:
        return Path(path).read_bytes().decode("utf-8-sig")
    except UnicodeDecodeError as e:
        raise UserDictionaryError(f"{os.fspath(path)}: UTF-8 で保存してください。") from e


def _normalize_notation(notation: str) -> str:
    """表記を、normalize が照合に使う文字列と同じ形にする（㈱ → (株)、株式會社 → 株式会社）。"""
    text, _ = nfkc_without_whitespace(notation)
    return variant_chars().fold_for_matching(symbol_rules().unify(text))


def _exclude(dictionary: CorporateTypeDictionary, text: str, source: str) -> CorporateTypeDictionary:
    # 1 行に 1 表記。空行と、# で始まる行は読み飛ばす
    notations = []
    for number, line in enumerate(text.split("\n"), start=1):
        notation = _normalize_notation(line)
        if not notation or notation.startswith("#"):
            continue

        # 書き間違いに気づけるよう、何も除外しない行は誤りとする
        if not dictionary.is_notation(notation):
            raise UserDictionaryError(
                f"{source}: {number} 行目の '{line.strip()}' は、組み込みの法人格の辞書にない表記です。"
            )

        notations.append(notation)

    return dictionary.without(notations)


class _JsonObject(list[tuple[str, Any]]):
    """JSON のオブジェクト。C# 版と同じく、同じ名前のプロパティが 2 つあればどちらも読む。"""


class _IncludeReader:
    """追加辞書の JSON を読む。綴り間違いに気づけるよう、知らないプロパティは誤りとする。"""

    def __init__(self, source: str, dictionary: CorporateTypeDictionary) -> None:
        self._source = source
        self._dictionary = dictionary
        # 正規化した表記（ASCII の英字は小文字） → 足す表記
        self._entries: dict[str, CorporateTypeEntry] = {}

    def read(self, text: str) -> list[CorporateTypeEntry]:
        try:
            root = json.loads(text, object_pairs_hook=_JsonObject, parse_constant=_reject_constant)
        except (ValueError, RecursionError) as e:
            raise UserDictionaryError(f"{self._source}: JSON として読めません。{e}") from e

        types = None
        for key, value in self._object(root, "全体"):
            match key:
                case "types":
                    types = self._array(value, "types")
                case "version":
                    if type(value) is not int or value != 1:
                        self._fail("version は 1 にしてください。")
                case "$schema" | "description" | "semantics":
                    pass
                case _:
                    self._fail(f"知らないプロパティ '{key}' があります。")

        if types is None:
            self._fail("types がありません。")

        for index, value in enumerate(types):
            self._read_type(value, f"types[{index}]")

        return list(self._entries.values())

    def _read_type(self, value: Any, where: str) -> None:
        name = None
        aliases: list[str] = []
        zengin: list[str] = []
        suffix_only = False
        word_boundary = False
        for key, item in self._object(value, where):
            item_where = f"{where}.{key}"
            match key:
                case "name":
                    name = self._string(item, item_where)
                case "aliases":
                    aliases += self._strings(item, item_where)
                case "zengin":
                    zengin += self._strings(item, item_where)
                case "position":
                    position = self._string(item, item_where)
                    if position not in ("suffix", "any"):
                        self._fail(f"{item_where} は suffix か any にしてください。")
                    suffix_only = position == "suffix"
                case "wordBoundary":
                    if not isinstance(item, bool):
                        self._fail(f"{item_where} は true か false にしてください。")
                    word_boundary = item
                case "group":
                    pass
                case _:
                    self._fail(f"{where} に知らないプロパティ '{key}' があります。")

        if name is None:
            self._fail(f"{where} に name がありません。")

        notations = []
        # 今ある法人格に別表記を足すだけなら、正規形そのものの規則（position など）は変えない
        name_notation = self._normalize(name, f"{where}.name")
        if self._dictionary.find_name(name_notation) != name:
            notations.append(name_notation)

        notations += [self._normalize(alias, f"{where}.aliases") for alias in aliases]
        for abbreviation in zengin:
            notations += zengin_notations(self._normalize(abbreviation, f"{where}.zengin"))

        for notation in notations:
            entry = CorporateTypeEntry(notation, name, suffix_only, word_boundary)
            # ㈱ と (株) のように、正規化すると同じになる表記を並べて書いてもよい
            existing = self._entries.setdefault(ascii_lower(notation), entry)
            if existing.name != name:
                self._fail(f"表記 '{notation}' が '{existing.name}' と '{name}' の両方にあります。")

    def _normalize(self, notation: str, where: str) -> str:
        return _normalize_notation(notation) or self._fail(f"{where} に空の値があります。")

    def _object(self, value: Any, where: str) -> _JsonObject:
        return value if isinstance(value, _JsonObject) else self._fail(f"{where} はオブジェクトにしてください。")

    def _array(self, value: Any, where: str) -> list[Any]:
        if isinstance(value, list) and not isinstance(value, _JsonObject):
            return value

        self._fail(f"{where} は配列にしてください。")

    def _string(self, value: Any, where: str) -> str:
        return value if isinstance(value, str) else self._fail(f"{where} は文字列にしてください。")

    def _strings(self, value: Any, where: str) -> list[str]:
        return [self._string(item, where) for item in self._array(value, where)]

    def _fail(self, message: str) -> NoReturn:
        raise UserDictionaryError(f"{self._source}: {message}")


def _reject_constant(value: str) -> NoReturn:
    # json は既定で NaN や Infinity を受け付けるが、JSON の書式にはない
    raise ValueError(f"{value} は使えません。")
