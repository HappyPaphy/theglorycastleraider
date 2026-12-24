"""Writes the rig (BellMonk.json) and motions.json of the Bell Monk. The bell sits in his right hand (the right of the picture),
"toss" is the same bell when it is out of his hand. EnemyBellMonk.cs: ring() is heard at frame 21 (0.7 s), strike() lands at frame 16 (0.533 s)."""
import sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent)); sys.dont_write_bytecode = True
from people import *

CLOTH, SKIN = ("6e5238", "4d3826", "86674a"), ("fad3ab", "c3a98e")
hang = lambda stiff, damp, length, limit, **more: {"hang": True, "stiff": stiff, "damp": damp, "length": length, "gain": 0.5, "turn": 0.4, "fall": 0.3, "limit": limit} | more
rig("BellMonk", HERE, {
    "ends": {"at": [146, 192, 20], "parent": "belt", "spring": hang(15, 0.2, 26, 26, gain=0.7)},
    "tail": {"at": [156, 190, -22], "parent": "hips", "spring": hang(13, 0.26, 34, 14)},
    "cape": {"at": [156, 124, 12], "parent": "torso", "spring": hang(18, 0.26, 30, 7)},
    "bell": {"at": [213, 120, 12], "parent": "hand", "empty": True},
    "clapper": {"at": [213, 44, 10], "parent": "bell", "spring": {"stiff": 14, "damp": 0.12, "length": 20, "gain": 1.3, "turn": 1.2, "limit": 38}},
    "waves": {"at": [208, 230, 20], "empty": True},
    "rosary": {"at": [121, 197, 24], "parent": "handS", "empty": True},
    "beads": {"at": [121, 197, 24], "parent": "rosary", "spring": hang(14, 0.16, 26, 30, gain=0.8, turn=0.6)},
    "toss": {"at": [213, 60, 20], "empty": True},
    "coatL": {"at": [140, 194, 8], "parent": "thighL", "spring": hang(17, 0.28, 34, 10)},
    "coatR": {"at": [175, 194, 6], "parent": "thighR", "spring": hang(17, 0.28, 34, 10)},
}, {
    "torso": {"bone": "torso", "depth": 0, "thickness": 13},
    "belt": {"bone": "belt", "frame": [2, 2], "depth": 14, "thickness": 6},
    "ends": {"bone": "ends", "frame": [3, 2], "depth": 19, "thickness": 4},
    "skirtL": {"bones": ["hips", "coatL"], "blend": [198, 224], "drawing": "stand", "switch": "hips", "frame": [2, 0], "depth": 11, "thickness": 7},
    "skirtR": {"bones": ["hips", "coatR"], "blend": [198, 224], "drawing": "stand", "switch": "hips", "frame": [3, 0], "depth": 8, "thickness": 7},
    "skirt_back": {"bones": ["hips", "tail"], "blend": [192, 216], "drawing": "stand", "switch": "hips", "frame": [0, 3], "depth": -24, "thickness": 4},
    "kneel": {"bone": "hips", "drawing": "kneel", "frame": [1, 2], "depth": 6, "thickness": 14, "area": area(96, 170, 216, 246)},
    "cape": {"bones": ["torso", "cape"], "blend": [126, 150], "frame": [0, 2], "depth": 13, "thickness": 10},
    **faces(), "stump": stump([1, 2]) | {"depth": 25},
    "bell": {"bone": "bell", "drawing": "on", "group": "bell", "frame": [1, 3], "anchor": [208, 104, 213, 120], "depth": 12, "thickness": 8, "area": area(174, 14, 242, 124)},
    "clapper": {"bone": "clapper", "drawing": "on", "switch": "bell", "group": "clapper", "frame": [1, 3], "anchor": [100, 60, 213, 44], "depth": 6, "thickness": 4, "area": area(90, 32, 110, 62)},
    "toss": {"bone": "toss", "drawing": "on", "group": "toss", "frame": [1, 3], "anchor": [208, 60, 213, 60], "depth": 20, "thickness": 8, "area": area(174, 14, 242, 124)},
    **{f"wave{i}": {"bone": "waves", "drawing": "on", "group": "waves", "frame": [1, 3], "depth": 20, "thickness": 2, "outline": 0, "keep": [[0, 0, 0]], "area": area(x, 204, x + w, 254)} for i, (x, w) in enumerate(((154, 11), (165, 11), (241, 10), (251, 11)))},
    "beads": {"bone": "beads", "group": "beads", "frame": [1, 3], "anchor": [61, 206, 121, 197], "drawing": "on", "switch": "rosary", "outline": 0, "keep": [[0, 0, 0], [138, 52, 52], [103, 36, 36], [176, 82, 82], [236, 202, 110]], "depth": 26, "thickness": 4, "area": area(44, 200, 78, 258)},
    "fist": {"bone": "hand", "group": "fist", "frame": [1, 3], "anchor": [60, 150, 213, 120], "depth": 20, "thickness": 5, "area": area(46, 136, 74, 164)},
    "fistS": {"bone": "handS", "group": "fistS", "frame": [1, 3], "anchor": [110, 150, 121, 192], "depth": 32, "thickness": 5, "area": area(96, 136, 124, 164)},
    "armS": sleeve(["armS", "foreS"], 0, CLOTH, 50, *SKIN, [[0, 10], [30, 11], [49, 13], [50.5, 6.2], [130, 6]]),
    "armH": sleeve(["armH", "foreH"], 3, CLOTH, 52, *SKIN, [[0, 10], [30, 11], [51, 13], [52.5, 6.2], [130, 6]]),
}, drop=("helmet",))

