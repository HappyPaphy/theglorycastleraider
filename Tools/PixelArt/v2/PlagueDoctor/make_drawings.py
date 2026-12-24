"""Draws every part of the Plague Doctor on its own, so nothing covers anything, plus the same sheet with blood and cracked lenses,
and the bottle, cloud and shards that the game throws around (PlagueDoctor_poison.png).

blender -b --factory-startup -P make_drawings.py       (or Blender's own python)

The legs come from the Soldier's sheet. All numbers are pixels in a 312x312 cell like the Soldier's;
the cells of the sheet are 412x372, with the 312x312 in the middle.
"""
import sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent.parent / "Concepts/source")); sys.dont_write_bytecode = True
from draw import *

SOLDIER = "Soldier/PixelArt-Soldier_100HP.png"
CW, CH, DX, DY = 412, 372, 50, 30
COAT, COAT_D, COAT_L = "51475c", "3a3344", "665a73"
CAPE, CAPE_D, CAPE_L = "3f3849", "2c2734", "534a60"
GLOVE, GLOVE_D = "6b4d33", "4a3422"
MASK, MASK_D, MASK_L = "d8c59c", "a8946a", "ece0bf"
HAT, HAT_D, HAT_L = "3b3230", "2a2322", "4d4240"
BRASS, BRASS_D = "b99e83", "7e664d"
POISON, POISON_D, POISON_L, SHINE = "8fae3a", "66802a", "b3cf5a", "cfe08a"
GLASS, GLASS_D = "bcd0b4", "8fa58a"
LEGS = {"47331e": "4a3a30", "3c2915": "382b24", "41515f": "3a3344", "36495a": "3a3344", "2f3e4b": "2c2734"}
BLOOD = "ac3232"


def box(x0, y0, x1, y1): return poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], False)


def torso(a):
    a.shape([(131, 124), (122, 140), (122, 165), (125, 185), (125, 202, 0), (187, 202, 0), (187, 185), (190, 165), (190, 140), (181, 124)], COAT, COAT_D, (9, 3), COAT_L, (-3, 0),
            lines=[[(156, 150), (157, 200)], [(133, 164), (139, 172)], [(180, 158), (174, 166)], [(178, 172), (174, 178)]])
    a.shape(tube([(181, 131), (160, 160), (131, 189)], [3.6, 3.6], False), GLOVE, ol=1, marks=[(BRASS, oval(160, 160, 2.4))])


def legs(a): a.theirs(SOLDIER, (105, 192, 205, 268), colors=LEGS)


BUTTONS = [(BRASS, oval(152, y, 1.7)) for y in (203, 215, 227, 238)]


def coatL(a):  # the front of the coat is open below the belt: this half lies on top
    a.shape([(125, 180, 0), (160, 180, 0), (160, 214), (161, 244, 0), (149, 242), (136, 246), (123, 243), (109, 243), (116, 215), (123, 194)], COAT, COAT_D, (5, 3), COAT_L, (-3, 0),
            lines=[[(134, 198), (129, 220), (125, 242)], [(144, 200), (142, 225), (143, 241)], [(127, 206), (124, 218)]], marks=BUTTONS)


def coatR(a):
    a.shape([(153, 180, 0), (187, 180, 0), (189, 194), (196, 215), (203, 242), (189, 244), (177, 242), (164, 245), (153, 243, 0)], COAT, COAT_D, (8, 3),
            lines=[[(170, 198), (173, 220), (172, 241)], [(181, 200), (186, 222), (189, 242)], [(163, 206), (164, 222)]])


def coat_back(a):
    a.shape([(126, 184, 0), (186, 184, 0), (192, 212), (197, 236), (184, 234), (170, 237), (156, 234), (142, 237), (128, 234), (115, 236), (120, 212)], CAPE_D, "211d28", (6, 3),
            lines=[[(140, 204), (137, 234)], [(158, 204), (159, 232)], [(174, 204), (177, 234)]])


def belt(a):
    a.shape(box(121, 183, 191, 193), "3c3125", "292621", (0, 3))
    a.shape(box(150, 181, 163, 195), BRASS, BRASS_D, (2, 2), marks=[(K, box(154, 186, 159, 190))])


