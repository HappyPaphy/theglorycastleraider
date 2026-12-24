"""Puts chosen frames of sprite sheets side by side, one row per sheet, to judge a motion or compare it with the drawn one.

blender -b --factory-startup -P contact_sheet.py -- out.png scale "sheet.png:0-9" "other sheet.png:72,73,80" [cell=312 or cell=412x362] [ground=268]

Frames count left to right, top to bottom. The magenta line is the ground. Also prints the lowest drawn row of every frame:
below the ground line the floor hides it in game, well above it the character floats.
"""
import sys
from pathlib import Path

import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[4] / "Tools" / "PixelArt"))
from convert import read_image, write_png

out, scale, *rest = sys.argv[sys.argv.index("--") + 1:]
options = dict(r.split("=") for r in rest if r.startswith(("cell=", "ground=")))
size = options.get("cell", "312").split("x")  # 312 = 312x312
cw, ch = int(size[0]), int(size[-1])
ground = int(options.get("ground", 268))
rows = []
for source in (r for r in rest if not r.startswith(("cell=", "ground="))):
    path, frames = source.rsplit(":", 1)
    sheet = read_image(Path(path).resolve())
    numbers = [n for part in frames.split(",") for a, _, b in [part.partition("-")] for n in range(int(a), int(b or a) + 1)]
    row, low = [], []
    for n in numbers:
        y, x = n // (sheet.shape[1] // cw) * ch, n % (sheet.shape[1] // cw) * cw
        f = sheet[y:y + ch, x:x + cw]
        drawn = np.where((f[..., 3] > 0.5).any(1))[0]
        low.append(int(drawn.max()) if len(drawn) else None)
        v = f[..., :3] * f[..., 3:] + np.array([0.55, 0.75, 0.55]) * (1 - f[..., 3:])
        v[ground] = v[ground] * 0.5 + np.array([0.5, 0, 0.5])
        v[:, 0] = [1, 0, 1]
        row.append(v)
    print(f"{Path(path).name}: lowest row per frame {low}")
    rows.append(np.hstack(row))
width = max(r.shape[1] for r in rows)
picture = np.vstack([np.pad(r, ((0, 0), (0, width - r.shape[1]), (0, 0))) for r in rows]).repeat(int(scale), 0).repeat(int(scale), 1)
write_png(Path(out).resolve(), (np.dstack([picture, np.ones(picture.shape[:2])]) * 255).round().astype(np.uint8))
print("saved", out)
