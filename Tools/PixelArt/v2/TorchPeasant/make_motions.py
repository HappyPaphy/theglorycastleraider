"""Writes the rig (TorchPeasant.json) and motions.json of the Torch Peasant. Torch in his right hand (the right of the picture), a jug
of lamp oil in the other. "toss" and "spill" are the same torch and jug when they are out of his hands.
EnemyTorchPeasant.cs: oil runs from frame 6 to 21 of pour, the torch touches it at frame 28 (0.933 s)."""
import sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent)); sys.dont_write_bytecode = True
from people import *

CLOTH, SKIN = ("a08a63", "7a6746", "b9a57f"), ("fad3ab", "c3a98e")
FLAMES = ("a", "b", "c")
rig("TorchPeasant", HERE, {
    "skirt": {"at": [156, 192, 8], "parent": "hips", "spring": {"hang": True, "stiff": 17, "damp": 0.24, "length": 28, "gain": 0.6, "turn": 0.5, "fall": 0.3, "limit": 15}},
    "cloth": {"at": [156, 126, 14], "parent": "torso"},
    "helmet": {"at": [156, 86, 12], "parent": "head", "empty": True},
    "hat": {"at": [156, 86, 12], "parent": "helmet", "spring": {"stiff": 22, "damp": 0.28, "length": 34, "gain": 0.5, "turn": 0.4, "limit": 11}},
    "loose": {"at": [156, 80, 12], "empty": True},
    "torch": {"at": [213, 120, 12], "parent": "hand", "empty": True},
    "fire": {"at": [213, 66, 12], "parent": "torch", "empty": True},
    "flame": {"at": [213, 66, 12], "parent": "fire", "spring": {"upright": 35}},
    "jug": {"at": [121, 194, 24], "parent": "handS", "empty": True, },
    "jugS": {"at": [121, 194, 24], "parent": "jug", "spring": {"stiff": 13, "damp": 0.2, "length": 36, "gain": 0.8, "turn": 0.5, "limit": 24}},
    "oil": {"at": [150, 200, 40], "empty": True},
    "toss": {"at": [213, 90, 20], "empty": True},
    "spill": {"at": [60, 234, 30], "empty": True},
}, {
    "torso": {"bone": "torso", "depth": 0, "thickness": 14},
    "skirt": {"bones": ["hips", "skirt"], "blend": [196, 218], "frame": [2, 0], "depth": 11, "thickness": 10},
    "cloth": {"bone": "cloth", "frame": [0, 2], "depth": 13, "thickness": 10},
    **faces(), "stump": stump([3, 0]) | {"depth": 26}, "kneel": KNEEL,
    "hat": {"bone": "hat", "drawing": "on", "switch": "helmet", "group": "hat", "frame": [1, 2], "depth": 18, "thickness": 15},
    "loose_hat": {"bone": "loose", "drawing": "on", "group": "loose_hat", "frame": [1, 2], "depth": 16, "thickness": 15},
    "torch": {"bone": "torch", "drawing": "on", "group": "torch", "frame": [2, 2], "anchor": [208, 116, 213, 120], "depth": 12, "thickness": 4, "area": area(190, 46, 226, 146)},
    **{f"flame_{d}": {"bone": "flame", "drawing": d, "switch": "fire", "group": "flame", "frame": [3, 2], "anchor": [60 + 80 * i, 160, 213, 67], "scale": 0.92, "depth": 11, "thickness": 4, "area": area(40 + 80 * i, 96, 80 + 80 * i, 164)} for i, d in enumerate(FLAMES)},
    "toss": {"bone": "toss", "drawing": "on", "group": "toss", "frame": [2, 2], "anchor": [208, 90, 213, 90], "depth": 20, "thickness": 4, "area": area(190, 46, 226, 146)},
    "jug": {"bone": "jugS", "drawing": "on", "switch": "jug", "group": "jug", "frame": [2, 2], "anchor": [59, 209, 121, 196], "depth": 24, "thickness": 12, "area": area(34, 200, 84, 262)},
    "spill": {"bone": "spill", "drawing": "on", "group": "spill", "frame": [2, 2], "depth": 30, "thickness": 12, "area": area(34, 200, 84, 262)},
    **{f"oil_{d}": {"bone": "oil", "drawing": d, "group": "oil", "frame": [2, 2], "anchor": [150 + 30 * i, 200, 150, 200], "depth": 40, "thickness": 2, "area": area(138 + 30 * i, 194, 164 + 30 * i, 254)} for i, d in enumerate("ab")},
    "fist": {"bone": "hand", "group": "fist", "frame": [2, 2], "anchor": [60, 150, 213, 120], "depth": 18, "thickness": 5, "area": area(46, 136, 74, 164)},
    "fistS": {"bone": "handS", "group": "fistS", "frame": [2, 2], "anchor": [110, 150, 121, 192], "depth": 32, "thickness": 5, "area": area(96, 136, 124, 164)},
    "armS": sleeve(["armS", "foreS"], 0, CLOTH, 52, *SKIN, [[0, 10], [40, 9], [51, 9.5], [52.5, 6.2], [130, 6]]),
    "armH": sleeve(["armH", "foreH"], 3, CLOTH, 50, *SKIN, [[0, 10], [40, 9], [49, 9.5], [50.5, 6.2], [130, 6]]),
}, drop=("belt",))

