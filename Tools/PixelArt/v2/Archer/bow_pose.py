"""Pose maths of the rig: lets the bow and the hands be placed where they should be seen, whatever the body does."""
import json, math, numpy as np
from pathlib import Path
HERE = Path(__file__).resolve().parent
CFG = json.loads((HERE / "Archer.json").read_text(encoding="utf-8")); B = CFG["bones"]; FAR = CFG["camera"]; OX, OY = CFG["origin"]
def P(x, y, d=0): s = (FAR - d) / FAR; return np.array([(x + OX - 156) * s, (156 - y - OY) * s, d], float)  # screen pixel + depth -> right, up, towards the viewer
rest = {n: P(*b["at"]) for n, b in B.items()}
def R(pitch=0, yaw=0, rot=0):
    a, b, c = (math.radians(v) for v in (pitch, yaw, rot)); ca, sa, cb, sb, cc, sc = math.cos(a), math.sin(a), math.cos(b), math.sin(b), math.cos(c), math.sin(c)
    return np.array([[cc, -sc, 0], [sc, cc, 0], [0, 0, 1]]) @ np.array([[cb, 0, sb], [0, 1, 0], [-sb, 0, cb]]) @ np.array([[1, 0, 0], [0, ca, -sa], [0, sa, ca]])
def euler(m):
    b = math.asin(max(-1, min(1, -m[2, 0])))
    return [math.degrees(v) for v in ((math.atan2(m[2, 1], m[2, 2]), b, math.atan2(m[1, 0], m[0, 0])) if abs(m[2, 0]) < 0.9999 else (math.atan2(-m[1, 2], m[1, 1]), b, 0))]
def value(keys, bone, f):  # pose of a bone at a frame: between its keys, eased like the rig
    ks = sorted((float(k), v[bone]) for k, v in keys.items() if bone in v); get = lambda v: np.array((list(v.get("move", [0, 0])) + [0])[:3] + [v.get("pitch", 0), v.get("yaw", 0), v.get("rot", 0)], float)
    if not ks: return np.zeros(6)
    if f <= ks[0][0]: return get(ks[0][1])
    for (a, u), (b, v) in zip(ks, ks[1:]):
        if a <= f <= b: t = (f - a) / (b - a); t = t * t * (3 - 2 * t) * 0.5 + t * 0.5; return get(u) * (1 - t) + get(v) * t
    return get(ks[-1][1])
def frame(keys, bone, f):  # position and rotation of a bone in the world
    if bone is None: return np.zeros(3), np.eye(3)
    par = B[bone].get("parent"); p, m = frame(keys, par, f); v = value(keys, bone, f)
    return p + m @ (rest[bone] - (rest[par] if par else 0) + v[:3]), m @ R(*v[3:])
def solve(keys, bone, f, at, rot):
    par = B[bone]["parent"]; p, m = frame(keys, par, f); mv = m.T @ (np.asarray(at, float) - p) - (rest[bone] - rest[par]); e = euler(m.T @ rot)
    return {"move": [round(float(v), 1) + 0.0 for v in mv], **{k: round(float(v), 1) + 0.0 for k, v in zip(("pitch", "yaw", "rot"), e) if abs(v) > 0.05}}
def near(e, old):  # the same rotation written so that it turns the short way from the last key
    for k in ("pitch", "yaw", "rot"):
        while e.get(k, 0) - old.get(k, 0) > 180: e[k] = e.get(k, 0) - 360
        while e.get(k, 0) - old.get(k, 0) < -180: e[k] = e.get(k, 0) + 360
    return e
