"""Writes motions.json for the stray dog. Run it with any Python 3, then build StrayDog.json.

Lengths follow EnemyDog.cs and the original clips: idle 0.333 s, walk 0.667 s, run 0.2 s (all loops), attack 0.4375 s
(the leap starts at 0.3 s = preAttackDuration), hits 0.3 s, kicked 1 s (kickRecoveryTime), parried 1.5 s (parryRecoveryTime),
stunned: an intro, then a loop repeated for 2 minutes (his stun has no timer: it lasts until he is executed), executed 0.667 s (the blow lands at 0.147 s =
executeDuration; the dog has no loose-head prefab, so the head falls inside the picture), death 0.8 s.
move = [right, up, towards the viewer] in pixels, rot = counter-clockwise degrees.
"""
import json, math
from pathlib import Path

S, C = math.sin, math.cos
TAU = math.tau


def r(v, n=2):
    return [round(x, n) for x in v] if isinstance(v, (list, tuple)) else round(v, n)


def pose(**bones):
    """bone=dict(move=..., rot=..., ...) with the numbers rounded"""
    out = {}
    for b, v in bones.items():
        out[b] = {k: (r(x) if k != "drawing" else x) for k, x in v.items()}
    return out


STAND = dict(drawing="stand")
SIT = dict(drawing="sit")


def every(n, f):
    return {str(i): f(i) for i in range(n)}


def ease(t):
    t = min(max(t, 0), 1)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return [x + (y - x) * t for x, y in zip(a, b)] if isinstance(a, list) else a + (b - a) * t


def track(keys, t):
    """keys: [(time, value), ...] -> value at t, eased between keys"""
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, a), (t1, b) in zip(keys, keys[1:]):
        if t <= t1:
            return lerp(a, b, ease((t - t0) / (t1 - t0)))
    return keys[-1][1]


M = {}

# ---------- idle: sitting and panting (one pant per loop) with a wagging tail ----------
def idle(i):
    p = i / 10 * TAU
    return pose(master={}, hips=dict(SIT, move=[0, 0.8 * S(p)], scale=[1 + 0.012 * S(p), 1 + 0.008 * S(p), 1]),
                head=dict(drawing="side", move=[0, 0.9 * S(p - 0.9)], rot=0.8 * S(p - 0.5)),
                tail=dict(rot=11 * S(p + 0.6)), footL={}, footR={}, kneeL={}, kneeR={})
M["idle"] = {"frames": 10, "fps": 30, "loop": True, "keys": every(10, idle)}


# ---------- legs: stance from +z (reaching forward) to -z, then a swing that lifts the paw and folds the wrist ----------
def front_foot(ph, lift=10, reach=10, duty=0.55):
    """ph in [0, 1): 0 = paw lands"""
    if ph < duty:
        t = ph / duty
        return [0, 0, reach * (1 - 2 * t)]
    t = (ph - duty) / (1 - duty)
    return [0, lift * S(math.pi * t) ** 0.8, reach * -C(math.pi * t)]


# ---------- walk (flank): a trot seen from the front, 0.667 s ----------
def walk(i):
    ph = i / 20
    fl, fr = front_foot(ph % 1), front_foot((ph + 0.5) % 1)
    b = ph * 2 * TAU  # two steps per cycle
    side = S(ph * TAU)  # weight goes over the standing leg
    return pose(master={}, hips=dict(STAND, move=[1.4 * side, -1.6 + 1.6 * C(b), 0], rot=-1.8 * side),
                head=dict(drawing="calm", move=[0.6 * side, 1.2 * C(b - 0.8)], rot=1.2 * side, yaw=3 * S(ph * TAU + 0.4)),
                footL=dict(move=fl), footR=dict(move=fr), tail={}, kneeL={}, kneeR={})
M["walk"] = {"frames": 20, "fps": 30, "loop": True, "keys": every(20, walk)}


