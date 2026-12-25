"""リポジトリ直下の data/ と schemas/ の JSON を、パッケージの中に入れるビルドフック。

C# 版と同じファイルを使うため、python/ の下に写しを置かない。
sdist には src/ja_entity_name/ の下に入れるので、sdist から wheel を作るときは何もしなくてよい。
"""

from pathlib import Path
from typing import Any

from hatchling.builders.hooks.plugin.interface import BuildHookInterface

SHARED = ("data", "schemas")


class CustomBuildHook(BuildHookInterface):  # type: ignore[type-arg]
    def initialize(self, version: str, build_data: dict[str, Any]) -> None:
        # 編集可能インストールでは、リポジトリの data/ を直接読む（_data.py）
        if version == "editable":
            return

        package = Path(self.root, "src", "ja_entity_name")
        if (package / "data").is_dir():
            return

        target = "src/ja_entity_name" if self.target_name == "sdist" else "ja_entity_name"
        for directory in SHARED:
            files = sorted(Path(self.root).parent.joinpath(directory).glob("*.json"))
            if not files:
                raise FileNotFoundError(f"リポジトリの {directory}/ に JSON がありません。")

            for file in files:
                build_data["force_include"][str(file)] = f"{target}/{directory}/{file.name}"