m = Motions(drop=("helmet", "loose"))
BELL_ON, BELL_OFF = {"drawing": "on"}, {"drawing": "none"}
TOSS, WAVES = (213, 60, 20), (208, 230, 20)


def monk(bell=True, toss=None, waves=None, beads=True, **a):
    """toss = (x, y, z, rot) of the bell out of his hand, waves = (x, y, scale) of the strokes beside the ringing bell"""
    return pose(**a, rosary=BELL_ON if beads else BELL_OFF, bell=BELL_ON if bell else BELL_OFF, toss=BELL_OFF if toss is None else place(toss[:3], TOSS, toss[3], "on"),
                waves=BELL_OFF if waves is None else place((*waves[:2], 20), WAVES, 0, "on", scale=waves[2]))


# ---- idle: he prays, the beads in his hand, the bell against his shoulder ----

def rest(breath=0, nod=0, sway=0, bead=0, **more):
    a = dict(hips=[sway, -2 + breath, 0], torso=[5 - 2.5 * breath, 0, -sway * 0.6], head=["calm", 10 + nod, -4, -sway], hand=(211 + sway * 0.5, 142 - breath * 1.5, 14), grip=(-7, 0, 0),
             left=(143 + sway * 0.6, 168 - breath * 1.5 + bead, 46), turn=-14 + bead * 3, L=dict(), R=dict())
    return monk(**(a | more))


m.add("idle", 60, {0: rest(0), 9: rest(0.8, 3, 0.8, 1), 14: rest(1, 1, 1.2, -1), 22: rest(0.4, 4, 1.6, 1), 30: rest(0, -4, 0.8, -1, head=["alert", 2, 8, 0]), 38: rest(0.6, -5, -0.4, 0, head=["alert", 0, -14, -3]), 44: rest(1, 0, -1.2, 1), 52: rest(0.4, 4, -1.2, -1)})

# ---- ready: he has seen the player, half turned away behind his bell ----

FEET = dict(L=dict(dx=-6, z=18), R=dict(dx=9, z=-16, toes=6))


