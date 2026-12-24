"""日本の企業名・法人名を、照合や名寄せのための比較用キーに正規化するライブラリ。"""

from ja_entity_name._models import CorporateTypePosition, EntityName, EntityNameOptions
from ja_entity_name._normalizer import normalize
from ja_entity_name._user_dictionary import UserDictionary, UserDictionaryError

__all__ = [
    "CorporateTypePosition",
    "EntityName",
    "EntityNameOptions",
    "UserDictionary",
    "UserDictionaryError",
    "normalize",
]
