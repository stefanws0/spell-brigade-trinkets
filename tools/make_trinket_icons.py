"""Draw the trinket art into src/SpellBrigadeTrinkets/Assets (embedded into the DLL):

  <icon>.png  128x128 white symbol with a dark outline on transparent (tinted / shown on the orbs and the HUD)
  orb.png     128x128 soft white glowing ball (tinted with the trinket colour in game)
  glow.png    128x128 soft radial disc (wizard glow, orb halo)
  ring.png    128x128 thick white ring (HUD timer, drawn as a radial fill)
  disc.png    128x128 solid circle with a soft edge (HUD icon background)

Usage: python -I tools/make_trinket_icons.py src/SpellBrigadeTrinkets/Assets
"""
import math
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

S = 512  # drawn large, scaled down for smooth edges
OUT = 128
W = (255, 255, 255, 255)


def finish(mask, dst, outline=True):
    """mask: L image of the symbol. Adds a dark outline so it reads on any colour."""
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    if outline:
        grown = mask.filter(ImageFilter.MaxFilter(31))
        dark = Image.new("RGBA", (S, S), (25, 20, 35, 230))
        img.paste(dark, (0, 0), grown)
    white = Image.new("RGBA", (S, S), W)
    img.paste(white, (0, 0), mask)
    img = img.resize((OUT, OUT), Image.LANCZOS)
    img.save(dst)


def new_mask():
    m = Image.new("L", (S, S), 0)
    return m, ImageDraw.Draw(m)


def feather():
    m, d = new_mask()
    # vane: a leaf curving from bottom-left to top-right
    pts = []
    n = 60
    for i in range(n + 1):
        t = i / n
        x = 120 + t * 280
        y = 420 - t * 330
        w = math.sin(t * math.pi) * 95 * (1 - 0.35 * t)
        nx, ny = 0.76, 0.65
        pts.append((x + nx * w, y + ny * w))
    for i in range(n, -1, -1):
        t = i / n
        x = 120 + t * 280
        y = 420 - t * 330
        w = math.sin(t * math.pi) * 70 * (1 - 0.35 * t)
        pts.append((x - 0.76 * w, y - 0.65 * w))
    d.polygon(pts, fill=255)
    # barb notches
    for t in (0.35, 0.55, 0.72):
        x = 120 + t * 280
        y = 420 - t * 330
        d.polygon([(x, y), (x + 95, y + 30), (x + 70, y + 60)], fill=0)
    # quill
    d.line([(85, 460), (395, 95)], fill=0, width=14)
    d.line([(70, 478), (150, 384)], fill=255, width=22)
    return m


def rune():
    m, d = new_mask()
    d.rounded_rectangle([120, 70, 392, 442], radius=70, fill=255)
    # carved glyph (cut out): an arrow-like rune
    g = [(256, 120), (256, 392)]
    d.line(g, fill=0, width=34)
    d.line([(256, 150), (330, 230)], fill=0, width=30)
    d.line([(256, 230), (330, 310)], fill=0, width=30)
    d.line([(256, 200), (182, 280)], fill=0, width=30)
    return m


def mushroom():
    m, d = new_mask()
    d.pieslice([70, 80, 442, 400], 180, 360, fill=255)
    d.rectangle([70, 236, 442, 262], fill=255)
    d.rounded_rectangle([196, 250, 316, 450], radius=40, fill=255)
    # spots (cut out)
    for (x, y, r) in ((170, 175, 30), (270, 130, 26), (350, 195, 24)):
        d.ellipse([x - r, y - r, x + r, y + r], fill=0)
    d.line([(90, 262), (422, 262)], fill=0, width=16)
    return m


def ward():
    m, d = new_mask()
    right = [(256, 60), (420, 120), (410, 270)] + [(410 - t * 154, 270 + math.sin(t * math.pi / 2) * 190)
                                                  for t in (i / 30 for i in range(1, 31))]
    left = [(512 - x, y) for (x, y) in reversed(right)]
    d.polygon(right + left, fill=255)
    # inner cut line
    inner_r = [(256, 115), (372, 158), (364, 270)] + [(364 - t * 108, 270 + math.sin(t * math.pi / 2) * 135)
                                                     for t in (i / 30 for i in range(1, 31))]
    inner_l = [(512 - x, y) for (x, y) in reversed(inner_r)]
    d.line(inner_r + inner_l + [inner_r[0]], fill=0, width=18)
    return m


def spring():
    m, d = new_mask()
    d.ellipse([106, 170, 406, 450], fill=255)
    d.polygon([(256, 50), (132, 260), (380, 260)], fill=255)
    # shine (cut)
    d.arc([160, 250, 300, 400], 120, 200, fill=0, width=22)
    return m


def clover():
    m, d = new_mask()
    c = (256, 230)
    r = 82
    for a in (0, 90, 180, 270):
        ang = math.radians(a + 45)
        cx = c[0] + math.cos(ang) * 82
        cy = c[1] + math.sin(ang) * 82
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=255)
    for a in (0, 90, 180, 270):
        ang = math.radians(a)
        d.line([c, (c[0] + math.cos(ang) * 120, c[1] + math.sin(ang) * 120)], fill=0, width=14)
    d.line([(256, 300), (330, 470)], fill=255, width=34)
    return m


def pouch():
    m, d = new_mask()
    d.ellipse([90, 190, 422, 470], fill=255)
    d.polygon([(190, 205), (322, 205), (360, 110), (152, 110)], fill=255)
    d.line([(150, 200), (362, 200)], fill=0, width=22)
    # coin mark (cut)
    d.ellipse([206, 270, 306, 370], outline=0, width=20)
    d.line([(256, 290), (256, 350)], fill=0, width=16)
    return m


def radial(dst, fn):
    img = Image.new("RGBA", (OUT, OUT), (0, 0, 0, 0))
    px = img.load()
    c = (OUT - 1) / 2
    for y in range(OUT):
        for x in range(OUT):
            r = math.hypot(x - c, y - c) / (OUT / 2)
            a = max(0.0, min(1.0, fn(r)))
            px[x, y] = (255, 255, 255, int(round(a * 255)))
    img.save(dst)


def main(out):
    os.makedirs(out, exist_ok=True)
    for name, fn in (("feather", feather), ("rune", rune), ("mushroom", mushroom), ("ward", ward), ("spring", spring),
                     ("clover", clover), ("pouch", pouch)):
        finish(fn(), os.path.join(out, name + ".png"))

    # Glowing ball: bright core, soft halo.
    radial(os.path.join(out, "orb.png"), lambda r: (1.0 if r < 0.42 else max(0.0, 1 - (r - 0.42) / 0.58) ** 2.2)
           if r < 1 else 0.0)
    radial(os.path.join(out, "glow.png"), lambda r: max(0.0, 1 - r) ** 1.8)
    radial(os.path.join(out, "ring.png"), lambda r: 1.0 if 0.78 <= r <= 0.97 else (
        max(0.0, 1 - (0.78 - r) / 0.03) if 0.75 < r < 0.78 else (max(0.0, 1 - (r - 0.97) / 0.03) if 0.97 < r < 1 else 0.0)))
    radial(os.path.join(out, "disc.png"), lambda r: 1.0 if r <= 0.92 else max(0.0, 1 - (r - 0.92) / 0.06))


if __name__ == "__main__":
    main(sys.argv[1])