def ready(dy=0, sway=0, **more):
    a = dict(hips=[sway, -8 + dy, 0], hy=6, torso=[7, 6, 0], head=["alert", 3, -8, -3], hand=(218 + sway, 134 - dy, 8), grip=(-12, 0, 0), left=(136 + sway, 166 - dy, 48), turn=-8, **FEET)
    return monk(**(a | more))


r0 = ready()
m.add("ready", 36, {0: r0, 7: ready(-2, 2, grip=(-17, 0, 0), head=["alert", 4, -4, 4]), 14: ready(0.5, 3, hand=(220, 131, 6), grip=(-10, 0, 0)), 21: ready(-1.5, 0, grip=(-16, 0, 0), head=["alert", 2, -12, -6]), 29: ready(0.5, -2.5, hand=(214, 132, 8), grip=(-9, 0, 0))})


# ---- walk ----

def walking(u):
    w, b = 2 * math.pi * u, math.cos(4 * math.pi * (u - 0.07)); late, side, c = math.cos(4 * math.pi * (u - 0.14)), math.sin(w), math.cos(w)
    return ready(hips=[-5 * side, -8 - 3.5 * b, 3], hy=10 * c, hr=-3 * side, torso=[9 + 1.5 * b, -8 * c, 3 * side], head=["alert", 1 - 2.5 * late, 4 * c - 4, -2 - 3 * side],
                 hand=(218 - 3 * side, 133 + 4 * late, 10 - 8 * c), grip=(-12 + 7 * late, 0, 0), left=(134 - 4 * side - 4 * c, 167 + 3 * late, 38 + 14 * c), turn=-8 + 6 * c, L=dict(dx=-3, **step(u, 42)), R=dict(dx=4, **step(u + 0.5, 42)))


m.add("walk", 28, {f: walking(f / 28) for f in range(28)})

# ---- ring: he winds up low, throws the bell up over his head and swings it from side to side; first heard at frame 21 ----

def high(s, dy=0, waves=None, **more):  # s = -1 left ... 1 right
    a = dict(hips=[-5 * s, -4 + dy, 2], hy=4 * s, hr=2 * s, torso=[-5, 8 * s, -5 * s], head=["shout", -8, -6 * s, 5 * s], hand=(214 + 13 * s, 84 + 4 * abs(s) - dy, 24), grip=(-24 * s, 0, 0), left=(112 - 5 * s, 146 - 4 * s, 46), turn=30, elbow=(14, 30, 0), elbow_s=(-26, 10, 0),
             L=dict(dx=-10, z=14, lift=4 if s > 0.6 else 0), R=dict(dx=13, z=-8, lift=4 if s < -0.6 else 0), waves=waves)
    return monk(**(a | more))


m.add("ring", 45, {0: r0,
    5: ready(-6, -3, hips=[-3, -15, 2], torso=[14, 14, 3], head=["alert", 10, -10, 0], hand=(204, 170, 40), grip=(-34, 0, 0), left=(126, 178, 50)),
    9: ready(-9, -4, hips=[-5, -19, 2], hy=10, torso=[18, 20, 5], head=["calm", 14, -18, 2], hand=(196, 184, 48), grip=(-52, 0, 0), left=(122, 184, 48)), 12: ready(-9, -4, hips=[-5, -20, 2], hy=10, torso=[19, 20, 5], head=["calm", 15, -18, 2], hand=(195, 187, 48), grip=(-56, 0, 0), left=(122, 186, 48)),
    16: high(-0.4, -2, hand=(212, 116, 34), grip=(-10, 0, 0), head=["alert", 0, 0, 0]), 19: high(-1, 3), 21: high(-0.8, 3, (196, 48, 0.8)), 23: high(0.2, 0, (208, 44, 1.05)), 25.5: high(1, 2), 27: high(0.9, 2, (236, 48, 0.8)), 29: high(-0.1, 0, (214, 44, 1.05)),
    31.5: high(-1, 2), 33: high(-0.9, 2, (196, 48, 0.8)), 35: high(0, -1, (212, 46, 1.0)), 37.5: high(0.7, -2, grip=(-10, 0, 0)), 41: ready(1, 2, hand=(222, 116, 12), grip=(-4, 0, 0), head=["alert", 0, -4, 0], left=(128, 162, 48)), 44: r0}, loop=False)

