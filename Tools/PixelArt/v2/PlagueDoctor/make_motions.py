"""Writes motions.json for the Plague Doctor. Run it with any Python, then build (see ../../README.md).

Both hands are placed where they should be *seen*, as (x, y, depth) in the pixels of a 312x312 cell like the Soldier's
(middle 156, floor 267), and the arms reach for them. The bottle sits in his right hand (the right of the picture);
"toss" is the same bottle when it is out of his hand, "second" the new one he takes out of the satchel.
"""
import json, math
from pathlib import Path

FAR = 450
OUT = {}


def world(x, y, z): return ((x - 156) * (FAR - z) / FAR, (156 - y) * (FAR - z) / FAR, z)
def sub(a, b): return [round(i - j, 2) for i, j in zip(a, b)]


HAND, HAND_S, TOSS, LOOSE, SPLASH = world(213, 120, 16), world(121, 192, 30), world(213, 103, 20), world(156, 80, 12), world(156, 104, 50)


def foot(dx=0, z=0, lift=0, toes=0, rot=0, left=True):
    """keeps the sole on the floor of the game: a foot towards the viewer would sink into it"""
    row = 268 + (z * 0.08 if z > 0 else z * 0.16) - lift
    y0, y1 = (156 - 268) * (FAR + 4) / FAR, (156 - row) * (FAR - (z - 4)) / FAR
    return {"move": [dx, round(y1 - y0, 2), z], "pitch": toes, "rot": rot}


def pose(hips=None, hy=0, hr=0, hp=0, kneel=False, torso=None, head=None, hat=None, hand=None, grip=(0, 0, 0), flask="a", second=None, left=None, turn=0,
         toss=None, splash=None, loose=None, L=None, R=None, master=None, elbow=None, elbow_s=None, strap=0):
    """hips, torso = [pitch, yaw, rot], head = [face, pitch, yaw, rot, move], hand = (x, y, z) of the bottle hand, grip = its (rot, pitch, yaw),
    left = (x, y, z) of the other hand, turn = its rot, toss / loose = (x, y, z, rot) or "none", L / R = foot(...)"""
    p = {}
    if master is not None: p["master"] = {"move": list(master[:3]), "rot": master[3]}
    if hips is not None: p["hips"] = {"move": list(hips), "yaw": hy, "rot": hr, "pitch": hp, "drawing": "kneel" if kneel else "stand"}
    if torso is not None: p["torso"] = dict(zip(("pitch", "yaw", "rot"), torso))
    if head is not None:
        p["head"] = {"drawing": head[0]} | dict(zip(("pitch", "yaw", "rot"), head[1:4])) | ({"move": head[4]} if len(head) > 4 else {})
        p["helmet"] = {"drawing": "none"} if head[0] == "gone" else {"drawing": "hatless"} if hat == "off" else {"drawing": "on"} | ({} if hat is None else {"pitch": hat[0], "rot": hat[1], "move": hat[2] if len(hat) > 2 else [0, 0, 0]})
    if hand is not None:
        p["hand"] = {"move": sub(world(*hand), HAND)} | dict(zip(("rot", "pitch", "yaw"), grip))
        p["flask"] = {"drawing": flask} if flask else {"move": [0, -2000, 0]}  # no bottle: far out of the picture
    if left is not None: p["handS"] = {"move": sub(world(*left), HAND_S), "rot": turn}
    p["second"] = {"drawing": "on", "rot": second} if second is not None else {"drawing": "none"}
    p["toss"] = {"drawing": "none"} if toss in (None, "none") else {"drawing": "on", "move": sub(world(*toss[:3]), TOSS), "rot": toss[3]}
    p["splash"] = {"drawing": "none"} if splash is None else {"drawing": splash[0], "move": sub(world(*splash[1:4]), SPLASH), "scale": splash[4]}
    p["loose"] = {"drawing": "none"} if loose is None else {"drawing": "on", "move": sub(world(*loose[:3]), LOOSE), "rot": loose[3]}
    if hips is not None: p["strap"] = {"move": [strap, 0, 0]}  # lying down, the satchel rests on the floor instead of in it
    if L is not None: p["footL"] = foot(**L)
    if R is not None: p["footR"] = foot(**R, left=False)
    if elbow is not None: p["elbowH"] = {"move": list(elbow)}
    if elbow_s is not None: p["elbowS"] = {"move": list(elbow_s)}
    return p


