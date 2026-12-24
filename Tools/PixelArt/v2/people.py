"""Shared by the Bell Monk, the Crossbowman and the Torch Peasant (each make_motions.py): the skeleton of the Plague Doctor
with other clothes, and poses in which the hands are placed where they should be *seen*, as (x, y, depth) in the pixels of a
312x312 cell like the Soldier's (middle 156, floor 267). Change a pose, run the character's make_motions.py, then build."""
import json, math
from pathlib import Path

ROOT = Path(__file__).resolve().parent
FAR = 450


# ------------------------------------------------------------------------------------------------ the rig

def rgb(s): return [int(s[i:i + 2], 16) for i in (0, 2, 4)]
def stripes(cloth, dark, light): return [rgb(dark)] * 12 + [rgb(light)] * 3 + [rgb(cloth)] * 7 + [rgb(dark)] * 4


def sleeve(bones, seed, cloth, cut, end, end_dark, radius):
    """an arm: cloth up to `cut` pixels along it, then something else (skin, a leather cuff)"""
    k = [0, 0, 0]
    return {"bones": bones, "radius": radius, "soft": 12, "seed": seed, "stripes": stripes(*cloth),
            "marks": [[0, 26, cut - 2, cut, k], [0, 26, cut, 130, rgb(end)], [0, 12, cut, 130, rgb(end_dark)], [22, 26, cut, 130, rgb(end_dark)], [17, 18, 14, 24, k], [20, 21, cut - 20, cut - 11, k], [13, 14, cut - 26, cut - 18, k]]}


def rig(name, sheet, bones, parts, drop=()):
    """the Plague Doctor's bones and legs; `bones` and `parts` are added or replace his"""
    doctor = json.loads((ROOT / "PlagueDoctor/PlagueDoctor.json").read_text(encoding="utf-8"))
    keep_parts = ("torso", "footL", "footR", "legL", "legR")
    old = {k: v for k, v in doctor["bones"].items() if k in ("master", "hips", "torso", "belt", "neck", "head", "handS", "elbowS", "armS", "foreS", "hand", "elbowH", "armH", "foreH", "footL", "footR", "kneeL", "kneeR", "thighL", "shinL", "thighR", "shinR")}
    out = {k: doctor[k] for k in ("cell", "frame", "origin", "camera", "outline")}
    out = {"image": f"Tools/PixelArt/v2/{name}/{name}_drawings_100HP.png"} | out | {"animations": "motions.json", "bones": {k: v for k, v in (old | bones).items() if k not in drop},
           "parts": {k: v for k, v in ({k: doctor["parts"][k] for k in keep_parts} | parts).items() if k not in drop}}
    rows = lambda d: "{\n" + ",\n".join(f'    "{k}": {json.dumps(v)}' for k, v in d.items()) + "\n  }"
    text = "{\n" + ",\n".join(f'  "{k}": ' + (rows(v) if k in ("bones", "parts") else json.dumps(v)) for k, v in out.items()) + "\n}\n"
    (sheet / f"{name}.json").write_text(text, encoding="utf-8", newline="\n")
    for hp in ("67HP", "34HP"): (sheet / f"{name}_{hp}.json").write_text(json.dumps({"base": f"{name}.json", "paint": f"Tools/PixelArt/v2/{name}/{name}_drawings_{hp}.png"}) + "\n", encoding="utf-8", newline="\n")


def area(x0, y0, x1, y1): return [[x0, y0], [x1, y0], [x1, y1], [x0, y1]]


def faces(row=1):  # calm, alert, shout, hurt beside each other
    return {f"face_{n}": {"bone": "head", "drawing": n, "group": "head", "frame": [c, row], "depth": 12, "thickness": 17} for c, n in enumerate(("calm", "alert", "shout", "hurt"))}


def stump(frame): return {"bone": "torso", "drawing": "gone", "switch": "head", "frame": frame, "depth": 14, "thickness": 3, "area": area(130, 120, 182, 146)}


