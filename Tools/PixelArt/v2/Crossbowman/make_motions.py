"""Writes the rig (Crossbowman.json) and motions.json of the Crossbowman. The crossbow hangs on nothing: every pose says where it should be
*seen* (its middle, on the stock) and how it is turned, and the hands are put on it. loaded / cocked / pull2 / pull1 / loose = how far its string is drawn,
aim / shot = seen from its point. EnemyCrossbowman.cs: the bolt leaves at frame 30 of shoot (1 s), reload takes 75 frames (2.5 s)."""
import sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent)); sys.dont_write_bytecode = True
from people import *

CLOTH, CUFF = ("56683f", "3d4b2c", "6f8252"), ("6b4d33", "4a3422")
MIDDLE = (149, 191, 40)
SIDE = {"loaded": [0, 3], "cocked": [1, 3], "pull2": [2, 3], "pull1": [3, 3], "loose": [0, 4]}
rig("Crossbowman", HERE, {
    "skirt": {"at": [156, 192, 8], "parent": "hips", "spring": {"hang": True, "stiff": 19, "damp": 0.28, "length": 26, "gain": 0.5, "turn": 0.5, "fall": 0.25, "limit": 12}},
    "back": {"at": [138, 158, -16], "parent": "torso"},
    "quiver": {"at": [138, 158, -16], "parent": "back", "spring": {"stiff": 26, "damp": 0.35, "length": 50, "gain": 0.4, "turn": 0.3, "limit": 6}},
    "helmet": {"at": [156, 90, 12], "parent": "head", "empty": True},
    "hat": {"at": [156, 90, 12], "parent": "helmet", "spring": {"stiff": 30, "damp": 0.4, "length": 40, "gain": 0.1, "turn": 0.1, "limit": 2}},
    "loose": {"at": [156, 80, 12], "empty": True},
    "bow": {"at": list(MIDDLE)},
    "bolt": {"at": [121, 192, 36], "parent": "handS", "empty": True},
}, {
    "torso": {"bone": "torso", "depth": 0, "thickness": 15},
    "skirt": {"bones": ["hips", "skirt"], "blend": [196, 218], "frame": [2, 0], "depth": 11, "thickness": 10},
    "quiver": {"bone": "quiver", "frame": [0, 2], "depth": -16, "thickness": 6},
    **faces(), "stump": stump([3, 0]) | {"depth": 14}, "kneel": KNEEL,
    "cap": {"bone": "hat", "drawing": "on", "switch": "helmet", "group": "hat", "frame": [1, 2], "depth": 7, "thickness": 18},
    "loose_cap": {"bone": "loose", "drawing": "on", "group": "loose_hat", "frame": [1, 2], "depth": 16, "thickness": 18},
    **{n: {"bone": "bow", "drawing": n, "group": "bow", "frame": f, "depth": 40, "thickness": 5} for n, f in SIDE.items()},
    "aim": {"bone": "bow", "drawing": "aim", "group": "bow", "frame": [3, 2], "anchor": [156, 150, *MIDDLE[:2]], "depth": 40, "thickness": 6},
    "shot": {"bone": "bow", "drawing": "shot", "group": "bow", "frame": [1, 4], "anchor": [156, 150, *MIDDLE[:2]], "depth": 40, "thickness": 6},
    "bolt": {"bone": "bolt", "drawing": "on", "group": "bolt", "frame": [2, 2], "anchor": [92, 120, 121, 192], "depth": 36, "thickness": 3, "area": area(50, 104, 164, 134)},
    "fist": {"bone": "hand", "group": "fist", "frame": [2, 2], "anchor": [60, 60, 213, 120], "depth": 18, "thickness": 5, "area": area(44, 44, 76, 76)},
    "fistS": {"bone": "handS", "group": "fistS", "frame": [2, 2], "anchor": [110, 60, 121, 192], "depth": 32, "thickness": 5, "area": area(94, 44, 126, 76)},
    "armS": sleeve(["armS", "foreS"], 0, CLOTH, 52, *CUFF, [[0, 10.5], [51, 8.5], [53, 9], [130, 8]]),
    "armH": sleeve(["armH", "foreH"], 3, CLOTH, 52, *CUFF, [[0, 10.5], [51, 8.5], [53, 9], [130, 8]]),
}, drop=("belt",))

m = Motions()


