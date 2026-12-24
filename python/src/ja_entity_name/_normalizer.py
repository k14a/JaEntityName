"""企業名を比較用キーに正規化する入口。"""

from ja_entity_name._branch_rules import branch_rules
from ja_entity_name._corporate_types import built_in_corporate_types
from ja_entity_name._kana_folder import kana_folder
from ja_entity_name._models import EntityName, EntityNameOptions
from ja_entity_name._symbol_rules import symbol_rules
from ja_entity_name._text import nfkc_without_whitespace
from ja_entity_name._variant_chars import variant_chars

_DEFAULT_OPTIONS = EntityNameOptions()


def normalize(name: str, options: EntityNameOptions = _DEFAULT_OPTIONS) -> EntityName:
    """企業名を正規化する。

    NFKC 正規化、空白の除去、記号の異体の統一、支店名の切り離し（切れ目が確かなときだけ）、
    法人格の取り出し（先頭か末尾を辞書の最長一致で）、
    比較キー用の異体字・カナの統一と記号の除去（key にだけ適用）を行う。
    """
    text, word_breaks = nfkc_without_whitespace(name)
    # 記号の異体（ハイフン・中黒・括弧など）を揃えてから法人格を探す（【株】 → (株) など）。文字数は変わらない
    text = symbol_rules().unify(text)
    # 旧字体の法人格（株式會社 など）も見つかるよう、照合には異体字を揃えた文字列を使う（文字数は同じ）
    match_text = variant_chars().fold_for_matching(text)

    user_dictionary = options.user_dictionary
    corporate_types = user_dictionary._corporate_types if user_dictionary else built_in_corporate_types()
    branch_name = None
    if split := branch_rules().find_split(text, word_breaks, match_text, corporate_types):
        head_length, branch_start = split
        branch_name = text[branch_start:]
        text = text[:head_length]
        match_text = match_text[:head_length]

    match = corporate_types.extract(text, word_breaks, match_text)
    key = variant_chars().fold(match.core_name, include_optional=options.unify_name_variants)
    # 長音の代わりのハイフンはカナのルールで扱うので、記号はカナの統一の後で消す
    key = kana_folder().fold(
        key,
        hiragana_to_katakana=options.hiragana_to_katakana,
        remove_prolonged_sound_marks=options.remove_prolonged_sound_marks,
    )
    if options.remove_symbols:
        key = symbol_rules().remove(key)

    return EntityName(
        original=name,
        key=key,
        core_name=match.core_name,
        corporate_type=match.corporate_type,
        position=match.position,
        branch_name=branch_name,
    )