KNEEL = {"bone": "hips", "drawing": "kneel", "depth": -8, "frame": [3, 0], "anchor": [157, 246, 157, 216], "hidden": [[[123, 240], [191, 240], [191, 247], [123, 247]]],
         "area": [[121, 252], [126, 242], [189, 242], [192, 252], [191.5, 269], [170, 269], [140, 268], [132, 263], [121, 263]]}  # the Soldier's kneeling legs, below a short tunic


# ------------------------------------------------------------------------------------------------ poses

def world(x, y, z): return ((x - 156) * (FAR - z) / FAR, (156 - y) * (FAR - z) / FAR, z)
def sub(a, b): return [round(i - j, 2) for i, j in zip(a, b)]
def mix(a, b, t): return a + (b - a) * t


def place(at, rest, rot=0, drawing=None, **more):
    """puts a bone that hangs on nothing where it should be seen; rest = the same for its place in the rig"""
    return ({"drawing": drawing} if drawing else {}) | {"move": sub(world(*at), world(*rest)), "rot": rot} | more


def foot(dx=0, z=0, lift=0, toes=0, rot=0):
    """keeps the sole on the floor of the game: a foot towards the viewer would sink into it"""
    row = 268 + (z * 0.08 if z > 0 else z * 0.16) - lift
    y0, y1 = (156 - 268) * (FAR + 4) / FAR, (156 - row) * (FAR - (z - 4)) / FAR
    return {"move": [dx, round(y1 - y0, 2), z], "pitch": toes, "rot": rot}


HAND, HAND_S, LOOSE = (213, 120, 16), (121, 192, 30), (156, 80, 12)


def pose(hips=None, hy=0, hr=0, hp=0, kneel=False, torso=None, head=None, hat=None, hand=None, grip=(0, 0, 0), left=None, turn=0,
         loose=None, L=None, R=None, master=None, elbow=None, elbow_s=None, **bones):
    """hips, torso = [pitch, yaw, rot], head = [face, pitch, yaw, rot, move], hand = (x, y, z) of his right hand (the right of the
    picture), grip = its (rot, pitch, yaw), left = (x, y, z) of the other hand, turn = its rot, hat / loose = on his head / rolling away,
    L / R = foot(...), everything else = keys of a bone of this character"""
    p = {}
    if master is not None: p["master"] = {"move": list(master[:3]), "rot": master[3]}
    if hips is not None: p["hips"] = {"move": list(hips), "yaw": hy, "rot": hr, "pitch": hp, "drawing": "kneel" if kneel else "stand"}
    if torso is not None: p["torso"] = dict(zip(("pitch", "yaw", "rot"), torso))
    if head is not None:
        p["head"] = {"drawing": head[0]} | dict(zip(("pitch", "yaw", "rot"), head[1:4])) | ({"move": head[4]} if len(head) > 4 else {})
        p["helmet"] = {"drawing": "none"} if head[0] == "gone" or hat == "off" else {"drawing": "on"} | ({} if hat is None else {"pitch": hat[0], "rot": hat[1], "move": hat[2] if len(hat) > 2 else [0, 0, 0]})
    if hand is not None: p["hand"] = {"move": sub(world(*hand), world(*HAND))} | dict(zip(("rot", "pitch", "yaw"), grip))
    if left is not None: p["handS"] = {"move": sub(world(*left), world(*HAND_S)), "rot": turn}
    if hips is not None or loose is not None: p["loose"] = {"drawing": "none"} if loose is None else place(loose[:3], LOOSE, loose[3], "on")
    if L is not None: p["footL"] = foot(**L)
    if R is not None: p["footR"] = foot(**R)
    if elbow is not None: p["elbowH"] = {"move": list(elbow)}
    if elbow_s is not None: p["elbowS"] = {"move": list(elbow_s)}
    return p | {k: v for k, v in bones.items() if v is not None}


