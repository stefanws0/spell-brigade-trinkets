"""Draws the buff counter digits 0-9 (white, dark outline) as PNGs embedded in the mod.
The HUD shows them as plain UI images, so the counter never depends on TextMeshPro font atlases."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

out = Path(__file__).resolve().parent.parent / "src/SpellBrigadeTrinkets/Assets"
font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 52)
for d in "0123456789":
    im = Image.new("RGBA", (48, 64), (0, 0, 0, 0))
    dr = ImageDraw.Draw(im)
    box = dr.textbbox((0, 0), d, font=font, stroke_width=4)
    w, h = box[2] - box[0], box[3] - box[1]
    dr.text(((48 - w) / 2 - box[0], (64 - h) / 2 - box[1]), d, font=font, fill=(255, 255, 255, 255),
            stroke_width=4, stroke_fill=(10, 10, 14, 255))
    im.save(out / f"digit{d}.png")
print("ok")
