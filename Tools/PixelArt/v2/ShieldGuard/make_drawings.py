"""Draws every part of the Shield Guard on its own, so nothing covers anything, plus the same sheet with blood.

blender -b --factory-startup -P make_drawings.py       (or Blender's own python)

Legs, kneeling legs and faces come from the Soldier's sheet. All numbers are pixels in a 312x312 cell like the Soldier's;
the cells of the sheet are 412x372, with the 312x312 in the middle.
"""
import sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent.parent / "Concepts/source")); sys.dont_write_bytecode = True
from draw import *

SOLDIER = "Soldier/PixelArt-Soldier_100HP.png"
CW, CH, DX, DY = 412, 372, 50, 30
SKIN, SKIN_D = "fad3ab", "c3a98e"
CLOTH, CLOTH_D, CLOTH_L = "8c7035", "6b5426", "a38747"
IRON, IRON_D, IRON_L, GLINT = "7b828a", "565c63", "a9b1b9", "d1d6db"
RED, RED_D, BONE, BONE_D = "8a3434", "672424", "cbbd9b", "a39674"
WOOD, WOOD_D, WOOD_L = "7e664d", "5a4632", "937a5e"
LEGS = {"41515f": "5a5148", "36495a": "4d453d", "2f3e4b": "3a342e"}
BLOOD = "ac3232"


def box(x0, y0, x1, y1): return poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], False)


def torso(a):
    a.shape([(130, 126), (124, 145), (127, 170), (127, 200, 0), (186, 200, 0), (186, 170), (188, 145), (182, 126)], CLOTH, CLOTH_D, (7, 3), CLOTH_L, (-3, 0),
            lines=[[(180, 152), (176, 160)], [(133, 158), (138, 166)], [(130, 174), (136, 178)], [(182, 172), (176, 178)], [(156, 142), (157, 184)]],
            marks=[("6b5426", box(152, 138, 154, 139))])


def legs(a): a.theirs(SOLDIER, (105, 192, 205, 268), colors=LEGS)


def skirt(a):
    a.shape([(128, 180, 0), (184, 180, 0), (184, 190), (189, 204), (193, 216, 0), (156, 217), (119, 216, 0), (122, 204), (128, 190)], CLOTH, CLOTH_D, (7, 3), CLOTH_L, (-3, 0),
            lines=[[(172, 196), (176, 212)], [(157, 196), (158, 214)], [(141, 196), (138, 212)], [(182, 198), (186, 212)], [(130, 198), (126, 212)]])
    a.shape([(125, 184, 0), (187, 184, 0), (187, 193, 0), (125, 193, 0)], "3c3125", "292621", (0, 3), marks=[("c3a98e", box(x, 187, x + 2, 189)) for x in range(130, 186, 6)])


def kneel(a):
    a.theirs(SOLDIER, (105, 236, 205, 272), colors=LEGS, cell=(0, 10))
    # the neck without a head
    a.shape([(137, 132, 0), (141, 128), (156, 126), (171, 128), (175, 132, 0), (171, 139), (156, 141), (141, 139)], "7c3131", "530e0e", (0, 3), marks=[("aa6a6a", oval(153, 131, 10, 1.6))])


def head(a, features, shift, at=(0, 0)):
    """mail coif with one of the Soldier's faces; features = the box around his eyes, nose and mouth"""
    a.shape([(156, 78), (137, 86), (132, 104), (131, 120), (123, 130), (136, 138), (156, 141), (176, 138), (189, 130), (181, 120), (180, 104), (175, 86)], "686868", "4a4a4a", (5, 4), "838383", (-3, -2),
            lines=[("4a4a4a", [(x, y), (x + 2, y + 1), (x + 4, y)]) for y in range(112, 138, 5) for x in range(127 + y % 2 * 3, 184, 7)])
    x = 156 + at[0]
    i = a.shape(oval(x, 104, 17.5, 18), SKIN, SKIN_D, (2, 2), marks=[(SKIN_D, box(130, 80, 182, 94))])
    cell, rect = features
    f = Art(); f.theirs(SOLDIER, rect, shift, cell=cell)
    rgb = f.px[..., :3].astype(int)
    drawn = (f.px[..., 3] > 0) & ~((rgb[..., 0] - rgb[..., 2] > 25) & (rgb[..., 1] > 100))  # without his skin
    a.px[i & drawn] = f.px[i & drawn]


CALM = ((0, 0), (149, 91, 177, 116))
ALERT = ((3, 2), (149, 92, 178, 118))
SHOUT = ((0, 7), (149, 96, 178, 123))
HURT = ((1, 4), (172, 99, 193, 126))