def step(u, reach=44, lift=30, floor=0.56):
    """one foot through a step: on the floor from far in front to far behind, then lifted forward"""
    u %= 1
    if u < floor:
        t = u / floor
        return dict(z=round(mix(reach, -reach * 0.91, t), 1), lift=round(6 * max(0, (t - 0.8) / 0.2), 1), toes=round(-12 * max(0, 1 - t / 0.16) + 22 * max(0, (t - 0.72) / 0.28), 1))
    t = (u - floor) / (1 - floor); s = t * t * (3 - 2 * t)
    return dict(z=round(mix(-reach * 0.91, reach, s), 1), lift=round(6 * (1 - t) + lift * math.sin(math.pi * t) ** 1.1, 1), toes=round(mix(22, -12, s), 1))


class Motions:
    """collects the animations and writes motions.json. every = {bone: [drawings, frames]}: drawings that follow each other all the time, like a flame"""
    def __init__(self, drop=(), every=None): self.out, self.drop, self.every = {}, drop, every or {}

    def add(self, name, frames, keys, fps=30, loop=True, repeat=None):
        keys = {k: {b: dict(v) for b, v in p.items() if b not in self.drop} for k, p in sorted(keys.items())}
        for bone, (names, n) in self.every.items():
            for f in range(0, frames, n):
                shown = [v for k, v in sorted(keys.items()) if k <= f and bone in v]
                if shown and shown[-1][bone].get("drawing") != "none" and (f not in keys or bone in keys[f]): keys.setdefault(f, {})[bone] = {"drawing": names[f // n % len(names)]}
        self.out[name] = {"frames": frames, "fps": fps} | ({} if loop else {"loop": False}) | ({"repeat": repeat} if repeat else {}) | {"keys": {f"{k:g}": v for k, v in sorted(keys.items())}}

    def head(self, far, **show):
        """only his head, which flies off when he is executed; far = bones that hang on nothing and must be out of the picture"""
        far = {b: {"move": [0, -2000, 0]} for b in ("hand", "handS", *far)}
        self.out["head"] = {"frames": 1, "fps": 30, "loop": False, "keys": {"0": {k: v for k, v in ({"master": {"move": [0, -1000, 0]}, "head": {"drawing": "calm", "move": [0, 1000, 0]}, "helmet": {"drawing": "on"}} | far | show).items() if k not in self.drop}}}

    def save(self, folder):
        def tidy(v): return round(v, 2) if isinstance(v, float) else [tidy(x) for x in v] if isinstance(v, (list, tuple)) else {k: tidy(x) for k, x in v.items()} if isinstance(v, dict) else v
        lines = []
        for name, a in self.out.items():
            a = dict(a); keys = a.pop("keys")
            lines.append(f'  "{name}": ' + json.dumps(a)[:-1] + ', "keys": {\n' + ",\n".join(f'    "{k}": {json.dumps(tidy(v))}' for k, v in keys.items()) + "\n  }}")
        (folder / "motions.json").write_text("{\n" + ",\n".join(lines) + "\n}\n", encoding="utf-8", newline="\n")
        print(folder.name, len(self.out), "animations,", sum(a["frames"] for a in self.out.values()), "frames")


# ------------------------------------------------------------------------------------------------ how everybody reacts
# Only the body: every character adds its own hands. Feet are dicts for foot().

F = dict
KICKED = {0: F(hips=[1, -10, -8], hy=6, torso=[12, 4, 0], head=["shout", 10, -6, 0], L=F(dx=-6, z=18), R=F(dx=9, z=-16, toes=6)),
    2: F(hips=[2, -14, -20], torso=[20, 0, -2], head=["shout", 18, 0, 0], hat=[6, 0, [0, 3, 0]], L=F(dx=-6, z=18), R=F(dx=9, z=-26, lift=4)),
    4: F(hips=[5, -9, -27], hy=-6, hr=-2, torso=[4, -8, -5], head=["hurt", 8, 6, 5], hat=[-8, 6, [0, 7, 0]], L=F(dx=-4, z=24, lift=16, toes=-20), R=F(dx=13, z=-32, toes=6)),
    8: F(hips=[11, -5, -28], hy=-14, hr=-4, torso=[-11, -16, -11], head=["shout", -14, 14, 6], hat=[-6, 8, [0, 3, 0]], L=F(dx=-1, z=22, lift=26, toes=-24), R=F(dx=15, z=-32, toes=3)),
    12: F(hips=[9, -12, -22], hy=-8, hr=-3, torso=[2, -8, -6], head=["shout", 0, 8, 4], L=F(dx=-8, z=16, lift=6), R=F(dx=14, z=-28, toes=6)),
    16: F(hips=[8, -21, -15], torso=[17, 0, -3], head=["hurt", 12, 4, 0], hat=[7, 0], L=F(dx=-12, z=14), R=F(dx=14, z=-20, lift=3, toes=8)),
    20: F(hips=[4, -16, -8], hy=6, torso=[12, 2, 0], head=["alert", 6, 4, 0], L=F(dx=-8, z=16), R=F(dx=11, z=-17, toes=6))}
FALLEN = dict(kneel=True, L=F(), R=F())
STUNNED = {4: F(hips=[-3, -20, -6], hr=2, torso=[18, -4, 6], head=["shout", 16, 2, 10], hat=[6, 4], L=F(dx=-6, z=18), R=F(dx=9, z=-16, toes=6)),
    7: F(hips=[3, -27, 0], hr=-1, torso=[14, 0, -5], head=["shout", 8, 0, -6], hat=[8, 0], L=F(dx=-6, z=18), R=F(dx=9, z=-16, toes=6)),
    9: F(hips=[1, -32, 0], torso=[21, 0, 1], head=["shout", 14, 0, 2], **FALLEN), 11: F(hips=[0, -33, 0], torso=[25, 0, 3], head=["shout", 18, 0, 8], **FALLEN),
    16: F(hips=[0, -31, 0], torso=[17, 0, 3], head=["shout", 12, 0, 6], hat=[2, 2], **FALLEN), 23: F(hips=[2, -30, 0], torso=[12, 0, -4], head=["shout", 2, 0, -4], **FALLEN),
    31: F(hips=[-1, -31, 0], torso=[19, 0, 5], head=["shout", 14, 0, 12], **FALLEN), 38: F(hips=[-1, -30, 0], torso=[13, 0, 4], head=["shout", 5, 0, 10], **FALLEN)}
STUNNED[46] = STUNNED[16]
GONE = ["gone", 0, 0, 0]
_down = lambda rot, lift, x: F(master=[x, lift, 0, rot], hips=[0, -30, 0], torso=[3, 0, 2], hand=(104, 246, 30), grip=(80, 0, 0), left=(140, 252, 40), turn=70, elbow=(40, 60, -20), elbow_s=(60, 40, 30), **FALLEN)
_tip = lambda t: F(master=[9, 6, 0, 12], hips=[0, -30, 0], torso=[6 + t, 0, 4 + t], hand=(196, 226, 36), grip=(80, 0, 0), left=(116, 246, 46), turn=70, elbow=(10, 30, 0), elbow_s=(0, 20, 0), **FALLEN)
EXECUTED = {0: STUNNED[16], 5: STUNNED[16] | F(torso=[14, 0, 0], head=["shout", 8, 0, 4]), 8: STUNNED[16] | F(head=["calm", 14, 0, 6]), 9: STUNNED[16] | F(head=GONE, torso=[6, 0, -8]),
    11: F(hips=[2, -29, 0], torso=[-5, 0, -7], head=GONE, **FALLEN), 14: F(hips=[2, -30, 0], torso=[2, 0, -3], head=GONE, hand=(214, 226, 38), left=(112, 244, 46), **FALLEN),
    17: _tip(0) | F(head=GONE), 20: _down(46, 29, 40) | F(head=GONE, torso=[8, 0, 8], hand=(150, 236, 34), left=(128, 250, 44)),
    23: _down(88, 46, 74) | F(head=GONE), 24.5: _down(84, 50, 74) | F(head=GONE), 26: _down(90, 45, 74) | F(head=GONE), 27: _down(90, 45, 74) | F(head=GONE)}
DEATH = {0: F(hips=[9, -12, -12], hy=6, torso=[2, -4, -11], head=["hurt", 2, 6, -14], hat=[2, -8], L=F(dx=-6, z=18), R=F(dx=9, z=-16, toes=6)),
    3: F(hips=[3, -24, -6], hy=6, torso=[17, 0, -2], head=["shout", 14, 0, 0], hat=[6, 0], L=F(dx=-6, z=18), R=F(dx=9, z=-16, toes=6)),
    5.5: F(hips=[0, -34, 0], torso=[21, 0, 2], head=["shout", 12, 0, 5], hand=(214, 214, 34), left=(140, 172, 62), turn=60, **FALLEN),
    8: F(hips=[0, -30, 0], torso=[8, 0, -4], head=["calm", -4, 0, -6], hand=(212, 206, 36), left=(142, 166, 60), turn=60, **FALLEN),
    11.5: F(hips=[1, -30, 0], torso=[-5, 0, -8], head=["calm", -14, 0, -12], hat=[-6, -5], hand=(212, 220, 32), left=(128, 190, 56), turn=30, **FALLEN),
    15: _tip(1) | F(head=["calm", 8, 0, 6], hat=[4, 4], left=(116, 236, 46)), 17.5: _down(44, 28, 38) | F(head=["calm", 4, 0, 12], hat=[4, 8, [0, 4, 0]], torso=[8, 0, 8], hand=(152, 236, 34), left=(126, 250, 44)),
    20: _down(88, 46, 74) | F(head=["calm", 0, 0, 2], hat="off", loose=(46, 222, 30, 100)), 21.5: _down(84, 50, 74) | F(head=["calm", 0, 0, 0], hat="off", loose=(30, 206, 30, 150)),
    23.5: _down(90, 45, 74) | F(head=["calm", 0, 0, 0], hat="off", loose=(12, 230, 30, 196)), 25: _down(90, 45, 74) | F(head=["calm", 0, 0, 2], hat="off", loose=(2, 244, 30, 186)),
    27: _down(90, 45, 74) | F(head=["calm", 0, 0, 4], hat="off", loose=(0, 249, 30, 180))}


def played(make, body, **per_frame):
    """body = one of the tables above; per_frame = argument name: {frame: value}, a value holds until the next one. make = the character's pose()"""
    keys = {}
    for f, b in body.items():
        more = {k: v[max(g for g in v if g <= f)] for k, v in per_frame.items() if min(v) <= f}
        keys[f] = make(**(b | {k: v for k, v in more.items() if v is not None}))
    return keys


def struck_body(s, t, base):
    """hit, thrown to the left (s = -1) or right; t = how much; base = the hips height of his ready pose"""
    return F(hips=[s * 13 * t, base - 7 * t, -11 * t], hy=6 * (1 - t), hr=-s * 3 * t, torso=[7 + 4 * t, 6 * (1 - t) + s * 26 * t, -s * 11 * t], hat=[-4 * t, s * 10 * t, [-s * 2 * t, 3 * t, 0]],
             head=["hurt" if t > 0.3 else "alert", 3 + 4 * t, -8 + s * 14 * t, -3 * (1 - t) - s * 14 * t, [s * 4 * t, -2 * t, 0]],
             L=F(dx=-6 - (8 * t if s < 0 else 0), z=18 - 6 * t, lift=(16 * t * (1 - t) if s < 0 else 0)), R=F(dx=9 + (8 * t if s > 0 else 0), z=-16 - 6 * t, toes=6, lift=(16 * t * (1 - t) if s > 0 else 0)))
