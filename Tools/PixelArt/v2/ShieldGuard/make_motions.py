"""Writes motions.json for the Shield Guard. Run it with any Python, then build (see ../../README.md).

Hand, spear and shield do not hang on the body: they are placed where they should be *seen*, as (x, y, depth) in the pixels of a
312x312 cell like the Soldier's (middle 156, floor 267), and the arms reach for them.
"""
import json, math
from pathlib import Path

FAR = 450
BUTT = 114.8                 # from the fist to the lower end
REACH = 103.6                # from the fist to the middle of the spearhead
OUT = {}


def world(x, y, z): return ((x - 156) * (FAR - z) / FAR, (156 - y) * (FAR - z) / FAR, z)
def sub(a, b): return [round(i - j, 2) for i, j in zip(a, b)]


HAND, SPEAR, SHIELD, LOOSE = world(203, 141, 34), world(203, 141, 30), world(126, 186, 58), world(156, 80, 12)


def aim(hand, x, y, reach=REACH):
    """pitch and yaw that make the spear in this hand point at what is seen at x, y"""
    hx, hy, hz = world(*hand); z = hz + reach * 0.9
    for _ in range(60):
        tx, ty, _ = world(x, y, z); dx, dy = tx - hx, ty - hy
        z = hz + math.sqrt(max(reach**2 - dx * dx - dy * dy, 1))
    return {"pitch": math.degrees(math.acos(max(-1, min(1, dy / reach)))), "yaw": math.degrees(math.atan2(dx, z - hz))}


def planted(at, d):
    """how far down the shaft the fist must hold the spear so that its end stands on the floor"""
    s = 0
    for _ in range(40): s += (156 - (at[1] - (s + BUTT) * d[1]) * FAR / (FAR - at[2] + (s + BUTT) * d[2]) - 267) * -0.8
    return s


def lying(x, z, pitch, yaw=0, rot=0):
    """the shield with its lower edge on the floor"""
    a = math.radians(pitch); low = -53 * math.sin(a)
    y = -112 * (FAR - z - low) / FAR + 53 * math.cos(a)
    return [x, 156 - y * FAR / (FAR - z), z, pitch, yaw, rot]


def foot(dx=0, z=0, lift=0, toes=0, rot=0, left=True):
    """keeps the sole on the floor of the game: a foot towards the viewer would sink into it"""
    x = 134 if left else 178
    row = 268 + (z * 0.08 if z > 0 else z * 0.16) - lift
    y0, y1 = (156 - 268) * (FAR + 4) / FAR, (156 - row) * (FAR - (z - 4)) / FAR
    return {"move": [dx, round(y1 - y0, 2), z], "pitch": toes, "rot": rot}


