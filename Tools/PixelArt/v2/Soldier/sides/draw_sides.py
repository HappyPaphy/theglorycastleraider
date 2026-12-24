"""The Soldier's own sheet with four rows added below it: his head, coat, belt and shoes from the other sides (he looks to the right)."""
import sys, json, copy
from pathlib import Path
V = Path("D:/Game Project/theglorycastleraider/Tools/PixelArt/v2"); HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(V)); sys.dont_write_bytecode = True
from people_draw import *
DARK, MID, COAT, SHADE = "31363a", "36495a", "41515f", "2f3e4b"
H1, H2, H3, C1, C2 = "b9b9b9", "9b9b9b", "d1d1d1", "686868", "5a5a5a"
SHOE, SHOE_D, BELT = "47331e", "3c2915", "292621"

def quilt(a, m, x0, x1, y0, y1, flare=0, seam=None, gap=6):
    """his quilted coat: dark wavy stripes that spread towards the hem"""
    i = a.shape(m, COAT); mid = (x0 + x1) / 2
    for n, x in enumerate(np.arange(x0 + 2, x1, gap)):
        w = 1.2 * np.sin(n * 2.1); f = flare * (x - mid) / (x1 - x0) * 2
        for dx, c, t in ((0, DARK, 2), (3, MID, 2)): a.put(i & line([(x + dx, y0), (x + dx + w, y0 * .6 + y1 * .4), (x + dx + f - w, y1)], t), c)
    if seam is not None:
        s = i & line([(seam, y0), (seam + 1, (y0 + y1) / 2), (seam + 2 + flare * (seam - mid) / (x1 - x0) * 2, y1)], 2)
        a.put(s, "949494"); a.put(s & (YY % 5 == 0), K)
    return i

def torso(a, v):
    box_ = {45: (134, 183), 90: (142, 181), 135: (134, 182), 180: (131, 184)}[v]; x0, x1 = box_
    i = quilt(a, poly([(x0 + 9, 126), (x0 + 1, 138), (x0, 160), (x0 + 1, 194, 0), (x1 - 1, 194, 0), (x1, 160), (x1 - 1, 138), (x1 - 9, 126)]), x0, x1, 126, 194, seam={45: 171}.get(v))
    if v == 45:
        b = i & P((174, 134), (184, 134), (184, 150), (180, 161)); a.put(b, "530e0e"); a.put(i & P((177, 141), (183, 141), (183, 143), (177, 143)), "8f4e4e"); a.put(i & P((180, 138), (182, 138), (182, 152), (180, 152)), "8f4e4e")
    if v in (135, 180): a.put(i & line([({135: 148, 180: 158}[v], 126), ({135: 146, 180: 158}[v], 160), ({135: 148, 180: 158}[v], 194)], 1), K)

def hips(a, v):
    x0, x1 = {45: (133, 183), 90: (140, 180), 135: (133, 182), 180: (130, 184)}[v]
    quilt(a, poly([(x0 + 2, 186, 0), (x1 - 2, 186, 0), (x1 - 1, 197), (x1 + 6, 215, 0), (157, 217), (x0 - 6, 215, 0), (x0 + 1, 197)]), x0, x1, 186, 217, flare=6, seam={45: 171}.get(v))
    a.shape(poly([(x0 - 1, 187, 0), (x1 + 1, 187, 0), (x1 + 1, 196, 0), (x0 - 1, 196, 0)]), BELT, marks=[("c0c0c0", (abs(YY - 191) < 1) & (XX % 5 < 2) & (XX > x0 + 2) & (XX < x1 - 2))])

