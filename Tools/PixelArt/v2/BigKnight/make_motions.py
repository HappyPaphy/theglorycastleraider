"""Writes motions.json for the BigKnight (armoured). Run it with any Python 3, then build BigKnight.json.

Lengths follow his original clips (Enemy_BigKnight_Front_Armor_100%/*.anim) and EnemyBigKnight.cs with the prefab's values:
idle 0.4 s, fall 0.4 s (he lands, then holds), flank 0.571 s and run 0.444 s (loops, run played at 1.2x), attack1 and attack2
0.417 s, attack3 0.3125 s (each swing lands at preAttackDuration 0.5 s, the clip holds its last pose until then),
block_left/right 1 s (blockDuration 0.5 s), hits 6.8125 s (the blow, then panting until the tired timer ends), tired 0.333 s
(loop), kick 0.75 s (the foot lands at 0.4 s), stunned (down on his knees in 0.4 s, then panting repeated
for 2 minutes: the stun has no timer, it lasts until he is executed),
executed 0.333 s, death 0.8 s (the approved length; his original is 0.333 s).
move = [right, up, towards the viewer] in pixels, rot = counter-clockwise degrees. F = his right arm (the viewer's left).
"""
import json, math
from pathlib import Path

S, C, TAU = math.sin, math.cos, math.tau
BONES = ["master", "hips", "chest", "head", "sword", "footL", "footR", "elbowF", "elbowB", "kneeL", "kneeR"]
EXTRA = ["hipL", "hipR", "gripF", "gripB"]  # only written by the animations that move them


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
    for bone in BONES + [b for b in EXTRA if b in p]:
        v = p.get(bone, {})
        k = {"drawing": "stand"} if bone in ("footL", "footR") else {}  # the feet always name their drawing (the kick swaps in the sole)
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
# The hands hold the sword, so the sword bone carries both arms. Its rest is upright at (224, 220), 34 px in front of the body.
# His bottom hand (B, the viewer's right) has a short reach, so one-sided moves are posed to his left side and the other side
# is the same animation rendered mirrored ("mirror": true), as in his drawings: attack row 3 is row 2 flipped, and so are the blocks.
REST = P(sword=dict(move=[3, -2, 0], rot=-14))                     # upright at his left side, as drawn
HIGH_R = P(sword=dict(move=[26, 80, -20], rot=78, pitch=-10))      # wound up: fists over his left shoulder, blade above the helmet pointing left
UPRIGHT = P(sword=dict(move=[-16, 30, 4], rot=0, pitch=-6))        # swinging through: straight up in front of the face
CHOP = P(sword=dict(move=[-18, -14, 30], rot=0, pitch=20))         # the blow: fists at the belly, the blade up in front of the face, thrust at the player
GUARD_R = P(sword=dict(move=[28, 66, 4], rot=119, pitch=12), gripF=dict(move=[0, 0, -14]), gripB=dict(move=[0, 0, -14]),
            elbowF=dict(move=[0, -50, -20]))                       # block: hilt beside the helmet, blade slanting down across him, in front of both arms
LOWERED = P(sword=dict(move=[-28, -37, 6], rot=-104))              # tired: tip on the floor to the viewer's right
LAP = P(sword=dict(move=[-13, -22, 14], rot=-58))                  # kneeling: across his lap, tip up to the right

SLUMP = P(hips=dict(move=[0, -6, 0]), chest=dict(pitch=12, move=[0, -2, 0]), head=dict(pitch=14, move=[0, -9, 2]))
KNEEL = P(hips=dict(move=[0, -38, 0]), footL=dict(move=[-1, 3, -20]), footR=dict(move=[1, 3, -20]),   # hips 38 px above the floor, toes behind
          chest=dict(pitch=10), head=dict(pitch=12, move=[0, -6, 2]))

M = {}


