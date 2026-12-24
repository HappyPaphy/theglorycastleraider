"""Blood for the enemies that have no drawn blood sheets: the Big Knight (and the Castle Lord), the Stray Dog and the Megaphone man.

blender -b --factory-startup -P make_blood.py       (or Blender's own python)

Writes <Name>/<Name>_drawings_67HP.png and _34HP.png, the same drawings with dried strokes like the ones on the Soldier's blood sheets, and
<Name>_67HP.json and _34HP.json. These looks are layers ("overlay"): only the blood is saved, and the game lays it over the clean picture.
(x, y, length, width, angle) = one stroke; the numbers are pixels in the cell (column, row) of the sheet. "stains" = the same on sleeves,
as "marks". Weapons, hands and shoes stay clean: a layer is a box around all its strokes, so far strokes cost a lot of memory. The drawings for the other sides get their strokes in sides/kit.py.
"""
import json, math, sys
from pathlib import Path
HERE = Path(__file__).resolve().parent; PROJECT = HERE.parents[2]
sys.path.insert(0, str(HERE.parent)); sys.dont_write_bytecode = True
import numpy as np
from convert import read_image, write_png
BLOOD, DARK = (172, 50, 50), (92, 14, 18)  # dark: on what is red itself
ART = "Assets/001-Sprite/001A-MyAsset/Character/"

WHO = {
    # his breastplate is put together from three frames: (0, 0) the middle, (0, 2) the left half and below, (0, 3) the right half
    "BigKnight": dict(sheet=ART + "BigKnight/PixelArt-BigKnightWithArmor.png", cell=(412, 362), more={
        "armF": [[17, 20, 27, 34], [18, 21, 31, 39], [12, 15, 44, 50], [13, 16, 47, 52]], "armB": [[17, 20, 44, 51], [18, 21, 48, 54], [20, 23, 27, 31]]}, cells={
        (0, 0): ([(197, 137, 8, 3, 62), (218, 160, 6, 2.6, -55), (189, 262, 8, 3, 65), (228, 284, 6, 3, 60)],
                 [(214, 128, 9, 3.4, 50), (191, 162, 6, 2.6, 80), (203, 121, 5, 2.4, 70), (225, 256, 8, 3.4, -60), (182, 286, 6, 3, -50), (183, 308, 7, 2.4, 15), (155, 178, 7, 3, 60)]),
        (0, 2): ([(176, 209, 9, 3, 58), (222, 229, 9, 3.4, 60)], [(192, 232, 11, 4, 72), (174, 224, 6, 2.6, -40), (235, 238, 6, 2.6, 75), (208, 240, 6, 2.6, 60)]),
        (0, 3): ([(240, 203, 7, 2.8, 55)], [(234, 197, 5, 2.4, -50)])}),
    "StrayDog": dict(sheet=ART + "StrayDog/PixelArt-StrayDog.png", cell=(312, 312), more={}, cells={
        (0, 1): ([(171, 180, 7, 2.6, 60), (145, 222, 8, 2.8, 65), (174, 240, 7, 2.6, 75)], [(143, 178, 6, 2.4, -50), (166, 202, 6, 2.4, 40), (165, 224, 7, 2.8, 60), (137, 246, 7, 2.6, 80), (184, 180, 5, 2.2, 70)]),
        (1, 3): ([(173, 165, 7, 2.6, 60)], [(143, 164, 6, 2.4, -50), (170, 194, 6, 2.4, 40), (188, 170, 5, 2.2, 70)]),
        (4, 3): ([(177, 130, 8, 2.8, 60)], [(143, 128, 7, 2.6, -50), (174, 162, 6, 2.6, 60), (197, 140, 6, 2.4, 70)]),
        (3, 5): ([(190, 188, 7, 2.6, 60)], [(166, 189, 7, 2.4, -50), (170, 212, 6, 2.4, 40), (202, 186, 5, 2.2, 70)]),
        (3, 6): ([(142, 190, 7, 2.6, 60)], [(122, 188, 7, 2.4, -50), (146, 212, 6, 2.4, 40), (108, 186, 5, 2.2, 70)]),
        (0, 7): ([(163, 178, 7, 2.6, 80)], [(153, 192, 6, 2.4, 20), (170, 204, 6, 2.4, 60), (177, 162, 4, 2.2, 60)]),
        (0, 0): ([(173, 169, 7, 2.6, 60), (160, 216, 9, 3, 70), (133, 236, 8, 3, 55)], [(152, 175, 7, 2.6, -50), (176, 199, 6, 2.4, 40), (177, 226, 8, 2.8, 75), (144, 250, 6, 2.6, -40), (166, 246, 6, 2.6, 80)]),
        (0, 9): ([(160, 228, 8, 3, 70), (133, 243, 7, 2.8, 55)], [(177, 236, 7, 2.8, 75), (144, 254, 5, 2.4, -40), (166, 250, 6, 2.6, 80)]),
        (3, 9): ([(160, 250, 6, 2.6, 30), (134, 254, 6, 2.6, 55)], [(176, 253, 6, 2.6, 60), (148, 256, 5, 2.4, -30)])}),
    # row 0 is his body, row 1 what he wears
    "Megaphone": dict(sheet="Tools/PixelArt/v2/Megaphone/Megaphone_drawings.png", cell=(512, 512), more={}, cells={
        (0, 0): ([(285, 340, 8, 3, 20)], [(160, 356, 9, 3, 75), (308, 356, 8, 3, 80), (246, 212, 8, 3, 70)]),
        (0, 1): ([(214, 268, 14, 4, 62), (272, 292, 10, 3.6, 70)], [(268, 256, 14, 4.6, 58), (222, 300, 10, 4, 65), (248, 306, 9, 3.6, 80), (196, 250, 8, 3.4, 50)]),
        (1, 1): ([(190, 232, 11, 4, 62), (288, 236, 10, 3.6, 55)], [(222, 242, 9, 3.6, 70), (306, 224, 10, 4, 65), (262, 250, 8, 3.4, 75), (173, 232, 8, 3, 80), (240, 342, 7, 3, 20)]),
        (2, 1): ([(210, 342, 11, 4, 65)], [(262, 338, 12, 4.4, 60), (232, 350, 8, 3.4, 75), (278, 354, 7, 3, 50)]),
        (3, 1): ([], [(214, 380, 10, 3, 75), (215, 316, 6, 2.6, 70)])}),
}