m = Motions(every={"fire": [FLAMES, 3]})
TOSS, SPILL, OIL = (213, 90, 20), (60, 234, 30), (150, 200, 40)


def man(torch=True, jug=True, oil=None, toss=None, spill=None, **a):
    """oil = (x, y, scale) of the stream out of the jug; toss, spill = (x, y, z, rot) of the torch and the jug out of his hands"""
    on = lambda b: {"drawing": "on" if b else "none"}
    return pose(**a, torch=on(torch), fire={"drawing": "a" if torch else "none"}, jug=on(jug), oil=on(False) if oil is None else place((*oil[:2], 40), OIL, 0, "ab"[round(oil[0]) % 2], scale=oil[2]),
                toss=on(False) if toss is None else place(toss[:3], TOSS, toss[3], "on"), spill=on(False) if spill is None else place(spill[:3], SPILL, spill[3], "on"))


# ---- idle: he holds the torch out and keeps looking over his shoulder ----

def rest(breath=0, look=0, sway=0, **more):
    a = dict(hips=[sway, -3 + breath, 0], torso=[4 - 2.5 * breath, look * 0.2, -sway * 0.6], head=["calm", 1 + breath, look, look * 0.1], hand=(213 + sway * 0.5, 128 - breath * 1.5, 16), grip=(-4 - sway, 0, 0),
             left=(116 + sway * 0.6, 190 - breath * 1.5, 34), turn=sway, L=dict(), R=dict())
    return man(**(a | more))


m.add("idle", 60, {0: rest(0), 8: rest(1, -6, 0.8), 13: rest(0.6, -26, 1.6, head=["alert", 0, -26, -5]), 22: rest(0.2, -28, 1.8, head=["alert", 0, -28, -5]), 26: rest(-0.6, 0, 0.8), 31: rest(0.4, 26, -0.6, head=["alert", 0, 26, 5]), 40: rest(1, 28, -1.4, head=["alert", 0, 28, 5]), 45: rest(0, 4, -1.2), 52: rest(0.8, 0, -0.6)})

# ---- ready: knees together, trembling, the torch between him and you ----

FEET = dict(L=dict(dx=2, z=16), R=dict(dx=1, z=-14, toes=6))


def ready(dy=0, sway=0, **more):
    a = dict(hips=[sway, -10 + dy, -4], hy=4, torso=[9, 4, 0], head=["alert", 2, -4, -3], hand=(214 + sway, 134 - dy, 30), grip=(4, 8, 0), left=(112 + sway, 178 - dy, 30), turn=6, **FEET)
    return man(**(a | more))


r0 = ready()
m.add("ready", 24, {0: r0, 3: ready(0.8, 1), 6: ready(-1, -1, head=["alert", 3, 0, 2]), 9: ready(0.6, 1), 12: ready(-1.4, 0, head=["alert", 1, -10, -4]), 15: ready(0.6, -1.4), 18: ready(-0.8, 1), 21: ready(0.6, -0.6)})


# ---- walk: on tiptoe ----

def walking(u, reach=36, low=9, lean=8, lift=28, face="alert", arms=1.0):
    w, b = 2 * math.pi * u, math.cos(4 * math.pi * (u - 0.07)); late, side, c = math.cos(4 * math.pi * (u - 0.14)), math.sin(w), math.cos(w)
    return ready(hips=[-4 * side, -low - 3.5 * b, 0], hy=10 * c, hr=-3 * side, torso=[lean + 1.5 * b, -8 * c, 3 * side], head=[face, 1 - 2.5 * late, 4 * c - 4, -2 - 3 * side],
                 hand=(214 - 3 * side, 132 + 4 * late, 28 - 10 * arms * c), grip=(2 + 6 * late, 8, 0), left=(112 - 4 * side, 178 + 4 * late, 26 + 12 * arms * c), turn=6 + 5 * c, L=dict(dx=0, **step(u, reach, lift)), R=dict(dx=2, **step(u + 0.5, reach, lift)))


m.add("walk", 26, {f: walking(f / 26) for f in range(26)})

# ---- run: away from the fire, face to it, knees high ----

