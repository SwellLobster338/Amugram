from pathlib import Path
import re
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[1]
APP = ROOT / "Amugram"
HELPER = APP / "Common" / "EmojiFontFallback.cs"
XAML = APP / "Controls" / "Drawers" / "EmojiDrawer.xaml"
EMOTICON = APP / "Common" / "Emoticon.cs"
CHAT_CELL_XAML = APP / "Controls" / "Cells" / "ChatCell.xaml"
CHAT_CELL_CODE = APP / "Controls" / "Cells" / "ChatCell.xaml.cs"
ASSETS = APP / "Assets" / "Emoji"


def font_data(name):
    font = TTFont(ASSETS / f"{name}.ttf")
    cmap = set()
    reverse = {}
    for table in font["cmap"].tables:
        if table.isUnicode():
            for codepoint, glyph in table.cmap.items():
                cmap.add(codepoint)
                reverse.setdefault(glyph, codepoint)

    ligatures = set()
    for lookup in font["GSUB"].table.LookupList.Lookup:
        if lookup.LookupType != 4:
            continue
        for subtable in lookup.SubTable:
            for first, entries in getattr(subtable, "ligatures", {}).items():
                for entry in entries:
                    sequence = tuple(reverse.get(glyph) for glyph in (first, *entry.Component))
                    if all(codepoint is not None for codepoint in sequence):
                        ligatures.add(sequence)
    font.close()
    return cmap, ligatures


def unicode_literals():
    source = EMOTICON.read_text(encoding="utf-8-sig")
    values = set()
    for block in re.findall(r"Items\s*=\s*new\s*\[\]\s*\{(.*?)\}", source, re.S):
        for literal in re.findall(r'"((?:\\.|[^"\\])*)"', block):
            values.add(bytes(literal, "utf-8").decode("unicode_escape"))
    return values


def sequence_key(value):
    return "-".join(f"{ord(char):X}" for char in value)


helper = HELPER.read_text(encoding="utf-8")
xaml = XAML.read_text(encoding="utf-8")
fluent, fluent_ligatures = font_data("fluent")
noto, noto_ligatures = font_data("noto")

actual_ranges = set()
for first, last in re.findall(r"new CodepointRange\(0x([0-9A-F]+), 0x([0-9A-F]+)\)", helper):
    actual_ranges.update(range(int(first, 16), int(last, 16) + 1))
expected_ranges = noto - fluent
if actual_ranges != expected_ranges:
    raise SystemExit(f"FAIL cmap fallback differs from font assets: actual={len(actual_ranges)} expected={len(expected_ranges)}")
range_bounds = [(int(first, 16), int(last, 16)) for first, last in re.findall(r"new CodepointRange\(0x([0-9A-F]+), 0x([0-9A-F]+)\)", helper)]
if range_bounds != sorted(range_bounds) or any(range_bounds[i][0] <= range_bounds[i - 1][1] for i in range(1, len(range_bounds))):
    raise SystemExit("FAIL fallback ranges must be sorted and disjoint for binary search")
if "NotoSequencesByFirstCodepoint.TryGetValue" not in helper or "while (low <= high)" not in helper or "first < 0x80" not in helper:
    raise SystemExit("FAIL fallback lookup must use prefix indexing, binary-search ranges, and ASCII fast path")

actual_sequences = set(re.search(r'@"(.*?)"\.Split', helper, re.S).group(1).split(";\n            "))
expected_sequences = set()
for value in unicode_literals():
    codepoints = tuple(map(ord, value))
    if 0x200D not in codepoints:
        continue
    base = tuple(cp for cp in codepoints if cp not in (0xFE0E, 0xFE0F))
    if not all(cp in noto or cp in (0x200D, 0x20E3) for cp in base):
        continue
    without_vs = tuple(cp for cp in base if cp != 0xFE0F)
    fluent_has_scalars = all(cp in fluent or cp in (0x200D, 0x20E3) for cp in base)
    if not fluent_has_scalars or (without_vs not in fluent_ligatures and base not in fluent_ligatures):
        if without_vs not in noto_ligatures and base not in noto_ligatures:
            raise SystemExit(f"FAIL Noto cannot shape fallback sequence {value!r}")
        expected_sequences.add(sequence_key(value))