def vials(a):
    a.shape(box(166, 189, 189, 193), GLOVE, ol=1)
    for x, c, d in ((172, POISON, POISON_D), (183, "b5652c", "8a4a1f")):
        a.shape(oval(x, 202, 5.6, 6.4), c, d, (2, 2), marks=[("e0ccaa", oval(x - 2, 200, 1.2))])
        a.shape(box(x - 3, 190, x + 3, 198), BRASS, BRASS_D, (2, 0), ol=1)


def satchel(a):
    a.shape([(114, 190), (131, 188), (140, 192), (141, 212), (136, 218), (116, 217), (111, 210)], GLOVE, GLOVE_D, (3, 4), "7f5d3f", (-2, -2),
            lines=[[(112, 200), (126, 205), (141, 200)], [(116, 212), (136, 213)]], marks=[(BRASS, oval(126, 206, 2.4))])


def cape(a):
    a.shape([(140, 116), (126, 124), (115, 141), (118, 152), (129, 150), (138, 158), (148, 153), (157, 161), (166, 153), (175, 158), (184, 150), (195, 152), (198, 141), (187, 124), (172, 116)],
            CAPE, CAPE_D, (6, 4), CAPE_L, (-3, -2), lines=[[(130, 130), (126, 143)], [(143, 134), (140, 150)], [(171, 134), (174, 150)], [(184, 130), (189, 144)]])


def head(a, lens="7c3131", shine="d98a7a"):
    a.shape([(156, 78), (139, 84), (134, 102), (137, 118), (143, 126), (156, 130), (169, 126), (175, 118), (179, 102), (173, 84)], CAPE, CAPE_D, (4, 3), CAPE_L, (-2, 0))
    a.shape([(156, 84), (144, 89), (141, 102), (144, 114), (156, 119), (168, 114), (172, 102), (168, 89)], MASK, MASK_D, (4, 3), lines=[(MASK_D, [(156, 88), (156, 95)])])
    for x in (142, 170): a.put(line([(x, 100), (x + (-5 if x < 156 else 5), 99)], 3, False), GLOVE_D)  # the strap
    for x in (148, 166):
        a.shape(oval(x, 100, 7.2, 7.2), "8d7a5c", "5f4d38", (2, 2)); a.put(oval(x, 100, 4.3), K); a.put(oval(x, 100, 3.6), lens)
        if shine: a.put(oval(x - 1.3, 98.5, 1.5), shine)


def head_dark(a): head(a, "3a1a1a", None)


def beak(a):
    a.shape([(150, 101), (158, 98), (166, 102), (167, 112), (161, 124), (151, 137), (139, 147), (133, 150, 0), (135, 142), (140, 131), (145, 118)], MASK, MASK_D, (4, 3), MASK_L, (-2, -1),
            lines=[[(162, 104), (160, 115), (151, 129), (140, 143)], [(150, 114), (155, 116)], [(146, 124), (150, 126)]], marks=[(BRASS_D, oval(156, 109, 1.2) | oval(153, 120, 1.2) | oval(148, 129, 1.2))])


def hat(a):
    a.shape([(120, 88), (136, 82), (156, 80), (177, 82), (193, 88), (186, 93), (172, 92), (156, 91), (140, 92), (127, 93)], HAT, HAT_D, (3, 3), HAT_L, (0, -2))
    a.shape([(139, 86, 0), (141, 70), (146, 61), (156, 59), (167, 61), (172, 70), (174, 86, 0), (156, 88)], HAT, HAT_D, (6, 2), HAT_L, (-3, -2), lines=[[(147, 66), (150, 72)], [(163, 64), (160, 70)]])
    a.shape([(139, 78), (156, 81), (174, 78), (175, 86), (156, 89), (138, 86)], "7c3131", "581313", (5, 2), ol=1)


def kneel(a):  # the coat over his knees, spread on the floor, and the neck without a head
    a.shape([(125, 180, 0), (187, 180, 0), (191, 198), (200, 214), (204, 234, 0), (190, 236), (174, 233), (157, 236), (140, 233), (124, 236), (108, 234, 0), (112, 214), (121, 198)], COAT, COAT_D, (8, 4), COAT_L, (-3, -1),
            lines=[[(156, 194), (155, 214), (157, 235)], [(136, 200), (125, 214), (122, 230)], [(176, 200), (187, 214), (190, 230)], [(139, 212), (146, 222), (144, 232)], [(173, 212), (167, 222), (169, 232)]],
            marks=[(BRASS, oval(152, y, 1.7)) for y in (202, 213, 224)])
    a.shape([(137, 128, 0), (141, 122), (156, 119), (171, 122), (175, 128, 0), (171, 137), (156, 140), (141, 137)], CAPE, CAPE_D, (2, 3))
    a.shape(oval(156, 125, 12, 4.5), "7c3131", "530e0e", (0, 2), marks=[("aa6a6a", oval(154, 124, 6, 1.4))])