# ---------- idle (0.4 s loop): heavy breaths inside the armour, the sword shifting in his grip ----------
def idle(i):
    p = i / 12 * TAU
    b = S(p)
    return add(REST, hips=dict(move=[0, -0.4 - 0.4 * C(p)]), chest=dict(move=[0, 0.9 * b], scale=[1 + 0.01 * b, 1 + 0.006 * b, 1]),
               head=dict(move=[0, 0.7 * S(p - 0.7)], rot=0.6 * S(p - 1)), sword=dict(move=[0.3 * S(p - 0.5), 0.6 * b], rot=0.8 * S(p - 0.6)))
M["idle"] = {"frames": 12, "fps": 30, "loop": True, "keys": every(12, idle)}


# ---------- fall (0.4 s): drops in from above, lands at 0.13 s with a deep crouch, rises (then holds the pose) ----------
def fall(i):
    t = i / 30
    tuck = track([(0, 0.6), (0.11, 1), (0.133, 0)], t)                   # knees drawn up in the air
    land = track([(0.12, 0), (0.15, 1.15), (0.22, 1), (0.36, 0)], t)      # the crouch that soaks up the landing
    arms = track([(0, 1), (0.13, 1.2), (0.17, 0.4), (0.4, 0)], t)
    return add(REST, footL=dict(move=[-2 * tuck, 9 * tuck, 4 * tuck]), footR=dict(move=[2 * tuck, 9 * tuck, 4 * tuck]),
               hips=dict(move=[0, -22 * land + 4 * tuck, 4 * land]), chest=dict(pitch=11 * land, rot=-2 * land),
               head=dict(pitch=8 * land, move=[0, -3 * land]), sword=dict(move=[-4 * arms, 8 * arms - 6 * land, 6 * arms], rot=-6 * arms))
M["fall"] = {"frames": 12, "fps": 30, "loop": False, "keys": every(12, fall)}


# ---------- run (0.444 s, played at 1.2x) and flank, his walk (0.571 s): heavy armoured strides seen from the front ----------
def stride(n, stance, front, back, lift, bob, sway, lean, swing, grow):
    """one leg's step, seen from the front: it lands ahead, passes under him, pushes off behind with the heel up, then the knee drives
    through. front/back/lift = how far the foot goes in pixels, grow = how much bigger the near leg is drawn (and smaller the far one)"""
    pull = -0.35 * (front + back) / stance * (1 - stance)  # the foot leaves and lands still moving backwards

    def leg(ph, out):  # out = -1 for the viewer's left leg, 1 for the right
        if ph < stance:
            u, w = ph / stance, 0
            z, up, toe = front - (front + back) * u, 0, 22 * ease((u - 0.6) / 0.4) - 9 * ease(1 - u / 0.2)
        else:
            w = (ph - stance) / (1 - stance)
            z = (2 * w**3 - 3 * w**2 + 1) * -back + (w**3 - 2 * w**2 + w) * pull + (3 * w**2 - 2 * w**3) * front + (w**3 - w**2) * pull
            up, toe = lift * S(math.pi * w ** 0.85) ** 0.9, track([(0, 22), (0.25, 30), (0.7, -4), (1, -9)], w)
        knee = track([(0.35, 0), (0.7, 1), (1, 0)], w) * lift / 26         # a raised knee: the top of the thigh tucks up under the armour
        near = z / front if z > 0 else z / back
        size = 1 + grow * near
        floor = 317.5 + (4.5 if z > 0 else 9) * near                        # the row his sole stands on: 325 is where the game's floor hides it
        y = 119 + 17 * size - (floor - 181) * (450 - z) / 450               # undoes the camera's perspective, so the near foot does not sink
        return (dict(move=[out * (1.5 * max(near, 0) - 2 * S(math.pi * w)), y + up, z], rot=-out * toe, scale=[size] * 3),
                dict(move=[-out * 2 * knee, 7 * knee, -5 * knee], scale=[size] * 3), near)

    def f(i):
        ph = i / n
        side = S(ph * TAU)                                        # 1 = standing on the viewer's left leg
        down = -bob * (0.55 + 0.45 * C((ph - 0.07) * 2 * TAU))    # lowest just after each foot lands
        (fl, hl, nl), (fr, hr, nr) = leg(ph, -1), leg((ph + 0.5) % 1, 1)
        turn = 4.5 * (nl - nr)                                    # the hips turn with the leading leg, the shoulders against them
        return add(REST, hips=dict(move=[-sway * side, down], rot=-2 * side, yaw=turn),
                   chest=dict(rot=2.6 * side, yaw=-1.5 * turn, pitch=lean, move=[0, 0.6 * C((ph - 0.1) * 2 * TAU)]),
                   head=dict(rot=0.8 * side, yaw=0.5 * turn, move=[-0.5 * side, 0.8 * C((ph - 0.14) * 2 * TAU)]),
                   footL=fl, footR=fr, hipL=hl, hipR=hr,
                   sword=dict(move=[0.9 * side, swing * C((ph - 0.12) * 2 * TAU), 0], rot=2.2 * side))
    return f