def shoe(a, v):  # beside the middle: the rig puts it under the right leg
    p = {45: [(151, 246, 0), (162, 246, 0), (163, 253), (172, 258), (175, 264), (172, 268, 0), (152, 268, 0), (149, 262)],
         90: [(147, 246, 0), (159, 246, 0), (160, 254), (171, 257), (179, 261), (180, 268, 0), (146, 268, 0), (145, 258)],
         135: [(152, 246, 0), (163, 246, 0), (164, 254), (171, 257), (173, 263), (169, 266, 0), (161, 268), (151, 267), (149, 258)],
         180: [(151, 246, 0), (163, 246, 0), (164, 254), (171, 259), (173, 265), (166, 267, 0), (150, 267, 0), (149, 257)]}[v]
    a.shape(poly(p), SHOE, SHOE_D, (2, 3), lines=[(SHOE_D, [(154, 250), (155, 258), (160, 262)])] if v < 135 else [[(150, 263), (163, 263)]])

def leg90(a):
    a.shape([(143, 192, 0), (159, 192, 0), (161, 208), (161, 220), (158, 232), (159, 252, 0), (147, 252, 0), (145, 236), (143, 224), (142, 210)], COAT, SHADE, (4, 0),
            lines=[[(152, 214), (156, 220), (155, 224)], [(148, 222), (147, 232)], [(140, 206), (143, 214)], [(151, 236), (150, 244)]])

def kneel90(a):
    a.shape([(141, 224), (142, 239, 0), (125, 239, 0), (122, 231), (128, 224)], SHOE, SHOE_D, (2, 3))
    a.shape([(144, 205, 0), (170, 205, 0), (177, 222), (177, 239, 0), (138, 239, 0), (137, 227), (149, 222)], COAT, SHADE, (4, 3), lines=[[(152, 226), (164, 226)], [(168, 230), (171, 224)]])

def kneel180(a):
    a.shape([(125, 205, 0), (188, 205, 0), (190, 222), (190, 238, 0), (123, 238, 0), (123, 222)], COAT, SHADE, (4, 4), lines=[[(157, 212), (157, 238)], [(134, 214), (131, 224)], [(178, 214), (182, 224)]])
    for x in (139, 174): a.shape([(x - 11, 226), (x + 9, 226), (x + 11, 236), (x + 8, 240), (x - 9, 240), (x - 12, 236)], SHOE, SHOE_D, (3, 2), lines=[(SHOE_D, [(x - 6, 233), (x + 6, 233)])])

def head45(a, kind):
    a.shape([(139, 98), (138, 116), (134, 129), (141, 139), (160, 142), (182, 138), (193, 131), (188, 122), (189, 98)], C1, C2, (6, 4), C2, (0, 0))
    a.shape([(137, 112), (135, 94), (140, 82), (153, 74), (168, 73), (181, 79), (188, 90), (189, 101, 0), (180, 92), (168, 94), (164, 104, 0), (153, 107), (143, 114, 0)], H1, H2, (4, 4), H3, (-5, -3), lines=[("1f2020", [(172, 74), (176, 82), (178, 90)], 2)])
    cell, rect, shift = FACES[kind]; cx = 172
    a.put(oval(cx, 106, 18, 19.5), K); i = oval(cx, 106, 16, 17.5); a.put(i, SKIN); a.put(i & ~move(i, 3, -2), SKIN_D); a.put(i & box(130, 80, 200, 94), "b99e83")
    f = Art(); f.theirs(SOLDIER, rect, (shift[0] + 16, shift[1] + 1), cell=cell); c = f.px[..., :3].astype(int)
    m = oval(cx, 106, 14.5, 16) & (f.px[..., 3] > 0) & ~((c[..., 0] - c[..., 2] > 25) & (c[..., 1] > 100)); a.px[m] = f.px[m]

