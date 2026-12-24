"""The Megaphone man from the other sides. blender -b --factory-startup -P megaphone.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
G, G_D, G_L, G_K = "475e4d", "2d3c31", "5c7662", "1f2a23"
B, B_D, B_L = "2e3e60", "1d2740", "425882"
GOLD, GOLD_D = "deac52", "9e6e2e"
R, R_D, R_L = "ac3232", "712121", "bf6969"


def cup(a, v):
    if v in (45, 90):
        rx, x = (14, 296) if v == 45 else (7, 304)
        i = a.shape([(224, 146), (209, 153), (200, 168), (206, 184), (224, 190), (260, 192), (x - 2, 203), (x - 2, 130), (262, 140)], R, R_D, (3, 9), ol=4)
        a.put(i & poly([(214, 160), (240, 156), (262, 154), (262, 166), (236, 170), (214, 172)]), R_L)
        a.shape(oval(x, 166, rx + 4, 38), R, R_D, (3, 6), ol=4)
        if v == 45: a.shape(oval(x + 1, 166, rx - 2, 27), "804f4f", "4c2a2a", (-4, 0), ol=4)
        else: a.put(oval(x + 3, 166, 3.5, 28), K)
    elif v == 135:
        a.shape(oval(276, 166, 17, 37), R_D, "4c1616", (4, 6), ol=4)
        i = a.shape([(226, 146), (209, 152), (201, 168), (206, 185), (226, 192), (250, 192), (274, 200), (272, 134), (250, 142)], R, R_D, (4, 9), ol=4); a.put(i & poly([(214, 160), (246, 156), (246, 168), (214, 172)]), R_L)
    else:
        a.shape(oval(234, 164, 37, 37), R_D, "4c1616", (6, 8), ol=4); a.shape(oval(234, 168, 26, 25), R, R_D, (5, 7), ol=4); a.put(oval(228, 161, 9, 7), R_L)


def torso(a, v):
    k, q = {45: (62, 33), 90: (37, 24), 135: (62, 33), 180: (66, 35)}[v]; m = 235 + (3 if v == 90 else 0)
    i = a.shape([(m - k + 14, 210), (m - k, 226), (m - k + 4, 246), (m - q - 8, 284), (m - q, 325, 0), (m + q, 325, 0), (m + q + 8, 284), (m + k - 4, 246), (m + k, 226), (m + k - 14, 210)], G, G_D, (12, 5), G_L, (-6, 0), ol=4)
    for f in (-.75, -.45, -.12, .2, .5, .8):
        if v == 45 and f == .2: continue
        a.put(i & line([(m + f * k, 226), (m + f * k * .85, 256), (m + f * q, 322)], 2), G_K)
    if v == 45:
        for y in range(238, 300, 13): a.put(i & line([(262, y), (272, y + 9)], 3), "47331e"); a.put(i & line([(272, y), (262, y + 9)], 3), "47331e"); a.put(i & box(264, y + 2, 270, y + 8), "e0ccaa")
    if v > 90: a.put(i & line([(m, 214), (m - 1, 270), (m, 324)], 3), K)


def cape(a, v):
    k = {45: 74, 90: 46, 135: 74, 180: 79}[v]; m = 236; n = 10 if v != 90 else 7
    hem = [(m + k - 2 * k * i / (2 * n), 262 - 15 * abs(1 - i / n) ** 2 - (14 if i % 2 else 0), 0) for i in range(2 * n + 1)]
    pts = [(m - k * .5, 202), (m - k * .8, 214), (m - k, 240)] + hem[::-1] + [(m + k, 240), (m + k * .8, 214), (m + k * .5, 202)]
    i = a.shape(pts, GOLD, GOLD_D, (6, 4), ol=4); j = move(i, 0, -7) & i; a.put(move(i, 0, -5) & i, K); a.put(j, B); a.put(j & ~move(j, -9, -5), B_D)
    for f in (-.8, -.5, -.2, .1, .42, .74): a.put(j & line([(m + f * k * .6, 208), (m + f * k * .9, 226), (m + f * k, 252)], 5), B_L); a.put(j & line([(m + f * k * .6 + 5, 208), (m + f * k * .9 + 5, 226), (m + f * k + 5, 252)], 2), K)


def hood(a, v):
    """the hood he does not wear: a roll around the neck, and behind it the hood hanging down"""
    k = {45: 44, 90: 32, 135: 44, 180: 46}[v]; m = 235
    if v >= 90:
        s = {90: -34, 135: -16, 180: 0}[v]; w = {90: 20, 135: 32, 180: 38}[v]
        a.shape([(m + s - w, 206), (m + s - w + 2, 226), (m + s - w * .5, 248), (m + s, 264), (m + s + w * .5, 248), (m + s + w - 2, 226), (m + s + w, 206)], B, B_D, (7, 5), B_L, (-4, -3), ol=4, lines=[(K, [(m + s, 212), (m + s - 1, 254)], 2), (B_D, [(m + s - w * .5, 214), (m + s - w * .3, 240)], 3), (B_D, [(m + s + w * .5, 214), (m + s + w * .3, 240)], 3)])
    a.shape([(m - k, 196), (m - k - 2, 208), (m - k * .5, 220), (m, 224), (m + k * .5, 220), (m + k + 2, 208), (m + k, 196), (m + k * .5, 206), (m, 209), (m - k * .5, 206)], B, B_D, (4, 5), B_L, (-3, -3), ol=4, lines=[(K, [(m - k * .8, 208), (m, 216), (m + k * .8, 208)], 2)])


def skirt(a, v):
    k, e = {45: (32, 47), 90: (24, 38), 135: (32, 47), 180: (34, 51)}[v]; m = 236
    i = a.shape([(m - k, 302, 0), (m + k, 302, 0), (m + (k + e) / 2, 335), (m + e, 360, 0), (m + e * .5, 365), (m, 362 if v == 90 else 366), (m - e * .5, 365), (m - e, 360, 0), (m - (k + e) / 2, 335)], GOLD, GOLD_D, (5, 3), ol=4)
    j = move(i, 0, -7) & i; a.put(move(i, 0, -5) & i, K); a.put(j, G_D); a.put(j & ~move(j, 8, 0), G); a.put(j & ~move(j, -9, -2), G_K)
    for f in (-.65, -.3, .05, .4, .72): a.put(j & line([(m + f * k, 318), (m + f * e, 358)], 5), G if f < .3 else G_D); a.put(j & line([(m + f * k + 6, 318), (m + f * e + 6, 358)], 2), K)


def belt(a, v):
    k = {45: 36, 90: 28, 135: 36, 180: 38}[v]; m = 236
    a.shape(poly([(m - k, 302, 0), (m, 305), (m + k, 302, 0), (m + k, 321, 0), (m, 325), (m - k, 321, 0)]), "47331e", "32261c", (0, 6), ol=4, marks=[("e0ccaa", (abs(YY_() - 312) < 2) & (XX_() % 10 < 6))])
    if v == 45: a.shape(box(252, 301, 270, 327), GOLD, GOLD_D, (3, 3), ol=4, marks=[(K, box(257, 307, 265, 321)), ("32261c", box(259, 309, 263, 319))])


def YY_(): return D.YY
def XX_(): return D.XX


def make(out):
    canvas(512, 512); s = Sides("Megaphone", out)
    s.only((0,), "cup", "cup_loose", "hood", "hood_back", "belt", "ray1", "ray2", "ray3", "ray4"); s.only((0, 180), "footL", "footR")
    for v in VIEWS:
        where = {k: s.old["cup"][k] for k in ("bones", "blend")} if v < 135 else {"bone": "cup"}
        s.add("cup", v, s.draw(cup, v, clean=True), **where, drawing="on", switch="cup", depth=8, thickness=14)
        s.add("cup_loose", v, s.draw(cup, v, clean=True), bone="loose", drawing="off", switch="cup", depth=20, thickness=14)
        s.add("hood", v, s.draw(hood, v), bone="torso", depth=17, thickness=6); s.add("belt", v, s.draw(belt, v), bone="hips", depth=22, thickness=4)
        if v < 180:
            p = s.old["footR"]
            for side, x in (("L", -76), ("R", 74)):
                d, near = s.place(v, x, 5); s.parts[f"foot{side}@{v}"] = {**copy.deepcopy(p), "bone": "foot" + side, "views": [v], "face": v, "group": "foot" + side, "depth": round(near, 1), "anchor": [207, 3, round(133 + d - (8 if v == 90 else 0), 1), 0], "scale": [{45: .85, 90: 1, 135: .8}[v], 1]}
    s.body("torso", lambda v: s.draw(torso, v), 0, 14); s.body("cape", lambda v: s.draw(cape, v), 15, 6); s.body("skirt", lambda v: s.draw(skirt, v), 14, 8)
    s.same("neck", "pelvis"); s.same("ray1", "ray2", "ray3", "ray4", views=(45, 90)); s.turn("handL", "handR"); s.turn("pouch", "scroll", pull=1.1)
    s.cfg["level"] = True
    for a in s.motions.values():  # shouting at the viewer: from the front the horn is short and wide, from the sides long and level
        for k in a["keys"].values():
            c = k.get("cup", {})
            if c.get("rot", 0) < -100 and c.get("scale", [0, 1])[1] < .7: c["rot"] = round(c["rot"] + 108, 1); c["scale"] = [1.2, 1.25, 1]; k["mouth"] = {"scale": [1.25, 1.15, 1]}
    return s


if __name__ == "__main__": main(make)
