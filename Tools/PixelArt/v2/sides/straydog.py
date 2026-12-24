"""The Stray Dog from the other sides. blender -b --factory-startup -P straydog.py -- <work folder>
From the front he only has a chest and two legs, so here he gets a skeleton and poses of his own (the same lengths as in ../StrayDog/make_motions.py).
His sitting body and most of his faces are the user's own drawings."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *

F, F_D, F_G, F_K, DARK = "826c55", "514e47", "7c7b76", "655243", "2d2a22"
S, C, TAU = math.sin, math.cos, math.tau
FEET = {"FL": (-15, 22), "FR": (15, 22), "HL": (-14, -28), "HR": (14, -28)}


# ---------- drawings; his neck joint is at (156, 204), the floor at 266 ----------
def head90(a, v, kind):
    a.shape([(150, 178), (141, 172), (135, 158), (137, 148), (145, 156), (156, 170)], F_K, F, (3, 2), F_G, (3, 0))
    i = a.shape([(140, 174), (150, 166), (166, 164), (175, 168), (178, 178), (190, 182), (196, 187), (194, 196), (183, 203), (166, 209), (150, 207), (141, 196)], F, F_K, (4, 4), F_D, (-6, -4), lines=[(F_G, [(148, 186), (154, 198), (166, 204)], 5), (F_G, [(162, 170), (172, 172)], 3)])
    a.put(i & poly([(141, 174), (152, 165), (168, 164), (163, 171), (157, 175), (152, 184), (146, 192), (141, 196), (138, 186)]), F_D)  # his dark crown and the striped cheek of the user's drawing
    paint(a, i & box(140, 164, 168, 178), [(.3, .42, F), (.62, .72, F_K)], seed=3, wave=1); folds(a, i, "3b3933", [(150, 170, 8, -3), (145, 180, -2, 9), (156, 177, -3, 8)])
    a.put(i & poly([(151, 186), (157, 184), (161, 194), (170, 201), (160, 205), (152, 198)]), F_G); folds(a, i, F_K, [(156, 189, 3, 8), (162, 197, 8, 4), (170, 188, 7, 3), (182, 185, 8, 2), (170, 178, 4, 5)]); folds(a, i, F, [(153, 190, 2, 7), (160, 201, 6, 2)])
    a.put(i & poly([(176, 199), (190, 197), (184, 204), (168, 208)]), F_K); [a.put(i & box(x, y, x + 1, y + 1), K) for x, y in ((181, 190), (185, 189), (184, 192))]
    a.put(oval(194, 186, 4, 3.5), K); a.put(i & line([(166, 175), (177, 178)], 3, False), K)
    if kind == "dazed": a.put(i & line([(168, 183), (177, 183)], 3, False), "ffffff"); a.put(i & line([(168, 185), (177, 185)], 1, False), K)
    else: a.put(i & line([(168, 182), (177, 183)], 2, False), "ffffff" if kind == "snarl" else K)
    if kind == "calm": a.put(i & line([(180, 195), (187, 194), (193, 195)], 2, False), K); return
    if kind == "snarl":
        a.put(i & poly([(176, 191), (194, 191), (190, 200), (178, 200)], False), K); a.put(i & box(179, 193, 192, 195), "ffffff"); a.put(i & box(181, 197, 189, 198), "ffffff"); [a.put(box(x, 192, x, 199), K) for x in (182, 186, 190)]; return
    drop = 11 if kind == "bite" else 5  # an open mouth: the lower jaw hangs below the snout
    a.shape([(164, 198), (180, 198 + drop * .5), (191, 194 + drop), (189, 201 + drop), (176, 206 + drop), (160, 208)], F_K, F_D, (2, 2)); a.put(poly([(172, 195), (193, 192), (190, 194 + drop), (178, 199 + drop * .6)], False), K)
    a.put(line([(177, 199), (187, 196 + drop * .8)], 3, False), "ac3232")
    if kind == "bite": [a.put(box(x, 193, x + 2, 196), "ffffff") for x in (179, 184, 189)]; [a.put(box(x, 190 + drop, x + 2, 192 + drop), "ffffff") for x in (182, 187)]


def head_back(a, v, kind=""):
    d = 4 if v == 135 else 0  # his left ear hangs, the right one stands up
    e = [(174, 172), (182, 164), (185, 148), (177, 152), (166, 168)] if v == 180 else [(146, 170), (136, 164), (131, 148), (139, 152), (152, 167)]; h = [(140, 170), (131, 168), (125, 176), (126, 188), (132, 187), (142, 176)] if v == 180 else [(174, 170), (184, 168), (190, 176), (189, 188), (183, 187), (172, 178)]
    if v == 135: a.shape([(176, 182), (188, 185), (191, 191), (185, 198), (174, 200)], F, F_K, (2, 3)); a.put(oval(190, 188, 2.6, 2.8), K)
    a.shape(e, F, F_K, (3, 2)); a.shape(h, F, F_K, (3, 2), F_G, (-2, 0))
    a.shape([(140, 172), (148, 166), (164, 166), (172, 172), (175 + d, 186), (172, 200), (162, 208), (150, 208), (140, 200), (137, 186)], F_D, "3b3933", (5, 4), F, (-5, -3), lines=[(F_G, [(150, 172), (149, 186)], 3), (F_K, [(162, 172), (164, 192)], 4)])
    i = poly([(140, 172), (148, 166), (164, 166), (172, 172), (175 + d, 186), (172, 200), (162, 208), (150, 208), (140, 200), (137, 186)]); i = erode(i, 2)
    a.put(i & poly([(138, 176), (145, 170), (146, 186), (143, 202), (138, 194)]), F); a.put(i & poly([(139, 178), (143, 174), (143, 192), (140, 192)]), F_G); a.put(i & poly([(169, 172), (175, 184), (171, 201), (165, 206), (168, 188)]), F_K)
    for q in ([(150, 168), (149, 176), (151, 183)], [(156, 167), (156, 178), (155, 187)], [(163, 168), (164, 176), (162, 182)]): a.put(i & line([(x + 2, y) for x, y in q], 2), F_G); a.put(i & line(q, 2), K)  # the stripes of his fur run over his crown
    folds(a, i, "3b3933", [(152, 190, 1, 10), (160, 188, -1, 12), (166, 180, 1, 9)]); folds(a, i, F, [(147, 188, 2, 11), (157, 193, -1, 9), (163, 192, 1, 7)]); a.put(i & ~move(i, 0, -3), F_K)


def stripes(a, i, xs, y0, y1, bow=-3):
    for x in xs: a.put(i & line([(x, y0), (x + bow, (y0 + y1) / 2), (x + 1, y1)], 3), K); a.put(i & line([(x + 5, y0), (x + 5 + bow, (y0 + y1) / 2), (x + 6, y1)], 3), F_G)


def collar_(a, pts): a.put(line(pts, 6), K); a.put(line(pts, 3), "9badb7")


def body(a, v):
    if v == 90:
        i = a.shape([(168, 199), (158, 210), (140, 212), (122, 211), (112, 220), (112, 234), (122, 240), (138, 238), (156, 240), (172, 244), (184, 240), (193, 228), (196, 212), (194, 200)], F, F_K, (3, 6), F_D, (0, -4)); stripes(a, i, (124, 137, 150, 163), 208, 230); a.put(i & line([(118, 226), (128, 220), (134, 230)], 2), K); collar_(a, [(168, 205), (180, 210), (194, 206)])
    elif v == 45:
        i = a.shape([(158, 200), (148, 210), (134, 212), (124, 222), (126, 236), (140, 241), (158, 246), (176, 246), (190, 238), (196, 222), (192, 200)], F, F_K, (4, 6), F_D, (0, -4)); stripes(a, i, (136, 148), 210, 234)
        a.put(i & line([(162, 214), (160, 228), (164, 244)], 2), K); a.put(i & line([(172, 218), (178, 228), (174, 240)], 5), F_G); a.put(i & line([(184, 214), (188, 226), (184, 240)], 2), K); collar_(a, [(160, 206), (176, 212), (192, 206)])
    elif v == 135:
        i = a.shape([(164, 200), (152, 208), (136, 210), (124, 218), (120, 232), (126, 246), (142, 249), (156, 244), (172, 243), (188, 236), (192, 220), (190, 202)], F, F_K, (4, 6), F_D, (0, -4)); stripes(a, i, (158, 170), 208, 232, 3); a.put(i & line([(150, 214), (154, 228), (148, 244)], 2), K); a.put(i & line([(130, 224), (136, 232), (132, 242)], 5), F_G); a.put(i & line([(141, 230), (140, 246)], 2), K)
    else:
        i = a.shape([(147, 194), (143, 206), (134, 215), (129, 230), (132, 246), (144, 250), (156, 246), (168, 250), (180, 246), (183, 230), (178, 215), (169, 206), (165, 194)], F, F_K, (5, 6), F_D, (0, -4)); a.put(i & line([(156, 226), (156, 247)], 2), K)
        for s in (-1, 1): a.put(i & line([(156 + s * 20, 218), (156 + s * 13, 229), (156 + s * 17, 244)], 2), K); a.put(i & line([(156 + s * 9, 208), (156 + s * 7, 222)], 3), F_G)


def sit_back(a, v, stump=False):
    d = 6 if v == 135 else 0
    if d: a.shape([(172, 226), (184, 236), (186, 258), (192, 262), (190, 266, 0), (176, 266, 0), (172, 250)], F, F_K, (3, 2), F_G, (-2, 0)); a.put(line([(182, 262), (183, 266)], 1), K)
    i = a.shape([(146 + d, 198), (138 + d, 212), (131, 228), (124, 244), (124, 258), (132, 266), (156, 267), (180 - d, 266), (188 - d, 258), (188 - d, 244), (181, 228), (174 + d, 212), (166 + d, 198)], F, F_K, (6, 5), F_D, (-4, -3))
    a.put(i & line([(157 + d, 206), (156 + d / 2, 230), (156, 250)], 5), F_D)
    for s in (-1, 1):
        for y in (212, 224, 236): a.put(i & line([(156 + d + s * 18, y - 3), (156 + d + s * 9, y + 3)], 3), K)
        a.put(i & line([(156 + s * 27, 240), (156 + s * 16, 246), (156 + s * 14, 260)], 2), K); a.put(i & line([(156 + s * 24, 248), (156 + s * 21, 260)], 4), F_G)
    if stump: a.put(oval(156 + d, 201, 13, 5), K); a.put(oval(156 + d, 201, 11, 3.4), "ac3232"); a.put(box(153 + d, 200, 160 + d, 202), "ffffff")
    else: collar_(a, [(144 + d, 205), (156 + d, 209), (168 + d, 205)])


def dead(a, v):
    if v in (45, 90, 135):
        for l in ([(176, 250), (188, 258), (206, 259)], [(132, 252), (146, 259), (164, 259)]): a.shape(tube(l, [6, 5, 4]), F_K, F_D, (2, 3))
        i = a.shape([(114, 254), (116, 242), (126, 236), (140, 240), (156, 243), (172, 236), (188, 236), (197, 246), (194, 258), (180, 264), (160, 260), (142, 259), (126, 266), (116, 264)], F, F_K, (3, 5), F_D, (0, -4)); stripes(a, i, (143, 156), 238, 256)
        for l in ([(180, 254), (190, 262), (212, 263)], [(124, 252), (136, 262), (154, 263)]): a.shape(tube(l, [8, 5, 4]), F, F_K, (2, 3), F_G, (-1, -2), lines=[[(l[2][0], 261), (l[2][0], 266)], [(l[2][0] - 4, 262), (l[2][0] - 4, 266)]])
        a.put(line([(118, 246), (128, 243), (134, 252)], 2), K)
    else:
        for x in (136, 176): a.shape(tube([(156 + (x - 156) * .6, 250), (x + (x > 156) * 8 - (x < 156) * 8, 260)], [7, 6]), F, F_K, (2, 3), F_G, (-1, -1))
        i = a.shape([(130, 252), (138, 238), (156, 233), (174, 238), (182, 252), (176, 264), (136, 264)], F, F_K, (5, 5), F_D, (0, -4)); a.put(i & line([(156, 240), (156, 262)], 2), K)
        for s in (-1, 1): a.put(i & line([(156 + s * 18, 244), (156 + s * 11, 252), (156 + s * 14, 262)], 2), K)


def upper(a, hind, dark):
    c = (F_K, F_D, F_D) if dark else (F, F_K, F_G)
    if hind: i = a.shape([(147, 218), (163, 218), (167, 228), (164, 240), (159, 250), (152, 250), (147, 240), (143, 228)], c[0], c[1], (3, 2), c[2], (-3, -1)); a.put(i & line([(150, 226), (158, 226), (159, 238)], 1), K)
    else: i = a.shape([(149, 224), (163, 224), (164, 236), (161, 253), (151, 253), (148, 236)], c[0], c[1], (3, 0), c[2], (-3, 0)); a.put(i & line([(157, 230), (155, 240), (157, 250)], 2), K)


def lower(a, hind, dark):
    c = (F_K, F_D, F_D) if dark else (F, F_K, F_G); a.shape([(151, 245), (161, 245), (161, 264), (152, 264)], c[0], c[1], (3, 0), c[2], (-2, 0), lines=[[(157, 250), (156, 260)]])


def paw(a, v, dark=False):
    p = {45: [(149, 258), (160, 257), (166, 262), (165, 266, 0), (149, 266, 0)], 90: [(148, 257), (160, 257), (168, 261), (168, 266, 0), (148, 266, 0)], 135: [(150, 258), (161, 257), (166, 261), (163, 266, 0), (149, 266, 0)], 180: [(150, 258), (162, 258), (163, 266, 0), (149, 266, 0)]}[v]
    a.shape(p, F_K if dark else F, F_D, (2, 2)); 
    if v < 135: a.put(line([(160, 262), (160, 266)], 1), K); a.put(line([(164, 263), (164, 266)], 1), K)


def tail(a, v): a.shape(tube([(156, 216), (147, 214), (137, 206), (131, 194)], [4, 3.6, 3, 2]) if v < 180 else tube([(156, 216), (161, 208), (170, 200), (174, 190)], [4, 3.6, 3, 2]), F_D, DARK, (1, 2), F, (-1, -1))


# ---------- poses: move = [right, up, forward], pitch = nose down ----------
def ease(t): t = min(max(t, 0), 1); return t * t * (3 - 2 * t)


def track(keys, t):
    if t <= keys[0][0]: return keys[0][1]
    for (t0, a), (t1, b) in zip(keys, keys[1:]):
        if t <= t1: return a + (b - a) * ease((t - t0) / (t1 - t0))
    return keys[-1][1]


def pose(**b):
    out = {n: {} for n in ("master", "hips", "head", "tail", "tailsit", *("foot" + k for k in FEET))}; out |= b
    return {n: {k: ([round(q, 2) for q in x] if isinstance(x, (list, tuple)) else x if k == "drawing" else round(x, 2)) for k, x in v.items()} for n, v in out.items()}


def seated(drawing="calm", d=(0, 0, 0), **s):  # his head in the user's sitting drawing: higher and further back than when he stands
    return dict(drawing=drawing, move=[d[0], -3 + d[1], -30 + d[2]], **s)


def step(ph, lift, reach, duty=.55):
    if ph < duty: return [0, 0, reach * (1 - 2 * ph / duty)]
    t = (ph - duty) / (1 - duty); return [0, lift * S(math.pi * t) ** .8, -reach * C(math.pi * t)]


def idle(i):
    p = i / 10 * TAU; return pose(hips=dict(drawing="sit", move=[0, .8 * S(p), 0]), head=seated(d=(0, .9 * S(p - .9), 0), pitch=1.2 * S(p - .5)), tailsit=dict(rot=11 * S(p + .6), pitch=6 * S(p + .6)))


def walk(i):
    ph = i / 20; b = ph * 2 * TAU; f = {"foot" + k: dict(move=step((ph + o) % 1, 9, 12)) for k, o in (("FL", 0), ("HR", .05), ("FR", .5), ("HL", .55))}
    return pose(hips=dict(drawing="stand", move=[1.2 * S(ph * TAU), -1.6 + 1.6 * C(b), 0], pitch=1.5 * S(b)), head=dict(drawing="calm", move=[0, 1.2 * C(b - .8), 0], pitch=2 * S(b - .6)), tail=dict(rot=6 * S(ph * TAU), pitch=5 * S(b)), **f)


def run(i):
    p = i / 6 * TAU; g = lambda o, r, l: dict(move=[0, max(0, S(p + o)) * l, r * C(p + o)])
    return pose(master=dict(move=[0, 2.5 + 2.5 * S(p + .6), 0]), hips=dict(drawing="stand", move=[0, 0, 0], pitch=7 * S(p + .4)), head=dict(drawing="calm", move=[0, -1.5 * S(p), 2], pitch=-5 * S(p + .4)), tail=dict(pitch=-26 + 8 * S(p)),
                footFL=g(0, 24, 13), footFR=g(-.5, 24, 13), footHL=g(2.5, 24, 12), footHR=g(2.0, 24, 12))


def attack(i):
    t = i / 32; crouch = max(track([(0, 0), (.12, 1), (.29, 1), (.33, 0)], t), 0); fly = track([(.29, 0), (.33, .3), (.37, .7), (.41, 1)], t); shake = .8 * S(i * 2.6) if .08 < t < .3 else 0
    return pose(master=dict(move=[0, 34 * fly, 46 * fly]), hips=dict(drawing="stand", move=[shake, -8 * crouch, -9 * crouch], pitch=6 * crouch - 20 * fly),
                head=dict(drawing="calm" if t < .02 else "snarl" if t < .3 else "bite", move=[shake * .5, -5 * crouch - 7 * fly, 3 * crouch + 5 * fly], pitch=-6 * crouch + 14 * fly), tail=dict(pitch=-20 * crouch - 34 * fly),
                **{"foot" + k: dict(move=[0, 20 * fly, 20 * fly + 5 * crouch] if k[0] == "F" else [0, (-2 + 4 * (k[1] == "L")) * fly + 1 * fly, -24 * fly]) for k in FEET})


def hit(s):
    def f(i):
        t = i / 30; k = track([(0, 0), (.05, 1), (.13, .7), (.3, 0)], t); w = track([(.1, 0), (.17, -.35), (.25, .12), (.3, 0)], t)
        return pose(hips=dict(drawing="stand", move=[s * (6 * k + 3 * w), -3 * k, -7 * k], rot=-s * (7 * k + 3 * w), pitch=-5 * k), head=dict(drawing="yelp" if t < .22 else "calm", move=[s * 4 * k, 2 * k - w, -3 * k], rot=-s * (10 * k + 4 * w), pitch=-12 * k - 4 * w), tail=dict(pitch=20 * k))
    return f


def kicked(i):
    t = i / 30; air = track([(0, 0), (.06, .5), (.17, 1), (.3, .15), (.34, 0)], t); back = track([(0, 0), (.33, 1), (.6, .8), (1, 0)], t); land = track([(.3, 0), (.34, 1), (.42, -.3), (.5, .2), (.58, 0)], t)
    shake = S((t - .62) * 50) * track([(.6, 0), (.66, 1), (.84, 1), (.92, 0)], t); scr = track([(.4, 0), (.45, 1), (.6, 1), (.66, 0)], t); st = S(t * 60) * scr
    walk_ = lambda o: track([(.62, 0), (.68, 1), (.92, 1), (1, 0)], t) * max(0, S(t * 26 + o)) * 6
    f = {"foot" + k: dict(move=[0, (12 if k[0] == "F" else 4) * air + max(st * (1 if k in ("FL", "HR") else -1), 0) * 6 + walk_(0 if k in ("FL", "HR") else math.pi), (18 if k[0] == "F" else 10) * air + 4 * land * (1 if k[0] == "F" else -1)]) for k in FEET}
    return pose(master=dict(move=[0, 18 * air, -44 * back]), hips=dict(drawing="stand", move=[2 * shake, -9 * max(land, 0) - 2 * scr, 0], rot=-6 * shake, pitch=-17 * air + 6 * land), head=dict(drawing="yelp" if t < .32 else "calm", move=[3 * shake, 3 * air - 3 * land, -4 * air], rot=-16 * shake, pitch=-14 * air + 5 * land + 5 * shake), tail=dict(pitch=24 * air, rot=14 * shake), **f)


def parried(i):
    t = i / 30; air = track([(0, 0), (.08, 1), (.22, .2), (.27, 0)], t); back = track([(0, 0), (.25, 1), (.9, .7), (1.5, 0)], t); land = track([(.22, 0), (.27, 1), (.36, 0)], t); daze = track([(.3, 0), (.45, 1), (1.0, 1), (1.12, 0)], t)
    sway = S((t - .3) * 7.5) * daze; shake = S((t - 1.08) * 55) * track([(1.05, 0), (1.1, 1), (1.3, 1), (1.38, 0)], t); up = lambda s: 5 * max(s * S((t - .3) * 7.5 + 1.6), 0) * daze
    f = {"foot" + k: dict(move=[0, (9 if k[0] == "F" else 3) * air + up(1 if k in ("FL", "HR") else -1), (14 if k[0] == "F" else 6) * air + (3 if k[0] == "F" else -3) * daze]) for k in FEET}
    return pose(master=dict(move=[6 * sway, 14 * air, -34 * back]), hips=dict(drawing="stand", move=[3 * sway + 2 * shake, -7 * land - 2 * daze, 3 * sway], rot=-4 * sway - 5 * shake, pitch=-15 * air + 3 * sway), head=dict(drawing="yelp" if t < .3 else "calm", move=[4 * sway + 3 * shake, -4 * daze + 2 * air, 3 * sway], rot=8 * sway - 18 * shake, pitch=-14 * air + 9 * daze + 7 * sway), tail=dict(pitch=20 * air + 14 * daze, rot=12 * shake), **f)


def daze(i, n=25):
    p = i / n * TAU; return dict(hips=dict(drawing="sit", move=[.8 * S(p), -.6 * abs(C(p)), 0], rot=1.5 * S(p + .4)), head=seated("dazed", (3 * S(p), 2 * C(p) - 1, 2 * S(p)), rot=6 * S(p + .7), pitch=5 * S(p + .7)), tailsit=dict(rot=-4 + 3 * S(p)))


def stunned(i):
    t = i / 30
    if i >= 15: return pose(**daze(i - 15))
    w = S(t * 30) * track([(0, .4), (.15, 1), (.3, .6)], t); sink = track([(.1, 0), (.3, 1)], t)
    if i < 10: return pose(hips=dict(drawing="stand", move=[3 * w, -9 * sink, -3 * sink], rot=-4 * w, pitch=-13 * sink + 2 * w), head=dict(drawing="yelp" if i < 4 else "calm", move=[3 * w, -3 * sink, 0], pitch=8 * w), tail=dict(pitch=14 * sink), footHL=dict(move=[0, 0, 8 * sink]), footHR=dict(move=[0, 0, 8 * sink]))
    pop = track([(.33, 1), (.4, -.3), (.47, 0)], t); d = daze(0); d["hips"]["move"] = [0, -5 * pop, 0]; d["head"]["move"][1] -= 4 * pop; return pose(**d)


def executed(i):
    t = i / 30
    if t < .147: return pose(**daze(i))
    k = t - .147; out = track([(0, 0), (.12, 26), (.3, 50), (.4, 56), (.52, 58)], k); y = track([(0, 0), (.08, 20), (.16, 16), (.3, -22), (.36, -16), (.42, -22)], k); turn_ = track([(0, 0), (.3, 250), (.36, 265), (.52, 270)], k); q = track([(.16, 0), (.2, 1), (.28, -.2), (.34, 0)], k)
    return pose(hips=dict(drawing="headless" if k < .2 else "lying", move=[0, -3 * q, 0], scale=[1 + .05 * q, 1 - .06 * q, 1]), head=seated("dazed", (out * .35, y, out * .85 + 4), pitch=turn_, rot=0))


def death(i):
    t = i / 30; h = track([(0, 1), (.1, .3), (.2, 0)], t); b = track([(.05, 0), (.25, 1), (.4, 1.5)], t); pop = track([(.43, 1), (.5, -.3), (.58, 0)], t); tw = S((t - .6) * 40) * track([(.55, 0), (.6, 1), (.7, 0)], t)
    if i < 13: return pose(hips=dict(drawing="stand", move=[0, -13 * b, -5 * h], pitch=-5 * h + 4 * b), head=dict(drawing="yelp" if t < .2 else "calm", move=[0, -7 * b, 0], pitch=-14 * h + 12 * b), tail=dict(pitch=22 * b), **{"foot" + k: dict(move=[0, 0, (9 if k[0] == "F" else -7) * b]) for k in FEET})
    return pose(hips=dict(drawing="dead", move=[0, 4 * pop, 0]), head=dict(drawing="dazed", move=[0, -43 + 6 * pop + tw, 14], pitch=24 + 4 * tw), tail=dict(move=[0, -34, 0], pitch=42 + 5 * tw))


def make(out):
    s = Sides("StrayDog", out, blood=.75); B = s.cfg["bones"]; m = 157
    B.clear(); B |= {"master": {"at": [m, 266]}, "hips": {"at": [m, 228, 0], "parent": "master"}, "neck": {"at": [m, 212, 26], "parent": "hips", "spring": {"stiff": 26, "damp": .35, "length": 30, "gain": .6, "turn": .4, "limit": 10}}, "head": {"at": [m, 203, 30], "parent": "neck"}, "tail": {"at": [m, 216, -38], "parent": "hips"}, "tailsit": {"at": [m, 248, -50], "parent": "hips"}}
    for k, (x, z) in FEET.items():
        f = 1 if k[0] == "H" else -1; B["foot" + k] = {"at": [m + x, 262, z], "parent": "master"}; B["knee" + k] = {"at": [m + x, 246, 100 * f], "parent": "hips"}
        B["up" + k] = {"at": [m + x, 228, z + 2], "to": [m + x, 246, z + 2 + 6 * f], "parent": "hips", "stretch": .3}; B["lo" + k] = {"at": [m + x, 246, z + 2 + 6 * f], "to": [m + x, 262, z], "parent": "up" + k, "reach": "foot" + k, "elbow": "knee" + k, "stretch": .3}
    s.parts.clear()

    def card(name, v, frame, src, at, bone, near=0, **p):
        """a drawing for side v whose point src lies on the point at = (x, y, z) of his body"""
        x, d = s.place(v, at[0], at[2]); s.parts[f"{name}@{v}#{p.get('drawing', '')}"] = {**{k: q for k, q in p.pop("old", {}).items() if k in ("area", "fill", "patches", "hidden", "outline", "keep", "without", "scale")}, "frame": list(frame), "views": [v], "face": v, "group": name, "thickness": 10, "bone": bone, "depth": round(d + near, 1), "anchor": [*src, round(m + x, 1), at[1]], **p}
    old = lambda k: dict(old=s.old[k]); fr = lambda k: s.old[k].get("frame", s.cfg["frame"]); on = dict(switch="hips"); H = (0, 203, 30)
    for v in VIEWS:
        for k in ("calm", "snarl", "bite", "yelp", "dazed"):
            p = dict(bone="head", flat="head", near=14, drawing=k, thickness=14)
            if v == 45: q, src = {"calm": ("head_side", (165, 205)), "snarl": ("head_snarl", (155, 201)), "bite": ("head_bite", (154, 172)), "yelp": ("head_yelp_r", (175, 215)), "dazed": ("head_dazed", (164, 206))}[k]; card("head", v, fr(q), src, H, **p, **old(q))
            else: card("head", v, s.draw(head90 if v == 90 else head_back, v, k if v == 90 else ""), (156, 204), H, **p)
        card("body", v, s.draw(body, v), (156, 0), (0, 0, 0), "hips", drawing="stand", **on)
        card("dead", v, s.draw(dead, v), (156, 0), (0, 0, 0), "hips", drawing="dead", **on)
        for k in ("sit", "headless", "lying"):
            if v < 135 or k == "lying": card("body", v, fr(k), (166, 0), (0, 0, 0), "hips", drawing=k, **on, **old(k))
            else: card("body", v, s.draw(sit_back, v, *((True,) if k == "headless" else ())), (156, 0), (0, 0, 0), "hips", drawing=k, **on)
        if v < 135: card("tailsit", v, fr("tail"), (166, 0), (0, 0, 0), "tailsit", near=-8, drawing="sit", **on, **old("tail"))
        else: card("tailsit", v, s.draw(tail, v, clean=True), (156, 216), (0, 256, -34), "tailsit", near=6, drawing="sit", **on)
        for k in ("stand", "dead"): card("tail", v, s.draw(tail, v, clean=True), (156, 216), (0, 216, -38), "tail", near=2 if v > 90 else -6, drawing=k, **on)
        for k, (x, z) in FEET.items():
            dark = v == 90 and x > 0; hind = k[0] == "H"; common = dict(views=[v], group="leg" + k, thickness=6, drawing="stand", switch="hips", depth=z)
            card("paw" + k, v, s.draw(paw, v, dark, clean=True), (156, 0), (x, 0, z), "foot" + k, thickness=6, drawing="stand", group="leg" + k, **on)
            s.parts[f"up{k}@{v}"] = dict(frame=s.draw(upper, hind, dark), anchor=[156, 0, m + x, 0], bone="up" + k, limb=["up" + k, "lo" + k, 0, 1], **common)
            s.parts[f"lo{k}@{v}"] = dict(frame=s.draw(lower, hind, dark), anchor=[156, 0, m + x, 0], bone="lo" + k, limb=["lo" + k, "foot" + k, 0, 1], **common)
    for n, f in dict(idle=idle, walk=walk, run=run, attack=attack, hit_left=hit(-1), hit_right=hit(1), kicked=kicked, parried=parried, stunned=stunned, executed=executed, death=death).items(): s.motions[n]["keys"] = {str(i): f(i) for i in range(s.motions[n]["frames"])}
    return s


if __name__ == "__main__": main(make)
