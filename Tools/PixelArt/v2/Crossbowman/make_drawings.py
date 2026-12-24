"""Draws every part of the Crossbowman on its own, with three looks (healthy, 67%, 34%), and the bolt that flies in the game.
blender -b --factory-startup -P make_drawings.py"""
import sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent)); sys.dont_write_bytecode = True
from people_draw import *

M, D, L = "56683f", "3d4b2c", "6f8252"
I, ID, IL, GLINT = "7b828a", "565c63", "a9b1b9", "d1d6db"
B, BD, BL = "6b4d33", "4a3422", "86643f"
LEGS = {"47331e": "5a4028", "3c2915": "453020", "41515f": "5a4a3a", "36495a": "4e4032", "2f3e4b": "3b3026"}


def t(u, v): return (112 + u * 0.93 - v * 0.37, 206 - u * 0.37 - v * 0.93)  # along the crossbow, across it: the same numbers in motions
def q(*p): return [(*t(u, v), *([0] if s else [])) for u, v, s in p]


def torso(a):
    a.shape([(130, 126), (123, 145), (126, 170), (126, 200, 0), (186, 200, 0), (186, 170), (189, 145), (182, 126)], M, D, (8, 3), L, (-3, 0), lines=[(D, [(x, 120), (x + (x - 156) * 0.03, 202)]) for x in range(128, 190, 9)])
    a.shape(tube([(133, 128), (158, 158), (184, 184)], [3.6, 3.6]), B, BD, (2, 2), ol=1)


def skirt(a):
    a.shape([(127, 180, 0), (185, 180, 0), (186, 190), (190, 206), (194, 219, 0), (156, 221), (118, 219, 0), (121, 206), (127, 190)], M, D, (8, 3), L, (-3, 0), lines=[(D, [(x, 190), (x + (x - 156) * 0.12, 222)]) for x in range(128, 190, 9)] + [[(156, 196), (156, 220)]])
    a.shape(box(124, 184, 188, 194), "3c3125", "292621", (0, 3)); a.shape(box(150, 182, 163, 196), IL, I, (2, 2), marks=[(K, box(154, 186, 159, 191))])


def quiver(a):
    for x, y in ((118, 88), (125, 84), (112, 94)):
        a.shape(tube([(x, y), (x + 13, y + 36)], [2.6, 2.6], False), "b99e83", "7e664d", (1, 0), ol=1); a.shape([(x - 5, y - 6), (x + 2, y - 8), (x + 8, y + 7), (x + 1, y + 9)], "8a3434", "672424", (2, 1), ol=1)
    a.shape([(112, 104, 0), (131, 97, 0), (146, 156, 0), (130, 162, 0)], B, BD, (4, 2), BL, (-2, 0))


def legs_(a): legs(a, LEGS)
def kneel(a): kneel_legs(a, LEGS); neck(a)


def head(a, kind):
    a.shape([(156, 78), (137, 86), (132, 104), (131, 120), (120, 131), (136, 141), (156, 145), (176, 141), (192, 131), (181, 120), (180, 104), (175, 86)], "686868", "4a4a4a", (5, 4), "838383", (-3, -2),
            lines=[("4a4a4a", [(x, y), (x + 2, y + 1), (x + 4, y)]) for y in range(112, 143, 5) for x in range(125 + y % 2 * 3, 188, 7)])
    face(a, kind, 93)


def cap(a):
    a.shape([(134, 96, 0), (135, 80), (142, 67), (156, 61), (170, 67), (178, 80), (179, 96, 0), (168, 90), (156, 88), (144, 90)], I, ID, (7, 3), IL, (-4, -3), lines=[[(156, 63), (157, 87)]],
            marks=[(GLINT, oval(145, 75, 2.2, 3.6, 30))] + [("3a3e44", oval(x, y, 1.3)) for x, y in ((140, 90), (148, 86), (165, 86), (173, 90))])


BOW = [t(82, 56), t(98, 34), t(107, 6), t(100, -22), t(86, -44)]


def bolt(a, f, u=0):  # f places a point (along, across) of a bolt that is 94 long
    a.shape(tube([f(u, 0), f(u + 80, 0)], [2.2, 2.2], False), "d3c2a0", "9a8560", (0, 1), ol=1)
    a.shape([f(u + 76, -5), f(u + 94, 0), f(u + 76, 5)], IL, I, (2, 2), GLINT, (-1, -1), ol=1); a.shape([f(u + 2, -1), f(u + 12, 0), (*f(u + 12, 7), 0), (*f(u, 7), 0)], "8a3434", "672424", (2, 1), ol=1)


