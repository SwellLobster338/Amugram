from pathlib import Path
import codecs
import json
import re
import sys

try:
    from fontTools.ttLib import TTFont
except ImportError as error:
    raise SystemExit("Install fontTools into the current Python environment first.") from error

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Amugram" / "Assets" / "Emoji"
THEME = ROOT / "Amugram" / "Common" / "Theme.cs"
PICKER = ROOT / "Amugram" / "Common" / "Emoticon.cs"
PICKER_ADDITIONS = ROOT / "Tools" / "EmojiPickerAdditions-15-to-17.json"
SAMPLE_SCALARS = {
    "game controller": 0x1F3AE,
    "people holding hands": 0x1F465,
    "megaphone": 0x1F4E2,
    "woman": 0x1F469,
    "man": 0x1F468,
    "girl": 0x1F467,
    "zero-width joiner": 0x200D,
    "skin tone modifier": 0x1F3FD,
}
NEWER_SCALARS = {
    "face with bags under eyes": 0x1FAE9,
    "distorted face": 0x1FAEA,
}
SAMPLE_SEQUENCES = {
    "woman technologist": tuple(map(ord, "👩‍💻")),
    "person with medium skin tone": tuple(map(ord, "🧑🏽")),
}
OPTIONAL_SEQUENCES = {
    "family man-woman-girl": tuple(map(ord, "👨‍👩‍👧")),
}


def fail(message):
    print("FAIL " + message)
    raise SystemExit(1)


def read_font(font_id, expected_family):
    path = ASSETS / f"{font_id}.ttf"
    if not path.is_file():
        fail(f"missing bundled font {path}")
    font = TTFont(path, lazy=False)
    tables = set(font.keys())
    if not {"COLR", "CPAL", "GSUB", "cmap", "name"}.issubset(tables):
        fail(f"{font_id} is missing required COLR/CPAL/GSUB/cmap/name tables")
    families = {record.toUnicode() for record in font["name"].names if record.nameID == 1}
    if expected_family not in families:
        fail(f"{font_id} family name mismatch, found {sorted(families)}")

    cmap = set()
    glyph_to_codepoint = {}
    for table in font["cmap"].tables:
        if table.isUnicode():
            cmap.update(table.cmap)
            for codepoint, glyph in table.cmap.items():
                glyph_to_codepoint.setdefault(glyph, codepoint)

    for label, codepoint in SAMPLE_SCALARS.items():
        if codepoint not in cmap:
            fail(f"{font_id} lacks {label} U+{codepoint:04X}")
    if font_id == "noto":
        for label, codepoint in NEWER_SCALARS.items():
            if codepoint not in cmap:
                fail(f"{font_id} lacks {label} U+{codepoint:04X}")

    # Emoji-only fonts are assigned to mixed prose. Keep ordinary letters out
    # of their cmap so XAML can use the normal UI font for surrounding text.
    for char in "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz":
        if ord(char) in cmap:
            fail(f"{font_id} unexpectedly maps ordinary text character {char!r}")

    gsub_sequences = set()
    gsub = font["GSUB"].table
    if gsub.LookupList:
        for lookup in gsub.LookupList.Lookup:
            for subtable in lookup.SubTable:
                if lookup.LookupType == 4 and getattr(subtable, "ligatures", None):
                    for first, ligatures in subtable.ligatures.items():
                        for ligature in ligatures:
                            glyphs = (first, *ligature.Component)
                            cps = tuple(glyph_to_codepoint.get(glyph) for glyph in glyphs)
                            if all(cp is not None for cp in cps):
                                gsub_sequences.add(cps)
    normalized_gsub = {tuple(cp for cp in sequence if cp != 0xFE0F) for sequence in gsub_sequences}
    for label, sequence in SAMPLE_SEQUENCES.items():
        normalized = tuple(cp for cp in sequence if cp != 0xFE0F)
        if normalized not in normalized_gsub:
            fail(f"{font_id} lacks GSUB ligature for {label}")

    print(f"PASS {font_id}: {len(cmap)} mapped Unicode scalars, color COLR/CPAL, mixed-text fallback cmap, sample GSUB sequences")
    for label, sequence in OPTIONAL_SEQUENCES.items():
        normalized = tuple(cp for cp in sequence if cp != 0xFE0F)
        state = "supported" if normalized in normalized_gsub else "not covered by this font build"
        print(f"INFO {font_id}: {label} {state}")
    font.close()
    return cmap, normalized_gsub


noto_cmap, noto_gsub = read_font("noto", "Amugram Noto Emoji")
read_font("fluent", "Amugram Fluent Emoji")

theme_text = THEME.read_text(encoding="utf-8-sig")
for font_id, family in (("noto", "Amugram Noto Emoji"), ("fluent", "Amugram Fluent Emoji")):
    required = f'ms-appx:///Assets/Emoji/{font_id}.ttf#{family}'
    if required not in theme_text:
        fail(f"Theme.cs does not reference {font_id} using its internal family name")
print("PASS Theme.cs bundled font URIs")

picker_text = PICKER.read_text(encoding="utf-8-sig")
picker_values = {
    codecs.decode(value, "unicode_escape")
    for value in re.findall(r'"((?:\\.|[^"\\])*)"', picker_text)
}
skin_section = picker_text.split("public static readonly string[] _skinEmojis", 1)[1].split("private static readonly string[] _rawEmojis", 1)[0]
skin_values = {
    codecs.decode(value, "unicode_escape")
    for value in re.findall(r'"((?:\\.|[^"\\])*)"', skin_section)
}
manifest = json.loads(PICKER_ADDITIONS.read_text(encoding="utf-8"))
for entry in manifest["items"]:
    codepoints = tuple(int(value, 16) for value in entry["codepoints"])
    emoji = "".join(chr(value) for value in codepoints)
    if emoji not in picker_values:
        fail(f"picker is missing Unicode {entry['unicode_version']} addition {entry['codepoints']}")
    if len(codepoints) == 1:
        supported = codepoints[0] in noto_cmap
    else:
        normalized = tuple(value for value in codepoints if value != 0xFE0F)
        supported = normalized in noto_gsub
    if not supported:
        fail(f"picker addition {entry['codepoints']} is not supported by bundled Noto cmap/GSUB")
for entry in manifest.get("skin_bases", []):
    codepoints = tuple(int(value, 16) for value in entry["codepoints"])
    emoji = "".join(chr(value) for value in codepoints)
    if emoji not in skin_values:
        fail(f"skin-tone base {entry['codepoints']} is missing from Emoji._skinEmojis")
    if not set(value for value in codepoints if value != 0xFE0F).issubset(noto_cmap):
        fail(f"skin-tone base {entry['codepoints']} has scalars missing from bundled Noto cmap")
    variant = tuple(int(value, 16) for value in entry["example_variant"])
    if tuple(value for value in variant if value != 0xFE0F) not in noto_gsub:
        fail(f"skin-tone example {entry['example_variant']} is not supported by bundled Noto GSUB")
print(f"PASS picker contains {len(manifest['items'])} verified Unicode 15–17 Noto additions and {len(manifest.get('skin_bases', []))} registered skin-tone bases")
fluent_fallback = 'ms-appx:///Assets/Emoji/fluent.ttf#Amugram Fluent Emoji, Segoe UI'
if fluent_fallback not in theme_text:
    fail("Fluent must fall back to the UI text font")
print("PASS Fluent fallback chain")