def on_bow(bow, u, v, near=9):
    """where a point of the crossbow is seen: u along it from the butt, v across"""
    x, y, z, rot, *_ , scale = bow
    dx, dy = 112 + u * 0.93 - v * 0.37 - MIDDLE[0], 206 - u * 0.37 - v * 0.93 - MIDDLE[1]
    a, s = math.radians(rot), scale * (FAR - MIDDLE[2]) / (FAR - z)
    return (x + s * (dx * math.cos(a) + dy * math.sin(a)), y + s * (dy * math.cos(a) - dx * math.sin(a)), z + near)


def man(bow=None, hold=((18, 2.5), (76, -6)), bolt=False, yaw=0, flat=1, **a):
    """bow = (x, y, z, rot, drawing, scale); hold = where his left and right hand hold it (None = that hand is placed with left= / hand=); flat = pressed flat on the floor"""
    extra = {}
    if bow is not None:
        extra["bow"] = place(bow[:3], MIDDLE, bow[3], bow[4], yaw=yaw, scale=[bow[5], bow[5] * flat, 1] if flat != 1 else bow[5])
        if hold[0]: a.setdefault("left", on_bow(bow, *hold[0])); a.setdefault("turn", bow[3])
        if hold[1]: a.setdefault("hand", on_bow(bow, *hold[1])); a.setdefault("grip", (bow[3], 0, 0))
    if isinstance(a.get("hat"), list): a["hat"] = [v * 0.15 for v in a["hat"][:2]]  # a helmet sits tight, unlike a straw hat
    if a.get("master"): extra["back"] = {"rot": -a["master"][3] * 0.2, "move": [a["master"][3] * 0.06, 0, 0]}  # lying down, the quiver must not stick into the floor
    elif "hips" in a: extra["back"] = {}
    return pose(**a, **extra, bolt={"drawing": "on"} if bolt else {"drawing": "none"})


# ---- idle: the crossbow in the crook of his arm ----

def rest(breath=0, look=0, sway=0, **more):
    a = dict(hips=[sway, -2 + breath, 0], torso=[4 - 2.5 * breath, 0, -sway * 0.6], head=["calm", 1 + breath, look, look * 0.1], bow=(150 + sway * 0.6, 194 - breath * 1.6, 40, -2 + breath * 1.5, "loaded", 1), L=dict(), R=dict())
    return man(**(a | more))


m.add("idle", 60, {0: rest(0), 9: rest(1, 8, 0.8), 15: rest(0.6, 22, 1.5), 26: rest(0.2, 24, 1.6), 32: rest(1, 4, 0.6), 38: rest(0.4, -18, -0.8), 47: rest(0.8, -20, -1.4), 54: rest(0.4, -6, -0.8)})

# ---- ready ----

FEET = dict(L=dict(dx=-8, z=20), R=dict(dx=10, z=-16, toes=6))


def ready(dy=0, sway=0, **more):
    a = dict(hips=[sway, -9 + dy, 0], hy=8, torso=[7, 8, 0], head=["calm", 2, -8, -2], bow=(157 + sway, 192 - dy, 42, 1, "loaded", 1), **FEET)
    return man(**(a | more))


r0 = ready()
m.add("ready", 36, {0: r0, 7: ready(-1.5, 2, bow=(159, 193, 42, 3, "loaded", 1), head=["calm", 3, -4, 2]), 14: ready(0.5, 2.6), 21: ready(-1.5, -1, bow=(155, 194, 42, -1, "loaded", 1), head=["calm", 1, -12, -4]), 29: ready(0.4, -2.4)})


# ---- walk ----

def walking(u):
    w, b = 2 * math.pi * u, math.cos(4 * math.pi * (u - 0.07)); late, side, c = math.cos(4 * math.pi * (u - 0.14)), math.sin(w), math.cos(w)
    return ready(hips=[-5 * side, -9 - 3.5 * b, 3], hy=10 * c, hr=-3 * side, torso=[9 + 1.5 * b, -8 * c + 4, 3 * side], head=["calm", -2.5 * late, 4 * c - 6, -2 - 3 * side],
                 bow=(156 - 4 * side, 193 + 4 * late, 42, 1 + 3 * c, "loaded", 1), L=dict(dx=-4, **step(u, 44)), R=dict(dx=5, **step(u + 0.5, 44)))


m.add("walk", 28, {f: walking(f / 28) for f in range(28)})

# ---- shoot: he brings the crossbow up, takes his time, the bolt leaves at frame 30 ----