def head90(a, kind):
    a.shape([(142, 96), (140, 116), (135, 128), (142, 139), (160, 142), (178, 138), (184, 131), (177, 122), (176, 98)], C1, C2, (6, 4))
    i = a.shape([(168, 86, 0), (184, 86, 0), (185, 100), (191, 108, 0), (186, 111, 0), (187, 117), (183, 124), (175, 126), (167, 122), (162, 110), (163, 96)], SKIN, SKIN_D, (0, 3), marks=[("b99e83", box(160, 86, 190, 94)), (SKIN_D, box(160, 94, 166, 118))])
    a.put(i & line([(173, 97), (182, 98)] if kind != "alert" else [(173, 95), (182, 94)], 2, False), K)
    if kind == "alert": a.put(i & box(175, 99, 183, 105), K); a.put(i & box(176, 101, 183, 104), "ffffff"); a.put(i & box(180, 101, 182, 104), K)
    elif kind == "hurt": a.put(i & line([(175, 101), (180, 103), (175, 105)], 2, False), K)
    else: a.put(i & line([(174, 102), (181, 102)], 2, False), K); a.put(i & box(174, 104, 176, 105), K)
    if kind in ("shout", "hurt"): a.put(P((174, 113), (190, 113), (188, 122), (176, 121)) & i, K); a.put(box(177, 115, 186, 117) & i, "ffffff"); a.put(box(178, 118, 185, 120) & i, "7c3131")
    else: a.put(i & box(177, 117, 187, 119), K)
    a.shape([(139, 112), (137, 94), (142, 82), (155, 74), (170, 74), (182, 80), (188, 91, 0), (170, 92), (161, 98), (154, 108), (148, 114, 0)], H1, H2, (4, 5), H3, (-5, -3), lines=[[(150, 106), (158, 95), (170, 88), (186, 88)]])
    a.put(line([(145, 119), (153, 113), (160, 104)], 2), K)

def head135(a):
    a.shape(poly([(182, 96), (188, 104), (187, 116), (180, 120), (174, 104)]), SKIN, SKIN_D, (3, 2))
    a.shape([(138, 100), (137, 118), (131, 130), (139, 140), (158, 143), (178, 139), (186, 130), (180, 118), (181, 98)], C1, C2, (7, 4), lines=[(C2, [(150, 122), (147, 136)], 2), (C2, [(166, 122), (168, 137)], 2)])
    a.shape([(135, 111), (134, 94), (140, 82), (153, 74), (168, 74), (180, 80), (187, 93), (187, 102, 0), (178, 108), (160, 115), (144, 115)], H1, H2, (5, 5), H3, (-5, -3), lines=[("1f2020", [(148, 76), (143, 92), (146, 113)], 2), [(134, 107), (146, 111), (162, 110), (188, 98)]])

def head180(a):
    a.shape([(135, 100), (134, 118), (128, 129), (136, 140), (157, 143), (178, 140), (187, 129), (180, 118), (180, 100)], C1, C2, (7, 4), lines=[(C2, [(147, 122), (143, 137)], 2), (C2, [(166, 122), (170, 137)], 2)])
    a.shape([(132, 111), (131, 94), (137, 82), (149, 74), (165, 74), (177, 82), (183, 94), (182, 111), (170, 116), (157, 117), (144, 116)], H1, H2, (6, 5), H3, (-5, -3), lines=[("1f2020", [(158, 74), (159, 94), (158, 116)], 2), [(130, 107), (144, 112), (157, 113), (171, 112), (185, 107)]])

KIND = ("calm", "alert", "shout", "hurt")
CELLS = {**{(c, 12): (head45, k) for c, k in enumerate(KIND)}, **{(c, 13): (head90, k) for c, k in enumerate(KIND)}, (4, 12): (head135,), (4, 13): (head180,), (5, 13): (leg90,), (5, 12): (kneel90,), (6, 12): (kneel180,)}
VIEWS = (45, 90, 135, 180)
for c, v in enumerate(VIEWS): CELLS |= {(c, 14): (torso, v), (c + 4, 14): (hips, v), (c, 15): (shoe, v)}
sheet = np.round(read_image(C / SOLDIER) * 255).astype(np.uint8)
new = np.zeros((4 * 312, sheet.shape[1], 4), np.uint8)
for (c, r), (f, *arg) in CELLS.items():
    a = Art(); f(a, *arg); new[(r - 12) * 312:(r - 11) * 312, c * 312:(c + 1) * 312] = a.px
