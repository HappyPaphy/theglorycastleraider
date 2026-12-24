"""The Big Knight (and the Castle Lord, who is the same knight) from the other sides. blender -b --factory-startup -P bigknight.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
A, A_D, A_L, INK = "4d6f83", "365364", "6a8da2", "0a1f2b"
A_M, A_S, SLIT, BAND = "567c92", "2d4553", "142229", "132129"
R, R_D, RED, CROSS_ = "5f1e1e", "3d1010", "ac3232", "ff0000"


def pauldron(a, x, y, s=1.0, turn=0):
    i = a.shape([(x - 13 * s, y + 10), (x - 14 * s, y), (x - 8 * s, y - 10), (x + 2 * s, y - 12), (x + 11 * s, y - 6), (x + 15 * s, y + 6), (x + 14 * s, y + 12, 0), (x, y + 14)], A)
    paint(a, i, [(0, .16, A_D), (.24, .5, A_M), (.3, .42, A_L), (.76, 1, A_D)], seed=int(x)); a.put(i & ~move(i, 0, -4), A_D)
    a.put(i & line([(x - 13 * s, y + 5), (x, y + 8), (x + 14 * s, y + 5)], 2), K); a.put(i & line([(x - 11 * s, y + 9), (x, y + 12), (x + 12 * s, y + 9)]), INK)
    for q in (-8, 7): a.put(i & box(x + q * s - 1, y + 2, x + q * s + 1, y + 4), A_L)


def torso(a, v):
    x0, x1 = {45: (170, 243), 90: (178, 236), 135: (170, 243), 180: (167, 245)}[v]; m = (x0 + x1) / 2; W_ = x1 - x0
    i = a.shape([(x0 + 8, 172), (x0, 188), (x0 + 1, 212), (x0 + 7, 232), (x0 + 7, 250, 0), (x1 - 7, 250, 0), (x1 - 7, 232), (x1 + (3 if v == 90 else 0), 208), (x1, 188), (x1 - 8, 172)], A)
    chest, waist = i & (D.YY < 226), i & (D.YY >= 226)
    if v == 90: paint(a, chest, [(0, .14, A_D), (.2, .5, A_M), (.27, .42, A_L), (.7, 1, A_D), (.88, 1, A_S)], seed=4); paint(a, waist, [(0, .2, A_D), (.3, .55, A_M), (.75, 1, A_D)], seed=5)
    else: paint(a, chest, [(0, .1, A_D), (.14, .38, A_M), (.18, .3, A_L), (.58, .78, A_M), (.64, .72, A_L), (.88, 1, A_D)], seed=v); paint(a, waist, [(0, .12, A_D), (.18, .42, A_M), (.24, .36, A_L), (.6, .74, A_M), (.84, 1, A_D)], seed=v + 1)
    strap = {45: 223, 90: None, 135: 194, 180: 206}[v]
    if v == 45:  # the breastplate he drew: three plates with red bands between them, and the cross
        for q in ([(x0, 188), (200, 198), (223, 202)], [(x0, 218), (198, 220), (223, 220)], [(223, 202), (x1, 193)], [(223, 220), (x1, 218)]):
            a.put(i & line([(x, y + 6) for x, y in q], 3), INK); a.put(i & line(q, 7), K); a.put(i & move(line(q, 3), 1, 2), R)
        a.put(i & line([(174, 205), (190, 208), (203, 211)], 2), A_L); a.put(i & line([(176, 209), (192, 212)]), A_D); a.put(i & line([(x0 + 3, 184), (190, 189), (212, 196)], 2), A_L)
    elif v == 90:
        for q in ([(196, 176), (193, 200), (197, 226)], [(x0, 206), (194, 211)], [(196, 204), (214, 208), (x1 + 3, 203)]): a.put(i & line([(x + 1, y + 2) for x, y in q]), INK); a.put(i & line(q, 2), K)
        a.put(i & line([(199, 200), (214, 204), (228, 201)], 1), A_L); a.put(i & line([(180, 202), (192, 206)]), A_L)
    else:  # his back: two shoulder plates that overlap a middle one
        for s in (-1, 1):
            e = strap + s * {135: 30 if s > 0 else 20, 180: 33}[v]; q = [(strap + s * 6, 200), (strap + s * 14, 209), (e, 203), (e + s * 8, 192)]
            a.put(i & line([(x, y + 3) for x, y in q], 3), INK); a.put(i & line([(x, y + 6) for x, y in q], 2), A_D); a.put(i & line(q, 2), K)
            a.put(i & line([(strap + s * 10, 203), (e - s * 4, 198)], 2), A_L); a.put(i & line([(strap + s * 9, 216), (e - s * 3, 213)]), A_L)
            for x, y in ((strap + s * 9, 188), (strap + s * 9, 222), (e, 197)): a.put(i & box(x - 1, y, x + 1, y + 2), INK)
            a.put(i & line([(e - s * 9, 186), (e - s * 12, 190), (e - s * 11, 194)]), A_D)
    for q, n in (([(x0, 224), (m, 229), (x1, 224)], 2), ([(x0 + 4, 238), (m, 242), (x1 - 4, 238)], 2)): a.put(i & line([(x, y + 2) for x, y in q], 3), INK); a.put(i & line([(x, y + 5) for x, y in q]), A_D); a.put(i & line(q, n), K)
    if strap: a.put(i & line([(strap - 5, 180), (strap - 5, 252)], 10), SLIT); a.put(i & line([(strap - 4, 180), (strap - 4, 252)], 8), K); a.put(i & line([(strap - 2, 180), (strap - 2, 252)], 4), R); a.put(i & line([(strap - 2, 180), (strap - 2, 252)], 1), "7c2626")
    if v == 45: j = a.shape(oval(223, 206, 11, 14), R); a.put(j & ~move(j, -3, -3), R_D); a.put(j & (line([(224, 194), (224, 218)], 2, False) | line([(214, 209), (233, 209)], 2, False) | box(222, 194, 227, 198) | box(214, 207, 217, 212) | box(229, 207, 232, 212)), CROSS_); a.put(oval(224, 209.5, 3.5) & j, RED)
    k = {45: 31, 90: 24, 135: 31, 180: 33}[v]; c = {45: 210, 90: 207, 135: 203, 180: 206}[v]
    i = a.shape([(c - k * .65, 158), (c - k, 170), (c - k * .9, 178), (c, 184), (c + k * .9, 178), (c + k, 170), (c + k * .65, 158)], RED)
    paint(a, i, [(0, .07, R), (.13, .2, R), (.3, .38, R), (.5, .62, R), (.72, .79, R), (.86, 1, R)], seed=v + 7, wave=1, step=4); a.put(i & line([(c - k * .52, 160), (c - k * .66, 180)], 1), A_D); a.put(i & line([(c + k * .3, 160), (c + k * .36, 181)], 1), A_D); a.put(i & ~move(i, 0, -2), R)
    for x, y, s in {45: ((177, 182, 1.0), (246, 180, .6)), 90: ((206, 184, 1.15),), 135: ((236, 182, 1.0), (167, 180, .6)), 180: ((158, 181, 1.0), (254, 181, -1.0))}[v]: pauldron(a, x, y, s)


def hips(a, v):
    k = {45: 27, 90: 20, 135: 27, 180: 29}[v]
    i = a.shape([(206 - k, 240, 0), (206 + k, 240, 0), (206 + k + 3, 254), (206 + k * .4, 260), (206, 256), (206 - k * .4, 260), (203 - k, 254)], A_D)
    paint(a, i, [(.12, .4, A), (.2, .3, A_M), (.66, .84, A)], seed=v); a.put(i & line([(206 - k, 247), (206, 251), (206 + k, 247)], 3), INK); a.put(i & line([(206 - k, 246), (206, 250), (206 + k, 246)]), K)


def leg(a):  # three plates that overlap, each with the dark gap under the one above it
    j = a.shape([(194, 280, 0), (217, 280, 0), (218, 290), (214, 302, 0), (198, 302, 0), (193, 292)], A); paint(a, j, [(0, .2, A_D), (.3, .6, A_M), (.72, 1, A_D)], seed=2); a.put(j & ~move(j, 0, 8), INK)
    j = a.shape([(196, 262, 0), (215, 262, 0), (219, 274), (218, 288), (205, 292), (192, 287), (191, 274)], A); paint(a, j, [(0, .18, A_D), (.26, .56, A_M), (.34, .46, A_L), (.74, 1, A_D)], seed=6); a.put(j & ~move(j, 0, 7), INK); a.put(j & ~move(j, 0, -4), A_D)
    j = a.shape([(193, 244, 0), (218, 244, 0), (223, 258), (220, 270), (206, 274), (192, 270), (188, 258)], A); paint(a, j, [(0, .16, A_D), (.24, .54, A_M), (.32, .44, A_L), (.76, 1, A_D)], seed=9); a.put(j & ~move(j, 0, 3), INK); a.put(j & ~move(j, 0, -4), A_D)


def foot(a, v):
    p = {45: [(198, 294, 0), (214, 294, 0), (216, 303), (226, 309), (227, 316, 0), (199, 316, 0), (196, 308)], 90: [(196, 294, 0), (212, 294, 0), (214, 303), (228, 307), (237, 312), (237, 316, 0), (195, 316, 0), (194, 306)],
         135: [(199, 294, 0), (214, 294, 0), (217, 303), (225, 309), (223, 315, 0), (198, 316, 0), (196, 306)], 180: [(198, 294, 0), (214, 294, 0), (217, 304), (219, 313), (214, 316, 0), (198, 316, 0), (194, 312), (196, 304)]}[v]
    a.shape(p, A, A_D, (4, 2), A_M, (-4, -3), lines=[[(199, 302), (207, 305), (214, 302)]])


def head(a, v):
    if v >= 135:
        d = -3 if v == 135 else 0; c = 206 + 2 * d
        i = a.shape([(206 + d, 116, 0), (222 + d, 126), (229 + d, 138), (228 + d, 156), (222 + d, 168), (206 + d, 173), (190 + d, 168), (184 + d, 156), (183 + d, 138), (190 + d, 126)], A)
        paint(a, i & (D.XX < c), [(0, .16, A_D), (.3, .72, A_M), (.4, .6, A_L)], seed=v); paint(a, i & (D.XX >= c), [(0, .3, A_D), (.4, .66, A_M), (.8, 1, A_D), (.92, 1, A_S)], seed=v + 1)
        low = i & (D.YY > 150); a.put(low & (D.YY > 162), A_D)
        for q in ([(183 + d, 144), (c, 151), (229 + d, 144)], [(188 + d, 159), (c, 164), (224 + d, 159)]): a.put(i & line([(x, y + 2) for x, y in q], 3), INK); a.put(i & line(q, 2), K)
        a.put(i & line([(c, 118), (c, 172)], 2), K); a.put(i & line([(c - 5, 126), (c - 13, 134), (c - 15, 141)]), A_D); a.put(i & line([(c + 7, 128), (c + 14, 137)]), A_D)
        for x in (-16, -9, 9, 16): a.put(i & box(c + x, 154, c + x + 2, 156), INK)
        if d: j = a.shape([(222, 141, 0), (232, 145), (230, 161), (222, 167, 0)], A_D); a.put(j & box(222, 147, 232, 152), SLIT); a.put(j & box(224, 156, 225, 161), K); a.put(j & box(227, 156, 228, 160), K)
        return
    if v == 45:  # the open rim around the visor, the two faces of the visor, the eye slit and the breathing holes
        i = a.shape([(210, 116, 0), (225, 124), (232, 136), (231, 150), (226, 163), (216, 173), (202, 171), (190, 164), (185, 150), (184, 137), (194, 124)], A)
        paint(a, i, [(0, .1, A_D), (.13, .32, A_M), (.17, .26, A_L), (.4, 1, A_D)], seed=3); a.put(i & line([(185, 149), (199, 153)], 2), K); a.put(i & line([(186, 152), (199, 156)], 2), INK); a.put(i & line([(192, 128), (189, 137), (190, 144)]), A_D)
        a.put(i & line([(214, 121), (201, 135), (199, 150), (205, 171)], 2), K)
        left, right = i & poly([(217, 124), (204, 138), (219, 146)], False), i & poly([(219, 124), (231, 138), (220, 146)], False)
        a.put(left, A_M); a.put(left & ~move(left, 4, 0), A_L); a.put(left & (D.XX > 212), A_D); a.put(right, A); a.put(right & (D.XX < 223), A_D)
        jaw = i & poly([(200, 150), (219, 157), (233, 149), (229, 166), (217, 174), (204, 170)], False); a.put(jaw, A_M); a.put(jaw & (D.XX > 211) & (D.XX < 224), A_D); a.put(jaw & (D.YY > 166), A_D)
        slit = i & poly([(199, 138), (219, 146), (233, 138), (233, 149), (219, 157), (199, 149)], False); a.put(slit, K); a.put(erode(slit, 2), SLIT)
        a.put(i & line([(217, 122), (219, 146)], 2, False), K); a.put(i & line([(219, 156), (218, 172)], 1, False), K)
        for x, y, n in ((203, 154, 6), (207, 156, 6), (212, 158, 8), (215, 159, 9), (222, 159, 8), (226, 156, 6)): a.put(i & box(x, y, x + 2, y + n), K)
        for x, y in ((209, 165), (212, 168), (222, 168)): a.put(i & box(x, y, x + 1, y + 1), K)
    else:
        i = a.shape([(206, 116, 0), (220, 123), (227, 135), (234, 146, 0), (229, 158), (222, 170), (208, 173), (193, 168), (186, 154), (184, 138), (192, 123)], A)
        back, front = i & (D.XX < 206), i & (D.XX >= 206); paint(a, back, [(0, .16, A_D), (.3, .7, A_M), (.38, .56, A_L), (.86, 1, A_D)], seed=5); paint(a, front, [(0, .14, A_D), (.2, .56, A_M), (.28, .44, A_L), (.72, 1, A_D)], seed=8); a.put(i & (D.YY > 165), A_D)
        a.put(i & line([(185, 149), (206, 152)], 2), K); a.put(i & line([(186, 152), (205, 155)], 2), INK); a.put(i & line([(206, 118), (204, 140), (208, 172)], 2), K); a.put(i & line([(196, 126), (190, 134), (189, 143)]), A_D); a.put(i & line([(214, 124), (222, 134)]), A_D)
        slit = i & poly([(207, 137), (230, 139), (236, 146), (232, 151), (207, 150)], False); a.put(slit, K); a.put(erode(slit, 2), SLIT)
        for x, n in ((211, 9), (215, 10), (219, 9), (223, 8), (226, 6)): a.put(i & box(x, 154, x + 2, 154 + n), K)
        for x, y in ((190, 158), (199, 160), (196, 134)): a.put(i & box(x, y, x + 2, y + 2), INK)


def make(out):
    canvas(412, 362); s = Sides("BigKnight", out, mirrored=True)
    s.only((0,), "footL", "footR", "sole"); s.only((0, 45, 135, 180), "legL", "legR"); switch = {"footL": s.old["footL"], "footR": s.old["footR"]}
    for v in VIEWS:
        for side, x in (("L", -23), ("R", 23)):
            for d in ("stand", "sole") if side == "R" else ("stand",): s.add("foot" + side, v, s.draw(foot, v), at=(x, 0), y=300, bone="foot" + side, drawing=d, switch="foot" + side, thickness=9)
    for side, d in (("L", 20), ("R", -20)): s.add("leg" + side, 90, s.draw(leg), depth=d, bones=["thigh" + side, "shin" + side], blend=[270, 285], thickness=11)
    s.parts["legL@-90"], s.parts["legR@-90"] = ({**s.parts[a], "bones": s.parts[b]["bones"]} for a, b in (("legR@-90", "legL@-90"), ("legL@-90", "legR@-90")))
    s.body("head", lambda v: s.draw(head, v), 14, 20); s.body("torso", lambda v: s.draw(torso, v), 0, 18); s.body("hips", lambda v: s.draw(hips, v), 2, 14)
    s.turn("fistF", "fistB")
    for n, y in (("bladeA", 212), ("bladeB", 66)): s.cfg["bones"][n] = {"at": [224, y, 34], "parent": "sword"}
    for n in ("blade", "guard"):  # his own drawing of the blade, always seen flat, laid along the sword as it points from this side
        s.only((0,), n)
        for v in VIEWS:
            for t in (1, -1): s.parts[f"{n}@{t * v}"] = {**copy.deepcopy(s.old[n]), "views": [t * v], "limb": ["bladeA", "bladeB", 0, 2]}
    for name, start, end in (("attack1", 9, 12.5), ("attack2", 9, 12.5), ("attack3", 4.5, 8)):  # from the front the blow ends upright, close to the viewer; from the sides that shows, so there the blade comes down
        for f, k in s.motions[name]["keys"].items():
            t = min(max((float(f) - start) / (end - start), 0), 1)
            if "sword" in k: k["sword"]["pitch"] = k["sword"].get("pitch", 0) + 72 * t * t * (3 - 2 * t)
    s.pose(135, "sword", pitch=38, move=[0, 0, 8], like=["idle", 0], within=[60, 60])  # else the blade seems to grow out of his head
    for a in s.motions.values():  # near legs are drawn bigger from the front; from the sides he keeps his size
        for k in a["keys"].values():
            for b in ("footL", "footR", "hipL", "hipR"):
                size = k.get(b, {}).pop("scale", None)
                if size and b.startswith("foot"): m = k[b].setdefault("move", [0, 0, 0]); m[1] = round(m[1] - 17 * ((size[1] if isinstance(size, list) else size) - 1), 2)
    for n, p in s.parts.items():  # a leg that reaches far gets longer, not fatter
        if n[:4] in ("legL", "legR") and "bones" in p: p["leg"] = [*p["bones"], *p["blend"]]
    for m, f, y in (("attack1", 8, -65), ("attack2", 8, 65), ("kick", 11, -65), ("attack3", 8, -65)): s.pose(90, "sword", yaw=y, anims=[m], like=[m if m != "attack3" else "attack1", f], within=[50, 50])  # raised over his shoulder: the blade points back
    s.cfg["over"] = {"legL": ["body"], "legR": ["body"]}
    return s


if __name__ == "__main__": main(make)
