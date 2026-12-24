"""Writes motions.json for the Brute. Run it with any Python 3, then build Brute.json (and Brute_33Blood.json, Brute_67Blood.json).

Lengths follow his original clips (Enemy_Brute/*.anim) and EnemyThief.cs + BruteGrab.cs:
idle 0.75 s, run 0.75 s (played at 1.8x), preattack 0.4375 s and attack 0.375 s (loops: the grab wind-up and the hug),
kicked 0.25 s then kicked_loop 0.4167 s (he stays down for kickRecoveryTime), hits 0.3 s (his "Damaged" length is read by the
script), block_kick 0.25 s (loop, blockKickDuration 0.7 s), block_left/right 1 s (blockDuration), stunned 0.333 s then
stunned_loop 0.333 s, executed 0.5 s (the head prefab flies off at executeDuration 0.333 s), death 0.8 s (the approved length).
move = [right, up, towards the viewer] in pixels, rot = counter-clockwise degrees. Left and right are the viewer's.
"""
import json, math
from pathlib import Path

S, C, TAU = math.sin, math.cos, math.tau
BONES = ["master", "hips", "chest", "head", "handL", "handR", "footL", "footR", "elbowL", "elbowR", "kneeL", "kneeR"]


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


# ---------- a tiny pose algebra: a pose is {bone: {channel: value}}, missing channels are 0 (scale 1) ----------
ZERO = {"move": [0, 0, 0], "rot": 0, "pitch": 0, "yaw": 0, "scale": [1, 1, 1]}


def chan(p, b, c):
    v = p.get(b, {}).get(c, ZERO[c])
    return list(v) + [0] * (3 - len(v)) if c == "move" else v


def mix(a, b, t):
    out = {}
    for bone in set(a) | set(b):
        out[bone] = {c: lerp(chan(a, bone, c), chan(b, bone, c), t) for c in ZERO}
        d = (b if t >= 0.5 else a).get(bone, {}).get("drawing") or a.get(bone, {}).get("drawing") or b.get(bone, {}).get("drawing")
        if d:
            out[bone]["drawing"] = d
    return out


def add(p, **extra):
    """adds offsets: add(pose, hips=dict(move=[...], rot=...)); a drawing replaces"""
    out = {b: dict(v) for b, v in p.items()}
    for bone, v in extra.items():
        cur = out.setdefault(bone, {})
        for c, x in v.items():
            if c == "drawing":
                cur[c] = x
            elif c == "scale":
                cur[c] = [s * y for s, y in zip(chan(out, bone, "scale"), x)]
            elif c == "move":
                cur[c] = [s + y for s, y in zip(chan(out, bone, "move"), list(x) + [0] * (3 - len(x)))]
            else:
                cur[c] = chan(out, bone, c) + x
    return out


def key(p):
    """a full key: every control bone, defaults left out, numbers rounded"""
    out = {}
    for bone in BONES:
        v = p.get(bone, {})
        k = {}
        for c, x in v.items():
            if c == "drawing":
                k[c] = x
            elif c == "scale":
                if any(abs(s - 1) > 1e-4 for s in x):
                    k[c] = [round(s, 4) for s in x]
            elif c == "move":
                if any(abs(s) > 1e-3 for s in x):
                    k[c] = [round(s, 2) for s in x]
            elif abs(x) > 1e-3:
                k[c] = round(x, 2)
        out[bone] = k
    return out


def every(n, f):
    return {str(i): key(f(i)) for i in range(n)}


def P(**bones):
    return bones


# ---------- poses ----------
STAND = P(hips=dict(drawing="stand"), head=dict(drawing="calm"))
SQUAT = P(hips=dict(drawing="stand", move=[0, -18, 0]), footL=dict(move=[-22, 0, 0]), footR=dict(move=[22, 0, 0]), head=dict(drawing="calm"))
DOWN = P(hips=dict(drawing="stand", move=[0, -28, -6]), footL=dict(move=[-26, 0, 0]), footR=dict(move=[26, 0, 0]),
         chest=dict(pitch=9), head=dict(drawing="shock", pitch=4))           # knocked down after a kick: deep squat, folded over