def crossbow(a, pull, loaded=False):
    """from its side and a bit from above; pull = where the string is held: 84 loose, 46 on the nut"""
    a.shape(q((-22, -9, 1), (-24, 6, 1), (6, 6, 0), (30, 6, 0), (112, 5, 1), (112, -5, 1), (40, -6, 0), (10, -7, 0)), B, BD, (0, 4), BL, (0, -2), lines=[[t(-14, 0), t(4, 1)], [t(44, 1), t(74, 1)]])
    a.shape(tube([t(34, -7), t(24, -15), t(8, -17)], [2.6, 2.6]), I, ID, (1, 1), ol=1)  # trigger lever
    a.shape(tube([t(44, 1), t(48, 1)], [3.4, 3.4]), I, ID, (1, 1), ol=1)  # the nut
    if loaded: bolt(a, lambda u, v: t(40 + u, 8 + v))
    for end in (BOW[0], BOW[-1]): a.put(tube([end, t(pull, 7)], [2.4, 2.4], False), K)
    for end in (BOW[0], BOW[-1]): a.put(tube([end, t(pull, 7)], [1.2, 1.2], False), "e0d5bc")
    a.shape(tube(BOW, [3.4, 5, 6.4, 5, 3.4]), I, ID, (3, 2), IL, (-2, -2)); a.shape(tube([t(98, 8), t(110, 0)], [4.4, 4.4]), "c9b48a", "9a8560", (2, 2), lines=[[t(98, 3), t(104, 10)], [t(104, 0), t(110, 6)]])
    a.shape(tube([t(114, -6), t(127, 0), t(114, 5)], [2, 2, 2]), I, ID, (1, 1), ol=1)  # stirrup


def loaded(a): crossbow(a, 46, True)
def cocked(a): crossbow(a, 46)
def pull2(a): crossbow(a, 58)
def pull1(a): crossbow(a, 71)
def loose(a): crossbow(a, 84)


def front(a, shot=False):
    """aimed at you: its middle at (156, 150)"""
    for s in (-1, 1): a.put(line([(156 + s * 52, 157), (156, 145 if not shot else 153)], 2, False), K); a.put(line([(156 + s * 52, 157), (156, 145 if not shot else 153)], 1, False), "e0d5bc")
    a.shape(box(147, 142, 166, 163), B, BD, (4, 4), BL, (-3, -2))
    a.shape(tube([(100, 160), (124, 148), (156, 150), (188, 148), (212, 160)], [3.6, 5.2, 6.6, 5.2, 3.6]), I, ID, (2, 4), IL, (-1, -2))
    a.shape(box(150, 143, 163, 158), "c9b48a", "9a8560", (2, 2), lines=[[(150, 147), (163, 153)], [(150, 153), (163, 147)]])
    a.shape([(150, 160, 0), (148, 172), (156, 177), (165, 172), (163, 160, 0), (159, 162, 0), (160, 169), (156, 172), (152, 169), (153, 162, 0)], I, ID, (1, 1), ol=1)
    if shot: return
    a.shape([(156.5, 131, 0), (165, 141, 0), (156.5, 151, 0), (148, 141, 0)], I, ID, (0, 0)); i = erode(poly([(156.5, 131, 0), (165, 141, 0), (156.5, 151, 0), (148, 141, 0)]), 2)
    for part, c in ((XX < 156) & (YY < 141), GLINT), ((XX < 156) & (YY >= 141), I), ((XX >= 156) & (YY < 141), IL), ((XX >= 156) & (YY >= 141), ID): a.put(i & part, c)


def aim(a): front(a)
def shot(a): front(a, True)


def things(a):
    a.fist(60, 60, SKIN, SKIN_D, -30, 1.0); a.fist(110, 60, SKIN, SKIN_D, 20, 1.0)
    bolt(a, lambda u, v: (60 + u, 120 - v))   # one bolt in his hand, held at (90, 120)
    for s in (-1, 1): a.put(line([(156 + s * 14, 200), (156 + s * 30, 196)], 2, False), K); a.put(line([(156 + s * 12, 190), (156 + s * 24, 178)], 2, False), K); a.put(line([(156 + s * 12, 212), (156 + s * 24, 222)], 2, False), K)  # the shot


CELLS = {"torso": (0, 0), "legs": (1, 0), "skirt": (2, 0), "kneel": (3, 0), "calm": (0, 1), "alert": (1, 1), "shout": (2, 1), "hurt": (3, 1),
         "quiver": (0, 2), "cap": (1, 2), "things": (2, 2), "aim": (3, 2), "loaded": (0, 3), "cocked": (1, 3), "pull2": (2, 3), "pull1": (3, 3), "loose": (0, 4), "shot": (1, 4)}
MARKS = {
    "torso": [[P((128, 170), (134, 168), (148, 178), (150, 183), (143, 184), (131, 176))], [P((172, 142), (179, 143), (184, 156), (180, 164), (174, 154)), P((146, 146), (154, 144), (156, 152), (149, 154))]],
    "legs": [[P((184, 220), (190, 221), (188, 232), (183, 240), (179, 238), (181, 228))], [P((128, 224), (134, 226), (138, 236), (135, 240), (130, 234))]],
    "skirt": [[P((132, 200), (138, 199), (141, 210), (135, 214))], [P((164, 198), (176, 200), (186, 209), (185, 215), (172, 213), (165, 206))]],
    "kneel": [[P((172, 252), (183, 250), (184, 262), (176, 265), (171, 260))], [P((128, 250), (136, 252), (138, 260), (130, 260))]],
    "head": [FACE_BLOOD[0], FACE_BLOOD[1] + [P((134, 124), (140, 126), (138, 134), (130, 132))]],
    "cap": [[], [P((164, 66), (169, 68), (174, 80), (173, 88), (168, 86), (163, 73))]],
}


def bolt_sheet():
    a = Art(); bolt(a, lambda u, v: (4 + u, 10 - v)); return a.px[:20, :104]


if __name__ == "__main__":
    write(HERE, "Crossbowman", CELLS, {**globals(), "legs": legs_}, MARKS, 5)
