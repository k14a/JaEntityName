"""公開する型。"""

from __future__ import annotations

from dataclasses import dataclass
from enum import StrEnum
from typing import TYPE_CHECKING

if TYPE_CHECKING:
    from ja_entity_name._user_dictionary import UserDictionary


class CorporateTypePosition(StrEnum):
    """法人格が企業名のどこに付いていたか。"""

    NONE = "none"
    """法人格なし。"""

    PREFIX = "prefix"
    """前株など、本体の前に付いていた（例：株式会社山田商店）。"""

    SUFFIX = "suffix"
    """後株など、本体の後ろに付いていた（例：山田商店株式会社）。"""


@dataclass(frozen=True, slots=True)
class EntityName:
    """企業名を正規化した結果。"""

    original: str
    """入力された文字列そのまま。"""

    key: str
    """照合・名寄せに使う比較用キー。"""

    core_name: str
    """法人格・支店名などを除いた本体の名前（カナ統一前の表示向けの形）。"""

    corporate_type: str | None
    """正規形の法人格（例：株式会社）。なければ None。"""

    position: CorporateTypePosition
    """法人格の位置。支店名を切り離した場合は、残りの部分での位置（山田(株)東京支店 は末尾）。"""

    branch_name: str | None
    """切り離した支店・営業所などの名前。なければ None。"""


@dataclass(frozen=True, slots=True, kw_only=True)
class EntityNameOptions:
    """正規化のオプション。user_dictionary のほかは key にだけ適用し、core_name は変えない。"""

    hiragana_to_katakana: bool = False
    """比較キーでひらがなをカタカナに揃えるか（例：みずほ と ミズホ を同じキーにする）。"""

    remove_prolonged_sound_marks: bool = True
    """比較キーから長音記号（ー）と、かなの後の長音の代わりの記号（- や 〜 など）を除くか。

    表記揺れを吸収できる一方、マサール と マサル のような別法人が同じキーになりやすい。
    """

    remove_symbols: bool = True
    """比較キーから記号（& ' , ‐ . ・ ( ) など）を除くか（例：A・B と A&B と AB を同じキーにする）。

    記号の異体（ハイフン・中黒・括弧など）を揃える処理は、このオプションにかかわらず行う。
    """

    unify_name_variants: bool = False
    """比較キーで、人名・社名では使い分けられることのある異体字も揃えるか（例：中嶋 と 中島）。

    旧字体（會→会）や字形の違い（髙→高、﨑→崎）は、このオプションにかかわらず常に揃える。
    """

    user_dictionary: UserDictionary | None = None
    """利用者が用意した法人格の辞書。None なら組み込みの辞書だけを使う。

    ほかのオプションと違い、corporate_type・position・core_name・branch_name にも効く。
    突き合わせる名前には、どちらも同じ辞書を使う。
    """