def pose(hips=None, hy=0, hr=0, hp=0, kneel=False, torso=None, head=None, shield=None, hand=None, spear=None, slide=0, L=None, R=None, master=None,
         hat=None, elbow=None, grip_s=None, elbow_s=None, off=None):
    """hips, torso = [pitch, yaw, rot], head = [face, pitch, yaw, rot], shield = [x, y, z, pitch, yaw, rot], hand = (x, y, z),
    spear = {"pitch", "yaw", "rot"}, slide = how far the fist sits up the shaft, L / R = foot(...)"""
    p = {}
    if master is not None: p["master"] = {"move": list(master[:3]), "rot": master[3]}
    if hips is not None: p["hips"] = {"move": list(hips), "yaw": hy, "rot": hr, "pitch": hp} | ({"drawing": "kneel"} if kneel else {})
    if torso is not None: p["torso"] = dict(zip(("pitch", "yaw", "rot"), torso))
    if head is not None:
        p["head"] = {"drawing": head[0]} | dict(zip(("pitch", "yaw", "rot"), head[1:4]))
        if len(head) > 4: p["head"]["move"] = head[4]
        p["helmet"] = {"drawing": "none"} if hat == "off" or head[0] == "gone" else {"drawing": "on"} if hat is None else {"drawing": "on", "pitch": hat[0], "rot": hat[1], "move": hat[2] if len(hat) > 2 else [0, 0, 0]}
    if shield is not None: p["shield"] = {"move": sub(world(*shield[:3]), SHIELD)} | dict(zip(("pitch", "yaw", "rot"), shield[3:]))
    if hand is not None:
        p["hand"] = {"move": sub(world(*hand), HAND)}
    if spear is not None:
        at = world(*(off or hand)); a = [math.radians(spear.get(k, 0)) for k in ("pitch", "yaw", "rot")]
        d = [math.sin(a[1]) * math.sin(a[0]), math.cos(a[0]), math.cos(a[1]) * math.sin(a[0])]
        d = [d[0] * math.cos(a[2]) - d[1] * math.sin(a[2]), d[0] * math.sin(a[2]) + d[1] * math.cos(a[2]), d[2]]
        if slide == "planted": slide = planted(at, d)
        p["spear"] = {"move": [round(q - s - slide * e, 2) for q, s, e in zip(at, SPEAR, d)]} | {k: round(v, 2) for k, v in spear.items()}
        p["tip"] = {"drawing": "front" if abs(spear.get("pitch", 0)) > 66 else "side"}
    if L is not None: p["footL"] = foot(**L)
    if R is not None: p["footR"] = foot(**R, left=False)
    if grip_s is not None: p["gripS"] = {"move": [grip_s, 0, 0]}
    if elbow_s is not None: p["elbowS"] = {"move": list(elbow_s)}
    if elbow is not None: p["elbowH"] = {"move": list(elbow)}
    return p


def anim(name, frames, keys, fps=30, loop=True, repeat=None):
    OUT[name] = {"frames": frames, "fps": fps} | ({} if loop else {"loop": False}) | ({"repeat": repeat} if repeat else {}) | {"keys": {f"{k:g}": v for k, v in sorted(keys.items())}}


def mix(a, b, t): return a + (b - a) * t


# ---- the poses the animations share: each starts and ends on one of them ----

GUARD_FEET = dict(L=dict(dx=-5, z=22), R=dict(dx=8, z=-18, toes=6))


def guard(dy=0, sway=0, **more):
    a = dict(hips=[sway, -9 + dy, 2], hy=8, torso=[5, 8, 0], head=["alert", -1, -12, 0], shield=[140 + sway, 171 - dy, 62, 0, 6, -2], hand=(207 + sway, 133 - dy, 6),
             spear={"pitch": 60, "yaw": -14}, elbow=(0, 0, 0), **GUARD_FEET)
    return pose(**(a | more))


def opened(**more):  # off balance, the shield hangs far out to his side and the spear holds him up
    a = dict(hips=[7, -9, -8], hy=-12, hr=-2, torso=[4, -14, -6], head=["shout", 4, 8, 6], hat=[4, 5], shield=[82, 188, 6, 6, -118, 14], hand=(212, 158, 22),
             spear={"rot": -9, "pitch": 4}, slide="planted", elbow=(0, 0, 0), L=dict(dx=-12, z=14), R=dict(dx=13, z=-12, toes=3))
    return pose(**(a | more))


def kneeling(**more):  # on his knees, hanging on spear and shield
    a = dict(hips=[0, -31, 0], kneel=True, torso=[17, 0, 2], head=["shout", 6, 0, 8], hat=[3, 5, [0, -2, 2]], shield=[99, 208, 26, -10, -32, 9], hand=(204, 176, 22),
             spear={"rot": -3}, slide="planted", elbow=(0, -10, 0), L=dict(), R=dict())
    return pose(**(a | more))


# ---- idle: at ease, the spear on the floor ----