def flask(a, x, bubbles):
    a.shape(oval(x, 103, 12.5, 12.5), POISON, POISON_D, (4, 4), POISON_L, (-3, -2),
            marks=[(GLASS, box(x - 15, 88, x + 15, 97) & oval(x, 103, 10.5)), (SHINE, oval(x - 4, 97.5, 1.8, 3.2, 30))] + [(SHINE, oval(x + dx, y, r)) for dx, y, r in bubbles])
    a.shape(box(x - 4, 82, x + 4, 93), GLASS, GLASS_D, (3, 0)); a.shape([(x - 5, 76, 0), (x + 5, 76, 0), (x + 4, 84, 0), (x - 4, 84, 0)], BRASS, BRASS_D, (3, 0))


BUBBLES = [((4, 105, 1.4), (0, 110, 1.2)), ((3, 101, 1.6), (-3, 108, 1.2), (5, 109, 1)), ((-1, 104, 1.5), (5, 106, 1.2), (1, 99, 1))]


def splat(a, x, y, s):
    """poison that hits something: a ragged star"""
    pts = [(x + s * r * np.cos(t), y + s * r * np.sin(t)) for t, r in zip(np.linspace(0, 2 * np.pi, 16, endpoint=False), (21, 12, 24, 11, 19, 12, 25, 13, 20, 11, 26, 12, 18, 11, 22, 13))]
    a.shape(pts, POISON, POISON_D, (4, 4), POISON_L, (-3, -3), marks=[(SHINE, oval(x - 5 * s, y - 5 * s, 3 * s, 2 * s, -30))])


def things(a):
    for x, b in zip((60, 100, 140), BUBBLES): flask(a, x, b)
    a.fist(60, 150, GLOVE, GLOVE_D, 0, 1.0)      # the raised hand
    a.fist(100, 150, GLOVE, GLOVE_D, 70, 0.95)   # the hand on the satchel
    splat(a, 220, 100, 1.0); splat(a, 220, 180, 0.72)


CELLS = {"torso": (0, 0), "legs": (1, 0), "coatL": (2, 0), "coatR": (3, 0), "head": (0, 1), "head_dark": (1, 1), "beak": (2, 1), "hat": (3, 1),
         "cape": (0, 2), "kneel": (1, 2), "belt": (2, 2), "vials": (3, 2), "satchel": (0, 3), "coat_back": (1, 3), "things": (2, 3)}


def blood(name, level):
    """dried strokes like the ones in the Soldier's blood sheets; level 1 = 67% health, 2 = 34%"""
    P = lambda *p: poly(p, False)
    marks = {
        "torso": [[P((128, 168), (134, 166), (147, 176), (150, 182), (143, 183), (131, 175))], [P((168, 158), (176, 160), (182, 172), (183, 182), (177, 180), (171, 170))]],
        "coatL": [[P((133, 206), (139, 205), (143, 218), (137, 222))], [P((116, 226), (124, 223), (128, 232), (126, 240), (118, 238)), P((147, 222), (150, 222), (150, 236), (146, 234))]],
        "coatR": [[P((178, 212), (184, 214), (187, 228), (182, 230))], [P((164, 204), (174, 206), (178, 216), (172, 220), (165, 214)), P((166, 232), (172, 230), (175, 238), (168, 240))]],
        "kneel": [[P((130, 206), (138, 204), (143, 216), (136, 220))], [P((168, 206), (180, 208), (186, 220), (178, 224), (170, 216)), P((114, 224), (122, 222), (124, 231), (116, 231))]],
        "cape": [[P((174, 128), (180, 129), (184, 142), (180, 148), (175, 140))], [P((131, 128), (142, 126), (144, 136), (139, 146), (132, 140)), P((152, 140), (160, 142), (160, 154), (155, 152))]],
        "head": [[P((166, 106), (171, 106), (169, 113), (164, 116))], [P((144, 87), (152, 86), (151, 93), (145, 95)), P((143, 108), (148, 109), (150, 116), (145, 114))]],
        "beak": [[P((157, 113), (163, 112), (160, 122), (155, 126))], [P((143, 126), (149, 128), (146, 137), (139, 143), (138, 137)), P((152, 101), (160, 100), (163, 105), (154, 107))]],
        "hat": [[], [P((164, 62), (169, 66), (171, 77), (166, 77), (162, 69))]],
        "satchel": [[], [P((116, 192), (124, 191), (126, 199), (118, 199))]],
    }.get("head" if name == "head_dark" else name, [[], []])
    return [m for stage in marks[:level] for m in stage]


