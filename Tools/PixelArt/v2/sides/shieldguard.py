"""The Shield Guard from the other sides. blender -b --factory-startup -P shieldguard.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
C, C_D, C_L = "8c7035", "6b5426", "a38747"


def torso(a, v): a.shape(trunk(v, 126, 200, 32, 3, 21), C, C_D, (7, 3), C_L, (-3, 0), lines=[[(156 + x, 152), (156 + x * .9, 164)] for x in (-16, 15)] + [[(156 + {45: 16, 90: 2, 135: -10, 180: 0}[v], 142), (156 + {45: 17, 90: 2, 135: -10, 180: 0}[v], 184)]])


def skirt(a, v):
    k = half(v, 29, 20)
    a.shape([(156 - k, 180, 0), (156 + k, 180, 0), (156 + k, 190), (161 + k, 204), (165 + k, 216, 0), (156, 217), (147 - k, 216, 0), (151 - k, 204), (156 - k, 190)], C, C_D, (7, 3), C_L, (-3, 0), lines=[[(156 + f * k, 196), (156 + f * (k + 6), 213)] for f in (-.8, -.4, .05, .5, .85)])
    a.shape(box(154 - k, 184, 158 + k, 193), "3c3125", "292621", (0, 3), marks=[("c3a98e", box(x, 187, x + 2, 189)) for x in range(int(159 - k), int(156 + k), 6)])


def make(out):
    s = Sides("ShieldGuard", out, (50, 30))
    s.person("5a5148", "3a342e")
    s.heads({"calm": "calm", "alert": "alert", "shout": "shout", "hurt": "hurt", "hurt_left": "hurt"}, lambda v, k: s.draw(coif, v, k if v < 135 else "", 141, 33))
    s.body("torso", lambda v: s.draw(torso, v)); s.body("skirt", lambda v: s.draw(skirt, v), {45: 24, 90: 24, 135: 24, 180: 14}, 10)
    s.turn("brim", z=2, near=17, flat=["head"]); s.turn("loose_hat", z=2, near=17); s.turn("strap_fist", "fist")
    s.only((0,), "point_front"); s.only((0, 45, 90, 135, 180), "point")
    s.real("point", drawings=("front",)); s.real("point", drawings=("side", "front"), turn=[0, 90, 0])  # two crossed cards: a spear point that is never seen as a line
    for b in ("hand", "spear"):
        s.pose(90, b, move=[0, 0, 34], anims=["hit_left", "hit_right", "kicked"])
        s.pose(135, b, move=[34, 0, 0], like=["idle", 0], within=[45, 70]); s.pose(90, b, move=[0, 0, 10], like=["idle", 0], within=[45, 70])
        s.pose(90, b, move=[0, -34, 6], like=["walk", 0], within=[45, 60])
    return s


if __name__ == "__main__": main(make)
