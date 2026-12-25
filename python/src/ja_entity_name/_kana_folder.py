"""比較キー用のカナ統一。規則の意味は data/kana-rules.json の "semantics" を参照。"""

from functools import cache

from ja_entity_name._data import read_json


class KanaFolder:
    def __init__(
        self,
        replacements: list[tuple[str, str]],
        always_remove: list[str],
        remove_after_kana: list[str],
        hiragana_to_katakana: list[tuple[str, str, int]],
    ) -> None:
        # 先頭文字 → その文字で始まる置換規則（from の長い順）
        self._replacements: dict[str, list[tuple[str, str]]] = {}
        for source, to in sorted(replacements, key=lambda r: -len(r[0])):
            self._replacements.setdefault(source[0], []).append((source, to))

        self._always_remove = frozenset(always_remove)
        self._remove_after_kana = frozenset(remove_after_kana)
        self._hiragana_to_katakana = {
            c: c + offset for first, last, offset in hiragana_to_katakana for c in range(ord(first), ord(last) + 1)
        }

    def fold(self, text: str, *, hiragana_to_katakana: bool, remove_prolonged_sound_marks: bool) -> str:
        """カナを比較キー用に統一する。"""
        folded = self._fold(text, remove_prolonged_sound_marks)
        return folded.translate(self._hiragana_to_katakana) if hiragana_to_katakana else folded

    def _fold(self, text: str, remove_marks: bool) -> str:
        result = []
        # 直前の入力文字（置換前）がかなか、remove_after_kana で削除された文字か
        previous_allows_removal = False
        i = 0
        while i < len(text):
            c = text[i]
            for source, to in self._replacements.get(c, ()):
                if text.startswith(source, i):
                    result.append(to)
                    i += len(source)
                    previous_allows_removal = is_kana(source[-1])
                    break
            else:
                i += 1
                if remove_marks and c in self._always_remove:
                    previous_allows_removal = is_kana(c)
                elif remove_marks and previous_allows_removal and c in self._remove_after_kana:
                    pass  # 削除。連続する記号も続けて削除できるよう True のまま
                else:
                    result.append(c)
                    previous_allows_removal = is_kana(c)

        return "".join(result)


def is_kana(c: str) -> bool:
    """ひらがな U+3041-309F、カタカナ U+30A1-30FA と U+30FC-30FF、片仮名拡張 U+31F0-31FF。中黒 U+30FB は除く。"""
    return (
        "\u3041" <= c <= "\u309f" or "\u30a1" <= c <= "\u30fa" or "\u30fc" <= c <= "\u30ff" or "\u31f0" <= c <= "\u31ff"
    )


@cache
def kana_folder() -> KanaFolder:
    rules = read_json("kana-rules.json")
    marks = rules["prolongedSoundMarks"]
    return KanaFolder(
        [(r["from"], r["to"]) for r in rules["replacements"]],
        marks["always"],
        marks["afterKana"],
        [(r["first"], r["last"], r["offset"]) for r in rules["hiraganaToKatakana"]["ranges"]],
    )
