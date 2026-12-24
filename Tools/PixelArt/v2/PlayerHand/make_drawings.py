"""Collects the chosen frames of the original hand sheets into PlayerHand_drawings.png (4 cells per row).
blender -b --factory-startup -P make_drawings.py"""
import json, re, sys
from pathlib import Path
import numpy as np
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1]))
from convert import PROJECT, read_image, write_png
ROOT = PROJECT / "Assets/001-Sprite/001A-MyAsset/Hand"
W, H = 722, 543
PICK = [("PixelArt_HandSword_OneHanded", 96), ("PixelArt_Hand_Block", 0), ("PixelArt_Dagger_OneHanded", 111), ("PixelArt_HandSword_OneHanded", 96, "mirror"),
        ("PixelArt_Spear_1Handed_1-3Attack", 0), ("PixelArt_Necromancy_TwoHanded", 0), ("PixelArt_Necromancy_OneHanded", 50), ("PixelArt_Shield_OneHanded", 0),
        ("PixelArt_Spear_2Handed_1-3Attack", 0), ("PixelArt_Spear_2Handed", 0), ("PixelArt_Shield_TwoHanded", 27), ("PixelArt_Hand_KickB", 2)]
PICK += [("PixelArt_Necromancy_OneHanded", i) for i in range(1, 30)]  # the flames
TIPS = [(0, (221, 228, 243), [(448, 146), (457.5, 176), (444, 176)]), (1, (221, 228, 243), [(103, 199), (150, 204), (150, 225)])]
FIRE, flames = [(172, 50, 50), (214, 78, 0), (214, 214, 0)], []
cache, out = {}, np.zeros((H * -(-len(PICK) // 4), W * 4, 4), np.uint8)
for k, (name, n, *how) in enumerate(PICK):
    path = next(ROOT.rglob(name + ".png"))
    if name not in cache: cache[name] = read_image(path), (path.parent / (path.name + ".meta")).read_text(encoding="utf-8")
    img, meta = cache[name]
    m = re.search(r"name: " + re.escape(name) + r"(?: 1)?_" + str(n) + r"\n\s+rect:\n\s+serializedVersion: 2\n\s+x: (\S+)\n\s+y: (\S+)\n", meta)
    x, y = (int(float(v)) for v in m.groups()); top = img.shape[0] - y - H
    c = np.round(img[top:top + H, x:x + W] * 255).astype(np.uint8)
    c[c[..., 3] < 128] = 0
    if how: c = c[:, ::-1]
    for cell, light, tip in TIPS:  # the drawn points are solid black; give them steel, so a thin clean outline can go around
        if k == cell:
            yy, xx = np.mgrid[:H, :W] + 0.5; inside = np.zeros((H, W), bool)
            for (x0, y0), (x1, y1) in zip(tip, tip[1:] + tip[:1]):
                if y0 != y1: inside ^= ((y0 > yy) != (y1 > yy)) & (xx < (x1 - x0) * (yy - y0) / (y1 - y0) + x0)
            c[inside] = [*light, 255]
            if k == 0: c[140:176][(c[140:176, :, :3].max(2) < 40) & (xx[140:176] < 444)] = 0  # too thick for an outline
    for _ in range(2 if k in (1, 9) else 0):  # these two are drawn larger, with a thicker line
        a = np.pad(c[..., 3] > 0, 1); rim = a[1:-1, 1:-1] & ~(a[:-2, 1:-1] & a[2:, 1:-1] & a[1:-1, :-2] & a[1:-1, 2:])
        c[rim & (c[..., :3].max(2) < 40)] = 0
    if 12 <= k:
        hot = np.logical_or.reduce([(c[..., :3] == f).all(2) for f in FIRE]) & (c[..., 3] > 0); ys, xs = np.where(hot)
        flames.append([k, round(float(xs[ys > ys.max() - 9].mean()), 1), int(ys.max())] if len(ys) > 25 else None)
    r, q = divmod(k, 4); out[r * H:(r + 1) * H, q * W:(q + 1) * W] = c
    u, f = np.unique(c[c[..., 3] > 0][:, :3], axis=0, return_counts=True)
    if k < 13 or k == 25: print("CELL", k, name, n, [(tuple(map(int, u[i])), int(f[i])) for i in f.argsort()[::-1][:9]])
write_png(HERE / "PlayerHand_drawings.png", out)
(HERE / "flames.json").write_text(json.dumps(flames))  # cell, middle and lowest row of each flame
print("CELL flames", flames)