# ---- strike: a clumsy blow with the bell when nobody helps him; lands at frame 16 ----

m.add("strike", 28, {0: r0, 5: ready(-3, 4, hips=[6, -11, -8], hy=14, torso=[-2, 18, -5], head=["alert", 4, -20, 2], hand=(230, 96, -20), grip=(-34, 0, 0), left=(116, 150, 52), elbow=(16, 10, -30)),
    10: ready(0, 6, hips=[8, -9, -14], hy=20, torso=[-8, 26, -8], head=["shout", 4, -28, 4], hand=(228, 86, -36), grip=(-52, 0, 0), left=(110, 140, 56), elbow=(20, 0, -50), L=dict(dx=-6, z=28, lift=14, toes=-12)), 12.5: ready(0, 6, hips=[7, -10, -12], hy=20, torso=[-9, 26, -8], head=["shout", 4, -28, 4], hand=(229, 85, -38), grip=(-56, 0, 0), left=(110, 140, 56), elbow=(20, 0, -50), L=dict(dx=-6, z=32, lift=10, toes=-10)),
    14.5: monk(hips=[-3, -15, 14], hy=-4, torso=[6, -4, 2], head=["shout", 0, 6, 0], hand=(208, 104, 44), grip=(6, 34, 0), left=(104, 156, 30), turn=20, elbow=(20, 20, 0), elbow_s=(-20, 0, -20), L=dict(dx=-8, z=48), R=dict(dx=12, z=-34, lift=2, toes=16)),
    16: monk(hips=[-7, -19, 24], hy=-16, torso=[15, -20, 5], head=["shout", -6, 24, 0], hand=(176, 152, 86), grip=(36, 52, 0), left=(98, 168, 4), turn=0, elbow=(24, 20, 20), elbow_s=(-26, 0, -30), L=dict(dx=-9, z=52), R=dict(dx=12, z=-38, lift=5, toes=26)),
    18.5: monk(hips=[-8, -22, 27], hy=-22, torso=[21, -26, 7], head=["shout", -10, 32, 0], hand=(152, 192, 82), grip=(64, 44, 0), left=(96, 174, -4), turn=-10, elbow=(20, 20, 0), elbow_s=(-28, 0, -30), L=dict(dx=-9, z=52), R=dict(dx=12, z=-38, lift=8, toes=28)),
    22: monk(hips=[-5, -18, 16], hy=-10, torso=[16, -12, 5], head=["alert", 2, 8, 2], hand=(176, 180, 60), grip=(26, 16, 0), left=(116, 178, 34), L=dict(dx=-8, z=42), R=dict(dx=11, z=-28, lift=6, toes=12)), 27: r0}, loop=False)

# ---- kicked: he folds and hugs his bell ----