KNEEL = P(hips=dict(drawing="kneel", move=[0, -49, 0]), chest=dict(pitch=4), head=dict(drawing="dazed"))
WIDE = P(handL=dict(move=[-40, 59, 0], rot=-90), handR=dict(move=[40, 59, 0], rot=90))   # arms spread for the grab
BELLY = P(handL=dict(move=[55, -17, 14], rot=75), handR=dict(move=[-55, -17, 14], rot=-75))  # clutching his belly
HANG = P(handL=dict(move=[-3, -6, 0], rot=-4), handR=dict(move=[3, -6, 0], rot=4))       # arms hanging loose
HUG = P(handL=dict(move=[-22, 48, 40], rot=-60), handR=dict(move=[22, 48, 40], rot=60))   # arms reaching round the player

M = {}


# ---------- idle: heavy breathing, weight drifting from foot to foot ----------
def idle(i):
    p = i / 24 * TAU
    b, w = S(p), S(p + 1.2)
    return add(STAND, hips=dict(move=[1.0 * w, 0.4 * C(2 * p)], rot=-0.8 * w),
               chest=dict(move=[0, 1.1 * b], rot=0.6 * w, scale=[1 + 0.012 * b, 1 + 0.008 * b, 1]),
               head=dict(move=[0, 0.8 * S(p - 0.7)], rot=0.8 * S(p + 0.3)),
               handL=dict(move=[-0.8 * b, 1.0 * b - 0.5], rot=-2 * S(p + 0.5)), handR=dict(move=[0.8 * b, 1.0 * b - 0.5], rot=2 * S(p + 0.5)))
M["idle"] = {"frames": 24, "fps": 32, "loop": True, "keys": every(24, idle)}


# ---------- run: a heavy jog seen from the front, two steps per cycle ----------
def foot(ph, lift=9, reach=4, duty=0.5):
    """ph in [0, 1): 0 = the foot lands in front"""
    if ph < duty:
        return [0, 0, reach * (1 - 2 * ph / duty)]
    t = (ph - duty) / (1 - duty)
    return [0, lift * S(math.pi * t) ** 0.8, -reach * C(math.pi * t)]


def run(i):
    ph = i / 24
    side = S(ph * TAU)                    # weight over the left foot in the first half
    bob = -2.5 - 2.5 * C((ph - 0.04) * 2 * TAU)   # lowest just after each landing
    armL, armR = -14 * C(ph * TAU), 14 * C(ph * TAU)  # arms swing against the legs
    return add(STAND, hips=dict(move=[-2 * side, bob], rot=-2.5 * side),
               chest=dict(rot=1.5 * side, yaw=4 * side, move=[0, 0.6 * C((ph - 0.1) * 2 * TAU)]),
               head=dict(move=[-0.8 * side, 0.5 * C((ph - 0.12) * 2 * TAU)], rot=1.2 * side),
               footL=dict(move=foot(ph)), footR=dict(move=foot((ph + 0.5) % 1)),
               handL=dict(move=[3 * max(armL, 0) / 14, 4 * max(armL, 0) / 14, armL], rot=8 * armL / 14),
               handR=dict(move=[-3 * max(armR, 0) / 14, 4 * max(armR, 0) / 14, armR], rot=-8 * armR / 14))
M["run"] = {"frames": 24, "fps": 32, "loop": True, "keys": every(24, run)}


# ---------- preattack: the grab wind-up, arms spread, swaying and flexing his fingers ----------
WINDUP = mix(SQUAT, WIDE, 1)
WINDUP = add(WINDUP, head=dict(drawing="shout"))


def preattack(i):
    p = i / 14 * TAU
    return add(WINDUP, hips=dict(move=[2.5 * S(p), 1.0 * C(2 * p)], rot=-1.5 * S(p)),
               chest=dict(rot=1.0 * S(p), scale=[1 + 0.01 * S(2 * p), 1 + 0.01 * S(2 * p), 1]),
               head=dict(move=[1.5 * S(p - 0.5), 0.6 * C(2 * p)], rot=-2 * S(p - 0.5)),
               handL=dict(move=[0, 2 * S(p)], rot=10 * S(2 * p)), handR=dict(move=[0, -2 * S(p)], rot=-10 * S(2 * p + 0.8)))
M["preattack"] = {"frames": 14, "fps": 32, "loop": True, "keys": every(14, preattack)}