def rest(breath=0, look=0, sway=0, **more):
    a = dict(hips=[sway, -2 + breath, 0], torso=[3 - 2.5 * breath, 0, -sway * 0.6], head=["calm", -2 + breath, look, 0], shield=[126 + sway * 0.6, 187 - breath * 1.6, 58, 0, 0, 0],
             hand=(203, 142 - breath, 34), spear={"rot": -sway * 0.35}, slide=0, elbow=(0, 0, 0), L=dict(), R=dict())
    return pose(**(a | more))


anim("idle", 60, {0: rest(0), 9: rest(1, 0, 1), 14: rest(1, -3, 1.5), 19: rest(0.4, -16, 2), 29: rest(0, -17, 2), 34: rest(0.8, 6, 0.5), 39: rest(1, 15, -1), 48: rest(0.2, 15, -1.5), 54: rest(0, 1, -0.6)})


# ---- walk: behind the shield, long steps ----

def step(u):
    """one foot through a step: on the floor from far in front to far behind, then lifted forward"""
    u %= 1
    if u < 0.56:
        t = u / 0.56
        return dict(z=round(mix(40, -36, t), 1), lift=round(6 * max(0, (t - 0.8) / 0.2), 1), toes=round(-12 * max(0, 1 - t / 0.16) + 22 * max(0, (t - 0.72) / 0.28), 1))
    t = (u - 0.56) / 0.44; s = t * t * (3 - 2 * t)
    return dict(z=round(mix(-36, 40, s), 1), lift=round(6 * (1 - t) + 28 * math.sin(math.pi * t) ** 1.1, 1), toes=round(mix(22, -12, s), 1))


def walking(u):
    w, b = 2 * math.pi * u, math.cos(4 * math.pi * (u - 0.07))  # b: lowest just after each foot lands
    late = math.cos(4 * math.pi * (u - 0.14)); side = math.sin(w)
    return guard(hips=[-4.5 * side, -10 - 3.5 * b, 3], hy=8 + 9 * math.cos(w), hr=-3 * side, torso=[6 + 1.5 * b, 8 - 7 * math.cos(w), 2.5 * side], head=["alert", -2 - 2 * late, -14 + 3 * math.cos(w), 0],
                 shield=[140 - 3 * side, 171 + 3.5 * late, 62 + 3 * math.cos(w), 2 * late, 6 - 3 * math.cos(w), -2 - 2 * side], hand=(207 - 3 * side, 134 + 3 * late, 6 - 6 * math.cos(w)),
                 spear={"pitch": 60 + 3 * late, "yaw": -14 + 2 * side}, L=dict(dx=-4, **step(u)), R=dict(dx=5, **step(u + 0.5)))


anim("walk", 26, {f: walking(f / 26) for f in range(26)})

# ---- guard: waiting behind the shield ----

anim("guard", 36, {0: guard(), 8: guard(-1.5, 1.5, spear={"pitch": 58, "yaw": -13}), 13: guard(-1, 2.5), 20: guard(0.5, 0.5, spear={"pitch": 62, "yaw": -15}), 27: guard(-1.5, -2.5, spear={"pitch": 60, "yaw": -13}), 31: guard(-0.5, -2)})

# ---- attack: the thrust over the rim of the shield. It lands at frame 18 (0.6 s) ----

BACK, OUTH = (222, 122, -44), (190, 140, 104)


def coil(t, shake=0, **more):
    h = (222 + shake, 122 + shake, -44)
    a = dict(hips=[5, -13 - t, -14], hy=20, torso=[-3 - t, 24, -3], head=["alert", 4, -40, 0], shield=[141, 162, 60, 0, 10, -3], hand=h, spear=aim(h, 178, 138), elbow=(16, 46, -40),
             L=dict(dx=-5, z=22, lift=4, toes=-6), R=dict(dx=10, z=-26, toes=8))
    return pose(**(a | more))