STRING = rest["string"] - rest["bow"]; CARRY = rest["fist"] - rest["bow"]
def seen(keys, bake):
    out = {}
    for b in ("bow", "fist", "hand") if bake else ():
        ks = sorted((float(k), p[b]) for k, p in keys.items() if b in p and "at" in p[b]); out[b] = {}
        for f in range(bake[0], bake[1] + 1):
            got = [(k, v) for k, v in ks if k == f]; lo = [x for x in ks if x[0] <= f]; hi = [x for x in ks if x[0] > f]
            if not lo: continue
            if got or not hi: v = lo[-1][1]; out[b][str(f)] = dict(v); continue
            (a, u), (c, v) = lo[-1], hi[0]; t = (f - a) / (c - a); mix = lambda x, y: [round(p * (1 - t) + q * t, 2) for p, q in zip(x, y)]
            out[b][str(f)] = {"at": mix(u["at"], v["at"]), "turn": mix(u.get("turn", [0, 0, 0]), v.get("turn", [0, 0, 0])), **({"drawing": u["drawing"]} if "drawing" in u else {})}
    for b in ("master", "hips", "torso") if bake else ():  # the body too, or the rig's own curves between two keys would carry them along
        out[b] = {}
        for f in range(bake[0], bake[1] + 1):
            v = [round(float(x), 2) + 0.0 for x in value(keys, b, f)]; old = [p[b] for k, p in sorted(keys.items(), key=lambda x: float(x[0])) if b in p and float(k) <= f]
            out[b][str(f)] = {"move": v[:3], **{k: x for k, x in zip(("pitch", "yaw", "rot"), v[3:]) if x}, **({"drawing": old[-1]["drawing"]} if old and "drawing" in old[-1] else {})}
    return out
def finish(keys, bake=None):
    """keys with  bow: {at: [x, y, depth] as seen, turn: [pitch, yaw, rot], drawing}   fist: {grip: 1 carry .. 0 middle}  or {at, turn}
       hand: {string: [right, up, near]} on the bowstring  or {at, turn}   arrow: {to: [x, y, depth]} points there, {back: n} held n px from its end"""
    keys = {k: {b: dict(v) for b, v in p.items()} for k, p in keys.items()}; last = {}
    for b, v in seen(keys, bake).items():  # every frame of its own, so that things stay where they are seen while the body falls over
        for k, w in v.items(): keys.setdefault(k, {})[b] = w
    for k in sorted(keys, key=float):
        f, p = float(k), keys[k]
        for b in ("bow", "fist", "hand", "arrow"):
            if b not in p: continue
            v = p[b]; keep = {x: v[x] for x in ("drawing", "scale") if x in v}
            if b == "bow": new = solve(keys, b, f, P(*v.get("at", B["bow"]["at"])), R(*v.get("turn", [0, 0, 0])))
            elif b == "arrow":
                if "to" not in v: new = {}
                else:
                    hp, hm = frame(keys, "hand", f); d = P(*v["to"]) - hp; d /= np.linalg.norm(d); new = solve(keys, b, f, hp - d * v.get("back", 0), R(0, -math.degrees(math.asin(d[2])), math.degrees(math.atan2(d[1], d[0]))))
            elif "at" in v: new = solve(keys, b, f, P(*v["at"]), R(*v.get("turn", [0, 0, 0])))
            else:
                bp, bm = frame(keys, "bow", f); t = [0, 0, math.degrees(math.atan2(bm[1, 0], bm[0, 0]))]
                if b == "fist": new = solve(keys, b, f, bp + bm @ (CARRY * np.array([v.get("grip", 1), v.get("grip", 1), 1]) if "aim" not in v.get("drawing", "") else np.array([0, 0, 0])) + (np.array([0, 0, 5]) if "aim" in v.get("drawing", "") else 0), R(0, 0, t[2] - (90 if "aim" in v.get("drawing", "") else 0)) @ R(*v.get("turn", [0, 0, 0])))
                else: new = solve(keys, b, f, bp + bm @ (STRING + np.array([-4, 0, 4]) + np.array(v.get("string", [0, 0, 0]), float)), R(0, 0, t[2]) @ R(*v.get("turn", [0, 0, 0])))
            new = near(new, last.get(b, {})); last[b] = new; p[b] = new | keep
    return keys
def dump(anims, path):
    def line(v): return json.dumps(v, ensure_ascii=False)
    out = []
    for n, a in anims.items():
        head = ", ".join(f'"{k}": {line(v)}' for k, v in a.items() if k != "keys"); ks = ",\n".join(f'    "{k}": {line({b: {x: y for x, y in v.items() if y not in ([0, 0, 0], 0)} for b, v in a["keys"][k].items()})}' for k in sorted(a["keys"], key=float)); out.append(f'  "{n}": {{{head}, "keys": {{\n{ks}\n  }}}}')
    open(path, "w", encoding="utf-8", newline="\n").write("{\n" + ",\n".join(out) + "\n}\n"); json.load(open(path, encoding="utf-8"))
