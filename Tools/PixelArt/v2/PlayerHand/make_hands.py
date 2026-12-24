"""Writes the rig (<Set>.json) and the poses (<Set>_motions.json) of every weapon grip. Run it with any Python that has numpy.

A grip is one drawing of the weapon with the gloves on it; arms are 3D sleeves that reach for the wrists. A pose says where the
fist is *seen* (x, y in the 722x543 cell, z = towards the player), which way the weapon points (turn = degrees to the left from
straight up, tilt = degrees away from the player) and its roll around its own length. The screen shows x 95-627, y 97-404.
"""
import json, math, random
from pathlib import Path
import numpy as np

HERE, FAR, W, H = Path(__file__).resolve().parent, 700, 722, 543
NAVY, STITCH, SKIN, TAN = [27, 23, 67], [60, 55, 112], [238, 195, 154], [212, 157, 104]
REST, RING = (466, 357, 0), 56


def world(x, y, z=0): return np.array([(x - W / 2) * (FAR - z) / FAR, (H / 2 - y) * (FAR - z) / FAR, z])
def screen(p): return [p[0] * FAR / (FAR - p[2]) + W / 2, H / 2 - p[1] * FAR / (FAR - p[2]), p[2]]


# ---- the drawings: cell in PlayerHand_drawings.png, point held by the fist, size, direction of the weapon, outline to cut, wrists ----
HOLD = {
    "sword": dict(cell=0, at=(466, 357), turn=6.6, wrist=(512, 359), area=[[430,130],[480,130],[490,325],[519,344],[508,372],[488,376],[490,400],[460,400],[440,380],[440,330]]),
    "guard2": dict(cell=1, at=(537, 300), scale=.49, turn=78, wrist=(533, 358), left=(191, 283),
                   area=[[95,170],[262,170],[262,215],[440,240],[480,240],[500,250],[580,250],[615,290],[610,335],[566,330],[556,359],[511,362],[500,330],[488,306],[460,322],[435,320],[430,295],[262,262],[240,268],[220,290],[163,279],[165,232],[95,215]]),
    "dagger": dict(cell=2, at=(408, 322), turn=-74, wrist=(414, 353), area=[[366,305],[372,296],[415,295],[435,305],[470,285],[522,285],[522,300],[440,325],[436,349],[396,359],[388,340],[366,342]]),
    "spear": dict(cell=4, at=(508, 440), turn=37, wrist=(543, 440), area=[[370,262],[384,262],[450,312],[455,335],[512,420],[528,418],[546,427],[546,453],[522,453],[522,462],[500,464],[490,445],[490,428],[425,350],[412,336]]),
    "spear2": dict(cell=8, at=(508, 440), turn=37, wrist=(543, 440), left=(466, 423),
                   area=[[370,262],[384,262],[450,312],[455,335],[480,375],[510,395],[510,415],[528,418],[546,427],[546,453],[522,453],[522,462],[500,464],[490,445],[490,432],[484,418],[478,430],[452,420],[462,400],[460,385],[425,350],[412,336]]),
    "spearguard": dict(cell=9, at=(540, 360), scale=.49, turn=76, wrist=(540, 410), left=(197, 333),
                       area=[[0,170],[80,190],[190,225],[262,235],[264,262],[500,318],[505,305],[582,305],[722,372],[722,420],[578,372],[562,411],[518,414],[500,380],[495,350],[262,290],[230,318],[224,343],[169,329],[175,262],[0,222]]),
    "shield": dict(cell=7, at=(385, 285), scale=.8, turn=0, wrist=(436, 301), wz=16, area=[[280,200],[462,200],[462,265],[456,288],[449,291],[428,315],[437,330],[452,330],[447,525],[280,525]],
                   more={"without": [NAVY, STITCH, SKIN, TAN], "hidden": [[[436,312],[452,316],[450,372],[436,372]]]}),
    "shield2": dict(cell=10, at=(478, 340), turn=0, wrist=(538, 360), left=(446, 411), wz=16, area=[[418,280],[552,280],[552,345],[547,352],[528,369],[538,385],[538,543],[418,543]],
                    more={"without": [NAVY, STITCH, SKIN, TAN], "hidden": [[[419,396],[440,401],[452,421],[440,470],[419,480]], [[528,366],[537,372],[536,410],[528,410]]]}),
    "palm": dict(cell=6, at=(504, 358), turn=0, wrist=(504, 381), left=(478, 411), area=[[460,330],[538,330],[538,360],[524,379],[485,384],[475,370],[460,355]]),
}
HOLD["sword2"] = HOLD["sword"] | dict(left=(426, 405))

