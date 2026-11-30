"""Soft magic ring for the ground under trinkets / the wizard: a thin bright band with a glow, broken into 12 arcs
so its slow turn is visible. White, tinted in game."""
import math, sys
from PIL import Image
N = 256
out = sys.argv[1] if len(sys.argv) > 1 else "groundring.png"
im = Image.new("RGBA", (N, N))
px = im.load()
for y in range(N):
    for x in range(N):
        dx, dy = (x + 0.5) / N * 2 - 1, (y + 0.5) / N * 2 - 1
        r = math.hypot(dx, dy)
        band = math.exp(-((r - 0.82) / 0.035) ** 2)
        glow = 0.45 * math.exp(-((r - 0.82) / 0.12) ** 2)
        inner = 0.12 * max(0.0, 1 - r / 0.82) ** 2
        ang = (math.atan2(dy, dx) / (2 * math.pi) * 12) % 1.0
        gap = 1.0 if 0.08 < ang < 0.92 else 0.25
        a = min(1.0, band * gap + glow + inner)
        px[x, y] = (255, 255, 255, int(255 * a))
im.save(out)