M["run"] = {"frames": 12, "fps": 27, "loop": True, "keys": every(12, stride(12, 0.42, 36, 46, 26, 8, 4, 6, 3, 0.22))}
M["flank"] = {"frames": 16, "fps": 28, "loop": True, "keys": every(16, stride(16, 0.56, 28, 34, 20, 5.5, 3.2, 2, 1.8, 0.16))}


# ---------- the combo: three chops at the player, each landing at preAttackDuration (0.5 s), the clip holding its last pose ----------
# As drawn: wound up over the shoulder, the blade swings over to straight up in front of the face, then down at the player.
def chop(start, t, wind, hang, through, down):
    up = track([(0, 0), (wind, 1), (hang, 1.05)], t)                      # wind-up, with a little extra coil before the blow
    over = track([(hang, 0), (through, 1)], t)                            # the blade comes over the head to upright
    hit = track([(through, 0), (down, 1.07), (down + 0.03, 1)], t)       # and down at the player, a small rebound
    pose = mix(mix(mix(start, HIGH_R, up), UPRIGHT, over), CHOP, hit)
    coil = up * (1 - over)
    return add(pose, hips=dict(move=[3 * coil, -3 * coil - 7 * hit, 2 * hit], rot=-2 * coil),
               chest=dict(yaw=12 * coil - 4 * hit, rot=-5 * coil, pitch=-5 * coil - 3 * over + 12 * hit),
               head=dict(rot=-3 * coil, pitch=-4 * coil + 7 * hit, move=[0, -2 * hit]),
               footL=dict(move=[0, 5 * S(math.pi * min(max((t - hang) / (down - hang), 0), 1)), 12 * track([(hang, 0), (down, 1)], t)]),
               footR=dict(move=[0, 0, -3 * hit]))


M["attack1"] = {"frames": 15, "fps": 36, "loop": False, "keys": every(15, lambda i: chop(REST, i / 36, 0.19, 0.25, 0.32, 0.36))}
M["attack2"] = {"frames": 15, "fps": 36, "loop": False, "mirror": True,   # from the first blow, wound up over the other shoulder
                "keys": every(15, lambda i: chop(CHOP, i / 36, 0.19, 0.25, 0.32, 0.36))}
M["attack3"] = {"frames": 10, "fps": 32, "loop": False, "keys": every(10, lambda i: chop(CHOP, i / 32, 0.13, 0.16, 0.22, 0.26))}


