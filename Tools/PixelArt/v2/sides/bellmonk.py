"""The Bell Monk from the other sides. blender -b --factory-startup -P bellmonk.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
M, D_, L = "6e5238", "4d3826", "86674a"


def torso(a, v): a.shape(trunk(v, 124, 202, 34, 3, 23), M, D_, (9, 3), L, (-3, 0), lines=[[(156 + x, 154), (156 + x * .9, 174)] for x in (-19, 2, 18)])


def make(out):
    s = Sides("BellMonk", out, (50, 30))
    s.person("4d3826", "3a2a1c", "5a4028", "453020", kneel=False, leg=5); s.stump(25)
    s.only((0,), "skirtL", "skirtR", "skirt_back", "kneel")
    s.heads({k: k for k in KINDS}, lambda v, k: s.draw(hood_side, v, k if v < 135 else "", M, D_, L, "33251a", "241a12", 62, 134))
    for v in VIEWS:
        s.add("kneel", v, s.draw(robe_kneel, v, M, D_, L), bone="hips", drawing="kneel", depth=6, thickness=14)
    s.skirts("skirtL", "skirtR", ("coatL", "coatR"), lambda v: s.draw(robe, v, M, D_, L))
    s.body("torso", lambda v: s.draw(torso, v), 0, 13); s.body("belt", lambda v: s.draw(rope, v, "c9b48a", "9a8560", 186, 34, 24), 27, 6)
    s.body("cape", lambda v: s.draw(cape, v, M, D_, L, 116, 157, 40, 30), 14, 10)
    s.turn("ends", pull=.85); s.turn("bell", "clapper", "toss", "wave0", "wave1", "wave2", "wave3", "beads", "fist", "fistS")
    s.pose(90, "hand", move=[0, 0, 52]); s.pose(135, "hand", move=[16, 0, 0]); s.pose(45, "hand", move=[16, 0, 0])  # the bell beside his hood, not on it
    s.pose(45, "handS", move=[-34, -14, -34], anims=["kicked"])
    return s


if __name__ == "__main__": main(make)
