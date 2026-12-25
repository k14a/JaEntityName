"""利用者が用意する辞書（JSON）を読むときの、共通の検査。"""

import json
import os
from collections.abc import Collection
from pathlib import Path
from typing import Any, NoReturn


def read_file(path: str | os.PathLike[str], error: type[ValueError]) -> str:
    try:
        return Path(path).read_bytes().decode("utf-8-sig")
    except UnicodeDecodeError as e:
        raise error(f"{os.fspath(path)}: UTF-8 で保存してください。") from e


class JsonObject(list[tuple[str, Any]]):
    """JSON のオブジェクト。C# 版と同じく、同じ名前のプロパティが 2 つあればどちらも読む。"""


class DictionaryJsonReader:
    """辞書の JSON を読む。誤りは source（ファイルのパスなど）を付けて、error の例外で知らせる。"""

    def __init__(self, source: str, error: type[ValueError]) -> None:
        self._source = source
        self._error = error

    def _root_array(self, text: str, array_name: str, ignored: Collection[str] = ()) -> list[Any]:
        """全体を調べ、本体の配列（array_name のプロパティ）を返す。"""
        try:
            root = json.loads(text, object_pairs_hook=JsonObject, parse_constant=_reject_constant)
        except (ValueError, RecursionError) as e:
            raise self._error(f"{self._source}: JSON として読めません。{e}") from e

        result = None
        for key, value in self._object(root, "全体"):
            if key == array_name:
                result = self._array(value, array_name)
            elif key == "version":
                if type(value) is not int or value != 1:
                    self._fail("version は 1 にしてください。")
            elif key not in ("$schema", "description") and key not in ignored:
                self._fail(f"知らないプロパティ '{key}' があります。")

        return self._fail(f"{array_name} がありません。") if result is None else result

    def _object(self, value: Any, where: str) -> JsonObject:
        return value if isinstance(value, JsonObject) else self._fail(f"{where} はオブジェクトにしてください。")

    def _array(self, value: Any, where: str) -> list[Any]:
        if isinstance(value, list) and not isinstance(value, JsonObject):
            return value

        self._fail(f"{where} は配列にしてください。")

    def _string(self, value: Any, where: str) -> str:
        return value if isinstance(value, str) else self._fail(f"{where} は文字列にしてください。")

    def _strings(self, value: Any, where: str) -> list[str]:
        return [self._string(item, where) for item in self._array(value, where)]

    def _fail(self, message: str) -> NoReturn:
        raise self._error(f"{self._source}: {message}")


def _reject_constant(value: str) -> NoReturn:
    # json は既定で NaN や Infinity を受け付けるが、JSON の書式にはない
    raise ValueError(f"{value} は使えません。")
