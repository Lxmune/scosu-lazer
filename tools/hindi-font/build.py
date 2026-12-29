#!/usr/bin/env python3
"""Pack pre-shaped Hindi syllables into osu-framework BMFont stores."""

import argparse
import hashlib
import io
import json
import re
import struct
import urllib.request
from dataclasses import dataclass
from pathlib import Path

import freetype
import uharfbuzz as hb
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from PIL import Image, ImageChops

RESOURCES = Path(__file__).resolve().parents[2] / "osu.Game/Resources"
OUT = RESOURCES / "Fonts/NotoDevanagari"
SOURCE = "https://raw.githubusercontent.com/google/fonts/main/ofl/notosansdevanagari/"
WEIGHTS = {"Regular": 400, "SemiBold": 600, "Bold": 700}
LINE_HEIGHT, BASELINE, EM = 100, 79, 70
PAGE_SIZE, SPACING = 1024, 4

# A virama joins the next consonant, unless a non-joiner terminates the syllable.
CONSONANT = r"[\u0915-\u0939\u0958-\u095F\u0978-\u097F]\u093C?"
VOWEL = r"[\u0904-\u0914\u0960-\u0961\u0972-\u0977]\u093C?"
VOWEL_SIGNS = r"[\u093A-\u093B\u093E-\u094C\u094E-\u094F\u0955-\u0957\u0962-\u0963]*"
MARKS = r"[\u0900-\u0903\u0951-\u0954]*"
SYLLABLE_RE = re.compile(
    rf"(?:{CONSONANT}\u094D\u200D?)*{CONSONANT}(?:\u094D[\u200C\u200D]?|{VOWEL_SIGNS}){MARKS}"
    rf"|{VOWEL}{VOWEL_SIGNS}{MARKS}|[\u0900-\u097F]"
)


def source_file(cache, name, url, sha256):
    path = cache / name if cache else None
    if path and path.exists():
        data = path.read_bytes()
    else:
        with urllib.request.urlopen(SOURCE + url, timeout=60) as response:
            data = response.read()
    if hashlib.sha256(data).hexdigest() != sha256:
        raise ValueError(f"{name} changed. Check the source font and licence before updating.")
    if path and not path.exists():
        path.write_bytes(data)
    return data


def collect_syllables():
    # Keep the language picker and regression examples independent of translation edits.
    texts = ["क्ष त्र हिन्दी रैंक कॉम्बो स्क्रीन प्रोफ़ाइल वर्ष टूर्नामेंट क़ ख़ ग़ ज़ ड़ ढ़ फ़ य़"]
    for name in ("hi.json", "hi-osu.json"):
        texts.extend(json.loads((RESOURCES / "Localisation" / name).read_bytes()).values())
    texts.append((RESOURCES.parent / "Localisation/HindiDates.cs").read_text(encoding="utf-8"))

    singles = [chr(i) for i in range(0x0900, 0x0980)]
    clusters = {s for text in texts for s in SYLLABLE_RE.findall(text) if len(s) > 1}
    codes = {s: code for code, s in enumerate(singles + sorted(clusters), 0xE000)}
    if len(codes) > 4096:
        raise ValueError("Exceeded the reserved U+E000..U+EFFF range")

    # Verify that the client's longest match produces exactly these boundaries.
    longest = max(map(len, codes))
    for text in texts:
        for match in SYLLABLE_RE.finditer(text):
            start = match.start()
            for length in range(longest, 0, -1):
                candidate = text[start:start + length]
                if candidate in codes:
                    if candidate != match[0]:
                        raise ValueError(f"Ambiguous syllable {candidate!r} in {text!r}")
                    break
    return codes


@dataclass
class Glyph:
    code: int
    left: int
    top: int
    advance: int
    mask: Image.Image


def render_syllable(face, font, code, syllable):
    buffer = hb.Buffer()
    buffer.add_str(syllable)
    buffer.direction, buffer.script, buffer.language = "ltr", "Deva", "hi"
    hb.shape(font, buffer)

    # HarfBuzz and FreeType share 26.6 pixel units. Keep fractional offsets
    # until all parts of a syllable have been placed.
    identity = freetype.Matrix(65536, 0, 0, 65536)
    pen = 0
    pieces = []
    for info, pos in zip(buffer.glyph_infos, buffer.glyph_positions):
        if not info.codepoint:
            raise ValueError(f"Missing glyph in {syllable!r}")
        x, fx = divmod(pen + pos.x_offset, 64)
        y, fy = divmod(pos.y_offset, 64)
        pen += pos.x_advance
        face.set_transform(identity, freetype.Vector(fx, fy))
        face.load_glyph(info.codepoint, freetype.FT_LOAD_RENDER | freetype.FT_LOAD_NO_HINTING)
        slot = face.glyph
        bmp = slot.bitmap
        if bmp.width and bmp.rows:
            mask = Image.frombytes("L", (bmp.width, bmp.rows), bytes(bmp.buffer), "raw", "L", bmp.pitch)
            pieces.append((x + slot.bitmap_left, -y - slot.bitmap_top, mask))

    # Use ink bounds, including any marks outside the advance or nominal line.
    left = min(x for x, y, mask in pieces)
    top = min(y for x, y, mask in pieces)
    right = max(x + mask.width for x, y, mask in pieces)
    bottom = max(y + mask.height for x, y, mask in pieces)
    result = Image.new("L", (right - left, bottom - top))
    for x, y, mask in pieces:
        box = (x - left, y - top, x - left + mask.width, y - top + mask.height)
        result.paste(ImageChops.lighter(result.crop(box), mask), box)
    return Glyph(code, left, BASELINE + top, round(pen / 64), result)


