"""C# 版と共有するルールの JSON を読む。"""

import json
from importlib.resources import files
from pathlib import Path
from typing import Any


def read_text(file_name: str) -> str:
    """data/ のファイルを読む。

    配布パッケージには ja_entity_name/data/ として入っている（hatch_build.py）。
    リポジトリから直接使うとき（編集可能インストールなど）は、リポジトリ直下の data/ を読む。
    """
    resource = files("ja_entity_name").joinpath("data", file_name)
    if resource.is_file():
        return resource.read_text(encoding="utf-8")

    return Path(__file__).parents[3].joinpath("data", file_name).read_text(encoding="utf-8")


def read_json(file_name: str) -> Any:
    return json.loads(read_text(file_name))
