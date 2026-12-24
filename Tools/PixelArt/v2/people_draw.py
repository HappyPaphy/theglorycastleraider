"""Shared by the Bell Monk, the Crossbowman and the Torch Peasant (each make_drawings.py): the Soldier's faces and legs,
cloth over the knees, blood, and the sheet itself. All numbers are pixels in a 312x312 cell like the Soldier's;
the cells of a sheet are 412x372 with the 312x312 in the middle, like the Plague Doctor's."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "Concepts/source")); sys.dont_write_bytecode = True
from draw import *

SOLDIER = "Soldier/PixelArt-Soldier_100HP.png"
CW, CH, DX, DY = 412, 372, 50, 30
SKIN, SKIN_D, BLOOD = "fad3ab", "c3a98e", "ac3232"
FACES = {"calm": ((0, 0), (149, 91, 177, 116), (-6, 0)), "alert": ((3, 2), (149, 92, 178, 118), (-6, -2)),
         "shout": ((0, 7), (149, 96, 178, 123), (-6, -5)), "hurt": ((1, 4), (172, 99, 193, 126), (-21, -7))}


def box(x0, y0, x1, y1): return poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], False)
def P(*p): return poly(p, False)


def face(a, kind, brow=94):
    """the skin and one of the Soldier's faces; above brow it lies in the shadow of what he wears"""
    cell, rect, shift = FACES[kind]
    i = a.shape(oval(156, 104, 17.5, 18), SKIN, SKIN_D, (2, 2), marks=[(SKIN_D, box(130, 80, 182, brow))])
    f = Art(); f.theirs(SOLDIER, rect, shift, cell=cell)
    rgb = f.px[..., :3].astype(int)
    m = i & (f.px[..., 3] > 0) & ~((rgb[..., 0] - rgb[..., 2] > 25) & (rgb[..., 1] > 100))  # without his skin
    a.px[m] = f.px[m]


FACE_BLOOD = [[P((140, 101), (145, 102), (152, 111), (150, 114), (144, 109)), P((168, 105), (171, 106), (168, 114), (165, 114))],
              [P((143, 92), (156, 89), (158, 93), (150, 96), (146, 100), (142, 98)), P((146, 117), (153, 118), (166, 116), (162, 121), (150, 121))]]


def legs(a, colors): a.theirs(SOLDIER, (105, 192, 205, 268), colors=colors)
def kneel_legs(a, colors): a.theirs(SOLDIER, (105, 236, 205, 272), colors=colors, cell=(0, 10))


def neck(a):
    """the neck without a head"""
    a.shape([(137, 132, 0), (141, 128), (156, 126), (171, 128), (175, 132, 0), (171, 139), (156, 141), (141, 139)], "7c3131", "530e0e", (0, 3), marks=[("aa6a6a", oval(153, 131, 10, 1.6))])


def sheet(cells, functions, blood, level, rows):
    px = np.zeros((CH * rows, CW * 4, 4), np.uint8)
    for name, (c, r) in cells.items():
        a = Art()
        if name in FACES: functions["head"](a, name)
        else: functions[name](a)
        ink = a.px[..., :3].max(2) < 40
        for m in [m for stage in (blood.get(name) or blood.get("head" if name in FACES else name, []))[:level] for m in stage]: a.put(m & (a.px[..., 3] > 0) & ~ink, BLOOD)
        px[r * CH + DY:r * CH + DY + H, c * CW + DX:c * CW + DX + W] = a.px
    return px


def write(here, name, cells, functions, blood, rows):
    for level, hp in ((0, "100HP"), (1, "67HP"), (2, "34HP")): write_png(here / f"{name}_drawings_{hp}.png", sheet(cells, functions, blood, level, rows))
    print("drew", name)