m.add("kicked", 26, {0: ready(hips=[1, -10, -8], torso=[12, 4, 0], head=["shout", 10, -6, 0]),
    2: ready(hips=[2, -14, -20], hy=0, torso=[20, 0, -2], head=["shout", 18, 0, 0], hand=(206, 156, 44), grip=(-24, 0, 0), left=(140, 176, 62), R=dict(dx=9, z=-26, lift=4)),
    4: monk(hips=[5, -9, -27], hy=-6, hr=-2, torso=[4, -8, -5], head=["hurt", 8, 6, 5], hand=(226, 130, 30), grip=(-40, 0, 0), left=(116, 150, 50), turn=30, elbow=(20, 40, 0), elbow_s=(-20, 20, 0), L=dict(dx=-4, z=24, lift=16, toes=-20), R=dict(dx=13, z=-32, toes=6)),
    8: monk(hips=[11, -5, -28], hy=-14, hr=-4, torso=[-11, -16, -11], head=["shout", -14, 14, 6], hand=(238, 124, 16), grip=(-56, 0, 0), left=(100, 118, 44), turn=60, elbow=(24, 50, -10), elbow_s=(-30, 40, 0), L=dict(dx=-1, z=22, lift=26, toes=-24), R=dict(dx=15, z=-32, toes=3)),
    12: monk(hips=[9, -12, -22], hy=-8, hr=-3, torso=[2, -8, -6], head=["shout", 0, 8, 4], hand=(232, 144, 20), grip=(-34, 0, 0), left=(122, 150, 54), turn=30, elbow=(12, 30, 0), elbow_s=(-10, 20, 0), L=dict(dx=-8, z=16, lift=6), R=dict(dx=14, z=-28, toes=6)),
    16: monk(hips=[8, -21, -15], torso=[17, 0, -3], head=["hurt", 12, 4, 0], hand=(222, 164, 32), grip=(-20, 0, 0), left=(146, 176, 58), turn=0, elbow=(8, 10, 0), L=dict(dx=-12, z=14), R=dict(dx=14, z=-20, lift=3, toes=8)),
    20: ready(-5, 4, hips=[4, -15, -8], torso=[12, 2, 0], head=["alert", 6, 4, 0], hand=(219, 148, 24), left=(142, 170, 54)), 25: r0}, loop=False)

# ---- parried: the bell is thrown back over his shoulder ----

m.add("parried", 28, {0: monk(hips=[-4, -16, 16], hy=-8, torso=[8, -10, 2], head=["shout", -4, 10, 0], hand=(186, 130, 66), grip=(20, 30, 0), left=(104, 164, 16), L=dict(dx=-9, z=44), R=dict(dx=12, z=-34, toes=16)),
    2.5: monk(hips=[4, -8, -14], hy=6, hr=-3, torso=[-10, 12, -8], head=["hurt", -12, -6, 6], hand=(238, 98, -12), grip=(-54, 0, 0), left=(94, 134, 24), turn=50, elbow=(24, 50, -20), elbow_s=(-30, 40, -20), L=dict(dx=-4, z=28, lift=14, toes=-16), R=dict(dx=14, z=-32, toes=5)),
    5.5: monk(hips=[12, -5, -26], hy=12, hr=-5, torso=[-15, 20, -13], head=["shout", -14, -10, 10], hand=(248, 102, -26), grip=(-80, 0, 0), left=(88, 118, 14), turn=70, elbow=(28, 60, -20), elbow_s=(-36, 60, -20), L=dict(dx=0, z=20, lift=26, toes=-20), R=dict(dx=16, z=-34, toes=2)),
    10: monk(hips=[12, -13, -22], hy=8, hr=-3, torso=[2, 10, -8], head=["shout", 2, -4, 4], hand=(244, 142, -14), grip=(-66, 0, 0), left=(104, 148, 40), turn=30, elbow=(18, 30, -10), elbow_s=(-20, 20, 0), L=dict(dx=-12, z=14, lift=2), R=dict(dx=16, z=-26, lift=3, toes=6)),
    14: monk(hips=[8, -20, -16], torso=[17, 4, -3], head=["hurt", 14, 0, -4], hand=(232, 170, 10), grip=(-44, 0, 0), left=(126, 178, 52), turn=0, elbow=(8, 6, 0), L=dict(dx=-13, z=14), R=dict(dx=15, z=-20, toes=8)),
    19: monk(hips=[5, -18, -12], torso=[14, 4, 0], head=["alert", 8, -4, 2], hand=(226, 160, 14), grip=(-30, 0, 0), left=(132, 174, 52), turn=0, L=dict(dx=-11, z=16), R=dict(dx=12, z=-18, toes=6)), 23: ready(-4, 1, grip=(-20, 0, 0)), 27: r0}, loop=False)