if actual_sequences != expected_sequences:
    raise SystemExit(f"FAIL GSUB fallback differs from font assets: actual={len(actual_sequences)} expected={len(expected_sequences)}")

if xaml.count('Converter={StaticResource EmojiFontFamilyConverter}') != 3:
    raise SystemExit("FAIL emoji picker templates must use per-item font selection")
if 'EmojiFontFamilyConverter' not in xaml or 'Amugram Fluent Emoji' not in helper or 'Amugram Noto Emoji' not in helper:
    raise SystemExit("FAIL per-item Noto fallback wiring is incomplete")
if 'codepoint == 0x23 || codepoint == 0x2A || (codepoint >= 0x30 && codepoint <= 0x39)' not in helper or '.Select(sequence => sequence.Trim())' not in helper:
    raise SystemExit("FAIL plain-number guard is missing")
print(f"PASS picker fallback tables match bundled fonts ({len(actual_ranges)} cmap scalars, {len(actual_sequences)} sequences)")


ranges = []
for first, last in re.findall(r"new CodepointRange\(0x([0-9A-F]+), 0x([0-9A-F]+)\)", helper):
    ranges.append((int(first, 16), int(last, 16)))


def should_use_noto(value):
    key = "-".join(f"{ord(char):X}" for char in value)
    if key in actual_sequences:
        return True
    has_emoji = False
    has_noto_only = False
    for char in value:
        cp = ord(char)
        if cp == 0x20E3:
            has_emoji = True
            has_noto_only = True
            continue
        if cp in (0x200D, 0xFE0E, 0xFE0F):
            continue
        if cp in (0x23, 0x2A) or 0x30 <= cp <= 0x39:
            continue
        has_emoji = True
        if any(first <= cp <= last for first, last in ranges):
            has_noto_only = True
    return has_emoji and has_noto_only


for value, expected in (("🎮", False), ("👥", False), ("👨‍👩‍👧", True), ("1", False), ("1️⃣", True)):
    if should_use_noto(value) != expected:
        raise SystemExit(f"FAIL fallback decision for {value!r}")


def split_fallback(value):
    sequences = ["".join(chr(int(part, 16)) for part in key.split("-")) for key in actual_sequences]
    sequences.sort(key=len, reverse=True)
    segments = []
    index = 0
    while index < len(value):
        match = next((sequence for sequence in sequences if value.startswith(sequence, index)), None)
        if match is None and value[index] in "#*0123456789":
            keycap_end = index + 1
            if keycap_end < len(value) and value[keycap_end] == "\uFE0F":
                keycap_end += 1
            if keycap_end < len(value) and value[keycap_end] == "\u20E3":
                match = value[index:keycap_end + 1]
        if match:
            segments.append((index, index + len(match), True))
            index += len(match)
            continue
        cp = ord(value[index])
        candidate = cp in actual_ranges and cp not in (0x23, 0x2A) and not 0x30 <= cp <= 0x39
        candidate = candidate and (cp >= 0x1F000 or (index + 1 < len(value) and value[index + 1] == "\uFE0F"))
        if candidate:
            end = index + 1
            while end < len(value) and (value[end] == "\uFE0F" or 0x1F3FB <= ord(value[end]) <= 0x1F3FF):
                end += 1
            segments.append((index, end, True))
            index = end
        else:
            start = index
            index += 1
            while index < len(value):
                next_cp = ord(value[index])
                if next_cp in actual_ranges and next_cp >= 0x1F000:
                    break
                if value[index] in "#*0123456789":
                    keycap_end = index + 1
                    if keycap_end < len(value) and value[keycap_end] == "\uFE0F":
                        keycap_end += 1
                    if keycap_end < len(value) and value[keycap_end] == "\u20E3":
                        break
                if any(value.startswith(sequence, index) for sequence in sequences):
                    break
                index += 1
            segments.append((start, index, False))
    return segments


