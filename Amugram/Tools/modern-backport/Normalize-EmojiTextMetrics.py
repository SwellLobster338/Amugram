"""Normalize text metrics in generated COLRv0 emoji fonts (requires fontTools).
Run on the generated assets before packaging. Preserve keycap substitutions.
"""
from pathlib import Path
import sys
from fontTools.ttLib import TTFont


def normalize(path):
    font = TTFont(path)
    cmap = font.getBestCmap()
    metrics = font["hmtx"].metrics
    glyf = font["glyf"]
    for code, width in [(32, 256), (35, 600), (42, 600)] + [(n, 560) for n in range(48, 58)]:
        name = cmap.get(code)
        if name is None:
            continue
        old_width, lsb = metrics[name]
        if old_width == width:
            continue
        glyph = glyf[name]
        if glyph.numberOfContours > 0:
            delta = round((width - old_width) / 2)
            glyph.coordinates.translate((delta, 0))
            glyph.recalcBounds(glyf)
            lsb = glyph.xMin
        metrics[name] = (width, lsb)
    temp = path.with_suffix(".tmp.ttf")
    font.save(temp)
    font.close()
    temp.replace(path)


if __name__ == "__main__":
    for argument in sys.argv[1:]:
        normalize(Path(argument))