# ---------- attack: the hug, squeezing in time with the damage ticks ----------
def attack(i):
    p = i / 12 * TAU
    s = (1 - C(p)) / 2
    base = add(mix(P(hips=dict(drawing="stand", move=[0, -10, 0]), footL=dict(move=[-14, 0, 0]), footR=dict(move=[14, 0, 0])), HUG, 1),
               head=dict(drawing="shout"))
    return add(base, hips=dict(move=[0, -2 * s]), chest=dict(scale=[1 + 0.03 * s, 1 + 0.02 * s, 1], move=[0, 1 * s]),
               head=dict(move=[0, -1.5 * s], rot=2 * S(2 * p)),
               handL=dict(move=[14 * s, -3 * s, 4 * s], rot=12 * s), handR=dict(move=[-14 * s, -3 * s, 4 * s], rot=-12 * s))
M["attack"] = {"frames": 12, "fps": 32, "loop": True, "keys": every(12, attack)}


# ---------- kicked: the kick in the gut folds him over and drops him into a deep squat ----------
def kicked(i):
    t = i / 32
    k = track([(0, 0), (0.07, 1)], t)
    fold = track([(0, 0), (0.05, 1.6), (0.13, 0.9), (0.25, 1)], t)
    sink = track([(0, 0), (0.12, 1.15), (0.19, 0.95), (0.25, 1)], t)
    legs = mix(SQUAT, DOWN, sink)
    arms = mix(WIDE, BELLY, k)
    p = {**legs, "handL": arms["handL"], "handR": arms["handR"]}
    return add(p, hips=dict(move=[0, 0, -6 * fold]), chest=dict(pitch=9 * (fold - sink)),
               head=dict(drawing="shout" if t < 0.03 else "shock", pitch=6 * (fold - sink), move=[0, -2 * (fold - sink), 4 * fold]))
M["kicked"] = {"frames": 8, "fps": 32, "loop": False, "keys": every(8, kicked)}


# ---------- kicked_loop: down on his haunches, clutching his belly and panting ----------
DOWNED = {**DOWN, "handL": BELLY["handL"], "handR": BELLY["handR"]}
DOWNED = add(DOWNED, hips=dict(move=[0, 0, -6]), head=dict(move=[0, 0, 4]))


def kicked_loop(i):
    p = i / 10 * TAU
    return add(DOWNED, chest=dict(move=[0, 1.2 * S(p)], scale=[1 + 0.015 * S(p), 1 + 0.01 * S(p), 1]),
               head=dict(move=[0, 0.8 * S(p - 0.8)], rot=1.5 * S(p)),
               handL=dict(move=[0, 1.0 * S(p)]), handR=dict(move=[0, 1.0 * S(p)]))
M["kicked_loop"] = {"frames": 10, "fps": 24, "loop": True, "keys": every(10, kicked_loop)}


# ---------- hits: 0.3 s, struck while he is down, the head snaps away and the body twists after it ----------
def hit(sign):
    def f(i):
        t = i / 30
        k = track([(0, 0), (0.04, 1), (0.12, 0.8), (0.3, 0)], t)
        wob = track([(0.1, 0), (0.17, -0.3), (0.24, 0.1), (0.3, 0)], t)
        face = ("hurt_r" if sign > 0 else "hurt_l") if t < 0.22 else "shock"
        return add(DOWNED, hips=dict(move=[sign * (5 * k + 2 * wob), -2 * k], rot=-sign * 4 * k),
                   chest=dict(rot=-sign * (8 * k + 3 * wob), yaw=sign * 10 * k),
                   head=dict(drawing=face, move=[sign * 5 * k, -2 * k], rot=-sign * (14 * k + 4 * wob)),
                   handL=dict(move=[sign * 4 * k, -2 * k]), handR=dict(move=[sign * 4 * k, -2 * k]))
    return f
M["hit_left"] = {"frames": 9, "fps": 30, "loop": False, "keys": every(9, hit(-1))}
M["hit_right"] = {"frames": 9, "fps": 30, "loop": False, "keys": every(9, hit(1))}


# ---------- block_kick: the kick bounces off his belly and he chuckles (loops for 0.7 s) ----------
BELLYSQUAT = add({**SQUAT, "handL": BELLY["handL"], "handR": BELLY["handR"]}, head=dict(drawing="grin"))