# ---- hit. Left = thrown to the left of the picture ----

def struck(s, t):
    return ready(hips=[s * 13 * t, -8 - 7 * t, -11 * t], hy=6 * (1 - t), hr=-s * 3 * t, torso=[7 + 4 * t, 6 * (1 - t) + s * 26 * t, -s * 11 * t], head=["hurt" if t > 0.3 else "alert", 3 + 4 * t, -8 + s * 14 * t, -3 * (1 - t) - s * 14 * t, [s * 4 * t, -2 * t, 0]],
                 hand=(218 + (s * 14 + 6) * t, 134 + (8 if s > 0 else -6) * t, 8 - 8 * t), grip=(-12 - (s * 18 + 14) * t, 0, 0), left=(136 + (s * 12 - 12) * t, 166 - 10 * t, 48), turn=-8 + 40 * t,
                 L=dict(dx=-6 - (8 * t if s < 0 else 0), z=18 - 6 * t, lift=(16 * t * (1 - t) if s < 0 else 0)), R=dict(dx=9 + (8 * t if s > 0 else 0), z=-16 - 6 * t, toes=6, lift=(16 * t * (1 - t) if s > 0 else 0)))


for name, s in (("hit_left", -1), ("hit_right", 1)): m.add(name, 13, {0: struck(s, 0.35), 1.5: struck(s, 1), 4: struck(s, 0.95), 8: struck(s, 0.4), 12: r0}, loop=False)

# ---- stunned: on his knees, one hand on the floor, the bell standing on the other side ----

def kneeling(**more):
    a = dict(hips=[0, -31, 0], kneel=True, torso=[17, 0, 3], head=["shout", 12, 0, 6], hand=(216, 226, 36), grip=(-26, 0, 0), left=(112, 250, 46), turn=0, elbow=(10, 30, 0), elbow_s=(-20, 20, 0), L=dict(), R=dict(), beads=False)
    return monk(**(a | more))


k0 = kneeling()
m.add("stunned", 46, {0: ready(head=["hurt", 6, 4, -6]),
    4: ready(hips=[-3, -20, -6], hr=2, torso=[18, -4, 6], head=["shout", 16, 2, 10], hand=(228, 168, 10), grip=(-34, 0, 0), left=(110, 186, 40)),
    7: ready(hips=[3, -27, 0], hr=-1, torso=[14, 0, -5], head=["shout", 8, 0, -6], hand=(224, 196, 24), grip=(-20, 0, 0), left=(106, 214, 44), beads=False),
    9: kneeling(hips=[1, -32, 0], torso=[21, 0, 1], head=["shout", 14, 0, 2]), 11: kneeling(hips=[0, -33, 0], torso=[25, 0, 3], head=["shout", 18, 0, 8], hand=(216, 230, 36)),
    16: k0, 23: kneeling(hips=[2, -30, 0], torso=[12, 0, -4], head=["shout", 2, 0, -4], hand=(217, 222, 36), grip=(-20, 0, 0)),
    31: kneeling(hips=[-1, -31, 0], torso=[19, 0, 5], head=["shout", 14, 0, 12], hand=(215, 228, 36), grip=(-30, 0, 0)), 38: kneeling(hips=[-1, -30, 0], torso=[13, 0, 4], head=["shout", 5, 0, 10], hand=(216, 224, 36), grip=(-24, 0, 0)), 46: k0}, loop=False, repeat=[16, 5])

# ---- executed: the head comes off at frame 9 (0.3 s) ----

FLOOR = 238  # the middle of a bell that lies on the floor


def dead(rot, lift, x=74, **more):
    a = dict(master=[x, lift, 0, rot], hips=[0, -30, 0], kneel=True, torso=[3, 0, 2], hand=(104, 246, 30), bell=False, beads=False, grip=(80, 0, 0), left=(140, 252, 40), turn=70, elbow=(40, 60, -20), elbow_s=(60, 40, 30), L=dict(), R=dict())
    return monk(**(a | more))