# ---------- run (chase): a gallop seen from the front, 0.2 s, played at 1.5x by the script ----------
RUN = [  # master up, hips up, hips rot, left paw, right paw, head up, head pitch
    (0, -1, 0, [0, 0, 8], [0, 2, 10], -2, 4),
    (0, -4, 2, [0, 0, 0], [0, 0, 6], -3, 6),
    (2, -1, 0, [0, 2, -8], [0, 0, -4], 0, 0),
    (5, 2, -2, [0, 9, -2], [0, 8, -6], 2, -6),
    (4, 3, 0, [0, 8, 9], [0, 9, 5], 1, -4),
    (1, 1, 1, [0, 3, 12], [0, 6, 12], -1, 2),
]
def run(i):
    m, h, rot, l, rr, hu, hp = RUN[i]
    return pose(master=dict(move=[0, m]), hips=dict(STAND, move=[0, h], rot=rot), head=dict(drawing="calm", move=[0, hu], pitch=hp),
                footL=dict(move=l), footR=dict(move=rr), tail={}, kneeL={}, kneeR={})
M["run"] = {"frames": 6, "fps": 30, "loop": True, "keys": every(6, run)}


# ---------- attack: snarl and crouch for 0.3 s, then the leap at the player (14 frames at 32 fps) ----------
def attack(i):
    t = i / 32
    crouch = track([(0, 0), (0.12, 1), (0.29, 1), (0.32, 0.3), (0.36, -0.4)], t)
    fly = track([(0.29, 0), (0.33, 0.25), (0.37, 0.65), (0.41, 1)], t)
    shake = 0.8 * S(i * 2.6) if 0.08 < t < 0.3 else 0
    return pose(master=dict(move=[0, 4 + 58 * fly if fly else 0, -5 * crouch * (1 - fly) + 235 * fly]),
                hips=dict(STAND, move=[shake, -9 * max(crouch, 0) + 3 * max(-crouch, 0), 0], pitch=-6 * max(crouch, 0) + 14 * fly),
                head=dict(drawing="calm" if t < 0.02 else ("snarl" if t < 0.3 else "bite"), move=[shake * 0.5, -4 * max(crouch, 0) + 4 * fly, 6 * max(crouch, 0)], pitch=-8 * max(crouch, 0) + 10 * fly),
                footL=dict(move=[-3 * fly, 30 * fly, 48 * fly]), footR=dict(move=[3 * fly, 28 * fly, 50 * fly]), tail={}, kneeL={}, kneeR={})
M["attack"] = {"frames": 14, "fps": 32, "loop": False, "keys": every(14, attack)}


# ---------- hits: 0.3 s, the head snaps away with a yelp, the body reels and catches itself ----------
def hit(sign):  # sign -1 = reels to the left (DamageLeft), +1 to the right
    def f(i):
        t = i / 30
        k = track([(0, 0), (0.05, 1), (0.13, 0.7), (0.3, 0)], t)
        wob = track([(0.1, 0), (0.17, -0.35), (0.25, 0.12), (0.3, 0)], t)
        return pose(master={}, hips=dict(STAND, move=[sign * (6 * k + 3 * wob), -3 * k, -4 * k], rot=-sign * (7 * k + 3 * wob)),
                    head=dict(drawing=("yelp_l" if sign < 0 else "yelp_r") if t < 0.22 else "calm", move=[sign * 4 * k, 2 * k - 1 * wob], rot=-sign * (12 * k + 4 * wob)),
                    footL=dict(move=[sign * 3 * k - 2 * k, 2 * k * (sign > 0)]), footR=dict(move=[sign * 3 * k + 2 * k, 2 * k * (sign < 0)]), tail={}, kneeL={}, kneeR={})
    return f
M["hit_left"] = {"frames": 9, "fps": 30, "loop": False, "keys": every(9, hit(-1))}
M["hit_right"] = {"frames": 9, "fps": 30, "loop": False, "keys": every(9, hit(1))}


