"""The Brute from the other sides. blender -b --factory-startup -P brute.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
S, S_D = "e1b489", "9a7f65"


def torso(a, v):
    p = {45: [(140, 92), (122, 101), (114, 116), (118, 134), (126, 154), (130, 176, 0), (186, 176, 0), (190, 154), (198, 134), (200, 114), (190, 100), (172, 91)],
         90: [(146, 92), (132, 102), (126, 118), (130, 136), (137, 154), (139, 176, 0), (178, 176, 0), (181, 156), (189, 138), (193, 120), (184, 102), (168, 92)],
         135: [(142, 91), (124, 100), (114, 114), (116, 134), (125, 154), (129, 176, 0), (185, 176, 0), (188, 154), (196, 134), (200, 116), (192, 101), (174, 92)],
         180: [(135, 92), (113, 101), (110, 112), (115, 131), (124, 153), (126, 176, 0), (189, 176, 0), (191, 153), (200, 131), (205, 112), (202, 101), (179, 92)]}[v]
    i = a.shape(p, S, S_D, (6, 4)); b = lambda *q: (a.put(move(line(q, 3), 1, 2) & i, S_D), a.put(line(q, 2) & i, K))
    if v == 45:
        b((134, 122), (146, 127), (160, 125), (174, 118)); b((174, 112), (174, 124)); b((176, 120), (186, 125), (197, 121)); b((150, 107), (164, 104)); b((183, 106), (192, 110))
        for y, r in ((137, 26), (149, 22), (160, 19)): b((174 - r, y - 3), (164, y + 3), (174, y), (188, y - 1))
        b((174, 134), (174, 168))
    elif v == 90:
        b((166, 128), (178, 129), (190, 122)); b((170, 108), (182, 112))
        for y in (140, 151, 161): b((166, y), (175, y + 2), (184, y - 1))
        b((146, 120), (152, 134), (152, 150))
    else:
        m = {135: 149, 180: 157}[v]; b((m, 100), (m - 1, 130), (m, 170))
        for s, r in ((-1, 1 if v == 180 else .72), (1, 1)):
            b((m + s * 14 * r, 106), (m + s * 30 * r, 112), (m + s * 32 * r, 126), (m + s * 16 * r, 134)); b((m + s * 9, 140), (m + s * 18 * r, 152)); b((m + s * 8, 160), (m + s * 10, 170))
            for q in ([(m + s * 6, 104), (m + s * 8, 122), (m + s * 5, 138)], [(m + s * 24 * r, 137), (m + s * 27 * r, 147), (m + s * 22 * r, 158)]): a.put(line(q, 3) & i, S_D)  # the muscles beside his spine
            b((m + s * 20 * r, 98), (m + s * 27 * r, 102)); b((m + s * 33 * r, 134), (m + s * 28 * r, 143), (m + s * 27 * r, 150)); b((m + s * 12, 172), (m + s * 20 * r, 168)); b((m + s * 21 * r, 114), (m + s * 25 * r, 120))
        a.put(line([(m + 3, 102), (m + 2, 130), (m + 3, 170)], 1) & i, S_D)


def hips(a, v):
    x0, x1 = {45: (123, 191), 90: (134, 184), 135: (123, 191), 180: (122, 194)}[v]; m = (x0 + x1) / 2
    if v == 90: a.shape([(x0, 178, 0), (x1, 178, 0), (x1, 190), (x1 - 8, 200), (m + 8, 208), (m - 8, 208), (x0 + 5, 200), (x0 - 1, 190)], "64756e", "3c4743", (5, 5), lines=[[(m - 10, 184), (m - 6, 202)]])
    else: a.shape([(x0, 178, 0), (x1, 178, 0), (x1, 190), (m + 20, 197), (m + 12, 207), (m, 210), (m - 12, 207), (m - 20, 197), (x0, 190)], "64756e", "3c4743", (5, 5), lines=[[(m, 184), (m, 205)]] if v > 90 else [])
    a.shape(box(x0 - 1, 172, x1 + 1, 182), "663931", "451e17", (0, 3), marks=[("451e17", box(176, 172, 182, 182))] if v == 45 else [])


def leg(a):
    a.shape([(142, 192, 0), (166, 192, 0), (171, 206), (167, 220), (161, 230), (159, 252, 0), (146, 252, 0), (144, 232), (139, 218), (138, 204)], S, S_D, (5, 0), lines=[[(160, 200), (164, 212), (158, 222)], [(146, 206), (147, 220)]])


def foot(a, v):
    shoe_side(a, v, S, S_D); a.shape(box(144, 244, 166, 250), "505050", "3a3a3a", (0, 2))


def head(a, v, kind=""):
    if v > 90:
        d = 2 if v == 135 else 0
        if d: a.shape([(172, 84), (178, 92), (176, 102), (168, 106)], S, S_D, (2, 2))
        a.shape(oval(157 - d, 87, 18.5, 20.5), S, S_D, (5, 4), lines=[[(147 - d, 100), (157 - d, 103), (167 - d, 100)], (S_D, [(147 - d, 74), (144 - d, 82)], 2)] + ([[(173, 88), (170, 94)]] if d else []));
        if not d: [a.shape(oval(157 + e * 19, 88, 3.4, 5), S, S_D, (1, 2)) for e in (-1, 1)]
        return
    open_, wide, grin = kind in ("shout", "shock"), kind in ("shock",), kind == "grin"
    if v == 45:
        i = a.shape([(158, 66), (144, 71), (138, 86), (143, 101), (157, 108), (170, 106), (177, 96), (178, 82), (171, 70)], S, S_D, (3, 3))
        eyes, nose, mouth = ((158, 165), (172, 176)), [(168, 86), (171, 91), (167, 92)], (160, 172)
        ear = (143, 88)
    else:
        i = a.shape([(157, 66), (143, 71), (137, 86), (142, 101), (155, 108), (170, 107), (175, 101), (174, 95), (180, 91, 0), (175, 84), (173, 73)], S, S_D, (3, 3))
        eyes, nose, mouth = ((165, 173),), [], (162, 171); ear = (152, 89)
    a.put(i & oval(*ear, 3.6, 4.6), K); a.put(i & oval(ear[0] + .5, ear[1], 2.2, 3.2), S_D)
    for x0, x1 in eyes:
        if wide: a.put(i & oval((x0 + x1) / 2 + .5, 83, 4, 4), K); a.put(i & oval((x0 + x1) / 2 + .5, 83, 2.6, 2.6), "ffffff"); a.put(i & box((x0 + x1) // 2 + 1, 82, (x0 + x1) // 2 + 3, 84), K)
        elif kind.startswith("hurt"): a.put(i & line([(x0, 80), (x1, 83), (x0, 86)], 2, False), K)
        else: a.put(i & line([(x0, 78 if kind != "shout" else 77), (x1, 79)], 2, False), K); a.put(i & line([(x0, 82), (x1, 82)], 2, False), K)
    if nose: a.put(i & line(nose, 2, False), K)
    x0, x1 = mouth
    if open_ or kind.startswith("hurt"):
        a.put(i & oval((x0 + x1) / 2, 99, (x1 - x0) / 2, 5), K); a.put(i & oval((x0 + x1) / 2, 100, (x1 - x0) / 2 - 2, 3), "7e3b3b"); a.put(i & box(x0 + 3, 96, x1 - 2, 98), "ffffff")
    elif grin: a.put(i & line([(x0, 95), ((x0 + x1) / 2, 100), (x1, 95)], 3), K); a.put(i & line([(x0 + 2, 96), ((x0 + x1) / 2, 99), (x1 - 2, 96)], 1), "ffffff")
    else: a.put(i & line([(x0, 100), ((x0 + x1) / 2, 96), (x1, 100)], 2), K)


def make(out):
    s = Sides("Brute", out, looks=("33Blood", "67Blood"))
    s.only((0,), "footL", "footR", "legL", "legR", "kneel", "stump"); s.only((0, 45, 135, 180), "legL", "legR")
    for v in VIEWS:
        for side, x in (("L", -24), ("R", 23)): s.add("foot" + side, v, s.draw(foot, v), at=(x, 0), y=250, bone="foot" + side, drawing="stand", switch="hips", thickness=6)
        s.add("kneel", v, s.draw(kneel_side if v == 90 else kneel_back, S, S_D, S, S_D), bone="hips", drawing="kneel", switch="hips", depth=-3, thickness=12, anchor=[157, 239, 157, 223])
        s.parts[f"stump@{v}"] = {**copy.deepcopy(s.old["stump"]), "views": [v], "face": v, "group": "stump"}
    s.parts["footR@180#stand"]["scale"] = [-1, 1]
    for side, d in (("L", 22), ("R", -22)): s.add("leg" + side, 90, s.draw(leg), depth=d, bones=["thigh" + side, "shin" + side], blend=[218, 234], drawing="stand", switch="hips")
    s.heads({k: k for k in ("calm", "shout", "shock", "hurt_r", "hurt_l", "grin", "dazed")}, lambda v, k: s.draw(head, v, k if v < 135 else ""), 10)
    s.body("torso", lambda v: s.draw(torso, v), 0, 16); s.body("hips", lambda v: s.draw(hips, v), 6, 14)
    for k in "LR": s.limb("up" + k, "up" + k, "lo" + k); s.limb("fore" + k, "lo" + k, "hand" + k); s.limb("hand" + k, "lo" + k, "hand" + k, True)
    s.pose(90, "handL", "handR", move=[0, 0, 44], like=["preattack", 0], within=[90, 50])  # his arms open in front of him, not over his face
    return s


if __name__ == "__main__": main(make)