def anim(name, frames, keys, fps=30, loop=True, repeat=None, bubbles=True):
    keys = dict(sorted(keys.items()))
    if bubbles:  # the poison fizzes: another drawing of the same bottle every 5 frames
        for f in range(0, frames, 5):
            last = keys[max(k for k, v in keys.items() if k <= f and "flask" in v)]["flask"]
            if "drawing" in last and f not in keys: keys[f] = {"flask": {"drawing": "abc"[f // 5 % 3]}}
            elif "drawing" in last: keys[f]["flask"] = {"drawing": "abc"[f // 5 % 3]}
    OUT[name] = {"frames": frames, "fps": fps} | ({} if loop else {"loop": False}) | ({"repeat": repeat} if repeat else {}) | {"keys": {f"{k:g}": v for k, v in sorted(keys.items())}}


def mix(a, b, t): return a + (b - a) * t


# ---- idle: he holds the bottle up against the light, swirls it and looks at it ----

def rest(breath=0, look=0, sway=0, swirl=0, lift=0, nod=0, **more):
    a = dict(hips=[sway, -2 + breath, 0], torso=[3 - 2.5 * breath, 0, -sway * 0.6], head=["calm", -2 + breath + nod, look, look * 0.12], hand=(213 + sway * 0.5 + swirl, 121 - breath * 1.5 - lift, 16), grip=(-swirl * 3, 0, 0),
             left=(121 + sway * 0.6, 192 - breath * 1.5, 48), L=dict(), R=dict())
    return pose(**(a | more))


anim("idle", 60, {0: rest(0), 8: rest(1, 10, 0.8), 14: rest(0.7, 24, 1.5, 0, 3, -3), 20: rest(0.2, 26, 1.8, 3, 4, -3), 24: rest(0.4, 26, 1.8, -3, 4, -3), 28: rest(0.8, 26, 1.6, 3, 4, -3), 32: rest(1, 24, 1.2, -2, 3, -2),
    40: rest(0.3, -6, -0.6, 0, 0, 2), 48: rest(0.8, -14, -1.4), 54: rest(0.3, -8, -0.8)})

# ---- ready: he has seen the player and waits for the moment, low, the bottle beside his head ----

READY_FEET = dict(L=dict(dx=-6, z=20), R=dict(dx=9, z=-16, toes=6))


def ready(dy=0, sway=0, **more):
    a = dict(hips=[sway, -9 + dy, 0], hy=6, torso=[7, 6, 0], head=["calm", 2, -8, -3], hand=(219 + sway, 126 - dy, 6), grip=(-8, 0, 0), left=(124 + sway, 176 - dy, 46), turn=20, **READY_FEET)
    return pose(**(a | more))


r0 = ready()
anim("ready", 36, {0: r0, 6: ready(-2, 2, hand=(224, 124, 4), grip=(-16, 0, 0), head=["calm", 3, -4, 5]), 11: ready(-0.5, 3, hand=(218, 121, 4), grip=(4, 0, 0)), 16: ready(0.5, 1, hand=(224, 125, 4), grip=(-16, 0, 0), head=["calm", 1, -10, -6]),
    22: ready(-2, -2, hand=(215, 125, 6), grip=(5, 0, 0), left=(119, 180, 46)), 29: ready(-0.5, -2.5, hand=(219, 122, 6), grip=(-12, 0, 0), head=["calm", 2, -12, -8])})


# ---- walk: long, creeping steps, the knees push the coat open ----

def step(u):
    """one foot through a step: on the floor from far in front to far behind, then lifted forward"""
    u %= 1
    if u < 0.56:
        t = u / 0.56
        return dict(z=round(mix(44, -40, t), 1), lift=round(6 * max(0, (t - 0.8) / 0.2), 1), toes=round(-12 * max(0, 1 - t / 0.16) + 22 * max(0, (t - 0.72) / 0.28), 1))
    t = (u - 0.56) / 0.44; s = t * t * (3 - 2 * t)
    return dict(z=round(mix(-40, 44, s), 1), lift=round(6 * (1 - t) + 30 * math.sin(math.pi * t) ** 1.1, 1), toes=round(mix(22, -12, s), 1))


def walking(u):
    w, b = 2 * math.pi * u, math.cos(4 * math.pi * (u - 0.07))  # b: lowest just after each foot lands
    late = math.cos(4 * math.pi * (u - 0.14)); side, c = math.sin(w), math.cos(w)
    return ready(hips=[-5 * side, -9 - 3.5 * b, 3], hy=10 * c, hr=-3 * side, torso=[9 + 1.5 * b, -8 * c, 3 * side], head=["calm", -1 - 2.5 * late, 4 * c - 4, -2 - 3 * side],
                 hand=(219 - 3 * side, 125 + 3.5 * late, 8 - 8 * c), grip=(-8 + 5 * late, 0, 0), left=(122 - 4 * side - 4 * c, 177 + 3 * late, 34 + 20 * c), turn=20 + 8 * c, L=dict(dx=-3, **step(u)), R=dict(dx=4, **step(u + 0.5)))


anim("walk", 28, {f: walking(f / 28) for f in range(28)})

# ---- throw: the bottle leaves his hand at frame 18 (0.6 s), then he takes a new one out of the satchel ----

def coil(t, shake=0, **more):
    a = dict(hips=[8, -13 - t, -16], hy=22, hr=2, torso=[-7 - t, 26, -8 - t], head=["calm", 5, -34, 4], hand=(224 + shake, 84 + shake, -46), grip=(-28, -20, 0), left=(112, 128, 58), turn=100, elbow=(20, -10, -60), elbow_s=(0, 10, 0),
             L=dict(dx=-6, z=30, lift=16 - 5 * abs(t - 1), toes=-14), R=dict(dx=11, z=-26, toes=6))
    return pose(**(a | more))


def empty(**more):  # after the throw, bent over his front leg
    a = dict(hips=[-9, -19, 32], hy=-24, torso=[20, -30, 8], head=["calm", -10, 42, 0], hand=(158, 188, 84), flask=None, grip=(60, 30, 0), left=(98, 166, -20), turn=-20, elbow=(20, 20, 0), elbow_s=(-30, 0, -40),
             L=dict(dx=-9, z=54), R=dict(dx=12, z=-40, lift=9, toes=30))
    return pose(**(a | more))


throw = {0: r0,
    4: ready(-5, 3, hips=[3, -17, -5], torso=[13, 14, -2], head=["calm", 4, -16, 0], hand=(228, 142, -8), grip=(-22, 0, 0), left=(118, 164, 52)),
    9: coil(0), 12: coil(1, 1.5), 14: coil(1.6, -1), 15.5: coil(2, hips=[5, -13, -10]),
    17: pose(hips=[-4, -14, 14], hy=-4, torso=[4, -4, 2], head=["calm", 0, 6, 0], hand=(214, 82, 26), grip=(-4, 20, 0), left=(104, 152, 30), turn=40, elbow=(20, 20, -10), elbow_s=(-20, 0, -20), L=dict(dx=-8, z=48, lift=4, toes=-8), R=dict(dx=12, z=-34, lift=2, toes=16)),
    18: pose(hips=[-7, -17, 24], hy=-16, torso=[12, -20, 5], head=["calm", -4, 28, 0], hand=(190, 104, 74), flask=None, grip=(16, 40, 0), left=(98, 160, 8), turn=10, elbow=(24, 20, 20), elbow_s=(-26, 0, -30), L=dict(dx=-9, z=54), R=dict(dx=12, z=-38, lift=5, toes=26)),
    20.5: empty(), 23: empty(hips=[-8, -18, 29], torso=[18, -27, 7], hand=(156, 192, 78)),
    27: pose(hips=[-3, -14, 10], hy=-6, torso=[13, -6, 5], head=["calm", 14, -14, 10], hand=(192, 176, 40), flask=None, grip=(40, 0, 0), left=(118, 194, 50), turn=-10, elbow=(8, 10, 0), elbow_s=(-10, 0, 0), L=dict(dx=-8, z=40), R=dict(dx=11, z=-28, lift=7, toes=12)),
    30: ready(-3, -2, torso=[13, 2, 5], head=["calm", 16, -18, 12], hand=(196, 170, 38), flask=None, grip=(30, 0, 0), left=(121, 200, 48), turn=-10, L=dict(dx=-7, z=28, lift=5)),
    34: ready(-2, 1, torso=[7, 2, 0], head=["calm", 8, 0, 2], hand=(180, 176, 50), flask=None, grip=(10, 0, 0), left=(154, 166, 60), turn=20, second=0, elbow_s=(0, -20, 0)),
    37: ready(-2, 1, torso=[7, 2, 0], head=["calm", 8, 6, 2], hand=(166, 156, 60), grip=(0, 0, 0), left=(150, 166, 58), turn=30),
    41: ready(1, 3, torso=[3, 8, -2], hand=(220, 118, 10), grip=(-14, 0, 0), left=(134, 172, 48), turn=20), 44: r0}
throw[30]["second"] = {"drawing": "none"}
throw[31.6] = {"second": {"drawing": "on", "rot": -14}}
anim("throw", 45, throw, loop=False)

# ---- kicked: he folds, the bottle flies up and he just catches it again ----

anim("kicked", 26, {0: ready(hips=[1, -10, -8], torso=[12, 4, 0], head=["calm", 10, -6, 0]),
    2: ready(hips=[2, -14, -20], hy=0, torso=[20, 0, -2], head=["calm", 18, 0, 0], hat=[6, 0, [0, 3, 0]], hand=(206, 146, 44), grip=(-14, 0, 0), left=(136, 176, 62), R=dict(dx=9, z=-26, lift=4)),
    4: pose(hips=[5, -9, -27], hy=-6, hr=-2, torso=[4, -8, -5], head=["calm", 8, 6, 5], hat=[-8, 6, [0, 7, 0]], hand=(214, 140, 40), flask=None, grip=(-20, 0, 0), left=(118, 150, 50), turn=50, toss=(218, 104, 34, -40), elbow=(20, 40, 0), elbow_s=(-20, 20, 0), L=dict(dx=-4, z=24, lift=16, toes=-20), R=dict(dx=13, z=-32, toes=6)),
    8: pose(hips=[11, -5, -28], hy=-14, hr=-4, torso=[-11, -16, -11], head=["calm", -14, 14, 6], hat=[-6, 8, [0, 3, 0]], hand=(228, 122, 26), flask=None, grip=(-30, 0, 0), left=(102, 116, 44), turn=80, toss=(214, 52, 30, -190), elbow=(24, 50, -10), elbow_s=(-30, 40, 0), L=dict(dx=-1, z=22, lift=26, toes=-24), R=dict(dx=15, z=-32, toes=3)),
    12: pose(hips=[9, -9, -22], hy=-8, hr=-3, torso=[-6, -8, -6], head=["calm", -12, 16, 4], hand=(218, 116, 40), flask=None, grip=(-10, 0, 0), left=(130, 118, 56), turn=70, toss=(208, 66, 32, -310), elbow=(16, 40, 0), elbow_s=(-10, 40, 0), L=dict(dx=-8, z=16, lift=6), R=dict(dx=14, z=-28, toes=6)),
    15: pose(hips=[8, -20, -16], hr=-1, torso=[10, 0, -3], head=["calm", 0, 14, 4], hat=[7, 0], hand=(204, 134, 50), flask=None, left=(182, 136, 56), turn=60, toss=(203, 117, 46, -360), elbow=(8, 20, 0), elbow_s=(20, 20, 0), L=dict(dx=-12, z=14), R=dict(dx=14, z=-20, lift=6, toes=8)),
    16: pose(hips=[8, -22, -15], torso=[13, 0, -3], head=["calm", 4, 14, 4], hat=[7, 0], hand=(203, 140, 50), left=(182, 144, 56), turn=60, elbow=(8, 20, 0), elbow_s=(20, 20, 0), L=dict(dx=-12, z=14), R=dict(dx=14, z=-20, lift=3, toes=8)),
    20: ready(-5, 4, hips=[4, -15, -8], torso=[10, 2, 0], head=["calm", 6, 10, 4], hand=(209, 134, 34), left=(160, 160, 54), turn=40), 25: r0}, loop=False)

# ---- parried: his own bottle bursts on his mask ----

anim("parried", 28, {0: ready(hips=[1, -10, -8], torso=[-2, 4, 0], head=["calm", -6, 0, 0], splash=("big", 156, 106, 50, 1.1)),
    2: pose(hips=[6, -7, -24], hy=-4, hr=-3, torso=[-12, -4, -8], head=["dark", -18, 6, 8], hat=[-14, 10, [0, 6, 0]], hand=(238, 112, -6), grip=(-46, 0, 0), left=(92, 132, 20), turn=70, elbow=(24, 60, -20), elbow_s=(-30, 50, -20), splash=("big", 160, 102, 50, 1.9), L=dict(dx=-4, z=26, lift=14, toes=-16), R=dict(dx=14, z=-32, toes=5)),
    5: pose(hips=[12, -5, -28], hy=-8, hr=-5, torso=[-14, -8, -13], head=["dark", -14, 10, 12], hat=[-10, 12, [0, 4, 0]], hand=(246, 116, -14), grip=(-60, 0, 0), left=(90, 116, 14), turn=90, elbow=(28, 70, -20), elbow_s=(-36, 60, -20), splash=("small", 166, 112, 50, 1.6), L=dict(dx=0, z=20, lift=26, toes=-20), R=dict(dx=16, z=-34, toes=2)),
    8: pose(hips=[11, -12, -22], hr=-3, torso=[2, -4, -8], head=["dark", 4, 6, 6], hand=(238, 142, -4), grip=(-40, 0, 0), left=(118, 118, 54), turn=90, elbow=(14, 30, -10), elbow_s=(-20, 30, 0), splash=("small", 164, 126, 46, 1.0), L=dict(dx=-12, z=14, lift=2), R=dict(dx=15, z=-26, lift=3, toes=6)),
    11: pose(hips=[8, -20, -16], torso=[17, 2, -2], head=["dark", 16, -4, -8], hat=[8, -2], hand=(224, 160, 14), grip=(-14, 0, 0), left=(150, 116, 66), turn=80, elbow=(8, 10, -10), elbow_s=(-20, 40, 0), L=dict(dx=-13, z=14), R=dict(dx=15, z=-20, lift=5, toes=8)),
    14: pose(hips=[6, -18, -14], torso=[15, 4, 0], head=["dark", 14, 4, 6], hand=(222, 156, 14), grip=(-18, 0, 0), left=(172, 110, 64), turn=70, elbow=(8, 10, -10), elbow_s=(-10, 40, 0), L=dict(dx=-13, z=14), R=dict(dx=14, z=-18, toes=6)),
    17: pose(hips=[4, -19, -12], torso=[17, 2, 1], head=["dark", 16, -6, -6], hand=(222, 158, 14), grip=(-12, 0, 0), left=(148, 114, 66), turn=80, elbow=(8, 10, -10), elbow_s=(-20, 40, 0), L=dict(dx=-12, z=16), R=dict(dx=13, z=-18, toes=6)),
    20: pose(hips=[3, -16, -8], torso=[10, 2, 1], head=["calm", 6, 8, 12], hand=(220, 146, 12), grip=(-16, 0, 0), left=(132, 142, 58), turn=50, elbow=(4, 6, 0), L=dict(dx=-10, z=18), R=dict(dx=11, z=-17, toes=6)),
    23: ready(-4, 1, head=["calm", 4, -10, -12]), 27: r0}, loop=False)

# ---- hit. Left = thrown to the left of the picture ----

def struck(s, t):
    return ready(hips=[s * 13 * t, -9 - 7 * t, -11 * t], hy=6 * (1 - t), hr=-s * 3 * t, torso=[7 + 4 * t, 6 * (1 - t) + s * 26 * t, -s * 11 * t], head=["dark" if t > 0.5 else "calm", 2 + 4 * t, -8 + s * 22 * t, -3 * (1 - t) - s * 14 * t, [s * 4 * t, -2 * t, 0]],
                 hat=[-4 * t, s * 12 * t, [-s * 2 * t, 3 * t, 0]], hand=(219 + (s * 14 + 4) * t, 126 + (6 if s > 0 else -8) * t, 6 - 8 * t), grip=(-8 - s * 24 * t, 0, 0), left=(124 + (s * 12 - 8) * t, 176 - 14 * t, 46), turn=20 + 30 * t,
                 L=dict(dx=-6 - (8 * t if s < 0 else 0), z=20 - 6 * t, lift=(16 * t * (1 - t) if s < 0 else 0)), R=dict(dx=9 + (8 * t if s > 0 else 0), z=-16 - 6 * t, toes=6, lift=(16 * t * (1 - t) if s > 0 else 0)))


for name, s in (("hit_left", -1), ("hit_right", 1)):
    anim(name, 13, {0: struck(s, 0.35), 1.5: struck(s, 1), 4: struck(s, 0.95), 8: struck(s, 0.4), 12: r0}, loop=False)

# ---- stunned: on his knees, one hand on the floor, the bottle held low ----

def kneeling(**more):
    a = dict(hips=[0, -31, 0], kneel=True, torso=[17, 0, 3], head=["dark", 12, 0, 6], hat=[2, 2], hand=(212, 226, 40), grip=(-14, 0, 0), left=(112, 252, 46), turn=0, elbow=(10, 30, 0), elbow_s=(-20, 20, 0), L=dict(), R=dict())
    return pose(**(a | more))


k0 = kneeling()
anim("stunned", 46, {0: ready(head=["dark", 6, 4, -6]),
    4: ready(hips=[-3, -20, -6], hr=2, torso=[18, -4, 6], head=["dark", 16, 2, 10], hat=[6, 4], hand=(224, 160, 10), grip=(-24, 0, 0), left=(108, 186, 40)),
    7: ready(hips=[3, -27, 0], hr=-1, torso=[14, 0, -5], head=["dark", 8, 0, -6], hat=[8, 0], hand=(220, 190, 26), grip=(-10, 0, 0), left=(106, 214, 44)),
    9: kneeling(hips=[1, -32, 0], torso=[21, 0, 1], head=["dark", 14, 0, 2], hand=(213, 224, 40)), 11: kneeling(hips=[0, -33, 0], torso=[25, 0, 3], head=["dark", 18, 0, 8], hand=(212, 230, 40)),
    16: k0, 23: kneeling(hips=[2, -30, 0], torso=[12, 0, -4], head=["dark", 2, 0, -4], hand=(213, 222, 40), grip=(-6, 0, 0)),
    31: kneeling(hips=[-1, -31, 0], torso=[19, 0, 5], head=["dark", 14, 0, 12], hand=(211, 228, 40), grip=(-18, 0, 0)), 38: kneeling(hips=[-1, -30, 0], torso=[13, 0, 4], head=["dark", 5, 0, 10], hand=(212, 224, 40), grip=(-10, 0, 0)), 46: k0}, loop=False, repeat=[16, 5])

# ---- executed: the head comes off at frame 9 (0.3 s); the bottle rolls away ----

FLOOR = 254  # the middle of a bottle that lies on the floor


def dead(rot, lift, x=74, **more):
    a = dict(master=[x, lift, 0, rot], hips=[0, -30, 0], kneel=True, torso=[3, 0, 2], hand=(104, 246, 30), flask=None, grip=(80, 0, 0), left=(140, 252, 40), turn=70, elbow=(40, 60, -20), elbow_s=(60, 40, 30), strap=20, L=dict(), R=dict())
    return pose(**(a | more))


gone = ["gone", 0, 0, 0]
anim("executed", 28, {0: k0, 5: kneeling(torso=[14, 0, 0], head=["dark", 8, 0, 4]), 8: kneeling(head=["calm", 14, 0, 6]),
    9: kneeling(head=gone, torso=[6, 0, -8]), 11: kneeling(head=gone, hips=[2, -29, 0], torso=[-5, 0, -7], hand=(216, 214, 40), grip=(-30, 0, 0), left=(110, 238, 46)),
    14: kneeling(head=gone, hips=[2, -30, 0], torso=[2, 0, -3], hand=(214, 226, 38), flask=None, left=(112, 244, 46), toss=(222, 238, 44, -50)),
    17: dead(12, 6, 9, head=gone, torso=[6, 0, 4], hand=(196, 226, 36), left=(116, 246, 46), elbow=(10, 30, 0), elbow_s=(0, 20, 0), toss=(226, FLOOR, 44, -86)),
    20: dead(46, 29, 40, head=gone, torso=[8, 0, 8], hand=(150, 236, 34), left=(128, 250, 44), toss=(232, FLOOR, 44, -95)),
    23: dead(88, 46, head=gone, toss=(238, FLOOR, 44, -102)), 24.5: dead(84, 50, head=gone, toss=(241, FLOOR, 44, -98)), 26: dead(90, 45, head=gone, toss=(243, FLOOR, 44, -94)), 27: dead(90, 45, head=gone, toss=(243, FLOOR, 44, -93))}, loop=False)

# ---- death: he sways, sinks to his knees and falls on his side; the hat rolls away ----

anim("death", 28, {0: ready(hips=[9, -12, -12], torso=[2, -4, -11], head=["dark", 2, 6, -14], hat=[2, -8], hand=(236, 134, 0), grip=(-40, 0, 0), left=(120, 150, 46)),
    3: ready(hips=[3, -24, -6], torso=[17, 0, -2], head=["dark", 14, 0, 0], hat=[6, 0], hand=(224, 176, 20), grip=(-30, 0, 0), left=(130, 160, 60), turn=60),
    5.5: kneeling(hips=[0, -34, 0], torso=[21, 0, 2], head=["dark", 12, 0, 5], hand=(214, 214, 36), left=(140, 172, 62), turn=60, toss=(222, 226, 40, -30), flask=None),
    8: kneeling(hips=[0, -30, 0], torso=[8, 0, -4], head=["dark", -4, 0, -6], hand=(212, 206, 36), flask=None, left=(142, 166, 60), turn=60, toss=(226, FLOOR, 44, -84)),
    11.5: kneeling(hips=[1, -30, 0], torso=[-5, 0, -8], head=["dark", -14, 0, -12], hat=[-6, -5], hand=(212, 220, 32), flask=None, left=(128, 190, 56), turn=30, toss=(232, FLOOR, 44, -96)),
    15: dead(12, 6, 9, head=["dark", 8, 0, 6], hat=[4, 4], torso=[7, 0, 5], hand=(196, 226, 36), left=(116, 236, 46), elbow=(10, 30, 0), elbow_s=(0, 20, 0), toss=(237, FLOOR, 44, -102)),
    17.5: dead(44, 28, 38, head=["dark", 4, 0, 12], hat=[4, 8, [0, 4, 0]], torso=[8, 0, 8], hand=(152, 236, 34), left=(126, 250, 44), toss=(241, FLOOR, 44, -98)),
    20: dead(88, 46, head=["dark", 0, 0, 2], hat="off", toss=(243, FLOOR, 44, -94), loose=(46, 222, 30, 100)), 21.5: dead(84, 50, head=["dark", 0, 0, 0], hat="off", toss=(244, FLOOR, 44, -94), loose=(30, 206, 30, 150)),
    23.5: dead(90, 45, head=["dark", 0, 0, 0], hat="off", toss=(244, FLOOR, 44, -93), loose=(12, 230, 30, 196)), 25: dead(90, 45, head=["dark", 0, 0, 2], hat="off", toss=(244, FLOOR, 44, -93), loose=(2, 244, 30, 186)),
    27: dead(90, 45, head=["dark", 0, 0, 4], hat="off", toss=(244, FLOOR, 44, -93), loose=(0, 249, 30, 180))}, loop=False)

# ---- only his head, which flies off when he is executed ----

OUT["head"] = {"frames": 1, "fps": 30, "loop": False, "keys": {"0": {"master": {"move": [0, -1000, 0]}, "head": {"drawing": "calm", "move": [0, 1000, 0]}, "helmet": {"drawing": "on"},
               **{b: {"move": [0, -2000, 0]} for b in ("hand", "handS")}}}}


def tidy(v): return round(v, 2) if isinstance(v, float) else [tidy(x) for x in v] if isinstance(v, (list, tuple)) else {k: tidy(x) for k, x in v.items()} if isinstance(v, dict) else v


lines = []
for name, a in OUT.items():
    a = dict(a); keys = a.pop("keys")
    lines.append(f'  "{name}": ' + json.dumps(a)[:-1] + ', "keys": {\n' + ",\n".join(f'    "{k}": {json.dumps(tidy(v))}' for k, v in keys.items()) + "\n  }}")
Path(__file__).with_name("motions.json").write_text("{\n" + ",\n".join(lines) + "\n}\n", encoding="utf-8", newline="\n")
print(len(OUT), "animations,", sum(a["frames"] for a in OUT.values()), "frames")