STAND = dict(L=dict(dx=-12, z=34), R=dict(dx=13, z=-28, toes=6))
LOW = dict(hips=[0, -13, 0], hy=6, torso=[12, 6, 0], head=["calm", 8, -4, 0], bow=(154, 200, 42, -8, "loose", 1), L=dict(dx=-9, z=22), R=dict(dx=11, z=-18, toes=6))


def aiming(dx=0, dy=0, back=0, drawing="aim", **more):
    a = dict(hips=[2 + dx * 0.4, -12 + dy * 0.3, 4 - back], hy=10, torso=[6 - back * 0.8, 8, 0], head=["calm", 6 - back * 0.5, -4, 7], bow=(156 + dx, 139 + dy, 78 - back * 2, 0, drawing, 0.94), hold=(None, None),
             left=(148 + dx, 153 + dy, 58 - back * 2), turn=-30, hand=(171 + dx, 152 + dy, 74 - back * 2), grip=(20, 0, 0), elbow=(8, 14, 20), elbow_s=(-22, 40, 20), **STAND)
    return man(**(a | more))


m.add("shoot", 42, {0: r0, 4: ready(-5, -1, torso=[13, 10, 2], head=["calm", 8, -10, 0], bow=(152, 202, 44, -6, "loaded", 1), L=dict(dx=-10, z=28, lift=5)),
    8: ready(-3, 1, torso=[4, 10, 0], head=["calm", 4, -6, 3], bow=(158, 164, 60, 2, "loaded", 0.96), yaw=48, **STAND), 9: aiming(3, 10), 11: aiming(0, -3), 13: aiming(-1, 0),
    18: aiming(-3, 1), 23: aiming(2, -0.5), 27: aiming(0, 0), 29: aiming(0, 0.5), 30: aiming(0, -4, 7, "shot"), 31.5: aiming(1, -9, 12, "shot", head=["calm", -2, -4, 4]), 34: aiming(1, 0, 5, "shot"), 36: aiming(1, 3, 2, "shot"),
    37: ready(-3, 0, torso=[8, 8, 0], bow=(156, 172, 54, -2, "loose", 0.97), yaw=44, **STAND), 41: man(**LOW)}, loop=False)

# ---- reload: foot in the stirrup, both hands on the string, up with the back, a bolt out of the quiver ----

DOWN = -111.7  # the crossbow standing on its nose


def crouch(bend, u, drawing, tilt=0, **more):  # bend = how deep, u = where his hands hold the string
    b = (154, 191, 60, DOWN + 9 + tilt, drawing, 0.8)
    a = dict(hips=[7, -8 - bend * 0.62, -bend * 0.5], torso=[8 + bend * 0.7, 0, -3], head=["calm", 8 + bend * 0.3, 0, 0], bow=b, hold=(None, None), left=on_bow(b, u, -15, 12), turn=60, hand=on_bow(b, u, 15, 12), grip=(-60, 0, 0),
             elbow=(24, 40, 0), elbow_s=(-24, 40, 0), L=dict(dx=-4, z=8), R=dict(dx=-14, z=44, lift=3))
    return man(**(a | more))


def fetch(**more):  # the crossbow in his right hand, the other one free
    a = dict(hips=[3, -9, 0], hy=4, torso=[5, 6, -2], head=["calm", 10, 6, 2], bow=(162, 196, 46, -6, "cocked", 1), hold=(None, (62, -6)), left=(112, 150, 30), turn=0, L=dict(dx=-8, z=16), R=dict(dx=9, z=-10, toes=4))
    return man(**(a | more))


