"""Turn a Meshy OBJ export (obj + png) into the compact model the mod embeds.

usage: python3 tools/prepare_model.py <meshy.obj> <meshy.png> <name>
Writes src/SpellBrigadeTrinkets/Assets/Models/<name>.obj (only v / vt / f, 4 decimals) and <name>.png (512 px).
The mod centres and scales the mesh itself, and flips it from OBJ (right-handed) to Unity (left-handed).
"""
import sys
from pathlib import Path
from PIL import Image

obj, png, name = sys.argv[1:4]
out = Path(__file__).resolve().parent.parent / "src/SpellBrigadeTrinkets/Assets/Models"
out.mkdir(parents=True, exist_ok=True)
lines = []
for line in open(obj, encoding="utf-8", errors="ignore"):
    p = line.split()
    if not p:
        continue
    if p[0] == "v":
        lines.append("v " + " ".join(f"{float(x):.4f}" for x in p[1:4]))
    elif p[0] == "vt":
        lines.append("vt " + " ".join(f"{float(x):.4f}" for x in p[1:3]))
    elif p[0] == "f":
        # keep position/uv indices only
        lines.append("f " + " ".join("/".join(c.split("/")[:2]) for c in p[1:]))
(out / f"{name}.obj").write_text("\n".join(lines) + "\n")
Image.open(png).convert("RGB").resize((512, 512), Image.LANCZOS).save(out / f"{name}.png", optimize=True)
print(name, sum(l.startswith("f ") for l in lines), "faces")