out = HERE / "Soldier"; out.mkdir(exist_ok=True)
write_png(out / "drawings.png", np.vstack([sheet, new]))

cfg = json.loads((V / "Soldier/Soldier.json").read_text(encoding="utf-8")); parts = cfg["parts"]
cfg["image"] = str(out / "drawings.png")
for n in ("head", "head_alert", "head_shout", "head_hurt", "head_hurt2", "torso", "hips"): parts[n]["views"] = [0]
for n in ("footL", "footR"): parts[n]["views"] = [0]
for n in ("legL", "legR"): parts[n]["views"] = [0, 45, 135, 180]
def add(name, frame, v, **s): parts[f"{name}@{v}"] = {"frame": list(frame), "views": [v], "face": v, "group": name, **s}
for v in VIEWS:
    for n, k in enumerate(("calm", "alert", "shout", "hurt", "hurt_right")):
        cell = {45: (min(n, 3), 12), 90: (min(n, 3), 13), 135: (4, 12), 180: (4, 13)}[v]
        add(f"head_{k}", cell, v, bone="head", drawing=k, depth=17, thickness=20); parts[f"head_{k}@{v}"]["group"] = "head"
    c = VIEWS.index(v)
    add("torso", (c, 14), v, bone="torso", depth=0, thickness=16)
    add("hips", (c + 4, 14), v, bones=["hips", "skirt"], blend=[175, 196], depth=11 if v == 180 else 24, thickness=10)
    import math
    for side, x in (("L", 54 - 77), ("R", 98 - 77)):
        t = math.radians(v); sx, d = x * math.cos(t) - 4 * math.sin(t), -4 * math.cos(t) - x * math.sin(t)
        add("foot" + side, (c, 15), v, bone="foot" + side, drawing="stand", switch="hips", depth=round(d, 1), thickness=6, anchor=[77, 230, round(77 + sx, 1), 230])
        if v == 180 and side == "R": parts["footR@180"]["scale"] = [-1, 1]
parts["kneel"]["views"] = [0]; parts["kneel@45"] = {**parts["kneel"], "views": [45], "face": 45, "group": "kneel"}
for v, c in ((90, 5), (135, 6), (180, 6)): add("kneel", (c, 12), v, bone="hips", drawing="kneel", depth=8, thickness=10)
parts["stump"]["views"] = [0, 45]
for v in (90, 135, 180): parts[f"stump@{v}"] = {**parts["stump"], "views": [v], "face": v, "group": "stump", "depth": 17}
for side, d in (("L", 20), ("R", -20)): add("leg" + side, (5, 13), 90, bones=["thigh" + side, "shin" + side], blend=[190, 207], drawing="stand", switch="hips", depth=d, thickness=8)
cfg["view_yaw"] = {"attack@45": {"sword": -1.1}, "attack2@135": {"sword": -1.3}}
(out / "Soldier.json").write_text(json.dumps(cfg)); 
# From the front the blade is drawn behind his head and gets bigger instead of coming closer. From the other sides that shows,
# so there the blade stays on its handle and the sword really swings: back over the shoulder, then down and forward.
SWING = {0: (-10, 0, 20), 2: (-45, 0, 26), 5: (-58, 0, 26), 6.5: (-50, 0, 24), 8: (20, -4, 12), 10: (66, -18, 0), 12: (84, -30, 0), 13: (87, -34, 0)}  # pitch, yaw, rot
motions = json.loads((V / "Soldier/motions.json").read_text(encoding="utf-8"))
for name, a in motions.items():
    for f, k in a["keys"].items():
        k.pop("blade", None)
        if "sword" in k: k["sword"].pop("drawing", None)
        if name in ("attack", "attack2") and "sword" in k:
            m, x = (1 if name == "attack" else -1), 2 if float(f) == 2.5 else float(f)
            pitch, yaw, rot = SWING[x]; k["sword"] |= {"pitch": pitch, "yaw": yaw * m, "rot": rot * m}
(out / "motions.json").write_text(json.dumps(motions))