m.add("reload", 75, {0: man(**LOW), 5: ready(-6, 0, torso=[14, 0, 0], head=["calm", 12, 0, 0], bow=(158, 196, 50, -62, "loose", 0.93), hold=((4, 0), (62, -8)), R=dict(dx=-2, z=20, lift=22)),
    10: crouch(14, 60, "loose", 4, hold=((2, 0), None), left=on_bow((154, 191, 60, DOWN + 13, "loose", 0.8), -8, 0, 12), R=dict(dx=-14, z=44, lift=10, toes=-10)),
    15: crouch(32, 84, "loose"), 18: crouch(35, 84, "loose", head=["calm", 20, 0, 3]), 22: crouch(27, 73, "pull1", head=["shout", 14, 0, 4]), 26: crouch(20, 65, "pull1", 1, head=["shout", 10, 0, -4]), 30: crouch(13, 57, "pull2", -1, head=["shout", 6, 0, 4]), 34: crouch(5, 45, "cocked", head=["shout", 0, 0, -2]),
    37: crouch(7, 46, "cocked", head=["calm", 8, 0, 0]), 41: crouch(3, 30, "cocked", 6, hold=((2, 0), None), left=on_bow((154, 191, 60, DOWN + 15, "cocked", 0.8), 4, 0, 12), hand=on_bow((154, 191, 60, DOWN + 15, "cocked", 0.8), 52, 4, 12)),
    45: fetch(bow=(160, 194, 50, -44, "cocked", 0.95), left=(118, 164, 44), R=dict(dx=2, z=14, lift=14)),
    49: fetch(torso=[2, -8, 3], head=["calm", 4, -18, -4], left=(92, 104, -6), turn=70, elbow_s=(-20, 50, 0), bow=(166, 200, 42, -14, "cocked", 1)), 52: fetch(torso=[2, -9, 3], head=["calm", 4, -20, -4], left=(94, 98, -8), turn=74, elbow_s=(-20, 54, 0), bow=(166, 200, 42, -14, "cocked", 1)),
    53: fetch(torso=[2, -8, 3], head=["calm", 4, -18, -4], left=(92, 92, -6), turn=74, elbow_s=(-20, 54, 0), bow=(166, 200, 42, -14, "cocked", 1), bolt=True), 56: fetch(left=(92, 108, 40), turn=52, elbow_s=(-24, 40, 0), bolt=True),
    60: fetch(torso=[10, 0, 0], head=["calm", 16, 6, 4], left=(146, 172, 62), turn=14, bolt=True), 64: fetch(torso=[11, 2, 0], head=["calm", 17, 4, 4], left=(160, 186, 58), turn=8, bow=(160, 195, 46, -4, "cocked", 1), bolt=True),
    65: fetch(torso=[11, 2, 0], head=["calm", 17, 4, 4], left=(160, 186, 58), turn=8, bow=(160, 195, 46, -4, "loaded", 1)), 69: ready(-2, 0, torso=[9, 6, 0], head=["calm", 8, 0, 0]), 74: r0}, loop=False)

# ---- hurt: the bolt is gone every time ----

BOW = {0: (154, 188, 42, 6, "cocked", 1), 2: (150, 200, 52, -8, "cocked", 1), 4: (160, 184, 44, 14, "cocked", 1), 8: (170, 168, 36, 34, "cocked", 1), 12: (166, 180, 40, 22, "cocked", 1), 16: (158, 200, 46, -2, "cocked", 1), 20: (155, 194, 44, 2, "cocked", 1)}
end = ready(bow=(154, 188, 42, 6, "cocked", 1))
m.add("kicked", 26, played(man, KICKED, bow=BOW, elbow={0: (0, 0, 0), 4: (16, 30, 0), 12: (0, 0, 0)}, elbow_s={0: (0, 0, 0), 4: (-16, 20, 0), 12: (0, 0, 0)}) | {25: end}, loop=False)
m.add("parried", 28, {0: aiming(0, 0, 2, "shot", head=["alert", 0, 0, 0]),  # his own bolt comes back
    2: man(hips=[5, -9, -20], hy=-4, hr=-3, torso=[-8, 18, -8], head=["hurt", -12, -6, 8], hat=[-8, 6, [0, 4, 0]], bow=(172, 148, 40, 40, "loose", 1), hold=(None, (76, -6)), left=(112, 146, 40), turn=30, elbow_s=(-20, 20, 0), L=dict(dx=-6, z=26, lift=12, toes=-14), R=dict(dx=14, z=-32, toes=5)),
    5: man(hips=[12, -6, -28], hy=6, hr=-5, torso=[-14, 24, -13], head=["shout", -14, -8, 12], hat=[-8, 8, [0, 3, 0]], bow=(184, 146, 28, 52, "loose", 1), hold=(None, (76, -6)), left=(104, 130, 30), turn=60, elbow=(20, 40, -20), elbow_s=(-30, 40, -10), L=dict(dx=0, z=20, lift=26, toes=-20), R=dict(dx=16, z=-34, toes=2)),
    9: man(hips=[11, -13, -22], hr=-3, torso=[4, 8, -8], head=["shout", 4, -2, 6], bow=(178, 176, 30, 26, "loose", 1), hold=(None, (76, -6)), left=(158, 148, 50), turn=30, L=dict(dx=-12, z=14, lift=2), R=dict(dx=15, z=-26, lift=3, toes=6)),
    14: man(hips=[7, -20, -16], torso=[18, 0, -3], head=["hurt", 14, 0, -4], bow=(172, 200, 32, 8, "loose", 1), hold=(None, (76, -6)), left=(166, 150, 54), turn=20, L=dict(dx=-13, z=14), R=dict(dx=14, z=-20, toes=8)),
    19: man(hips=[4, -18, -11], torso=[15, 2, 0], head=["hurt", 10, 0, 0], bow=(166, 200, 36, 0, "loose", 1), hold=(None, (76, -6)), left=(156, 154, 54), turn=16, L=dict(dx=-11, z=17), R=dict(dx=12, z=-18, toes=6)), 23: man(**(LOW | dict(hips=[1, -14, -4]))), 27: man(**LOW)}, loop=False)