def render_weight(source, weight, codes):
    tt = TTFont(io.BytesIO(source), recalcTimestamp=False)
    instance = instantiateVariableFont(tt, {"wght": weight, "wdth": 100}, inplace=True)
    data = io.BytesIO()
    instance.save(data)
    data.seek(0)
    face = freetype.Face(data)
    face.set_pixel_sizes(0, EM)
    font = hb.Font(hb.Face(hb.Blob(data.getvalue())))
    font.scale = (EM * 64, EM * 64)
    return [render_syllable(face, font, code, text) for text, code in codes.items()]


def block(kind, data):
    return struct.pack("<BI", kind, len(data)) + data


def write_font(stem, glyphs):
    pages = []
    chars = {}
    margin = SPACING // 2
    x = y = margin
    row_height = 0
    for glyph in sorted(glyphs, key=lambda g: (-g.mask.height, -g.mask.width, g.code)):
        w, h = glyph.mask.size
        if max(w, h) + SPACING > PAGE_SIZE:
            raise ValueError(f"Glyph U+{glyph.code:04X} exceeds page size")
        if x + w > PAGE_SIZE - margin:
            x = margin
            y += row_height + SPACING
            row_height = 0
        if not pages or y + h > PAGE_SIZE - margin:
            pages.append(Image.new("L", (PAGE_SIZE, PAGE_SIZE)))
            x = y = margin
            row_height = 0

        pages[-1].paste(glyph.mask, (x, y))
        chars[glyph.code] = struct.pack("<IHHHHhhhBB", glyph.code, x, y, w, h, glyph.left,
                                        glyph.top, glyph.advance, len(pages) - 1, 15)
        x += w + SPACING
        row_height = max(row_height, h)

    names = []
    digits = len(str(len(pages) - 1))
    for index, alpha in enumerate(pages):
        name = f"{stem}_{index:0{digits}d}.png"
        names.append(name)
        page = Image.new("RGBA", alpha.size, "white")
        page.putalpha(alpha)
        page.save(OUT / name, optimize=True)

    # AngelCode BMFont v3. White RGB, coverage in alpha, zero padding.
    info = struct.pack("<hBBH8B", LINE_HEIGHT, 0xC0, 0, 100, 4, 0, 0, 0, 0, SPACING, SPACING, 0)
    common = struct.pack("<5H5B", LINE_HEIGHT, BASELINE, PAGE_SIZE, PAGE_SIZE, len(pages), 0, 0, 4, 4, 4)
    binary = (b"BMF\x03" + block(1, info + b"Noto Sans Devanagari\0") + block(2, common)
              + block(3, b"".join(name.encode() + b"\0" for name in names))
              + block(4, b"".join(chars[c] for c in sorted(chars))))
    (OUT / f"{stem}.bin").write_bytes(binary)
    for old in OUT.glob(f"{stem}_*.png"):
        if old.name not in names:
            old.unlink()
    print(f"{stem}: {len(chars)} glyphs on {len(pages)} pages")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache-dir", type=Path, help="Reuse NotoSansDevanagari.ttf and OFL.txt here")
    cache = parser.parse_args().cache_dir
    if cache:
        cache.mkdir(parents=True, exist_ok=True)
    source = source_file(cache, "NotoSansDevanagari.ttf", "NotoSansDevanagari%5Bwdth%2Cwght%5D.ttf",
                         "14ec4af41f27482216d1c2229f417ff9b1425e1babb014e57d1d40d03229853e")
    licence = source_file(cache, "OFL.txt", "OFL.txt",
                          "a216f6f8d85c7228093e0ee5e258d9d377e6671f68acb4db1930b29583d0f331")
    codes = collect_syllables()
    OUT.mkdir(parents=True, exist_ok=True)
    for name, weight in WEIGHTS.items():
        write_font(f"NotoDevanagari-{name}", render_weight(source, weight, codes))
    (OUT / "OFL.txt").write_bytes(licence)
    mapping = "".join(f"{code:04X}\t{text}\n" for text, code in codes.items())
    (OUT / "NotoDevanagari-Map.tsv").write_text(mapping, encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