# ---------- blocks (1 s; blockDuration 0.5 s): the blow is already landing, so the guard is up at once ----------
def block(i):
    t = i / 30
    jolt = track([(0, 1), (0.1, -0.25), (0.22, 0.08), (0.36, 0)], t)
    shake = 0.6 * S(t * 55) * max(0, 1 - t / 0.5)
    return add(GUARD_R, hips=dict(move=[-3 * jolt, -5 - 2 * jolt, -3 * jolt]), chest=dict(rot=5 * jolt, pitch=-3 * jolt, yaw=-5 * jolt),
               head=dict(rot=4 * jolt, pitch=2 * jolt), sword=dict(move=[-5 * jolt + shake, -6 * jolt, -4 * jolt], rot=6 * jolt),
               footL=dict(move=[-3, 0, 0]), footR=dict(move=[3, 0, 0]))
M["block_left"] = {"frames": 30, "fps": 30, "loop": False, "mirror": True, "keys": every(30, block)}
M["block_right"] = {"frames": 30, "fps": 30, "loop": False, "keys": every(30, block)}


# ---------- tired (0.333 s loop): hunched, the tip on the floor, panting ----------
TIRED = add(mix(REST, LOWERED, 1), **SLUMP)


def pant(p, deep):
    b = S(p)
    return add(TIRED, chest=dict(move=[0, 1.6 * deep * b], scale=[1 + 0.02 * deep * b, 1 + 0.012 * deep * b, 1], pitch=-1.5 * deep * b),
               head=dict(move=[0, 1.2 * deep * S(p - 0.5)], pitch=-1.5 * deep * S(p - 0.5)), sword=dict(move=[0, -1.2 * b], rot=1 * b))


M["tired"] = {"frames": 10, "fps": 30, "loop": True, "keys": every(10, lambda i: pant(i / 10 * TAU, 1))}


# ---------- hits (6.8125 s): the blow, then panting until the tired timer runs out (his clips go back to the tired loop too) ----------
def hit(g):
    """g = +1 hit_right: bent over to the viewer's left, as drawn; -1 hit_left: to the viewer's right"""
    def f(i):
        if i < 10:  # the blow: 10 frames
            t = i / 32
            k = track([(0, 0), (0.04, 1), (0.14, 0.6), (0.31, 0)], t)
            return add(TIRED, hips=dict(move=[5 * g * k, -6 * k, -4 * k], rot=-3 * g * k), chest=dict(rot=13 * g * k, pitch=7 * k, yaw=8 * g * k),
                       head=dict(rot=16 * g * k, pitch=8 * k, move=[-4 * g * k, -4 * k]),
                       sword=dict(move=[-4 * g * k, 7 * k], rot=(6 if g > 0 else 14) * k),
                       footL=dict(move=[-3 * k, 0, 0]), footR=dict(move=[3 * k, 0, 0]))
        return pant((i - 10) / 16 * TAU, 1.15)  # panting: 16 frames, repeated
    return f
M["hit_left"] = {"frames": 26, "fps": 32, "loop": False, "repeat": [10, 13], "keys": every(26, hit(-1))}
M["hit_right"] = {"frames": 26, "fps": 32, "loop": False, "repeat": [10, 13], "keys": every(26, hit(1))}


# ---------- kick (0.75 s): sword wound up, knee up, the boot sole thrust at the player at 0.4 s, back down ----------
def kick(i):
    t = i / 32
    raise_ = track([(0, 0), (0.22, 1), (0.5, 1), (0.72, 0)], t)
    knee = track([(0.05, 0), (0.26, 1), (0.5, 1), (0.66, 0)], t)
    out = track([(0.29, 0), (0.37, 1.04), (0.42, 1), (0.52, 0)], t)
    foot = [3 * knee - 4 * out, 34 * knee + 30 * out, 20 * knee + 70 * out]
    return add(mix(REST, HIGH_R, raise_), footR=dict(move=foot, drawing="sole" if out > 0.3 else "stand"),
               hips=dict(move=[-5 * knee, 3 * knee - 4 * out, -4 * out], rot=-2 * knee),
               chest=dict(pitch=-4 * knee - 6 * out, rot=-2 * knee, yaw=4 * raise_), head=dict(pitch=-3 * knee - 4 * out),
               footL=dict(move=[-2 * knee, 0, 0]))