def stab(reach, **more):
    h = (180, 146, 116 + reach)
    a = dict(hips=[-8, -20, 34], hy=-22, torso=[13, -32, 4], head=["shout", -5, 46, 0], shield=[104, 184, 36, 2, -46, 9], hand=h, spear=aim(h, 157, 154, REACH + 30), slide=-30, elbow=(14, 46, 60),
             L=dict(dx=-9, z=56), R=dict(dx=13, z=-40, lift=6, toes=28))
    return pose(**(a | more))


g0 = guard()
anim("attack", 36, {0: g0,
    4: guard(-3, 2, hips=[3, -14, -5], torso=[3, 16, -1], hand=(215, 126, -22), spear=aim((215, 126, -22), 188, 112), elbow=(10, 30, -20)),
    9: coil(0), 12: coil(1.5, 1), 15: coil(2),
    16.5: pose(hips=[-2, -13, 6], hy=0, torso=[4, 0, 1], head=["shout", 0, 0, 0], shield=[126, 172, 50, 0, -14, 2], hand=(208, 130, 26), spear=aim((208, 130, 26), 172, 144), elbow=(12, 40, 0), L=dict(dx=-8, z=38, lift=9, toes=-10), R=dict(dx=11, z=-32, lift=2, toes=14)),
    18: stab(0), 19.5: stab(7), 23: stab(2, torso=[12, -29, 4]),
    27: pose(hips=[-2, -13, 10], hy=-4, torso=[7, -6, 1], head=["alert", 2, 2, 0], shield=[122, 172, 50, 0, -16, 3], hand=(205, 136, 34), spear=aim((205, 136, 34), 186, 108), elbow=(8, 20, 0), L=dict(dx=-8, z=40), R=dict(dx=11, z=-28, lift=3, toes=12)),
    31: guard(-3, 0.5, spear={"pitch": 64, "yaw": -13}, L=dict(dx=-6, z=30, lift=6, toes=-5)), 35: g0}, loop=False)

# ---- block: the blow rings on the shield and he ducks behind it ----

anim("block", 14, {0: guard(-4, 0, shield=[146, 157, 52, 4, 2, 4], head=["alert", 8, -10, 0]),
    1.5: guard(0, 0, hips=[4, -19, -15], torso=[12, 12, -5], head=["shout", 14, -12, -4], shield=[150, 152, 34, 9, -8, 8], hand=(212, 142, -8), spear={"pitch": 50, "yaw": -8, "rot": -8}, R=dict(dx=10, z=-28, toes=12)),
    4: guard(0, 0, hips=[3, -21, -13], torso=[12, 10, -3], head=["shout", 15, -12, -3], shield=[147, 156, 46, 4, 8, 3], hand=(211, 143, -4), spear={"pitch": 64, "yaw": -14, "rot": -3}, R=dict(dx=10, z=-28, toes=12)),
    8: guard(0, 0, hips=[1, -13, -3], torso=[7, 8, -1], head=["alert", 5, -12, 0], shield=[143, 160, 63, -2, 5, -4], hand=(208, 134, 4), spear={"pitch": 58, "yaw": -14}, R=dict(dx=9, z=-22, lift=3, toes=8)),
    13: g0}, loop=False)

# ---- kicked: the shield flies open like a door ----

