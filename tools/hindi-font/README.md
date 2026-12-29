# Hindi UI fonts

From the client root, after editing either `hi.json` or `hi-osu.json`, run

```sh
python3 tools/hindi-font/build.py
```

The build used Python 3, uharfbuzz 0.57.0, fonttools 4.69.1, Pillow 13.0.0 and
freetype-py 2.5.1. The script downloads [Noto Sans Devanagari 2.007](https://github.com/google/fonts/tree/main/ofl/notosansdevanagari)
and its SIL Open Font License, checking both hashes. Add `--cache-dir DIR` to
save or reuse `NotoSansDevanagari.ttf` and `OFL.txt` for offline builds.
Keep the map, .bin files, PNG pages and licence in
`osu.Game/Resources/Fonts/NotoDevanagari` together. New syllables can shift codes.

## How the client draws Hindi

TextBuilder draws one UTF-16 character at a time. The script shapes each Hindi
syllable with HarfBuzz and rasterises its complete ink bounds with FreeType.
HindiText uses the longest match in the TSV map (hex code, tab, syllable).
Single characters U+0900–U+097F occupy U+E000–U+E07F for fallback. The remaining
syllables follow in Unicode order. Rebuild whenever the translations change
so new conjuncts and vowel signs stay together.

The 4,096 private-use characters U+E000–U+EFFF have no case, combining or
whitespace behaviour. TextFlowContainer keeps them together between spaces.
We checked the character records in all 42 BMFonts from osu.Framework and
osu.Game.Resources 2026.1222.0 plus Outfit and Unbounded. None use this range.
FontAwesome5 starts at U+F000. OsuIcon requires the explicit Icons family,
and LegacySpriteText uses a separate store for its U+EBD9 suffix.

Noto-Basic supplies the reference metrics. BMFont size and line height are
100, baseline 79, padding zero, spacing 4 and pages 1024 × 1024. A 70 px em
gives क a 44 px body between Outfit Regular’s x (39) and H (56). Advances
are rounded per syllable. Deep signs may extend below the line, so the bitmap
keeps the entire mark. The first Hindi glyph lookup registers Regular, SemiBold
and Bold in that order. TextBuilder tries the weight suffix before falling
back to Regular.