mixed = "Join 65M+ 🫩 and 1️⃣"
segments = split_fallback(mixed)
if "".join(mixed[start:end] for start, end, _ in segments) != mixed:
    raise SystemExit("FAIL mixed fallback changed source text")
if not any(mixed[start:end] == "🫩" and use_noto for start, end, use_noto in segments):
    raise SystemExit("FAIL supplementary Unicode 17 emoji was not isolated")
if not any(mixed[start:end] == "1️⃣" and use_noto for start, end, use_noto in segments):
    raise SystemExit("FAIL keycap sequence was not isolated")
plain = next((mixed[start:end] for start, end, use_noto in segments if not use_noto and "65M+" in mixed[start:end]), None)
if plain != "Join 65M+ ":
    raise SystemExit(f"FAIL ordinary digits/text escaped to emoji font: {plain!r}")
if ("SplitFluentFallback" not in helper or "SplitSelectedEmoji" not in helper
        or "ApplySelectedEmoji" not in helper or "GetAllEmojiSequences" not in (APP / "Common" / "Emoji.cs").read_text(encoding="utf-8")
        or "AppendEmojiAwareInlines" not in (APP / "Controls" / "Messages" / "MessageBubble.xaml.cs").read_text(encoding="utf-8")):
    raise SystemExit("FAIL message-level fallback integration is missing")

picker_sequences = unicode_literals()
standalone_picker_scalars = {ord(value) for value in picker_sequences if len(value) == 1}
if any(ord(value) in standalone_picker_scalars for value in ("©", "™", "→")):
    raise SystemExit("FAIL text-default BMP symbols must not receive the emoji font without VS16")
if not any(value.startswith("©") and "\uFE0F" in value for value in picker_sequences):
    raise SystemExit("FAIL © with emoji variation selector should remain available as an emoji")
if "firstLength != sequence.Length" not in helper or "textPresentation" not in helper:
    raise SystemExit("FAIL scalar candidates must come from standalone fully-qualified emoji")

chat_cell_xaml = CHAT_CELL_XAML.read_text(encoding="utf-8")
chat_cell_code = CHAT_CELL_CODE.read_text(encoding="utf-8")
title_markup = re.search(r'<TextBlock\s+x:Name="TitleLabel"(.*?)/>', chat_cell_xaml, re.S)
if not title_markup or "EmojiThemeFontFamily" in title_markup.group(1):
    raise SystemExit("FAIL ChatCell title must use the normal UI font for prose")
if "SetTitleText" not in chat_cell_code or "ApplySelectedEmoji(TitleLabel" not in chat_cell_code:
    raise SystemExit("FAIL ChatCell title does not apply the selected font per emoji")

text_block_helper = (APP / "Common" / "TextBlockHelper.cs").read_text(encoding="utf-8")
chat_view_xaml = (APP / "Views" / "ChatView.xaml").read_text(encoding="utf-8")
bot_intro = re.search(r'<TextBlock(?=[^>]*common:TextBlockHelper\.FormattedText="\{x:Bind ViewModel\.BotIntroDescription)(.*?)/>', chat_view_xaml, re.S)
if not bot_intro or "EmojiThemeFontFamily" in bot_intro.group(1):
    raise SystemExit("FAIL bot intro prose must inherit the normal UI font")
if ("SplitSelectedEmoji(value)" not in text_block_helper
        or "AppendFormattedRuns(local.Inlines" not in text_block_helper
        or "FontFamily = segment.FontFamily" not in text_block_helper
        or "TextStyle.Monospace" not in text_block_helper):
    raise SystemExit("FAIL formatted text must split emoji while preserving entity formatting and links")
print("PASS ordinary prose and bot-intro text retain the UI font while selected emoji stay isolated")
