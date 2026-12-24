"""Shows the cut-out of rig parts exactly as the engine makes them, side by side, to check that a part holds no scrap of its neighbours.

blender -b --factory-startup -P part_cutout.py -- Tools/PixelArt/v2/<Name>/<Name>.json out.png 3 head torso sword

Run it from the project root. Checker background, grid every 10 px (strong every 50) in cell coordinates, so the numbers can go
straight into `area`, `fill`, `hidden` or `patches`. Also prints each part's pixel count and extent.
"""
import sys
from pathlib import Path

import numpy as np

sys.dont_write_bytecode = True
tools = Path(__file__).resolve().parents[4] / "Tools" / "PixelArt"
sys.path[:0] = [str(tools / "v2"), str(tools)]  # v2 first: tools/ has the old animate.py
import animate  # noqa: E402  (needs Blender's Python)
from convert import write_png  # noqa: E402

rig, out, scale, *names = sys.argv[sys.argv.index("--") + 1:]
ch, s, tiles = animate.Character(rig), int(scale), []
for name in names:
    area, rgb = ch.part(ch.cfg["parts"][name])
    ys, xs = np.where(area)
    print(name, "pixels", int(area.sum()), "x", xs.min(), xs.max(), "y", ys.min(), ys.max())
    y0, y1, x0, x1 = max(ys.min() - 4, 0), ys.max() + 5, max(xs.min() - 4, 0), xs.max() + 5
    yy, xx = np.mgrid[y0:y1, x0:x1]
    f = np.zeros((y1 - y0, x1 - x0, 4), np.uint8)
    f[..., :3] = np.where((((yy // 4) + (xx // 4)) % 2)[..., None] == 0, (235, 200, 235), (200, 235, 200))
    f[..., 3] = 255
    m = area[y0:y1, x0:x1]
    f[m, :3] = rgb[y0:y1, x0:x1][m]
    big = f.repeat(s, 0).repeat(s, 1)
    for v in range(x1 - x0):
        if (x0 + v) % 10 == 0:
            big[:, v * s, :3] = (230, 40, 40) if (x0 + v) % 50 == 0 else (250, 160, 160)
    for v in range(y1 - y0):
        if (y0 + v) % 10 == 0:
            big[v * s, :, :3] = (230, 40, 40) if (y0 + v) % 50 == 0 else (250, 160, 160)
    tiles.append(big)
height = max(t.shape[0] for t in tiles)
row = []
for t in tiles:
    row += [np.pad(t, ((0, height - t.shape[0]), (0, 0), (0, 0))), np.full((height, 6, 4), 255, np.uint8)]
write_png(Path(out).resolve(), np.concatenate(row[:-1], 1))
print("saved", out)