o0 = opened()
anim("kicked", 26, {0: guard(hips=[1, -9, -6], torso=[10, 6, 0], head=["shout", 8, -8, 0], shield=[140, 172, 34, 12, -16, 4]),
    2: guard(hips=[4, -11, -18], torso=[16, -6, -3], head=["shout", 12, 4, 0], shield=[112, 170, 26, 14, -62, 14], hand=(216, 128, 0), spear={"pitch": 30, "yaw": 0, "rot": -18}, R=dict(dx=9, z=-24, lift=4)),
    5: pose(hips=[8, -4, -24], hy=-16, hr=-3, torso=[-9, -20, -9], head=["shout", 6, 12, 6], hat=[-6, 8, [0, 3, 0]], shield=[67, 150, 6, 4, -106, 34], hand=(232, 116, -8), spear={"pitch": 4, "rot": -44}, elbow=(20, 70, -20), L=dict(dx=-4, z=24, lift=15, toes=-18), R=dict(dx=14, z=-32, toes=8)),
    9: pose(hips=[13, -4, -26], hy=-20, hr=-4, torso=[-12, -24, -13], head=["shout", 8, 16, 10], hat=[-4, 10, [0, 2, 0]], shield=[66, 149, -4, 4, -122, 38], hand=(236, 114, -14), spear={"pitch": -4, "rot": -54}, elbow=(24, 80, -20), L=dict(dx=0, z=20, lift=26, toes=-22), R=dict(dx=15, z=-32, toes=4)),
    14: pose(hips=[10, -13, -18], hy=-14, hr=-2, torso=[6, -16, -4], head=["shout", 10, 10, 4], hat=[8, 3], shield=[72, 178, 0, 8, -124, 24], hand=(224, 144, 8), spear={"pitch": 2, "rot": -30}, elbow=(8, 20, -10), L=dict(dx=-12, z=16, toes=0), R=dict(dx=14, z=-20, lift=6, toes=8)),
    18: opened(hips=[8, -16, -11], torso=[12, -14, -5], head=["shout", 12, 8, 4], shield=[80, 196, 4, 10, -118, 10], hand=(214, 164, 20), spear={"rot": -13, "pitch": 4}),
    25: o0}, loop=False)

# ---- opened: the moment to strike ----

anim("opened", 26, {0: o0, 7: opened(hips=[2, -13, -5], hr=1, torso=[12, -10, 1], head=["shout", 10, 6, 1], hat=[6, 2], shield=[84, 195, 8, 8, -112, 7], hand=(211, 163, 22), spear={"rot": -7, "pitch": 4}),
    13: opened(hips=[-4, -10, -5], hr=3, torso=[6, -8, 5], head=["shout", 5, 4, -3], hat=[3, -2], shield=[80, 191, 10, 4, -108, 4], hand=(210, 160, 22), spear={"rot": -5, "pitch": 3}),
    20: opened(hips=[3, -13, -8], hr=0, torso=[11, -12, -1], head=["shout", 10, 6, 2], hat=[6, 3], shield=[81, 195, 6, 8, -116, 12], hand=(212, 163, 22), spear={"rot": -8, "pitch": 4})})

anim("recover", 13, {0: o0, 2.5: opened(hips=[4, -15, -8], torso=[13, -20, -5], head=["alert", 8, 12, 2], hat=[4, 2], shield=[76, 196, -2, 8, -124, 12], hand=(214, 158, 18), spear={"rot": -10, "pitch": 10}),
    6: guard(0, 0, hips=[-2, -11, 2], hy=0, torso=[5, 2, 3], head=["alert", 4, -4, 0], shield=[112, 162, 58, -6, -44, -10], hand=(212, 142, 10), spear={"pitch": 40, "yaw": -8, "rot": -4}, L=dict(dx=-8, z=22, lift=7)),
    9: guard(2, 1, torso=[2, 12, -1], shield=[149, 155, 64, -4, 14, -5]), 12: g0}, loop=False)

# ---- parried: the spear is thrown up and turns him around ----

