"""Builds the trinket symbols for the pickup effect on the wizard, in the style of the game's own buff symbols
(ps_pickupbuff_icon_*): a bright painted symbol with a light rim glow and a soft dark halo, so it reads on grass,
stone and spell effects alike. Made from the HUD glyphs (buff_<name>.png); PickupFx tints them with the trinket
colour through the particle colour (the dark halo stays dark).

    python3 tools/make_fx_glyphs.py
"""
import os
from PIL import Image, ImageFilter, ImageChops, ImageEnhance

ROOT = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(ROOT, "..", "src", "SpellBrigadeTrinkets", "Assets")
NAMES = ["feather", "rune", "mushroom", "ward", "spring", "clover", "pouch", "coin"]
S = 256


def fx(name):
    src = Image.open(os.path.join(ASSETS, f"buff_{name}.png")).convert("RGBA").resize((S, S), Image.LANCZOS)
    a = src.split()[3]
    # the HUD glyph has its own faint glow; keep only the solid symbol, shrunk to leave room for halo and rim
    mask = a.point(lambda v: 0 if v < 120 else 255).filter(ImageFilter.GaussianBlur(0.8))
    box = mask.getbbox()
    sym = src.crop(box)
    m = mask.crop(box)
    side = max(sym.size)
    fit = int(S * 0.66)
    size = (max(1, sym.width * fit // side), max(1, sym.height * fit // side))
    sym = sym.resize(size, Image.LANCZOS)
    m = m.resize(size, Image.LANCZOS)
    off = ((S - size[0]) // 2, (S - size[1]) // 2)
    full = Image.new("L", (S, S), 0)
    full.paste(m, off)

    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    # soft dark halo (the game's symbols sit on a dark smudge)
    halo = full.filter(ImageFilter.MaxFilter(25)).filter(ImageFilter.GaussianBlur(14)).point(lambda v: v * 170 // 255)
    out.alpha_composite(Image.merge("RGBA", (Image.new("L", (S, S), 10),) * 3 + (halo,)))
    # light rim glow right around the symbol
    rim = full.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(2.5)).point(lambda v: min(255, v * 240 // 255))
    out.alpha_composite(Image.merge("RGBA", (Image.new("L", (S, S), 255),) * 3 + (rim,)))
    # the symbol itself: bright fill, its painted dark strokes kept but softened
    fill = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    lum = sym.convert("L")
    lum = ImageEnhance.Brightness(lum).enhance(1.25).point(lambda v: 90 + v * 165 // 255)
    sym_rgba = Image.merge("RGBA", (lum, lum, lum, m))
    fill.paste(sym_rgba, off)
    out.alpha_composite(fill)
    return out


if __name__ == "__main__":
    for nm in NAMES:
        fx(nm).save(os.path.join(ASSETS, f"fx_{nm}.png"))
        print("wrote", f"fx_{nm}.png")
