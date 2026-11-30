"""Thunderstore icon (thunderstore/icon.png, 256x256): the badge style of the other StrayingFox mods (white ring,
black disc) with three glowing trinket orbs (feather, rune, clover) from src/SpellBrigadeTrinkets/Assets.

Usage: python -I tools/make_icon.py thunderstore/icon.png
"""
import os
import sys

from PIL import Image, ImageDraw

S = 1024
HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "src", "SpellBrigadeTrinkets", "Assets")


def orb(name, color, size):
    glow = Image.open(os.path.join(ASSETS, "glow.png")).resize((size * 2, size * 2), Image.LANCZOS)
    ball = Image.open(os.path.join(ASSETS, "orb.png")).resize((size, size), Image.LANCZOS)
    icon = Image.open(os.path.join(ASSETS, name + ".png")).resize((int(size * 0.62), int(size * 0.62)), Image.LANCZOS)
    out = Image.new("RGBA", (size * 2, size * 2), (0, 0, 0, 0))
    g = Image.new("RGBA", glow.size, color + (255,))
    g.putalpha(glow.getchannel("A").point(lambda a: int(a * 0.6)))
    out.alpha_composite(g)
    b = Image.new("RGBA", ball.size, color + (255,))
    b.putalpha(ball.getchannel("A"))
    out.alpha_composite(b, (size // 2, size // 2))
    out.alpha_composite(icon, (size - icon.width // 2, size - icon.height // 2))
    return out


def main(dst):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.ellipse([8, 8, S - 8, S - 8], fill=(20, 20, 20, 255))
    d.ellipse([28, 28, S - 28, S - 28], fill=(245, 245, 245, 255))
    d.ellipse([60, 60, S - 60, S - 60], fill=(8, 8, 8, 255))
    layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    for name, color, size, (x, y) in (("rune", (255, 154, 60), 400, (300, 640)), ("clover", (91, 214, 91), 400, (724, 640)),
                                      ("feather", (127, 216, 255), 520, (512, 390))):
        o = orb(name, color, size)
        layer.alpha_composite(o, (x - o.width // 2, y - o.height // 2))
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).ellipse([60, 60, S - 60, S - 60], fill=255)
    clipped = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    clipped.paste(layer, (0, 0), Image.composite(layer.getchannel("A"), Image.new("L", (S, S), 0), mask))
    img.alpha_composite(clipped)
    img.resize((256, 256), Image.LANCZOS).save(dst)


if __name__ == "__main__":
    main(sys.argv[1])