anim("parried", 26, {0: stab(-10, head=["alert", 0, 30, 0]),
    2: pose(hips=[0, -10, 8], hy=0, torso=[-2, 4, -2], head=["shout", -4, 4, 0], shield=[104, 168, 26, 0, -58, 14], hand=(218, 112, 30), spear={"pitch": 46, "yaw": 6, "rot": -28}, elbow=(20, 60, -10), L=dict(dx=-6, z=34, lift=6), R=dict(dx=12, z=-30, toes=12)),
    5: pose(hips=[9, -5, -14], hy=22, hr=-4, torso=[-10, 30, -11], head=["shout", 6, -24, 8], hat=[-6, 8, [0, 2, 0]], shield=[84, 160, 12, 2, -84, 30], hand=(238, 98, -22), spear={"pitch": 2, "rot": -62}, elbow=(26, 90, -30), L=dict(dx=-2, z=22, lift=16, toes=-12), R=dict(dx=16, z=-34, toes=6)),
    9: pose(hips=[14, -5, -20], hy=24, hr=-5, torso=[-11, 32, -15], head=["shout", 8, -20, 12], hat=[-4, 10, [0, 1, 0]], shield=[76, 156, 8, 4, -98, 38], hand=(240, 100, -28), spear={"pitch": -4, "rot": -76}, elbow=(28, 90, -30), L=dict(dx=2, z=14, lift=24, toes=-16), R=dict(dx=18, z=-34, toes=2)),
    14: pose(hips=[10, -14, -14], hy=0, hr=-2, torso=[8, 4, -5], head=["shout", 10, -2, 4], hat=[8, 2], shield=[78, 184, 4, 8, -114, 20], hand=(226, 140, 2), spear={"pitch": 2, "rot": -36}, elbow=(8, 30, -10), L=dict(dx=-12, z=14), R=dict(dx=15, z=-20, lift=5, toes=8)),
    19: opened(hips=[7, -16, -10], torso=[13, -12, -4], head=["shout", 12, 6, 3], shield=[81, 196, 4, 10, -118, 9], hand=(213, 164, 20), spear={"rot": -11, "pitch": 4}),
    25: o0}, loop=False)

# ---- hit: without the shield in front of him. Left = thrown to the left of the picture ----

def struck(s, t):
    face = "hurt" if s > 0 else "hurt_left"  # s: 1 = to the right
    return opened(hips=[7 + s * 12 * t, -10 - 7 * t, -8 - 9 * t], hy=-12 * (1 - t), hr=-2 - s * 3 * t, torso=[4 + 8 * t, -14 + s * 24 * t, -6 * (1 - t) - s * 9 * t], head=[face, 4 + 4 * t, 8 - 8 * t, -s * 11 * t, [s * 4 * t, -2 * t, 0]],
                  hat=[2, -s * 12 * t, [-s * 2 * t, 4 * t, 0]], shield=[82 + s * 9 * t, 188 + 5 * t, 6, 6, -118 + s * 12 * t, 14 - s * 10 * t], hand=(212 + s * 9 * t, 158 + 4 * t, 22 - 10 * t), spear={"rot": -9 - s * 9 * t, "pitch": 4},
                  **({"R": dict(dx=13 + 7 * t, z=-12 - 8 * t, lift=5 * t * (1 - t) * 4)} if s > 0 else {"L": dict(dx=-12 - 7 * t, z=14 - 8 * t, lift=5 * t * (1 - t) * 4)}))


for name, s in (("hit_left", -1), ("hit_right", 1)):
    anim(name, 13, {0: struck(s, 0.35), 1.5: struck(s, 1), 4: struck(s, 0.95), 8: struck(s, 0.4), 12: o0}, loop=False)

# ---- stunned: his legs give way; he hangs on spear and shield until he is finished off or gets up ----

