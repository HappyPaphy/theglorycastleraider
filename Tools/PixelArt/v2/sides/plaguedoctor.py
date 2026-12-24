"""The Plague Doctor from the other sides. blender -b --factory-startup -P plaguedoctor.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
COAT, COAT_D, COAT_L = "51475c", "3a3344", "665a73"
CAPE, CAPE_D, CAPE_L = "3f3849", "2c2734", "534a60"
MASK, MASK_D, MASK_L, BRASS_D = "d8c59c", "a8946a", "ece0bf", "7e664d"


def torso(a, v):
    a.shape(trunk(v, 124, 202, 34, 3, 23), COAT, COAT_D, (9, 3), COAT_L, (-3, 0), lines=[[(156 + x, 158), (156 + x * .9, 172)] for x in (-20, 17)] + [[(156 + {45: 14, 90: 2, 135: -10, 180: 0}[v], 150), (156 + {45: 14, 90: 2, 135: -10, 180: 0}[v], 200)]])
    i = erode(poly(trunk(v, 124, 202, 34, 3, 23)), 2); pts = {45: [(184, 131), (134, 189)], 90: [(158, 126), (146, 190)], 135: [(134, 131), (182, 189)], 180: [(131, 131), (181, 189)]}[v]
    a.put(i & tube(pts, [4.6, 4.6], False), K); a.put(i & tube(pts, [2.8, 2.8], False), "6b4d33")


def coat(a, v):
    robe(a, v, COAT, COAT_D, COAT_L, 180, 243)
    if v == 45: a.put(line([(173, 184), (176, 210), (181, 243)], 1), K); [a.put(oval(168 + n * 1.4, 203 + 12 * n, 1.7), "b99e83") for n in range(4)]


def head(a, v, lens="7c3131", shine="d98a7a"):
    m = 156 + {45: 1, 90: -2, 135: -1, 180: 0}[v]
    if v == 90:
        a.shape([(152, 85, 0), (178, 87), (182, 100), (180, 118, 0), (154, 120, 0)], MASK, MASK_D, (3, 3))
    a.shape([(m, 78), (m - 18, 84), (m - 23, 102), (m - 20, 118), (m - 13, 127), (m, 131), (m + 13, 127), (m + 19, 118), (m + 23, 102), (m + 17, 84)] if v != 90 else [(154, 78), (136, 84), (131, 102), (134, 118), (142, 127), (154, 131), (166, 126), (164, 114), (161, 102), (165, 88), (164, 81)], CAPE, CAPE_D, (4, 3), CAPE_L, (-2, 0),
            lines=[[(156, 80), (157, 128)], [(142, 96), (143, 116)], [(171, 96), (170, 116)]] if v > 90 else [])
    if v == 45: a.shape([(168, 84), (156, 89), (153, 102), (156, 114), (168, 119), (178, 114), (181, 102), (177, 89)], MASK, MASK_D, (4, 3))
    for x in {45: (160, 175), 90: (173,)}.get(v, ()):
        a.put(line([(x - 8, 100), (x - 14, 99)], 3, False) & (a.px[..., 3] > 0), "4a3422")
        rx = 5.4 if x == 175 or v == 90 else 7
        a.shape(oval(x, 100, rx, 7.2), "8d7a5c", "5f4d38", (2, 2)); a.put(oval(x, 100, rx - 2.8, 4.3), K); a.put(oval(x, 100, rx - 3.4, 3.6), lens)
        if shine: a.put(oval(x - 1.3, 98.5, 1.5), shine)


def beak(a, v):
    p = {45: ([(166, 100), (174, 97), (181, 102), (184, 112), (184, 124), (180, 137), (173, 147), (167, 150, 0), (168, 141), (169, 130), (167, 116)], [[(177, 104), (178, 118), (174, 133), (170, 144)], [(168, 114), (172, 115)], [(169, 125), (173, 126)]]),
         90: ([(173, 101), (182, 99), (192, 105), (203, 116), (211, 130), (214, 144), (213, 150, 0), (207, 142), (198, 131), (186, 122), (174, 118)], [[(180, 107), (194, 117), (204, 130), (211, 145)], [(184, 121), (187, 117)], [(194, 128), (198, 124)]]),
         135: ([(164, 104), (178, 106), (187, 115), (193, 128), (194, 141, 0), (188, 132), (178, 124), (164, 122)], [[(178, 112), (186, 122), (191, 135)]])}[v]
    a.shape(p[0], MASK, MASK_D, (4, 3), MASK_L, (-2, -1), lines=p[1])


def make(out):
    s = Sides("PlagueDoctor", out, (50, 30))
    s.person("3a3344", "2c2734", "4a3a30", "382b24", kneel=False, leg=5); s.stump(25)
    s.only((0,), "head", "head_dark", "beak", "beak_hatless", "coatL", "coatR", "coat_back", "kneel")
    for v in VIEWS:
        for n, k in (("head", "calm"), ("head_dark", "dark")): s.add("head", v, s.draw(head, v, *(("3a1a1a", None) if k == "dark" else ())), bone="head", drawing=k, depth=13, thickness=15, flat=["head"])
        if v < 180:
            for k in ("on", "hatless"): s.add("beak", v, s.draw(beak, v), bone="beak", drawing=k, switch="helmet", depth=30 if v < 135 else -6, thickness=7, flat=["head"])
        s.add("kneel", v, s.draw(robe_kneel, v, COAT, COAT_D, COAT_L), bone="hips", drawing="kneel", depth=6, thickness=14)
    s.skirts("coatL", "coatR", ("coatL", "coatR"), lambda v: s.draw(coat, v))
    s.body("torso", lambda v: s.draw(torso, v), 0, 12); s.body("belt", lambda v: s.draw(belt, v, "3c3125", "292621", 183, 193, 35, 25, ("b99e83", "7e664d")), 27, 5)
    s.body("cape", lambda v: s.draw(cape, v, CAPE, CAPE_D, CAPE_L, 116, 161, 42, 31, 8), 14, 10)
    s.turn("hat", z=0, near=19, flat=["head"]); s.turn("loose_hat", z=0, near=19); s.turn("flask1", "flask2", "flask3", "toss1", "second1", "fist", "fistS", "splat1", "splat2"); s.turn("vials", "vials2", "satchel", pull=.85)
    s.pose(90, "hand", move=[0, 6, 56], like=["idle", 0], within=[60, 70]); s.pose(135, "hand", move=[18, 0, 0]); s.pose(45, "hand", move=[14, 0, 0])
    s.pose(45, "handS", move=[-34, -14, -34], anims=["kicked"]); s.pose((135, 180), "handS", move=[6, -30, 20], like=["throw", 20.5], within=[90, 60])
    return s


if __name__ == "__main__": main(make)