# ---------- kicked: 1 s, flung back, lands hard, scrambles and shakes it off ----------
def kicked(i):
    t = i / 30
    air = track([(0, 0), (0.06, 0.5), (0.17, 1), (0.3, 0.15), (0.34, 0)], t)
    back = track([(0, 0), (0.33, 1), (0.6, 0.8), (1, 0)], t)
    land = track([(0.3, 0), (0.34, 1), (0.42, -0.3), (0.5, 0.2), (0.58, 0)], t)
    spin = track([(0, 0), (0.1, 1), (0.3, 0.4), (0.4, -0.2), (0.5, 0)], t)
    shake = S((t - 0.62) * 50) * track([(0.6, 0), (0.66, 1), (0.84, 1), (0.92, 0)], t)
    scr = track([(0.4, 0), (0.45, 1), (0.6, 1), (0.66, 0)], t)
    step = S(t * 60) * scr
    return pose(master=dict(move=[3 * spin, 20 * air, -38 * back], rot=12 * spin),
                hips=dict(STAND, move=[2 * shake, -9 * land - 2 * scr, 0], rot=-6 * shake + 4 * land),
                head=dict(drawing="yelp_r" if t < 0.32 else "calm", move=[3 * shake, 3 * air - 3 * land], rot=-16 * shake + 10 * air, pitch=-6 * air),
                footL=dict(move=[-4 * air - 3 * land, 6 * air + max(step, 0) * 6, 12 * air]), footR=dict(move=[4 * air + 3 * land, 4 * air + max(-step, 0) * 6, 10 * air]),
                tail={}, kneeL={}, kneeR={})
M["kicked"] = {"frames": 30, "fps": 30, "loop": False, "keys": every(30, kicked)}


# ---------- parried: 1.5 s, bounced off, stumbles sideways dazed, a big shake and back on guard ----------
def parried(i):
    t = i / 30
    air = track([(0, 0), (0.08, 1), (0.22, 0.2), (0.27, 0)], t)
    back = track([(0, 0), (0.25, 1), (0.9, 0.7), (1.5, 0)], t)
    land = track([(0.22, 0), (0.27, 1), (0.36, 0)], t)
    daze = track([(0.3, 0), (0.45, 1), (1.0, 1), (1.12, 0)], t)
    sway = S((t - 0.3) * 7.5) * daze
    shake = S((t - 1.08) * 55) * track([(1.05, 0), (1.1, 1), (1.3, 1), (1.38, 0)], t)
    stepL = max(S((t - 0.3) * 7.5 + 1.6), 0) * daze
    stepR = max(-S((t - 0.3) * 7.5 + 1.6), 0) * daze
    return pose(master=dict(move=[6 * sway, 16 * air, -30 * back], rot=8 * air),
                hips=dict(STAND, move=[3 * sway + 2 * shake, -8 * land - 2 * daze, 0], rot=-4 * sway - 5 * shake),
                head=dict(drawing="yelp_l" if t < 0.3 else ("dazed_front" if False else "calm"), move=[4 * sway + 3 * shake, -2 * daze + 2 * air], rot=10 * sway - 18 * shake + 8 * air, yaw=8 * sway),
                footL=dict(move=[-3 * air - 3 * daze, 6 * air + 5 * stepL, 10 * air]), footR=dict(move=[3 * air + 3 * daze, 5 * air + 5 * stepR, 10 * air]),
                tail={}, kneeL={}, kneeR={})
M["parried"] = {"frames": 45, "fps": 30, "loop": False, "keys": every(45, parried)}


# ---------- stunned: wobble and sit down (0.5 s), then a dazed loop of 0.833 s, repeated for about 2 minutes ----------
DAZE = 25
def dazed_sit(i, extra=0.0):
    p = i / DAZE * TAU
    return dict(hips=dict(SIT, move=[0.8 * S(p), -0.6 * abs(C(p))], rot=1.5 * S(p + 0.4)),
                head=dict(drawing="dazed", move=[3 * S(p), 2 * C(p) - 1], rot=7 * S(p + 0.7)),
                tail=dict(rot=-4 + 3 * S(p)))
def stunned(i):
    t = i / 30
    if i >= 15:
        d = dazed_sit(i - 15)
        return pose(master={}, footL={}, footR={}, kneeL={}, kneeR={}, **d)
    wob = S(t * 30) * track([(0, 0.4), (0.15, 1), (0.3, 0.6)], t)
    sink = track([(0.1, 0), (0.3, 1)], t)
    if i < 10:
        return pose(master={}, hips=dict(STAND, move=[3 * wob, -14 * sink], rot=-4 * wob),
                    head=dict(drawing="yelp_l" if i < 4 else "calm", move=[3 * wob, -3 * sink], rot=8 * wob), tail={},
                    footL=dict(move=[-3 * sink, 0]), footR=dict(move=[3 * sink, 0]), kneeL={}, kneeR={})
    pop = track([(0.33, 1), (0.4, -0.3), (0.47, 0)], t)  # sits down with a bump
    d = dazed_sit(0)
    d["hips"]["move"] = [0, -5 * pop]
    d["head"]["move"] = [0, -4 * pop - 1]
    return pose(master={}, footL={}, footR={}, kneeL={}, kneeR={}, **d)
