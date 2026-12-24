"""文字列の下ごしらえ。

文字の種類の判定に str.isspace・str.lower・正規表現の \\s などを使うと、Unicode の版や言語によって範囲が変わる。
C# 版と結果を揃えるため、対象の文字はどれも明示する。
"""

import re
import string
import unicodedata

# NFKC の後は、全角スペース（U+3000）も U+0020 になる
_WHITESPACE = re.compile("[ \t\n\r\f\v\u00a0\u3000]+")
_ASCII_LOWER = str.maketrans(string.ascii_uppercase, string.ascii_lowercase)
_ASCII_LETTERS_AND_DIGITS = frozenset(string.ascii_letters + string.digits)


def nfkc_without_whitespace(text: str) -> tuple[str, frozenset[int]]:
    """NFKC 正規化をして空白を除き、NFC をかける。空白を除いた位置（NFC の後の位置）も返す。

    単独の濁点・半濁点（゛゜）は NFKC で「空白＋結合濁点」になり、空白を除くと直前のかなと並ぶ。
    NFC をかけ直して ハ゛ス → バス のように結合する（結合できないものは残る）。
    """
    parts = [part for part in _WHITESPACE.split(unicodedata.normalize("NFKC", text)) if part]
    joined = "".join(parts)
    result = unicodedata.normalize("NFC", joined)

    breaks = []
    position = 0
    for part in parts[:-1]:
        position += len(part)
        breaks.append(position)

    if result == joined:
        return result, frozenset(breaks)

    # NFC で文字数が変わった。空白の手前までを NFC にした長さを位置とする。
    # 結合が空白をまたぐ（空白の直後が結合文字）位置は、語の切れ目として使わない
    word_breaks = set()
    for b in breaks:
        prefix = unicodedata.normalize("NFC", joined[:b])
        if len(prefix) < len(result) and result.startswith(prefix):
            word_breaks.add(len(prefix))

    return result, frozenset(word_breaks)


def ascii_lower(text: str) -> str:
    """ASCII の英字だけを小文字にする。"""
    return text.translate(_ASCII_LOWER)


def is_inside_ascii_word(text: str, index: int) -> bool:
    """text[index - 1] と text[index] が、どちらも ASCII の英数字か。"""
    return text[index - 1] in _ASCII_LETTERS_AND_DIGITS and text[index] in _ASCII_LETTERS_AND_DIGITS