k0 = kneeling()
anim("stunned", 46, {0: opened(head=["hurt", 6, 4, -4]),
    4: opened(hips=[-2, -18, -4], hr=2, torso=[16, -4, 5], head=["shout", 12, 2, 8], hat=[6, 4], shield=[92, 200, 14, 0, -70, 12], hand=(208, 164, 22), spear={"rot": -5}),
    7: opened(hips=[3, -25, 0], hr=-1, torso=[14, 0, -4], head=["shout", 10, 0, -4], hat=[8, 0], shield=[97, 206, 22, -6, -44, 10], hand=(205, 168, 22), spear={"rot": -3}),
    9: kneeling(hips=[1, -32, 0], torso=[20, 0, 1], head=["shout", 10, 0, 4], hand=(204, 178, 22)), 11: kneeling(hips=[0, -33, 0], torso=[24, 0, 2], head=["shout", 12, 0, 8], hand=(204, 181, 22)),
    16: k0, 23: kneeling(hips=[2, -30, 0], torso=[12, 0, -3], head=["shout", 0, 0, 2], hat=[2, 2, [0, -1, 2]], hand=(204, 173, 22), shield=[99, 207, 26, -10, -30, 8]),
    31: kneeling(hips=[-1, -31, 0], torso=[18, 0, 4], head=["shout", 8, 0, 11], hand=(204, 177, 22)), 38: kneeling(hips=[-1, -30, 0], torso=[13, 0, 4], head=["shout", 1, 0, 10], hat=[2, 6, [0, -1, 2]], hand=(204, 174, 22)), 46: k0}, loop=False, repeat=[16, 5])

# ---- executed: the head comes off at frame 9 (0.3 s) ----

def falling(t, rot, move, hand, shield, spear, off, **more):
    """the body tips over to the left; the spear is let go and falls to the right"""
    a = dict(master=[*move, rot], kneel=True, hand=hand, shield=shield, spear=spear, off=off, slide="planted" if spear["rot"] > -60 else 0, L=dict(), R=dict())
    return pose(**(a | more))


dead = dict(grip_s=92, elbow_s=(150, 0, -110), hips=[0, -30, 0], torso=[3, 0, 2])
anim("executed", 28, {0: k0, 5: kneeling(torso=[14, 0, 0], head=["shout", 4, 0, 4], hand=(204, 174, 22)), 8: kneeling(head=["calm", 12, 0, 6]),
    9: kneeling(head=["gone"], torso=[6, 0, -8]), 11: kneeling(head=["gone"], hips=[2, -29, 0], torso=[-4, 0, -6], hand=(206, 170, 22), spear={"rot": -8}, shield=[97, 206, 26, -14, -30, 14]),
    14: falling(0, -2, [0, 0, 0], (210, 172, 24), lying(94, 22, -26, -24, 18), {"rot": -22}, (211, 176, 28), hips=[2, -30, 0], torso=[2, 0, -3], head=["gone"]),
    17: falling(0, 10, [8, 2, 0], (204, 190, 28), lying(88, 16, -48, -16, 14), {"rot": -50}, (212, 208, 30), hips=[0, -31, 0], torso=[6, 0, 4], head=["gone"]),
    20: falling(0, 44, [38, 14, 0], (168, 226, 34), lying(82, 8, -70, -8, 10), {"rot": -84}, (198, 252, 34), grip_s=50, elbow_s=(75, 0, -60), hips=[0, -31, 0], torso=[8, 0, 8], head=["gone"]),
    23: falling(0, 88, [74, 34, 0], (120, 246, 30), lying(78, 0, -82, 0, 6), {"rot": -93}, (190, 262, 34), head=["gone"], **dead),
    24.5: falling(0, 85, [74, 37, 0], (120, 243, 30), lying(78, 0, -79, 0, 6), {"rot": -89}, (190, 259, 34), head=["gone"], **dead),
    26: falling(0, 90, [74, 32, 0], (120, 248, 30), lying(78, 0, -82, 0, 6), {"rot": -91}, (190, 261, 34), head=["gone"], **dead), 27: falling(0, 90, [74, 32, 0], (120, 248, 30), lying(78, 0, -82, 0, 6), {"rot": -91}, (190, 261, 34), head=["gone"], **dead)}, loop=False)

# ---- death: knees, sways, falls on his side; the helmet rolls away ----

def down(rot, **more): return falling(0, rot, [74, 32, 0], (120, 248, 30), lying(78, 0, -82, 0, 6), {"rot": -91}, (190, 261, 34), **(dead | dict(head=["calm", 2, 0, 0], hat="off") | more))


