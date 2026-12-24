"""The Torch Peasant from the other sides. blender -b --factory-startup -P torchpeasant.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
M, D_, L = "a08a63", "7a6746", "b9a57f"
HAIR, HAIR_D = "5a4028", "3f2c1b"


def torso(a, v): a.shape(trunk(v, 126, 200, 32, 3, 21), M, D_, (8, 3), L, (-3, 0), lines=[[(156 + x, 156), (156 + x * .9, 170)] for x in (-18, 15)] + ([[(169, 142), (170, 158)], [(166, 147), (172, 147)], [(166, 152), (172, 152)]] if v == 45 else [[(156, 140), (157, 180)]] if v > 90 else []))


def skirt(a, v):
    k = half(v, 29, 20); e = k + 11; hem = [(156 + e - 2 * e * i / 8, 217 if i % 2 else 224, 0) for i in range(9)]
    a.shape([(156 - k, 180, 0), (156 + k, 180, 0), (157 + k, 192), (162 + k, 206)] + hem + [(150 - k, 206), (155 - k, 192)], M, D_, (8, 3), L, (-3, 0), lines=[[(156 + f * k, 197), (156 + f * (k + 6), 214)] for f in (-.6, .1, .7)])
    rope(a, v, "c9b48a", "9a8560", 186, 31, 22, 4.4)


def head(a, v, kind=""):
    if v == 90:
        face90(a, kind, -4, SKIN_D, 92)
        a.shape([(156, 78), (140, 83), (134, 98), (138, 114), (146, 124), (156, 126), (164, 122), (165, 110), (162, 100), (166, 88), (170, 80)], HAIR, HAIR_D, (4, 3), lines=[[(140, 100), (144, 116)], [(150, 104), (152, 120)]]); a.put(oval(160, 108, 4, 5), K); a.put(oval(160.5, 108, 2.6, 3.4), SKIN_D)
    else:
        m = 156 + {45: 1}.get(v, 0); a.shape([(m, 78), (m - 18, 84), (m - 22, 102), (m - 18, 118), (m, 127), (m + 18, 118), (m + 22, 102), (m + 18, 84)], HAIR, HAIR_D, (5, 4), "6f5234", (-3, -2), lines=[[(m + x, 92), (m + x * 1.05, 120)] for x in ((-15, -8, 1, 9, 15) if v > 90 else (-16, -11))])
        if v == 45: face45(a, kind, 168, 17, 19, SKIN_D, 92)


def make(out):
    s = Sides("TorchPeasant", out, (50, 30))
    s.person("6b5a4a", "473b30", "5a4028", "453020"); s.stump(26)
    s.heads({k: k for k in KINDS}, lambda v, k: s.draw(head, v, k if v < 135 else ""))
    s.body("torso", lambda v: s.draw(torso, v)); s.body("skirt", lambda v: s.draw(skirt, v), {45: 24, 90: 24, 135: 24, 180: 14}, 10)
    s.body("cloth", lambda v: s.draw(collar, v, "7c3131", "581313", "8f4545", 116, 143, 29, 23), 13, 10)
    s.turn("hat", z=1, near=19, flat=["head"]); s.turn("loose_hat", z=1, near=19); s.turn("torch", "toss", "jug", "spill", "oil_a", "oil_b", "fist", "fistS"); s.turn("flame_a", "flame_b", "flame_c")
    s.pose(90, "hand", move=[0, 0, 42]); s.pose(135, "hand", move=[24, 0, 0])  # the flame beside his hat, not in it
    s.pose(45, "handS", move=[-34, -14, -34], anims=["kicked"])
    return s


if __name__ == "__main__": main(make)
