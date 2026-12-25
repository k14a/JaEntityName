"""利用者が用意する別名辞書。言語共通の決まりは data/README.md の「別名辞書」を参照。"""

from __future__ import annotations

import os
from dataclasses import dataclass
from typing import Any

from ja_entity_name._dictionary_json import DictionaryJsonReader, read_file
from ja_entity_name._models import EntityNameOptions
from ja_entity_name._normalizer import normalize

_DEFAULT_OPTIONS = EntityNameOptions()


class AliasDictionaryError(ValueError):
    """別名辞書の内容に誤りがある。"""


@dataclass(frozen=True, slots=True)
class AliasEntity:
    """別名辞書に書かれた会社。"""

    id: str | None
    """利用者が付けた ID（法人番号など）。なければ None。"""

    name: str
    """代表の名前。辞書に書かれたまま。"""


class AliasDictionary:
    """略称や旧社名など、正規化では揃わない名前から会社を探す（例：NTT → 日本電信電話株式会社）。

    load か parse で作る。読み込みに時間がかかるので、名前ごとに作らず、1 度作ったものを使い回す。
    ライブラリにデータは入っていない。

    normalize の key には影響しない。社名変更などで辞書を直しても、保存済みの key はそのまま使える。
    """

    __slots__ = ("_notations", "_options")

    def __init__(
        self, _notations: dict[str, list[tuple[AliasEntity, str | None]]], _options: EntityNameOptions
    ) -> None:
        # 比較用キー → その名前を持つ会社と、書かれた法人格（辞書に書かれた順）
        self._notations = _notations
        self._options = _options

    @classmethod
    def load(cls, path: str | os.PathLike[str], options: EntityNameOptions = _DEFAULT_OPTIONS) -> AliasDictionary:
        """ファイル（UTF-8 の JSON）から読み込む。

        options は、辞書の名前と、探す名前の両方の正規化に使う。
        内容に誤りがあれば AliasDictionaryError を投げる。
        """
        text = read_file(path, AliasDictionaryError)
        return cls(_AliasReader(os.fspath(path), options).read(text), options)

    @classmethod
    def parse(cls, text: str, options: EntityNameOptions = _DEFAULT_OPTIONS) -> AliasDictionary:
        """文字列から読み込む。書式は load で読むファイルと同じ。

        内容に誤りがあれば AliasDictionaryError を投げる。
        """
        return cls(_AliasReader("aliases", options).read(text), options)

    def find(self, name: str) -> tuple[AliasEntity, ...]:
        """代表の名前か別名が一致する会社を、辞書に書かれた順にすべて返す。なければ空。

        key が同じで、corporate_type が食い違わないものを一致とする。
        法人格がどちらかにしかなければ、食い違いとはみなさない。
        """
        target = normalize(name, self._options)
        # 同じ会社の名前が 2 つ以上一致しても、1 回だけ返す
        return tuple(
            dict.fromkeys(
                entity
                for entity, corporate_type in self._notations.get(target.key, ())
                if corporate_type is None or target.corporate_type is None or corporate_type == target.corporate_type
            )
        )


class _AliasReader(DictionaryJsonReader):
    def __init__(self, source: str, options: EntityNameOptions) -> None:
        super().__init__(source, AliasDictionaryError)
        self._options = options
        self._notations: dict[str, list[tuple[AliasEntity, str | None]]] = {}

    def read(self, text: str) -> dict[str, list[tuple[AliasEntity, str | None]]]:
        entities = set()
        ids = set()
        for index, value in enumerate(self._root_array(text, "entities")):
            where = f"entities[{index}]"
            entity, aliases = self._read_entity(value, where)

            # 同じ会社を 2 か所に書くと、片方だけを直す間違いが起きやすい
            if entity.id is not None:
                if entity.id in ids:
                    self._fail(f"{where}.id の '{entity.id}' は、前にもあります。1 つにまとめてください。")
                ids.add(entity.id)

            if entity in entities:
                self._fail(
                    f"{where}.name の '{entity.name}' は、前にもあります。1 つにまとめるか、id で区別してください。"
                )
            entities.add(entity)

            self._add(entity, entity.name, f"{where}.name")
            for alias in aliases:
                self._add(entity, alias, f"{where}.aliases")

        return self._notations

    def _read_entity(self, value: Any, where: str) -> tuple[AliasEntity, list[str]]:
        entity_id = None
        name = None
        aliases: list[str] = []
        for key, item in self._object(value, where):
            item_where = f"{where}.{key}"
            match key:
                case "id":
                    entity_id = self._string(item, item_where)
                    if not entity_id:
                        self._fail(f"{item_where} が空です。使わないなら id を書かないでください。")
                case "name":
                    name = self._string(item, item_where)
                case "aliases":
                    aliases += self._strings(item, item_where)
                case _:
                    self._fail(f"{where} に知らないプロパティ '{key}' があります。")

        if name is None:
            self._fail(f"{where} に name がありません。")

        return AliasEntity(entity_id, name), aliases

    def _add(self, entity: AliasEntity, name: str, where: str) -> None:
        normalized = normalize(name, self._options)
        if not normalized.key:
            self._fail(f"{where} の '{name}' は、比較用キーが空になるので使えません。")

        self._notations.setdefault(normalized.key, []).append((entity, normalized.corporate_type))