def running(u):
    p = walking(u, 40, 8, -4, 42, "shout", 1.5); w = 2 * math.pi * u
    return p | {"hand": {"move": sub(world(224 - 4 * math.sin(w), 112 + 6 * math.cos(2 * w), 0), world(*HAND)), "rot": -16 + 8 * math.cos(2 * w)}, "handS": {"move": sub(world(96 - 4 * math.sin(w), 156 + 6 * math.cos(2 * w), 10), world(*HAND_S)), "rot": -24 + 8 * math.cos(w)}}


m.add("run", 16, {f: running(f / 16) for f in range(16)})

# ---- pour: oil from one side to the other, then the torch into it ----

m.add("pour", 45, {0: r0,
    3: ready(-3, -3, hips=[-4, -14, 2], hy=-10, torso=[14, -14, 3], head=["alert", 10, -8, 0], hand=(224, 124, 0), grip=(-14, 0, 0), left=(96, 178, 40), turn=30),
    6: man(hips=[-7, -20, 8], hy=-16, torso=[20, -20, 5], head=["calm", 12, 4, 0], hand=(230, 116, -14), grip=(-20, 0, 0), left=(82, 176, 66), turn=96, oil=(78, 186, 1.0), elbow_s=(-20, 30, 0), L=dict(dx=-12, z=34), R=dict(dx=10, z=-26, toes=16)),
    11: man(hips=[0, -21, 14], hy=0, torso=[22, 0, 0], head=["calm", 14, 2, 0], hand=(234, 112, -18), grip=(-24, 0, 0), left=(128, 178, 84), turn=100, oil=(125, 188, 1.0), elbow_s=(0, 10, 20), L=dict(dx=-12, z=38), R=dict(dx=11, z=-28, toes=18)),
    16: man(hips=[6, -19, 12], hy=14, torso=[19, 18, -4], head=["calm", 12, -4, 0], hand=(238, 110, -26), grip=(-26, 0, 0), left=(170, 176, 82), turn=98, oil=(166, 186, 1.0), elbow_s=(20, 10, 20), L=dict(dx=-12, z=36), R=dict(dx=12, z=-28, toes=16)),
    20: man(hips=[7, -17, 6], hy=18, torso=[14, 22, -5], head=["alert", 8, -8, 0], hand=(238, 112, -24), grip=(-24, 0, 0), left=(184, 170, 74), turn=84, oil=(181, 180, 0.8), elbow_s=(24, 10, 20), L=dict(dx=-10, z=30), R=dict(dx=12, z=-24, toes=12)),
    23: man(hips=[1, -15, 2], hy=4, torso=[10, 6, 0], head=["alert", 6, -4, 0], hand=(228, 124, 14), grip=(-6, 10, 0), left=(120, 170, 50), turn=20, L=dict(dx=-9, z=28), R=dict(dx=11, z=-22, toes=8)),
    26: man(hips=[-5, -22, 18], hy=-18, torso=[20, -20, 4], head=["alert", 8, 14, 2], hand=(188, 178, 84), grip=(66, 20, 0), left=(92, 166, 10), turn=-10, elbow=(10, 10, 10), elbow_s=(-20, 0, -30), L=dict(dx=-12, z=44), R=dict(dx=11, z=-32, toes=22)),
    28: man(hips=[-6, -26, 22], hy=-20, torso=[25, -22, 4], head=["alert", 4, 18, 2], hand=(178, 204, 92), grip=(108, 10, 0), left=(90, 164, 4), turn=-14, elbow=(10, 10, 10), elbow_s=(-20, 0, -30), L=dict(dx=-12, z=46), R=dict(dx=11, z=-34, toes=24)),
    30: man(hips=[-5, -25, 20], hy=-18, torso=[23, -20, 4], head=["shout", 2, 14, 2], hand=(180, 202, 90), grip=(104, 10, 0), left=(90, 162, 4), turn=-14, elbow=(10, 10, 10), elbow_s=(-20, 0, -30), L=dict(dx=-12, z=46), R=dict(dx=11, z=-34, toes=22)),
    33: man(hips=[5, -8, -16], hy=8, hr=-3, torso=[-9, 12, -7], head=["shout", -10, -4, 4], hand=(228, 108, -4), grip=(-24, 0, 0), left=(92, 132, 24), turn=-40, elbow=(20, 40, 0), elbow_s=(-26, 40, 0), L=dict(dx=-4, z=26, lift=20, toes=-18), R=dict(dx=12, z=-28, toes=4)),
    37: man(hips=[6, -14, -18], hy=6, hr=-2, torso=[2, 6, -5], head=["shout", 0, -2, 2], hand=(228, 118, 0), grip=(-18, 0, 0), left=(96, 156, 26), turn=-14, L=dict(dx=-3, z=6, lift=4), R=dict(dx=10, z=-24, toes=6)),
    44: ready(1, 1, head=["shout", 0, -2, 0])}, loop=False)