def cracks(a, level):
    """his lenses take the blows: first one, then both"""
    for pts in ([[(163, 97), (166, 100), (165, 103)], [(166, 100), (169, 99)]] if level else []) + ([[(145, 98), (148, 101), (151, 99)], [(148, 101), (147, 104)]] if level > 1 else []):
        a.put(line(pts, 1, False) & (oval(148, 100, 3.6) | oval(166, 100, 3.6)), "e8ddd0")


def sheet(level):
    px = np.zeros((CH * 4, CW * 4, 4), np.uint8)
    for name, (c, r) in CELLS.items():
        a = Art(); globals()[name](a)
        ink = a.px[..., :3].max(2) < 40
        lens = oval(148, 100, 7) | oval(166, 100, 7) if name.startswith("head") else np.zeros((H, W), bool)
        for m in blood(name, level): a.put(m & (a.px[..., 3] > 0) & ~ink & ~lens, BLOOD)
        if name.startswith("head"): cracks(a, level)
        px[r * CH + DY:r * CH + DY + H, c * CW + DX:c * CW + DX + W] = a.px
    return px


# ---- what the game shows by itself: the flying bottle, three puffs of the cloud, two shards and the pool on the floor ----

def puff(a, x, y, s, lobes):
    m = np.zeros((H, W), bool)
    for dx, dy, r in lobes: m |= oval(x + dx * s, y + dy * s, r * s)
    i = a.shape(m, "8aa348", "647a34", (4, 5), "adc163", (-4, -5))
    for dx, dy, r in lobes[:3]: a.put(i & (oval(x + dx * s, y + dy * s, r * s) & ~oval(x + dx * s - 1.5, y + dy * s - 1.5, r * s)) & (YY > y - 4 * s), "647a34")


def poison():
    a = Art(); flask(a, 20, BUBBLES[0]); a.px = np.roll(a.px, -72, 0)
    puff(a, 70, 28, 1.0, ((0, 0, 16), (-15, 5, 11), (15, 4, 12), (-6, -9, 11), (9, -8, 10)))
    puff(a, 135, 28, 1.0, ((0, 2, 15), (-14, -1, 11), (14, 6, 10), (4, -10, 11), (-6, 9, 10)))
    puff(a, 195, 28, 0.8, ((0, 0, 15), (-12, 4, 11), (12, 2, 12), (2, -9, 11)))
    a.shape([(228, 14, 0), (240, 20, 0), (232, 30, 0)], GLASS, GLASS_D, (2, 2)); a.shape([(246, 16, 0), (254, 14, 0), (257, 28, 0), (249, 24, 0)], POISON_L, POISON_D, (2, 2))
    a.shape([(6, 92), (20, 78), (44, 80), (62, 70), (86, 76), (108, 74), (118, 90), (108, 106), (114, 122), (92, 132), (70, 128), (48, 138), (26, 128), (18, 112)], POISON, POISON_D, (4, 4), POISON_L, (-3, -3),
            marks=[(SHINE, oval(38, 92, 5, 3) | oval(84, 88, 3, 2) | oval(60, 114, 4, 2.4) | oval(92, 116, 2.4))])
    return a.px[:144, :264]


if __name__ == "__main__":
    for level, name in ((0, "100HP"), (1, "67HP"), (2, "34HP")): write_png(HERE / f"PlagueDoctor_drawings_{name}.png", sheet(level)); print("drew", name)
    write_png(HERE / "PlagueDoctor_poison.png", poison()); print("drew poison")