def struck(s, t):
    return man(**(struck_body(s, t, -9) | {"head": ["hurt" if t > 0.3 else "alert", 3 + 4 * t, -8 + s * 6 * t, -s * 7 * t, [s * 3 * t, -1 * t, 0]]}), bow=(154 + s * 10 * t, 188 + 4 * t, 42 - 4 * t, 6 - s * 18 * t, "cocked", 1))


for name, s in (("hit_left", -1), ("hit_right", 1)): m.add(name, 13, {0: struck(s, 0.35), 1.5: struck(s, 1), 4: struck(s, 0.95), 8: struck(s, 0.4), 12: end}, loop=False)

# ---- stunned: he leans on the crossbow, its nose on the floor ----

LEAN = {4: (160, 196, 40, -30, "cocked", 1), 7: (176, 196, 40, -62, "cocked", 0.95), 9: (188, 198, 40, -92, "cocked", 0.86), 11: (188, 198, 40, -93, "cocked", 0.86), 16: (188, 198, 40, -92, "cocked", 0.86), 23: (188, 198, 40, -90, "cocked", 0.86), 31: (188, 198, 40, -93, "cocked", 0.86), 38: (188, 198, 40, -91, "cocked", 0.86), 46: (188, 198, 40, -92, "cocked", 0.86)}
ON = {4: ((18, 2.5), (76, -6)), 7: (None, (4, 0)), 9: (None, (-8, 0))}
m.add("stunned", 46, {0: ready(head=["hurt", 6, 4, -6], bow=(154, 188, 42, 6, "cocked", 1))} | played(man, STUNNED, bow=LEAN, hold=ON, left={7: (106, 212, 44), 9: (112, 246, 46), 11: (112, 250, 46), 16: (112, 249, 46)}, turn={7: 20, 9: 60}, grip={7: (-20, 0, 0)}, elbow={7: (14, 20, 0)}, elbow_s={7: (-20, 20, 0)}), loop=False, repeat=[16, 5])

# ---- the end: the crossbow falls flat beside him ----

LIES = {5.5: (212, 204, 36, -70, "cocked", 0.95), 8: (222, 236, 34, -26, "cocked", 0.95), 11.5: (226, 248, 32, -9, "cocked", 0.95), 15: (228, 247, 32, -7, "cocked", 0.95), 17.5: (228, 248, 32, -8, "cocked", 0.95)}
FLAT = {0: 1, 5.5: 0.9, 8: 0.45, 11.5: 0.3}
m.add("executed", 28, played(man, EXECUTED, bow={0: LEAN[16], 11: (190, 198, 40, -88, "cocked", 0.86), 14: LIES[5.5], 17: LIES[8], 20: LIES[11.5], 23: LIES[15], 24.5: LIES[17.5]}, flat={0: 1, 14: 0.9, 17: 0.45, 20: 0.3}, hold={0: ON[9], 14: (None, None)},
    left={0: (112, 249, 46), 11: (110, 238, 46), 14: None}, turn={0: 60, 14: 70}, grip={0: (-20, 0, 0), 14: (60, 0, 0)}, elbow={0: (14, 20, 0), 14: None}, elbow_s={0: (-20, 20, 0), 14: None}), loop=False)
m.add("death", 28, played(man, DEATH, bow={0: (164, 184, 36, 20, "cocked", 1), 3: (180, 190, 38, -30, "cocked", 1)} | LIES, flat=FLAT, hold={0: ((18, 2.5), (76, -6)), 3: (None, (60, -6)), 5.5: (None, None)}, left={3: (130, 176, 60), 5.5: None}, turn={3: 30, 5.5: 60}), loop=False)

m.head(("bow",))
m.save(HERE)