M["stunned"] = {"frames": 15 + DAZE, "fps": 30, "loop": False, "repeat": [15, 144], "keys": every(15 + DAZE, stunned)}


# ---------- executed: 0.667 s from the dazed sit; the blow at 0.147 s knocks the head off and the body slumps over ----------
def executed(i):
    t = i / 30
    if t < 0.147:
        d = dazed_sit(i)
        return pose(master={}, footL={}, footR={}, kneeL={}, kneeR={}, **d)
    k = (t - 0.147)
    # the head: up and to the right, spinning, then down onto the floor beside him and a small bounce
    hx = track([(0, 0), (0.12, 26), (0.3, 50), (0.4, 56), (0.52, 58)], k)
    hy = track([(0, 0), (0.08, 20), (0.16, 16), (0.3, -15), (0.36, -9), (0.42, -15)], k)
    hr = track([(0, 0), (0.3, -250), (0.36, -265), (0.52, -270)], k)
    slump = track([(0.0, 0), (0.08, 1)], k)
    body = "headless" if k < 0.2 else "lying"
    squash = track([(0.16, 0), (0.2, 1), (0.28, -0.2), (0.34, 0)], k)
    return pose(master={}, hips=dict(drawing=body, move=[0, -3 * squash], scale=[1 + 0.05 * squash, 1 - 0.06 * squash, 1]),
                head=dict(drawing="dazed", move=[hx, hy, 6], rot=hr), tail={}, footL={}, footR={}, kneeL={}, kneeR={})
M["executed"] = {"frames": 20, "fps": 30, "loop": False, "keys": every(20, executed)}


# ---------- death: 0.8 s, the legs give way and he flops onto his side ----------
def death(i):
    t = i / 30
    hit = track([(0, 1), (0.1, 0.3), (0.2, 0)], t)
    buckle = track([(0.05, 0), (0.25, 1)], t)
    roll = track([(0.22, 0), (0.42, 1), (0.47, 0.94), (0.52, 1)], t)
    twitch = S((t - 0.6) * 40) * track([(0.55, 0), (0.6, 1), (0.7, 0)], t)
    return pose(master=dict(move=[-45 * roll, 37 * roll - 2 * buckle * (1 - roll)], rot=-84 * roll),
                hips=dict(STAND, move=[2 * hit, -12 * buckle * (1 - roll) - 4 * roll, -4 * hit], rot=-3 * hit),
                head=dict(drawing="yelp_r" if t < 0.2 else ("calm" if t < 0.44 else "dazed"), move=[2 * hit, -5 * buckle * (1 - roll), 0], rot=-8 * hit + 6 * roll, pitch=-8 * buckle * (1 - roll)),
                footL=dict(move=[-4 * buckle - 2 * twitch, 0 + 3 * twitch, 0]), footR=dict(move=[4 * buckle + 6 * roll, 4 * roll, 0]), tail={}, kneeL={}, kneeR={})
M["death"] = {"frames": 24, "fps": 30, "loop": False, "keys": every(24, death)}


Path(__file__).with_name("motions.json").write_text(
    "{\n" + ",\n".join(f'  "{n}": {{"frames": {a["frames"]}, "fps": {a["fps"]}, "loop": {str(a["loop"]).lower()}'
                        + (f', "repeat": {a["repeat"]}' if "repeat" in a else "") + ', "keys": {\n'
                        + ",\n".join(f'    "{k}": {json.dumps(v, separators=(", ", ": "))}' for k, v in a["keys"].items()) + "\n  }}"
                        for n, a in M.items()) + "\n}\n", "utf-8")
print("wrote", len(M), "animations")
