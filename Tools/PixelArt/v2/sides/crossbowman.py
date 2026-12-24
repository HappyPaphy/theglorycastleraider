"""The Crossbowman from the other sides. blender -b --factory-startup -P crossbowman.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
M, D_, L = "56683f", "3d4b2c", "6f8252"
I, ID, IL, GLINT = "7b828a", "565c63", "a9b1b9", "d1d6db"
B, BD, BL = "6b4d33", "4a3422", "86643f"


def torso(a, v):
    p = trunk(v, 126, 200, 33, 3, 22); a.shape(p, M, D_, (8, 3), L, (-3, 0), lines=[(D_, [(x, 120), (x + (x - 156) * .03, 202)]) for x in range(128, 190, 9)]); i = erode(poly(p), 2)
    pts = {45: [(140, 126), (184, 178)], 90: [(152, 126), (166, 190)], 135: [(172, 126), (134, 178)], 180: [(179, 126), (130, 182)]}[v]
    a.put(i & tube(pts, [4.6, 4.6], False), K); a.put(i & tube(pts, [2.8, 2.8], False), B)


def skirt(a, v):
    k = half(v, 29, 20)
    a.shape([(156 - k, 180, 0), (156 + k, 180, 0), (157 + k, 190), (161 + k, 206), (165 + k, 219, 0), (156, 221), (147 - k, 219, 0), (151 - k, 206), (155 - k, 190)], M, D_, (8, 3), L, (-3, 0), lines=[(D_, [(x, 190), (x + (x - 156) * .16, 222)]) for x in range(130, 190, 9)])
    belt(a, v, "3c3125", "292621", 184, 194, 32, 23, (IL, I))


def cap(a, v):
    if v == 90: p = [(133, 104, 0), (131, 90), (138, 72), (153, 62), (168, 65), (178, 76), (182, 92, 0), (168, 90), (156, 93), (146, 106, 0)]
    elif v == 45: p = [(133, 101, 0), (133, 84), (140, 69), (155, 61), (171, 65), (182, 77), (186, 94, 0), (176, 88), (164, 89), (152, 96), (145, 104, 0)]
    else: p = [(131, 106, 0), (131, 84), (140, 67), (156, 61), (172, 67), (181, 84), (181, 106, 0), (168, 110), (156, 111), (144, 110)]
    a.shape(p, I, ID, (7, 3), IL, (-4, -3), lines=[[({45: 168, 90: 170, 135: 150, 180: 156}[v], 62), ({45: 172, 90: 176, 135: 146, 180: 156}[v], 80), ({45: 173, 90: 179, 135: 148, 180: 156}[v], 110)]], marks=[(GLINT, oval(145, 77, 2.2, 3.6, 30))])


def stock(a, loaded=False):
    """his crossbow from its side, level, without the bow; its middle at (156, 150)"""
    f = lambda u, w: (116 + u, 150 - w); q = lambda *p: [(*f(x, y), 0) if s else f(x, y) for x, y, s in p]
    a.shape(q((-22, -9, 1), (-24, 6, 1), (6, 6, 0), (30, 6, 0), (112, 5, 1), (112, -5, 1), (40, -6, 0), (10, -7, 0)), B, BD, (0, 4), BL, (0, -2), lines=[[f(-14, 0), f(4, 1)], [f(44, 1), f(74, 1)]])
    a.shape(tube([f(34, -7), f(24, -15), f(8, -17)], [2.6, 2.6]), I, ID, (1, 1), ol=1); a.shape(tube([f(44, 5), f(48, 5)], [3.4, 3.4]), I, ID, (1, 1), ol=1)
    if loaded:
        a.shape(tube([f(42, 9), f(116, 9)], [2.2, 2.2], False), "d3c2a0", "9a8560", (0, 1), ol=1); a.shape([f(112, 4), f(130, 9), f(112, 14)], IL, I, (2, 2), GLINT, (-1, -1), ol=1)
    a.shape(tube([f(114, -6), f(127, 0), f(114, 5)], [2, 2, 2]), I, ID, (1, 1), ol=1)


def limbs(a):
    """the bow itself, seen from its front, with the string running back to the middle"""
    for s in (-1, 1): a.put(line([(156 + s * 52, 157), (156, 146)], 2, False), K); a.put(line([(156 + s * 52, 157), (156, 146)], 1, False), "e0d5bc")
    a.shape(tube([(100, 160), (124, 149), (156, 150), (188, 149), (212, 160)], [3.6, 5.2, 6.4, 5.2, 3.6]), I, ID, (2, 4), IL, (-1, -2))
    a.shape(box(150, 143, 163, 158), "c9b48a", "9a8560", (2, 2), lines=[[(150, 147), (163, 153)], [(150, 153), (163, 147)]])


def make(out):
    s = Sides("Crossbowman", out, (50, 30))
    s.person("5a4a3a", "3b3026", "5a4028", "453020")
    s.heads({k: k for k in KINDS}, lambda v, k: s.draw(coif, v, k if v < 135 else ""))
    s.body("torso", lambda v: s.draw(torso, v)); s.body("skirt", lambda v: s.draw(skirt, v), {45: 24, 90: 24, 135: 24, 180: 14}, 10); s.body("cap", lambda v: s.draw(cap, v), 19, 18); [s.parts[p].__setitem__("flat", ["head"]) for p in s.parts if p.startswith("cap@")]
    s.turn("loose_cap", z=0, near=18); s.turn("fist", "fistS"); s.turn("quiver", views=(45, 90)); s.turn("quiver", views=(135, 180), near=46, dx={135: -12, 180: 15}, dy=9)
    side = ("loaded", "cocked", "pull2", "pull1", "loose"); s.only((0,), *side, "aim", "shot")
    for d in side + ("aim", "shot"):
        aim = d in ("aim", "shot"); common = dict(bone="bow", drawing=d, group="crossbow", drawings=(None,))
        s.real("stock_" + d, s.draw(stock, d in ("loaded", "aim")), depth=40, thickness=5, anchor=[156, 150, 149, 191], turn=[0, -90, 0] if aim else [0, 0, 21.7], **common)
        s.real("limbs_" + d, s.draw(limbs), depth=98, thickness=4, anchor=[156, 150, 149, 191], scale=1.16, turn=[0, 0, 0] if aim else [0, 90, 21.7], **common)
    for b, m, yaw in (("bow", [0, 0, -8], -60), ("hand", [-25, 0, 18], 0), ("handS", [3, 0, -30], 0)): s.pose(90, b, move=m, yaw=yaw, like=["idle", 0], within=[45, 45])  # held forward
    for f in (8, 37): s.pose((45, 90, 135, 180), "bow", yaw=-94, anims=["shoot"], like=["shoot", f], within=[15, 15])  # raised and lowered with the front to the target, from the front both ways look the same
    return s


if __name__ == "__main__": main(make)