ARM = {"R": dict(shoulder=(730, 960, 270), elbow=(745, 600, 170), pole=(960, 760, 200))}
ARM["L"] = {k: (W - v[0], v[1], v[2]) for k, v in ARM["R"].items()}


def unit(v): return v / np.linalg.norm(v)


def frame(turn, tilt=0, roll=0):
    """axes of a weapon that points this way with its drawn side to the player: [side, along, face]"""
    t, f, r = (math.radians(v) for v in (turn, tilt, roll))
    a = np.array([-math.sin(t) * math.cos(f), math.cos(t) * math.cos(f), -math.sin(f)])
    n = unit(np.array([0, 0, 1.0]) - a * a[2])
    n = n * math.cos(r) + np.cross(a, n) * math.sin(r)
    return np.stack([np.cross(a, n), a, n], 1)


def euler(m):
    return [math.degrees(math.atan2(m[2, 1], m[2, 2])), math.degrees(math.asin(max(-1, min(1, -m[2, 0])))), math.degrees(math.atan2(m[1, 0], m[0, 0]))]


def spline(keys, t):
    """smooth curve through the keys [(time, value, value, ...)], without overshooting at stops"""
    k = np.array(keys, float); x, y = k[:, 0], k[:, 1:]
    if len(x) == 1: return y[0]
    d = np.diff(y, axis=0) / np.diff(x)[:, None]; m = np.zeros_like(y); m[0], m[-1] = d[0], d[-1]
    for i in range(1, len(x) - 1):
        w1, w2 = 2 * (x[i + 1] - x[i]) + x[i] - x[i - 1], x[i + 1] - x[i] + 2 * (x[i] - x[i - 1]); same = d[i - 1] * d[i] > 0
        m[i][same] = ((w1 + w2) / (w1 / np.where(same, d[i - 1], 1) + w2 / np.where(same, d[i], 1)))[same]
    t = min(max(t, x[0]), x[-1]); i = min(np.searchsorted(x, t, "right") - 1, len(x) - 2); h = x[i + 1] - x[i]; u = (t - x[i]) / h
    return y[i] * (1 + 2 * u) * (1 - u) ** 2 + h * m[i] * u * (1 - u) ** 2 + y[i + 1] * u * u * (3 - 2 * u) + h * m[i + 1] * u * u * (u - 1)


def stitches(seed, start, end):
    """the short light strokes of the sleeves: [around, around, along, along, colour]"""
    r, out = random.Random(seed), []
    for k in range(0, RING, 8):
        s = start + r.uniform(0, 25)
        while s < end - 14:
            n = r.uniform(24, 44); out.append([k, k + 2, round(s), round(min(s + n, end - 8)), STITCH]); s += n + r.uniform(14, 34)
    return out


def rnd(v): return [round(float(i), 2) for i in v]