def block_kick(i):
    p = i / 8 * TAU
    return add(BELLYSQUAT, hips=dict(move=[0, -1.0 * (1 - C(p))]),
               chest=dict(move=[0, 1.5 * S(p)], scale=[1 + 0.02 * S(p), 1 + 0.01 * S(p), 1]),
               head=dict(move=[0, 1.2 * S(p - 0.6)], rot=2 * S(p)),
               handL=dict(move=[0, 1.2 * S(p)]), handR=dict(move=[0, 1.2 * S(p)]))
M["block_kick"] = {"frames": 8, "fps": 32, "loop": True, "keys": every(8, block_kick)}


# ---------- blocks: 1 s, a forearm across his face takes the blade, he is shoved a step and holds ----------
def block(sign):  # sign -1: the blade comes from the left (BlockSwordLeft, his right forearm up), +1 from the right
    guard, rest = ("handR", "handL") if sign < 0 else ("handL", "handR")
    def f(i):
        t = i / 30
        k = track([(0, 0.6), (0.04, 1), (0.2, 0.25), (0.4, 0)], t)
        g = sign  # the guard arm reaches across to the side the blade comes from
        p = add(STAND, **{guard: dict(move=[g * 73, 77, 22], rot=g * 95), rest: dict(move=[-g * 44, -8, 12], rot=-g * 70),
                          ("elbowR" if sign < 0 else "elbowL"): dict(move=[0, 70, 10])})
        return add(p, hips=dict(move=[-sign * 3 * k, -2 * k], rot=sign * 2 * k), chest=dict(rot=sign * 4 * k, move=[-sign * 2 * k, 0]),
                   head=dict(rot=sign * 6 * k, move=[-sign * 2 * k, -1 * k]), **{guard: dict(move=[-sign * 3 * k, -2 * k])})
    return f
M["block_left"] = {"frames": 30, "fps": 30, "loop": False, "keys": every(30, block(-1))}
M["block_right"] = {"frames": 30, "fps": 30, "loop": False, "keys": every(30, block(1))}


# ---------- stunned: from his haunches his legs give and he drops onto his knees, dazed ----------
KNELT = {**KNEEL, "handL": HANG["handL"], "handR": HANG["handR"]}


def stunned(i):
    t = i / 30
    wob = S(t * 40) * track([(0, 0.5), (0.1, 1), (0.22, 0)], t)
    arms = mix(BELLY, HANG, track([(0.05, 0), (0.22, 1)], t))
    if i < 4:
        sink = track([(0, 0), (0.12, 1)], t)
        p = add({**DOWNED, "handL": arms["handL"], "handR": arms["handR"]}, hips=dict(move=[2 * wob, -12 * sink]),
                footL=dict(move=[-4 * sink, 0]), footR=dict(move=[4 * sink, 0]), head=dict(drawing="shock"))
    else:
        bump = track([(0.13, 1), (0.19, -0.3), (0.26, 0)], t)
        p = add({**KNELT, "handL": arms["handL"], "handR": arms["handR"]}, hips=dict(move=[2 * wob, -4 * bump]))
    return add(p, chest=dict(rot=3 * wob), head=dict(rot=6 * wob, move=[2 * wob, 0]))
M["stunned"] = {"frames": 10, "fps": 30, "loop": False, "keys": every(10, stunned)}


# ---------- stunned_loop: on his knees, swaying, the head lolling ----------
def stunned_loop(i):
    p = i / 10 * TAU
    return add(KNELT, hips=dict(move=[0.6 * S(p), 0]), chest=dict(rot=1.2 * S(p + 0.3), move=[0, 0.8 * C(2 * p)]),
               head=dict(move=[2 * S(p), 1.2 * C(p)], rot=4 * S(p + 0.6)),
               handL=dict(move=[1 * S(p + 0.5), 0]), handR=dict(move=[1 * S(p + 0.5), 0]))
M["stunned_loop"] = {"frames": 10, "fps": 30, "loop": True, "keys": every(10, stunned_loop)}


# ---------- lying on his side, used by death and executed ----------
KNEELING = [(-37, 0), (38, 0), (-90, 90), (-85, 25), (-60, 140), (0, 153), (60, 140), (90, 90), (85, 25)]  # his outline on his knees