M["kick"] = {"frames": 24, "fps": 32, "loop": False, "keys": every(24, kick)}


# ---------- stunned: drops to his knees, then pants there until he is executed (repeated for about 2 minutes) ----------
KNELT = add(mix(REST, LAP, 1), **KNEEL)


def stunned(i):
    if i < 12:
        t = i / 30
        k = track([(0, 0), (0.2, 1.08), (0.3, 0.97), (0.4, 1)], t)
        sag = track([(0, 0), (0.1, 1), (0.3, 0)], t)
        return add(mix(TIRED, KNELT, k), head=dict(pitch=6 * sag, move=[0, -2 * sag]))
    p = (i - 12) / 10 * TAU
    b = S(p)
    return add(KNELT, chest=dict(move=[0, 1.5 * b], scale=[1 + 0.018 * b, 1 + 0.012 * b, 1]), head=dict(move=[0, 1.0 * S(p - 0.6)], pitch=-1.5 * S(p - 0.6)),
               sword=dict(move=[0, 0.8 * b]))
M["stunned"] = {"frames": 22, "fps": 30, "loop": False, "repeat": [12, 360], "keys": every(22, stunned)}


# ---------- death (0.8 s) and executed (0.333 s): from his knees he collapses onto his side, as drawn: hips left, helmet right ----------
def topple(p, roll):
    """turns the whole body clockwise about his hips (38 px above the floor when kneeling), then slides it so it lies where he drew it"""
    a = math.radians(-88 * roll)
    dx, dy = 38 * S(a), 38 - 38 * C(a)   # keeps the hips in place while turning
    return add(p, master=dict(move=[dx - 40 * roll, dy + 30 * roll], rot=-88 * roll), head=dict(rot=-8 * roll),
               footL=dict(move=[0, 12 * roll, 16 * roll]), footR=dict(move=[0, 12 * roll, 16 * roll]),   # the legs fold up under him
               sword=dict(move=[28 * roll, 14 * roll, 10 * roll], rot=64 * roll))                         # the sword flat on the floor in front


def death(i):
    t = i / 30
    slump = track([(0, 0), (0.2, 1)], t)
    roll = track([(0.14, 0), (0.48, 1.03), (0.56, 0.985), (0.66, 1)], t)
    return topple(add(KNELT, chest=dict(pitch=6 * slump, rot=-4 * slump), head=dict(pitch=10 * slump, move=[0, -3 * slump])), roll)
M["death"] = {"frames": 24, "fps": 30, "loop": False, "keys": every(24, death)}


def executed(i):  # the sword goes in at 0.147 s (executeDuration): he jerks up, then falls
    t = i / 30
    stab = track([(0.1, 0), (0.15, 1), (0.24, 0.3)], t)
    roll = track([(0.15, 0), (0.29, 1.03), (0.33, 1)], t)
    return topple(add(KNELT, chest=dict(pitch=-9 * stab, move=[0, 3 * stab]), head=dict(pitch=-14 * stab, rot=5 * stab, move=[0, 3 * stab])), roll)
M["executed"] = {"frames": 10, "fps": 30, "loop": False, "keys": every(10, executed)}


Path(__file__).with_name("motions.json").write_text(
    "{\n" + ",\n".join(f'  "{n}": {{"frames": {a["frames"]}, "fps": {a["fps"]}, "loop": {str(a["loop"]).lower()}'
                        + (f', "repeat": {a["repeat"]}' if "repeat" in a else "") + (', "mirror": true' if a.get("mirror") else "") + ', "keys": {\n'
                        + ",\n".join(f'    "{k}": {json.dumps(v, separators=(", ", ": "))}' for k, v in a["keys"].items()) + "\n  }}"
                        for n, a in M.items()) + "\n}\n", "utf-8")
print("wrote", len(M), "animations")