anim("death", 28, {0: opened(hips=[10, -12, -14], torso=[4, -6, -10], head=["hurt", 2, 4, -12], hat=[2, -8]),
    3: opened(hips=[4, -24, -6], torso=[16, 0, -2], head=["shout", 12, 0, 0], hat=[6, 0], shield=[92, 206, 16, -8, -70, 14], hand=(212, 170, 22), spear={"rot": -14}),
    5.5: kneeling(hips=[0, -34, 0], torso=[21, 0, 2], head=["shout", 8, 0, 4], hand=(210, 178, 24), spear={"rot": -20}, shield=lying(94, 22, -24, -36, 14)),
    8: kneeling(hips=[0, -30, 0], torso=[10, 0, -4], head=["calm", -2, 0, -4], hand=(208, 186, 26), spear={"rot": -42}, off=(216, 196, 30), shield=lying(88, 16, -50, -20, 12)),
    11.5: falling(0, -4, [0, 0, 0], (200, 200, 28), lying(82, 4, -76, -8, 8), {"rot": -86}, (196, 252, 34), hips=[1, -30, 0], torso=[-2, 0, -7], head=["calm", -10, 0, -12], hat=[-6, -5]),
    15: falling(0, 10, [8, 2, 0], (196, 206, 30), lying(78, 0, -82, 0, 6), {"rot": -91}, (190, 261, 34), hips=[0, -31, 0], torso=[8, 0, 5], head=["calm", 8, 0, 5], hat=[4, 4]),
    17.5: falling(0, 40, [34, 13, 0], (164, 224, 34), lying(78, 0, -82, 0, 6), {"rot": -91}, (190, 261, 34), grip_s=45, elbow_s=(75, 0, -60), hips=[0, -31, 0], torso=[8, 0, 8], head=["calm", 6, 0, 14], hat=[4, 8, [0, 3, 0]]),
    20: down(88), 21.5: down(84, master=[74, 36, 0, 84]), 23: down(90), 27: down(90, head=["calm", 2, 0, 4])}, loop=False)
for f, (x, y, r) in {20: (44, 222, 100), 21.5: (30, 206, 150), 23.5: (14, 226, 220), 25: (6, 237, 262), 26: (4, 233, 280), 27: (2, 238, 270)}.items():
    OUT["death"]["keys"].setdefault(f"{f:g}", {})["loose"] = {"drawing": "on", "move": sub(world(x, y, 30), LOOSE), "rot": r}
OUT["death"]["keys"]["0"]["loose"] = {"drawing": "none"}
OUT["death"]["keys"] = dict(sorted(OUT["death"]["keys"].items(), key=lambda k: float(k[0])))

# ---- only his head, which flies off when he is executed ----

OUT["head"] = {"frames": 1, "fps": 30, "loop": False, "keys": {"0": {"master": {"move": [0, -1000, 0]}, "head": {"drawing": "shout", "move": [0, 1000, 0]}, "helmet": {"drawing": "on"},
               **{b: {"move": [0, -1000, 0]} for b in ("shield", "hand", "spear")}}}}


def tidy(v): return round(v, 2) if isinstance(v, float) else [tidy(x) for x in v] if isinstance(v, (list, tuple)) else {k: tidy(x) for k, x in v.items()} if isinstance(v, dict) else v


lines = []
for name, a in OUT.items():
    a = dict(a); keys = a.pop("keys")
    lines.append(f'  "{name}": ' + json.dumps(a)[:-1] + ', "keys": {\n' + ",\n".join(f'    "{k}": {json.dumps(tidy(v))}' for k, v in keys.items()) + "\n  }}")
Path(__file__).with_name("motions.json").write_text("{\n" + ",\n".join(lines) + "\n}\n", encoding="utf-8")
print(len(OUT), "animations,", sum(a["frames"] for a in OUT.values()), "frames")