gone = ["gone", 0, 0, 0]
m.add("executed", 28, {0: k0, 5: kneeling(torso=[14, 0, 0], head=["shout", 8, 0, 4]), 8: kneeling(head=["calm", 14, 0, 6]),
    9: kneeling(head=gone, torso=[6, 0, -8]), 11: kneeling(head=gone, hips=[2, -29, 0], torso=[-5, 0, -7], hand=(218, 216, 38), grip=(-36, 0, 0), left=(110, 238, 46)),
    14: kneeling(head=gone, hips=[2, -30, 0], torso=[2, 0, -3], hand=(216, 226, 36), bell=False, left=(112, 244, 46), toss=(240, 212, 40, -66)),
    17: dead(12, 6, 9, head=gone, torso=[6, 0, 4], hand=(196, 226, 36), left=(116, 246, 46), elbow=(10, 30, 0), elbow_s=(0, 20, 0), toss=(244, FLOOR - 4, 40, -100)),
    20: dead(46, 29, 40, head=gone, torso=[8, 0, 8], hand=(150, 236, 34), left=(128, 250, 44), toss=(248, FLOOR - 1, 40, -88)),
    23: dead(88, 46, head=gone, toss=(250, FLOOR, 40, -97)), 24.5: dead(84, 50, head=gone, toss=(251, FLOOR, 40, -93)), 26: dead(90, 45, head=gone, toss=(251, FLOOR, 40, -95)), 27: dead(90, 45, head=gone, toss=(251, FLOOR, 40, -95))}, loop=False)

# ---- death: he sways, sinks to his knees and falls on his side ----

m.add("death", 28, {0: ready(hips=[9, -12, -12], torso=[2, -4, -11], head=["hurt", 2, 6, -14], hand=(238, 140, 0), grip=(-46, 0, 0), left=(120, 150, 46)),
    3: ready(hips=[3, -24, -6], torso=[17, 0, -2], head=["shout", 14, 0, 0], hand=(228, 180, 20), grip=(-40, 0, 0), left=(136, 166, 60)),
    5.5: kneeling(hips=[0, -34, 0], torso=[21, 0, 2], head=["shout", 12, 0, 5], hand=(218, 214, 34), left=(144, 176, 62), bell=False, toss=(240, 204, 38, -60)),
    8: kneeling(hips=[0, -30, 0], torso=[8, 0, -4], head=["calm", -4, 0, -6], hand=(212, 206, 36), bell=False, left=(146, 170, 60), toss=(244, FLOOR - 4, 40, -100)),
    11.5: kneeling(hips=[1, -30, 0], torso=[-5, 0, -8], head=["calm", -14, 0, -12], hand=(212, 220, 32), bell=False, left=(130, 190, 56), toss=(248, FLOOR, 40, -90)),
    15: dead(12, 6, 9, head=["calm", 8, 0, 6], torso=[7, 0, 5], hand=(196, 226, 36), left=(116, 236, 46), elbow=(10, 30, 0), elbow_s=(0, 20, 0), toss=(250, FLOOR, 40, -96)),
    17.5: dead(44, 28, 38, head=["calm", 4, 0, 12], torso=[8, 0, 8], hand=(152, 236, 34), left=(126, 250, 44), toss=(251, FLOOR, 40, -94)),
    20: dead(88, 46, head=["calm", 0, 0, 2], toss=(251, FLOOR, 40, -95)), 21.5: dead(84, 50, head=["calm", 0, 0, 0], toss=(251, FLOOR, 40, -95)),
    23.5: dead(90, 45, head=["calm", 0, 0, 0], toss=(251, FLOOR, 40, -95)), 27: dead(90, 45, head=["calm", 0, 0, 4], toss=(251, FLOOR, 40, -95))}, loop=False)

m.head(())
m.save(HERE)