def hat(a):
    a.shape([(126, 90), (138, 84), (156, 82), (174, 84), (187, 90), (180, 96), (168, 94), (156, 93), (144, 94), (132, 96)], IRON, IRON_D, (4, 3), IRON_L, (0, -2))
    a.shape([(137, 86, 0), (139, 73), (147, 63), (156, 60), (166, 63), (174, 73), (176, 86, 0), (156, 89)], IRON, IRON_D, (7, 2), IRON_L, (-4, -3),
            lines=[[(156, 62), (157, 88)], [(166, 72), (169, 76)]], marks=[(GLINT, oval(146, 72, 2.2, 3.4, 30))])


RIM = [(90, 138, 0), (108, 130), (126, 127), (144, 130), (162, 138, 0), (163, 180), (160, 226, 0), (144, 240), (126, 247), (108, 240), (92, 226, 0), (89, 180)]


def shield(a):
    m = poly(RIM); a.shape(m, IRON, IRON_D, (3, 3), IRON_L, (-2, -2)); i = erode(m, 8)
    a.put(erode(m, 7), K); cx = 126; q = (XX < cx) ^ (YY < 186); d = i & ~move(i, -7, -4)
    for where, light, dark in ((q, RED, RED_D), (~q, BONE, BONE_D)): a.put(i & where, light); a.put(d & where, dark)
    a.put(i & line([(cx - 1, 100), (cx - 1, 260)], 2, False), K); a.put(i & line([(60, 185), (220, 185)], 2, False), K)
    for p in ([(98, 160), (112, 172)], [(100, 165), (108, 171)], [(138, 206), (150, 198)], [(102, 212), (114, 222)], [(146, 150), (152, 160)]): a.put(i & line(p), K)
    a.shape(oval(cx, 186, 12.5, 12.5), IRON, IRON_D, (4, 4), IRON_L, (-3, -3), marks=[(GLINT, oval(cx - 4, 181, 2.6, 1.8, -30))])
    for x, y in ((94, 146), (158, 146), (94, 220), (158, 220), (93, 184), (159, 184)): a.put(oval(x, y, 2.2), K); a.put(oval(x - 0.5, y - 0.5, 1.2), IRON_L)


def shield_back(a):
    m = poly(RIM); a.shape(m, IRON_D, "3a3e44", (3, 3)); i = erode(m, 5)
    a.put(i, WOOD); a.put(i & ~move(i, -6, -4), WOOD_D); a.put(i & ~move(i, 3, 3), WOOD_L)
    for x in (103, 118, 133, 148): a.put(i & line([(x, 120), (x, 250)], 1, False), K)
    for p in ([(109, 150), (111, 168)], [(125, 205), (124, 222)], [(141, 156), (142, 172)], [(96, 190), (97, 204)]): a.put(i & line(p), WOOD_D)
    for y in (150, 214): a.shape(box(93, y, 160, y + 9), "4c3420", "352415", (0, 3), ol=1, marks=[(IRON_L, oval(98, y + 4.5, 1.6) | oval(154, y + 4.5, 1.6))])


def weapon(a):
    a.shape([(203, 13, 0), (210, 30), (207, 46, 0), (199, 46, 0), (196, 30)], IRON_L, IRON, (4, 0), GLINT, (-2, -2), lines=[[(203, 18), (203, 42)]])
    a.shape(box(198, 43, 208, 53), IRON_D, "3a3e44", (2, 0))
    a.fist(203, 141, SKIN, SKIN_D, 0, 1.05)                      # around the shaft
    # the spear seen from its point: four facets around the tip, the socket behind them
    a.shape([(260, 37, 0), (270, 60), (260, 83, 0), (250, 60)], IRON, IRON_D, (0, 0)); i = erode(poly([(260, 37, 0), (270, 60), (260, 83, 0), (250, 60)]), 2)
    for part, c in ((XX < 260) & (YY < 60), GLINT), ((XX < 260) & (YY >= 60), IRON), ((XX >= 260) & (YY < 60), IRON_L), ((XX >= 260) & (YY >= 60), IRON_D): a.put(i & part, c)
    a.put(i & line([(260, 40), (260, 80)], 1, False), K); a.put(i & line([(250, 60), (270, 60)], 1, False), K); a.put(oval(260.5, 60.5, 2.2), "ffffff")
    a.fist(100, 141, SKIN, SKIN_D, 180, 1.05)                    # the hand in the strap of the shield