def topple(p, roll, sprawl, settle=0):
    """falls onto his left side: rocks over the knee until the shoulder lands, never through the floor"""
    a = math.radians(84 * roll)
    lift = max(0, -min(x * S(a) + y * C(a) for x, y in KNEELING))
    return add(p, master=dict(move=[72 * roll, lift + settle], rot=84 * roll),
               handL=dict(move=[5 * sprawl, 105 * sprawl, 6 * sprawl], rot=180 * sprawl), handR=dict(move=[-24 * sprawl, -4 * sprawl, 10 * sprawl], rot=-30 * sprawl),
               head=dict(rot=8 * roll))


# ---------- death: 0.8 s, the legs give, he drops onto his knees and topples onto his side ----------
def death(i):
    t = i / 30
    hit = track([(0, 1), (0.08, 0.3), (0.16, 0)], t)
    arms = mix(BELLY, HANG, track([(0.04, 0), (0.2, 1)], t))
    if i < 4:
        sink = track([(0, 0), (0.12, 1)], t)
        p = add({**DOWNED, "handL": arms["handL"], "handR": arms["handR"]}, hips=dict(move=[-3 * hit, -14 * sink]), head=dict(drawing="hurt_l"))
    else:
        bump = track([(0.13, 1), (0.18, -0.2), (0.22, 0)], t)
        p = add({**KNELT, "handL": arms["handL"], "handR": arms["handR"]}, hips=dict(move=[-3 * hit, -4 * bump]),
                head=dict(drawing="hurt_l" if t < 0.3 else "dazed"))
    roll = track([(0.2, 0), (0.5, 1), (0.55, 0.95), (0.6, 1)], t)
    sprawl = track([(0.3, 0), (0.55, 1)], t)
    twitch = S((t - 0.65) * 45) * track([(0.62, 0), (0.66, 1), (0.74, 0)], t)
    p = add(p, chest=dict(rot=-6 * hit + 6 * roll), head=dict(rot=-10 * hit), handR=dict(move=[0, 3 * twitch]))
    return topple(p, roll, sprawl, DEATH_SETTLE.get(i, 0))
DEATH_SETTLE = {8: -3, 9: 2, 10: 3, 11: -13, 12: -23, 13: -18, 14: -4, 15: 1, 16: -4, 17: -4}  # measured: the lowest pixel stays on the floor (268)
M["death"] = {"frames": 24, "fps": 30, "loop": False, "keys": every(24, death)}


# ---------- executed: 0.5 s from his knees; the blade lands at 0.333 s, the head goes (the game throws it) and he falls ----------
def executed(i):
    t = i / 30
    if i < 10:
        flinch = track([(0.22, 0), (0.3, 1)], t)
        return add(stunned_loop(i), chest=dict(rot=-4 * flinch), head=dict(rot=-8 * flinch, move=[-2 * flinch, -1 * flinch]))
    k = t - 1 / 3
    jolt = track([(0, 1), (0.06, 0.2), (0.12, 0)], k)
    roll = track([(0.02, 0), (0.13, 1), (0.16, 0.96)], k)
    p = add(KNELT, head=dict(drawing="gone"), chest=dict(rot=6 * roll, move=[0, 2 * jolt]),
            handL=dict(move=[-4 * jolt, 8 * jolt]), handR=dict(move=[4 * jolt, 8 * jolt]))
    return topple(p, roll, roll, {12: -8, 13: -23}.get(i, 0))
M["executed"] = {"frames": 15, "fps": 30, "loop": False, "keys": every(15, executed)}


Path(__file__).with_name("motions.json").write_text(
    "{\n" + ",\n".join(f'  "{n}": {{"frames": {a["frames"]}, "fps": {a["fps"]}, "loop": {str(a["loop"]).lower()}'
                        + (f', "repeat": {a["repeat"]}' if "repeat" in a else "") + ', "keys": {\n'
                        + ",\n".join(f'    "{k}": {json.dumps(v, separators=(", ", ": "))}' for k, v in a["keys"].items()) + "\n  }}"
                        for n, a in M.items()) + "\n}\n", "utf-8")
print("wrote", len(M), "animations")