# ---- hurt ----

hands = dict(hand={0: (216, 136, 26), 2: (210, 150, 44), 4: (226, 124, 26), 8: (238, 118, 10), 12: (230, 134, 18), 16: (220, 152, 30), 20: (217, 142, 28)}, grip={0: (0, 0, 0), 2: (-4, 0, 0), 4: (-30, 0, 0), 8: (-44, 0, 0), 12: (-24, 0, 0), 16: (-6, 0, 0)},
             left={0: (112, 178, 34), 2: (128, 178, 56), 4: (104, 152, 44), 8: (86, 126, 36), 12: (104, 156, 40), 16: (118, 182, 44), 20: (114, 180, 34)}, turn={0: 6, 4: -30, 8: -64, 12: -20, 16: 10, 20: 6},
             elbow={0: (0, 0, 0), 4: (20, 40, 0), 12: (8, 10, 0)}, elbow_s={0: (0, 0, 0), 4: (-24, 30, 0), 12: (0, 0, 0)})
m.add("kicked", 26, played(man, KICKED, **hands) | {25: r0}, loop=False)


def struck(s, t):
    return man(**struck_body(s, t, -10), hand=(214 + (s * 14 + 6) * t, 134 + (8 if s > 0 else -8) * t, 30 - 24 * t), grip=(4 - (s * 18 + 14) * t, 0, 0), left=(112 + (s * 12 - 6) * t, 178 - 14 * t, 30 + 8 * t), turn=6 + s * 24 * t)


for name, s in (("hit_left", -1), ("hit_right", 1)): m.add(name, 13, {0: struck(s, 0.35), 1.5: struck(s, 1), 4: struck(s, 0.95), 8: struck(s, 0.4), 12: r0}, loop=False)

m.add("stunned", 46, {0: ready(head=["hurt", 6, 4, -6])} | played(man, STUNNED, hand={4: (226, 160, 14), 7: (222, 176, 24), 9: (218, 190, 34), 11: (218, 194, 34), 16: (218, 190, 34), 23: (219, 185, 34), 31: (217, 192, 34), 38: (218, 188, 34), 46: (218, 190, 34)},
    grip={4: (-24, 0, 0), 7: (-14, 0, 0), 9: (-16, 0, 0), 23: (-11, 0, 0), 31: (-20, 0, 0), 38: (-14, 0, 0), 46: (-16, 0, 0)}, left={4: (104, 188, 40), 7: (100, 204, 44), 9: (100, 216, 46), 11: (100, 219, 46), 16: (100, 217, 46)}, turn={4: 10, 7: 4, 9: 0}, elbow={7: (10, 20, 0)}, elbow_s={7: (-14, 0, 0)}), loop=False, repeat=[16, 5])

# ---- the end: torch and jug roll away, the flame goes out ----

LIES = {5.5: (238, 226, 40, -60), 8: (243, 252, 40, -92), 11.5: (248, 256, 40, -84), 15: (250, 257, 40, -90), 17.5: (251, 257, 40, -90)}
JUG = {5.5: (66, 236, 50, 20), 8: (58, 242, 50, 70), 11.5: (50, 244, 50, 104), 15: (44, 244, 50, 92), 17.5: (42, 244, 50, 96)}
m.add("executed", 28, played(man, EXECUTED, hand={0: (218, 190, 34), 9: (218, 188, 34), 11: (220, 182, 36), 14: None}, grip={0: (-16, 0, 0), 17: (60, 0, 0)}, left={0: (100, 217, 46), 11: (99, 206, 46), 14: (99, 204, 46), 17: None}, turn={0: 0, 17: 70}, elbow={0: (10, 20, 0), 14: None}, elbow_s={0: (-14, 0, 0), 14: None},
    torch={0: True, 14: False}, jug={0: True, 14: False}, toss={0: None, 14: LIES[5.5], 17: LIES[8], 20: LIES[11.5], 23: LIES[15], 24.5: LIES[17.5]}, spill={0: None, 14: JUG[5.5], 17: JUG[8], 20: JUG[11.5], 23: JUG[15], 24.5: JUG[17.5]}), loop=False)
m.add("death", 28, played(man, DEATH, hand={0: (234, 130, 6), 3: (226, 160, 20), 5.5: None}, grip={0: (-36, 0, 0), 3: (-40, 0, 0), 5.5: (60, 0, 0)}, left={0: (104, 166, 40), 3: (106, 190, 48), 5.5: None}, turn={0: -10, 3: 4, 5.5: 70}, torch={0: True, 5.5: False}, jug={0: True, 5.5: False}, toss={0: None} | LIES, spill={0: None} | JUG), loop=False)

m.head(())
m.save(HERE)