CELLS = {"torso": (0, 0), "legs": (1, 0), "skirt": (2, 0), "kneel": (3, 0), "calm": (0, 1), "alert": (1, 1), "shout": (2, 1), "hurt": (3, 1),
         "hurt_left": (0, 2), "hat": (1, 2), "shield": (2, 2), "weapon": (3, 2), "shield_back": (0, 3)}


def blood(name, level):
    """dried strokes like the ones in the Soldier's blood sheets; level 1 = 67% health, 2 = 34%"""
    P = lambda *p: poly(p, False)
    s = {
        "torso": [[P((128, 170), (134, 168), (148, 178), (150, 183), (143, 184), (131, 176)), P((170, 140), (176, 141), (180, 152), (182, 158), (177, 158), (173, 150))],
                  [P((146, 138), (158, 136), (164, 142), (163, 156), (158, 166), (153, 160), (154, 152), (147, 150))]],
        "legs": [[P((184, 220), (190, 221), (188, 232), (183, 240), (179, 238), (181, 228))], [P((128, 224), (134, 226), (138, 236), (135, 240), (130, 234))]],
        "skirt": [[P((133, 199), (139, 198), (142, 207), (136, 211))], [P((164, 197), (176, 199), (186, 208), (185, 213), (172, 211), (165, 205), (158, 202))]],
        "kneel": [[P((172, 252), (183, 250), (184, 262), (176, 265), (171, 260))], [P((128, 250), (136, 252), (138, 260), (130, 260))]],
        "hat": [[], [P((164, 66), (169, 68), (174, 80), (173, 84), (168, 82), (163, 73))]],
        "shield": [[P((136, 148), (142, 146), (147, 158), (145, 166), (140, 160)), oval(133, 152, 1.6), oval(149, 172, 1.8)],
                   [P((100, 196), (112, 192), (118, 200), (115, 214), (108, 224), (106, 210), (99, 206)), oval(98, 216, 2), oval(119, 222, 1.8), oval(104, 152, 2.4), oval(111, 147, 1.5)]],
        "weapon": [[], [P((203, 14), (207, 22), (209, 32), (204, 30), (200, 24)), P((260, 40), (266, 52), (266, 60), (259, 56), (254, 50))]],
    }
    face = [[P((140, 101), (145, 102), (152, 111), (150, 114), (144, 109)), P((168, 105), (171, 106), (168, 114), (165, 114))],
            [P((143, 92), (156, 89), (158, 93), (150, 96), (146, 100), (142, 98)), P((146, 117), (153, 118), (166, 116), (162, 121), (150, 121)), P((136, 118), (141, 122), (139, 131), (134, 128))]]
    marks = s.get(name) or (face if name in ("calm", "alert", "shout", "hurt", "hurt_left") else [[], []])
    return [m for stage in marks[:level] for m in stage]


def scratches(a, level):
    """the shield takes the blows for him: deeper cuts in every version"""
    i = erode(poly(RIM), 8)
    for p in ([(134, 138), (152, 152)], [(136, 141), (148, 150)], [(96, 176), (112, 166)])[:3 if level else 0] + ([(130, 200), (152, 222)], [(131, 204), (146, 219)], [(99, 226), (120, 208)], [(108, 138), (118, 160)])[:4 if level > 1 else 0]:
        a.put(i & line(p), K)


def sheet(level):
    px = np.zeros((CH * 4, CW * 4, 4), np.uint8)
    for name, (c, r) in CELLS.items():
        a = Art()
        if name in ("calm", "alert", "shout", "hurt", "hurt_left"):
            f, shift = {"calm": (CALM, (-6, 0)), "alert": (ALERT, (-6, -2)), "shout": (SHOUT, (-6, -5)), "hurt": (HURT, (-21, -7)), "hurt_left": (HURT, (-21, -7))}[name]
            head(a, f, shift)
            if name == "hurt_left": a.px = a.px[:, ::-1].copy(); a.px = np.roll(a.px, 1, 1)
        else: globals()[name](a)
        if name == "shield": scratches(a, level)
        ink = a.px[..., :3].max(2) < 40
        for m in blood(name, level): a.put(m & (a.px[..., 3] > 0) & ~ink, BLOOD)
        px[r * CH + DY:r * CH + DY + H, c * CW + DX:c * CW + DX + W] = a.px
    return px


if __name__ == "__main__":
    for level, name in ((0, "100HP"), (1, "67HP"), (2, "34HP")): write_png(HERE / f"ShieldGuard_drawings_{name}.png", sheet(level)); print("drew", name)