class Set:
    def __init__(self, name, holds, hands="R", elbow=None, sleeve=(50, 47, 33, 17), bare=True):
        self.name, self.holds, self.hands, self.anims = name, holds, hands, {}
        self.bones, self.parts = {"grip": {"at": list(REST)}}, {}
        for side in hands:
            a = ARM[side]; p = self.wrist(holds[0], side)
            self.bones |= {f"shoulder{side}": {"at": list(a["shoulder"])}, f"wrist{side}": {"at": rnd(screen(p + world(*REST))), "parent": "grip"},
                           f"pole{side}": {"at": list(a["pole"])},
                           f"upper{side}": {"at": list(a["shoulder"]), "to": list(a["elbow"]), "parent": f"shoulder{side}", "stretch": .05},
                           f"fore{side}": {"at": list(a["elbow"]), "to": rnd(screen(p + world(*REST))), "parent": f"upper{side}", "reach": f"wrist{side}", "elbow": f"pole{side}", "stretch": .05}}
            S0, E, P = world(*a["shoulder"]), world(*a["elbow"]), p + world(*REST)
            u = np.linalg.norm(E - S0); f = np.linalg.norm(P - E); self.reach = u + f
            pair = [f"upper{side}", f"fore{side}"]
            S0, E, P = np.array(a["shoulder"], float), np.array(a["elbow"], float), np.array(screen(P))  # the sleeve is measured in drawn pixels
            u = np.linalg.norm(E - S0); f = np.linalg.norm(P - E); T = u + f
            self.parts[f"sleeve{side}"] = {"bones": pair, "group": f"sleeve{side}", "soft": 70, "seed": 2, "short": 20 if bare else 4,
                                           "radius": [[0, sleeve[0]], [u, sleeve[1]], [u + f * .5, sleeve[2]], [T - 40, sleeve[3]], [T - 20, sleeve[3] - 1]],
                                           "segments": RING, "stripes": [NAVY] * RING, "marks": stitches(5 if side == "R" else 9, u * .5, T - 20)}
            if bare:
                self.parts[f"skin{side}"] = {"bones": pair, "group": f"skin{side}", "soft": 70, "short": -5, "radius": [[0, 3], [T - 60, 4], [T - 40, 11], [T + 5, 11]],
                                             "segments": RING, "stripes": [SKIN] * RING, "marks": [[k, k + 3, round(T - 19), round(T - 4), TAN] for k in range(2, RING, 9)]}
        if len(holds) > 1: self.bones["grip"]["note"] = "drawings: " + ", ".join(holds)
        for h in holds:
            d = HOLD[h]
            self.parts[h] = {"bone": "grip", "group": "held", "frame": [d["cell"] % 4, d["cell"] // 4], "depth": 0, "thickness": d.get("thick", 12),
                             "anchor": [*d["at"], *REST[:2]], "scale": d.get("scale", 1), "area": d["area"]} | ({"drawing": h} if len(holds) > 1 else {}) | d.get("more", {})

    def wrist(self, hold, side):
        d = HOLD[hold]; w = d["wrist"] if side == "R" else d["left"]
        return np.array([(w[0] - d["at"][0]) * d.get("scale", 1), -(w[1] - d["at"][1]) * d.get("scale", 1), d.get("wz", 0)])

    def pose(self, hold, v, shoulders=None):
        """v = x, y, z, turn, tilt, roll"""
        d = HOLD[hold]; at = world(*v[:3]); R = frame(*v[3:6]) @ frame(d["turn"]).T; e = euler(R)
        p = {"grip": {"move": rnd(at - world(*REST)), **dict(zip(("pitch", "yaw", "rot"), rnd(e)))} | ({"drawing": hold} if len(self.holds) > 1 else {})}
        if hasattr(self, "fist"): p["palmL"] = {"rot": self.fist}
        for side in self.hands:
            w = self.wrist(hold, side); p[f"wrist{side}"] = {"move": rnd(w - self.wrist(self.holds[0], side))}
            S0 = world(*ARM[side]["shoulder"]); S1 = S0 + np.array(list(shoulders[side]) if shoulders and side in shoulders else [0, 0, 0.]); P = at + R @ w
            far = np.linalg.norm(P - S1)
            if far > self.reach * .985: S1 = P + (S1 - P) * self.reach * .985 / far
            if far < self.reach * .45: S1 = P + (S1 - P) * self.reach * .45 / far
            p[f"shoulder{side}"] = {"move": rnd(S1 - S0)}; p[f"pole{side}"] = {"move": rnd(S1 - S0)}
        return p

    def anim(self, name, seconds, fps, keys, hold=None, shoulders=None, breathe=0, swap=None):
        """keys = {share of the time: (x, y, z, turn, tilt, roll)}; breathe = extra frames at 12 fps of resting after the move"""
        n = round(seconds * fps); out = {}; ks = [(t, *v) for t, v in sorted(keys.items())]; hold = hold or self.holds[0]
        for i in range(n):
            out[str(i)] = self.pose(hold if not swap or i / n < swap[0] else swap[1], spline(ks, i / max(n - 1, 1)), shoulders)
        self.anims[name] = {"frames": n, "fps": fps, "loop": False, "keys": out}
        return out

    def rest(self, v, n=16, up=3, turn=1.2, hold=None):
        """breathing: half a breath, played forwards and backwards by the game's clip"""
        keys = {}
        for i in range(n):
            u = (1 - math.cos(math.pi * i / (n - 1))) / 2; w = list(v); w[1] -= up * u; w[2] += 5 * u; w[3] += turn * u; w[4] += 1.5 * u
            keys[str(i)] = self.pose(hold or self.holds[0], w)
        self.anims["rest"] = {"frames": n, "fps": 12, "loop": False, "keys": keys}

    def left_fist(self, hold):
        """the same glove, mirrored, under the right one on the handle"""
        area = [[721 - x, y] for x, y in ([444,330],[470,328],[490,327],[519,344],[508,372],[488,376],[470,374],[444,374])]
        self.bones["palmL"] = {"at": [470, 393], "parent": "grip"}; self.fist = 13.2
        self.parts["fistL"] = {"bone": "palmL", "group": "fistL", "frame": [3, 0], "depth": 0, "thickness": 13, "anchor": [255, 357, 470, 393], "area": area, "drawing": hold, "switch": "grip"}

    def shaft(self, hold):
        """the spear goes on behind the fist, longer than it was drawn"""
        d = HOLD[hold]; t = math.radians(d["turn"]); x, y = REST[:2]; far = lambda n: rnd([x + math.sin(t) * n, y + math.cos(t) * n])
        self.bones |= {"shaftA": {"at": [x, y], "to": far(150), "parent": "grip"}, "shaftB": {"at": far(150), "to": far(330), "parent": "shaftA"}}
        wood, dark = [110, 66, 46], [76, 41, 25]
        self.parts["shaft"] = {"bones": ["shaftA", "shaftB"], "group": "shaft", "radius": [6.5, 7], "soft": 2, "short": 0, "stripes": [wood] * 26,
                               "marks": [[k, k + 4, s, s + 22, dark] for k in (2, 11, 20) for s in range(10 + k * 2, 300, 40)]}

    def flames(self):
        self.bones["flame"] = {"at": [466, 352, 8], "parent": "grip", "empty": True}; self.fire = []
        for f in json.loads((HERE / "flames.json").read_text()):
            self.fire.append(f"f{f[0]}" if f else "none")
            if f: self.parts[f"f{f[0]}"] = {"bone": "flame", "drawing": f"f{f[0]}", "group": "flame", "frame": [f[0] % 4, f[0] // 4], "depth": 8, "thickness": 6, "outline": 0,
                                            "anchor": [f[1], f[2], 466, 361], "keep": [[172, 50, 50], [214, 78, 0], [214, 214, 0]]}

    def save(self):
        (HERE / f"{self.name}_motions.json").write_text(json.dumps(self.anims, separators=(",", ":")).replace('},"', '},\n"'), "utf-8")
        cfg = {"image": "Tools/PixelArt/v2/PlayerHand/PlayerHand_drawings.png", "cell": [W, H], "camera": FAR, "outline": 3,
               "animations": f"{self.name}_motions.json", "bones": self.bones, "parts": self.parts}
        (HERE / f"{self.name}.json").write_text("{\n" + ",\n".join(f'"{k}": ' + ("{\n  " + ",\n  ".join(f'"{n}": {json.dumps(v)}' for n, v in x.items()) + "\n}" if k in ("bones", "parts") else json.dumps(x)) for k, x in cfg.items()) + "\n}\n", "utf-8")


# ---- one-handed sword ----
s = Set("Sword1H", ["sword"])
READY = (466, 357, 0, 11, 26, 0)  # the blade leans forward a little
s.anim("raise", .42, 60, {0: (520, 590, 60, -22, -10, 0), .45: (482, 400, 10, 2, 6, 0), .72: (462, 345, -5, 10, 3, 0), 1: READY})
s.rest(READY)
s.anim("slash1", .2, 120, {0: (565, 185, 120, -30, -30, 0), .18: (515, 200, 20, -14, 10, 12), .36: (440, 248, -130, 6, 42, 22), .54: (388, 318, -220, 20, 56, 28), .74: (325, 405, -150, 38, 58, 32), 1: (235, 615, 20, 56, 48, 35)})  # over the shoulder, then out in front
s.anim("slash2", .25, 120, {0: (215, 220, 70, 58, -10, 165), .18: (262, 225, -30, 44, 20, 150), .36: (345, 265, -160, 20, 44, 125), .54: (430, 328, -220, -12, 56, 60), .74: (520, 408, -120, -38, 56, 25), 1: (680, 620, 60, -66, 45, 10)})
s.anim("guard", .24, 60, {0: (462, 372, 60, 28, 0, 0), .22: (440, 338, 120, 47, -4, 0), .45: (452, 356, 105, 41, 0, 0), .7: (448, 349, 112, 44, -1, 0), 1: (449, 351, 110, 43, -1, 0)})
s.save()

NEAR = {"R": (0, 0, 120), "L": (0, 0, 120)}  # the guard is held close to the face

# ---- two-handed sword ----
s = Set("Sword2H", ["sword2", "guard2"], "RL"); s.left_fist("sword2")
READY = (446, 350, 0, 9, 24, 0)
s.anim("raise", .42, 60, {0: (480, 600, 60, -22, -10, 0), .45: (458, 394, 10, 1, 6, 0), .72: (443, 338, -5, 9, 3, 0), 1: READY})
s.rest(READY)
s.anim("slash1", .2533, 120, {0: (440, 160, 130, -16, -35, 0), .18: (418, 192, 50, -6, 8, 4), .38: (385, 270, -90, 5, 42, 8), .54: (370, 335, -150, 10, 56, 10), .76: (345, 440, -80, 18, 62, 12), 1: (315, 660, 60, 26, 55, 12)})  # straight down and out
s.anim("slash2", .25, 120, {0: (235, 190, 120, 48, -15, -8), .18: (278, 202, 30, 30, 16, -12), .38: (350, 268, -100, 4, 42, -18), .54: (405, 332, -150, -14, 55, -24), .76: (490, 430, -70, -42, 58, -28), 1: (620, 660, 80, -66, 48, -28)})
s.anim("guard", .2593, 60, {0: (545, 335, 320, 66, 0, 0), .22: (537, 288, 368, 81, 0, 0), .45: (537, 307, 348, 77, 0, 0), .7: (537, 298, 357, 78.5, 0, 0), 1: (537, 300, 355, 78, 0, 0)}, "guard2", NEAR)
s.save()

# ---- dagger, held back of the hand up ----
s = Set("Dagger", ["dagger"])
READY = (408, 322, 0, -74, 0, 0)
s.anim("raise", .4, 60, {0: (440, 600, 60, -112, 0, 0), .45: (420, 368, 10, -82, 8, 0), .72: (404, 310, -5, -70, 4, 0), 1: READY})
s.rest(READY, turn=2)
s.anim("slash1", .156, 120, {0: (545, 225, 110, -62, -25, 0), .2: (485, 225, 10, -45, 10, 0), .42: (415, 268, -150, -20, 44, 0), .58: (375, 310, -210, 0, 54, 0), .78: (310, 400, -130, 20, 54, 0), 1: (205, 615, 30, 38, 45, 0)})  # out in front
s.anim("slash2", .2083, 120, {0: (215, 265, 80, 12, -15, 0), .2: (265, 250, -20, -4, 14, 0), .42: (345, 270, -160, -20, 44, 0), .58: (412, 312, -210, -36, 54, 0), .78: (520, 402, -110, -58, 52, 0), 1: (690, 625, 60, -82, 40, 0)})
s.anim("guard", .29, 120, {0: (345, 360, 20, -22, 0, 0), .25: (385, 250, 90, -50, 0, 0), .5: (440, 215, 110, -74, 0, 0), .72: (520, 250, 70, -90, 0, 0), 1: (720, 600, 40, -108, 0, 0)})
s.save()

# ---- spear in one hand, then in two ----
for name, hold, hands in (("Spear1H", "spear", "R"), ("Spear2H", "spear2", "RL")):
    s = Set(name, [hold] + (["spearguard"] if hands == "RL" else []), hands); s.shaft(hold)
    READY = (508, 440, 0, 37, 0, 0)
    s.anim("raise", .32, 60, {0: (600, 640, 40, 20, -10, 0), .5: (522, 468, 5, 31, 6, 0), .75: (504, 430, -5, 39, 3, 0), 1: READY})
    s.rest(READY)
    s.anim("slash1", .325, 120, {0: (530, 425, 20, 38, 25, 0), .12: (480, 365, -70, 41, 50, 0), .26: (428, 318, -170, 44, 62, 0), .38: (425, 314, -178, 44, 62, 0), .62: (500, 410, -40, 39, 42, 0), 1: (640, 660, 60, 32, 15, 0)})
    s.anim("slash2", .25, 120, {0: (560, 180, 60, 60, 15, 0), .18: (500, 178, -10, 66, 40, 0), .38: (415, 205, -140, 73, 58, 0), .5: (405, 218, -150, 75, 58, 0), .72: (440, 350, -50, 60, 42, 0), 1: (580, 660, 60, 40, 15, 0)})
    s.anim("slash3", .2917, 120, {0: (590, 290, 90, -12, -20, 0), .2: (545, 285, 0, 4, 14, 0), .42: (470, 310, -140, 24, 45, 0), .58: (425, 345, -190, 35, 55, 0), .78: (370, 430, -100, 48, 57, 0), 1: (290, 690, 50, 60, 50, 0)})  # chopped down, out in front
    if hands == "RL":
        s.anim("guard", .3519, 60, {0: (548, 396, 320, 64, 0, 0), .2: (540, 347, 368, 79, 0, 0), .42: (540, 367, 348, 75, 0, 0), .68: (540, 358, 357, 76.5, 0, 0), 1: (540, 360, 355, 76, 0, 0)}, "spearguard", NEAR)
    s.save()

# ---- wooden shield ----
for name, hold, hands, k in (("Shield1H", "shield", "R", 0), ("Shield2H", "shield2", "RL", 0)):
    s = Set(name, [hold], hands)
    READY = (478, 340, 0, 0, 0, -8)
    s.anim("raise", .42, 60, {0: (520, 660, 40, -14, 0, -30), .45: (486, 382, 10, -3, 0, -14), .72: (475, 328, 0, 1.5, 0, -6), 1: READY})
    s.rest(READY, turn=.6)
    s.anim("guard", .2407, 60, {0: (440, 325, 60, -5, -6, -14), .22: (383, 270, 175, 2.5, 4, 3), .45: (387, 291, 130, -1, -2, 0), .7: (385, 283, 144, .5, 0, 0), 1: (385, 285, 140, 0, 0, 0)})
    s.save()

# ---- fire ----
for name, hands in (("Fire1H", "R"), ("Fire2H", "RL")):
    s = Set(name, ["palm"], hands, bare=False, sleeve=(50, 46, 34, 20)); s.flames()
    if hands == "RL": s.parts["clasp"] = {"bone": "grip", "group": "clasp", "frame": [1, 1], "depth": 26, "thickness": 8, "anchor": [504, 379, 466, 357], "without": [NAVY, STITCH],
                                          "area": [[474,420],[490,411],[535,411],[546,430],[546,452],[520,459],[500,452],[484,441]]}
    READY = (504, 358, 0, 0, 0, 0)
    s.anim("raise", .42, 60, {0: (520, 600, 40, -16, 0, 0), .45: (508, 396, 5, -3, 0, 0), .72: (502, 346, 0, 2, 0, 0), 1: READY})
    s.rest(READY)
    cast = s.anim("slash1", .5, 60, {0: (504, 352, 0, 0, 0, 0), .1: (502, 372, 50, -4, -10, 0), .24: (462, 305, -90, 12, 24, 0), .4: (460, 300, -95, 13, 22, 0), .62: (482, 372, -20, 6, 6, 0), 1: (520, 640, 50, -6, 0, 0)})
    for i, p in cast.items(): p["flame"] = {"drawing": s.fire[min(int(i) + 4, len(s.fire) - 1)]}
    s.save()

# ---- the kicking leg ----
s = Set.__new__(Set); s.name, s.anims = "Kick", {}
HIP, KNEE, ANKLE, HEEL = (190, 900, 250), (240, 360, 60), (300, 330, -180), (284, 384)
s.bones = {"hip": {"at": list(HIP)}, "foot": {"at": list(ANKLE)}, "kneeup": {"at": [235, 60, 110]},
           "thigh": {"at": list(HIP), "to": list(KNEE), "parent": "hip", "stretch": .05},
           "shin": {"at": list(KNEE), "to": list(ANKLE), "parent": "thigh", "reach": "foot", "elbow": "kneeup", "stretch": .05}}
a, k, f = (np.array(v, float) for v in (HIP, KNEE, ANKLE)); u, T = np.linalg.norm(k - a), np.linalg.norm(k - a) + np.linalg.norm(f - k)
s.parts = {"leg": {"bones": ["thigh", "shin"], "group": "leg", "soft": 55, "short": 0, "seed": 2, "radius": [[0, 78], [u * .6, 62], [u, 47], [u + 70, 40], [T - 25, 25], [T, 24]],
                   "segments": RING, "stripes": [NAVY] * RING, "marks": stitches(4, u * .3, T)},
           "shoe": {"bone": "foot", "group": "shoe", "frame": [3, 2], "depth": -168, "thickness": 16, "anchor": [*HEEL, *ANKLE[:2]], "scale": 1.45,
                    "area": [[285,394],[275,384],[293,350],[305,336],[320,338],[320,356],[300,394],[286,400]]}}
kick = {0: (300, 600, 60, -10, 0), .16: (296, 440, 20, 0, 10), .34: (335, 322, -150, 28, -6), .44: (345, 292, -235, 33, -12), .54: (345, 294, -230, 33, -12), .74: (306, 420, -30, 8, 6), 1: (296, 640, 60, -10, 0)}
n = 26; frames = {}; hip, foot = world(*HIP), world(*ANKLE); leg = np.linalg.norm(world(*KNEE) - hip) + np.linalg.norm(foot - world(*KNEE))
for i in range(n):
    x, y, z, rot, pitch = spline([(t, *v) for t, v in sorted(kick.items())], i / (n - 1)); at = world(x, y, z); d = at - hip; far = np.linalg.norm(d); h = hip
    if far > leg * .985: h = at - d * leg * .985 / far
    if far < leg * .5: h = at - d * leg * .5 / far
    frames[str(i)] = {"foot": {"move": rnd(at - foot), "rot": round(rot, 2), "pitch": round(pitch, 2)}, "hip": {"move": rnd(h - hip)}, "kneeup": {"move": rnd(h - hip)}}
s.anims["kick"] = {"frames": n, "fps": 60, "loop": False, "keys": frames}
s.save()