def stroke(shape, x, y, length, width, angle):
    """a ragged streak, thicker in the middle, like a splash that ran a little"""
    yy, xx = np.mgrid[:shape[0], :shape[1]] + 0.5; a = math.radians(angle); c, s = math.cos(a), math.sin(a)
    q = [(-1, -.4), (-.3, -1), (.8, -.8), (1, .3), (.2, 1), (-.8, .5)]; q = [(x + u * length * c - v * width * s, y + u * length * s + v * width * c) for u, v in q]
    inside = np.zeros(shape, bool)
    for (x0, y0), (x1, y1) in zip(q, q[1:] + q[:1]):
        if y0 != y1: inside ^= ((y0 > yy) != (y1 > yy)) & (xx < (x1 - x0) * (yy - y0) / (y1 - y0) + x0)
    return inside


def paint(who, level):
    a = np.round(read_image(PROJECT / who["sheet"]) * 255).astype(np.uint8); w, h = who["cell"]
    for (c, r), stages in who["cells"].items():
        cell = a[r * h:(r + 1) * h, c * w:(c + 1) * w]; rgb = cell[..., :3].astype(int)
        free = (cell[..., 3] > 127) & (rgb.max(2) >= 40)
        red = free & (rgb[..., 0] > 85) & (rgb[..., 0] > 1.8 * rgb[..., 1]) & (rgb[..., 0] > 1.8 * rgb[..., 2])
        for spot in [p for stage in stages[:level] for p in stage]:
            m = stroke(free.shape, *spot)
            if not (m & free).any(): print("  not on him:", (c, r), spot)
            cell[m & free & ~red, :3] = BLOOD; cell[m & red, :3] = DARK
    return a


if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name, who in WHO.items():
        if only and name not in only: continue
        for level, hp in ((1, "67HP"), (2, "34HP")):
            sheet = f"{name}/{name}_drawings_{hp}.png"; write_png(HERE / sheet, paint(who, level))
            look = {"base": f"{name}.json", "paint": f"Tools/PixelArt/v2/{sheet}", "overlay": True}
            if who["more"]: look["stains"] = {k: [[*m, list(BLOOD)] for m in v] for k, v in who["more"].items()} if level == 2 else {k: [[*m, list(BLOOD)] for m in v[:2]] for k, v in who["more"].items()}
            (HERE / name / f"{name}_{hp}.json").write_text(json.dumps(look) + "\n", encoding="utf-8")
        print("painted", name)
