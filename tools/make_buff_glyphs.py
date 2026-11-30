"""Builds the HUD buff glyphs and the slot ring in the style of the game's own spell icons.

Source: tools/art/buff_glyphs_src/raw_<name>.png, cream glyphs with dark brush-stroke detail (ChatGPT image sheet,
cut into 128 px cells). The game's spell slots draw a single-colour glyph on a black disc inside a glowing ring
in the element colour, so the glyphs stay cream here and BuffHud tints them with the trinket colour.

    python3 tools/make_buff_glyphs.py
"""
import os
from PIL import Image, ImageFilter, ImageChops

ROOT = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(ROOT, "art", "buff_glyphs_src")
OUT = os.path.join(ROOT, "..", "src", "SpellBrigadeTrinkets", "Assets")
NAMES = ["feather", "rune", "mushroom", "ward", "spring", "clover", "pouch"]
S = 128


def glyph(name):
    im = Image.open(os.path.join(SRC, f"raw_{name}.png")).convert("RGBA")
    r, g, b, a = im.split()
    # the sheet has a soft grey halo cut off at the cell edges; keep only the solid glyph (cream fill + dark strokes)
    solid = a.point(lambda v: 0 if v < 150 else min(255, (v - 150) * 255 // 70))
    solid = solid.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
    im.putalpha(solid)
    box = solid.point(lambda v: 255 if v > 40 else 0).getbbox()
    im = im.crop(box)
    side = max(im.size)
    fit = int(S * 0.80)
    w, h = im.size
    im = im.resize((max(1, w * fit // side), max(1, h * fit // side)), Image.LANCZOS)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.alpha_composite(im, ((S - im.width) // 2, (S - im.height) // 2))
    # soft light glow behind the glyph (tinted with the glyph), like the glow on the game's spell glyphs
    glow_a = out.split()[3].filter(ImageFilter.GaussianBlur(5)).point(lambda v: v * 95 // 255)
    glow = Image.new("RGBA", (S, S), (255, 248, 225, 0))
    glow.putalpha(glow_a)
    glow.alpha_composite(out)
    return glow


def slot_ring():
    """A thin bright ring with a glow on both sides (outer edge 0.98, band 0.84-0.93), like the game's slot rings."""
    n = 256
    im = Image.new("RGBA", (n, n), (255, 255, 255, 0))
    px = im.load()
    c = (n - 1) / 2
    for y in range(n):
        for x in range(n):
            d = ((x - c) ** 2 + (y - c) ** 2) ** 0.5 / (n / 2)
            if 0.845 <= d <= 0.925:
                v = 1.0
            elif d < 0.845:
                v = max(0.0, 1 - (0.845 - d) / 0.26) ** 2.2 * 0.55
            else:
                v = max(0.0, 1 - (d - 0.925) / 0.07) ** 1.6 * 0.6
            # bright core on the band
            core = 1.0 if 0.865 <= d <= 0.905 else 0.85
            px[x, y] = (int(255 * core), int(255 * core), int(255 * core), int(255 * v))
    return im


if __name__ == "__main__":
    for nm in NAMES:
        glyph(nm).save(os.path.join(OUT, f"buff_{nm}.png"))
        print("wrote", f"buff_{nm}.png")
    slot_ring().save(os.path.join(OUT, "slotring.png"))
    print("wrote slotring.png")
