# fast.py -- <look A>.json <look B>.json [anim ...] [view=N] : same pictures as "animate.py render", for looks that only differ in colour
import sys, json, math
from pathlib import Path
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import numpy as np, bpy, animate as A
from animate import SS, PX, CROSS, RING, shift, blocks, grow, flood
from mathutils import Vector
args = sys.argv[sys.argv.index("--") + 1:]
view = next((int(a[5:]) for a in args if a.startswith("view=")), 0)
looks = [A.Character(a) for a in args if a.endswith(".json")]
only = [a for a in args if not a.endswith(".json") and not a.startswith("view=")]
if view:
    for c in looks: c.w += 160
A.VIEW = view

def face_colors(ch):
    """palette number of every face of every drawing, and what is needed to prove that the shapes are the same"""
    out = {}
    for ob in bpy.data.objects:
        if "group" not in ob: continue
        me = ob.data
        c = np.empty(len(me.loops) * 4, np.float32); me.color_attributes["Pixels"].data.foreach_get("color_srgb", c)
        c = np.round(c.reshape(-1, 4)[::4, :3] * 255).astype(int)
        u, inv = np.unique(c, axis=0, return_inverse=True)
        near = ((u[:, None] - ch.palette[None].astype(int)) ** 2).sum(2).argmin(1)
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co)
        vi = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", vi)
        out[ob.name] = near[inv.ravel()], co, vi
    return out
tables = []
for ch in reversed(looks):
    bpy.ops.wm.open_mainfile(filepath=str(ch.blend))
    tables.insert(0, face_colors(ch))
for t in tables[1:]:
    assert t.keys() == tables[0].keys()
    for k in t: assert all(np.array_equal(p, q) for p, q in zip(t[k][1:], tables[0][k][1:])), k
COL = {k: np.stack([t[k][0] for t in tables]) for k in tables[0]}
LOOPS = {k: tables[0][k][2] for k in tables[0]}

def splat(ch, obs, deps):
    W, H = ch.w * SS, ch.h * SS
    cells, zs, ids, faces, base = [], [], [], [], 0
    for ob in obs:
        ev = ob.evaluated_get(deps); me = ev.to_mesh()
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co)
        mw = np.array(ev.matrix_world); ev.to_mesh_clear()
        co = co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
        if "squash" in ch.cfg and ob.get("rubber", True): co = A.rubber(ch, co)
        idx = LOOPS[ob.name]
        near = -co[:, 1] / PX
        k = ch.far / np.maximum(ch.far - near, 1)
        if A.VIEW:
            k = None
            if ob.get("stiff"): k = ch.far / (ch.far + bpy.data.objects["Rig"].pose.bones[json.loads(ob["stiff"])].head.y / PX)
            p = A.limb(ch, ob) if ob.get("limb") else A.leg(ch, ob) if ob.get("leg") else A.flat(ch, ob) if ob.get("flat") else A.turned(ch, co, k)
            co, near, k = np.stack([p[:, 0] * PX, co[:, 1], p[:, 1] * PX], 1), p[:, 2], 1
            if ob.get("cloth"):
                low = (ch.h / 2 - ch.oy - ch.cfg["bones"]["master"]["at"][1] + 10) * PX
                co[:, 2] = np.where(co[:, 2] < low, low - 14 * PX * np.tanh((low - co[:, 2]) / (14 * PX)), co[:, 2])
        scr = np.stack([(co[:, 0] / PX * k + ch.w / 2) * SS, (ch.h / 2 - co[:, 2] / PX * k) * SS, near], 1)
        q = scr[idx].reshape(-1, 4, 3)
        low, high = q[..., :2].min(1), q[..., :2].max(1)
        seen = np.flatnonzero((high >= 0).all(1) & (low[:, 0] < W) & (low[:, 1] < H))
        q, low, high = q[seen], low[seen], high[seen]
        faces.append(COL[ob.name][:, seen])
        size = np.ceil((high - low).max(1)).astype(int) + 1
        big = np.flatnonzero(size > 40)
        across, along = size, size
        if len(big):
            g = q[big]; across, along = size.copy(), size.copy()
            for t, pairs in ((across, ((0, 3), (1, 2))), (along, ((0, 1), (3, 2)))):
                t[big] = np.ceil(np.maximum(*(np.abs(g[:, i, :2] - g[:, j, :2]).max(1) for i, j in pairs))).astype(int) + 1
        key = across.astype(np.int64) * 100000 + along
        order = np.argsort(key, kind="stable"); key = key[order]
        cuts = np.flatnonzero(np.diff(key, prepend=-1, append=-1)) if len(key) else []
        for s, e in zip(cuts[:-1], cuts[1:]):
            na, nb = divmod(int(key[s]), 100000); f = order[s:e]
            a, b = (g.ravel()[None, :, None] for g in np.meshgrid((np.arange(na) + 0.5) / na, (np.arange(nb) + 0.5) / nb))
            p = q[f][:, None]
            pts = (p[:, :, 0] * (1 - a) + p[:, :, 3] * a) * (1 - b) + (p[:, :, 1] * (1 - a) + p[:, :, 2] * a) * b
            x, y = np.floor(pts[..., 0]).astype(np.int32).ravel(), np.floor(pts[..., 1]).astype(np.int32).ravel()
            z, i = pts[..., 2].ravel(), np.repeat(f + base, na * nb)
            ok = (x >= 0) & (x < W) & (y >= 0) & (y < H)
            if not ok.all(): x, y, z, i = x[ok], y[ok], z[ok], i[ok]
            cells.append((x, y)); zs.append(z); ids.append(i)
        base += len(seen)
    if not sum(len(z) for z in zs): return None
    x, y = (np.concatenate(c) for c in zip(*cells)); zs, ids = np.concatenate(zs).astype(np.float64), np.concatenate(ids)
    x0, y0 = int(x.min()) // SS, int(y.min()) // SS
    W, H = (int(x.max()) // SS + 1 - x0) * SS, (int(y.max()) // SS + 1 - y0) * SS
    at = (y - y0 * SS).astype(np.int64) * W + x - x0 * SS
    z = np.full(W * H, -np.inf); np.maximum.at(z, at, zs)
    win = np.flatnonzero(zs == z[at])  # the nearest; of equals the last one, as a stable sort gives
    face = np.full(W * H, -1); face[at[win]] = ids[win]
    table = np.concatenate(faces, 1)
    cols = [np.where(face >= 0, t[face], -1).reshape(H, W) for t in table]
    return cols, z.reshape(H, W), (y0, x0)

def layer(ch, cols, z, start, width):
    box, pad = [], []
    for s, n, size in zip(start, z.shape, (ch.h, ch.w)):
        a, b = max(s - 6, 0), min(s + n // SS + 6, size)
        box.append(slice(a, b)); pad.append(((s - a + 2) * SS, (b - s + 2) * SS - n))
    cols = [np.pad(c, pad, constant_values=-1) for c in cols]; z = np.pad(z, pad, constant_values=-np.inf)
    h, w = (s // SS for s in z.shape)
    cov = (cols[0] >= 0).astype(np.float32)
    kern = np.exp(-0.5 * (np.arange(-5, 6) / 1.9) ** 2); kern /= kern.sum()
    for ax in (0, 1): cov = sum(k * np.roll(cov, i - 5, ax) for i, k in enumerate(kern))
    solid = blocks(cov, h, w).mean(1).reshape(h, w) > 0.5
    weight = np.ones(SS * SS); weight[SS // 2 * SS + SS // 2] = SS * SS; weight = np.tile(weight, h * w)
    zmax = blocks(z, h, w).max(1).reshape(h, w)
    best = []
    for l, col in enumerate(cols):
        n = len(looks[l].palette); b = blocks(col, h, w).ravel(); hit = b >= 0
        rows = np.repeat(np.arange(h * w), SS * SS)[hit]
        votes = np.bincount(rows * n + b[hit], weight[hit], minlength=h * w * n).reshape(h, w, n)
        for _ in range(2):
            empty = votes.sum(2) == 0
            if not (empty & solid).any(): break
            votes = np.where(empty[..., None], sum(np.roll(votes, d, (0, 1)) for d in RING), votes)
            if l == 0: zmax = np.where(np.isinf(zmax), np.maximum.reduce([shift(zmax, *d, -np.inf) for d in RING]), zmax)
        best.append(votes.argmax(2)[2:-2, 2:-2])
    zi = np.where(solid, zmax, -np.inf); zo = zi
    for i in range(width): zo = np.maximum.reduce([zo] + [shift(zo, *d, -np.inf) for d in (CROSS if i % 2 == 0 else RING)])
    return tuple(box), best, zi[2:-2, 2:-2], np.where(solid, -np.inf, zo)[2:-2, 2:-2]

def drawn(ch, deps, side):
    rig, groups = bpy.data.objects["Rig"], {}
    for ob in bpy.data.objects:
        if "group" in ob and (not len(ob.get("views", [])) or side in list(ob["views"])) and ("drawing" not in ob or ob["drawing"] == rig.pose.bones[ob["switch"]]["drawing"]):
            groups.setdefault(ob["group"], []).append(ob)
    near = np.full((ch.h, ch.w), -np.inf)
    outs = [np.zeros((ch.h, ch.w, 4), np.uint8) for _ in looks]
    done = {}
    for name, obs in groups.items():
        got = splat(ch, obs, deps)
        if got: done[name] = layer(ch, *got, obs[0].get("outline", ch.cfg.get("outline", 2)))
    for name, (box, best, zi, zo) in done.items():
        for cloth in A.covers(ch, name):
            if cloth in done:
                b2, _, i2, o2 = done[cloth]; full = np.zeros((ch.h, ch.w), bool); full[b2] = np.maximum(i2, o2) > -np.inf
                zi, zo = (np.where(full[box], -np.inf, z) for z in (zi, zo))
        n = near[box]
        ink = zo > n; np.maximum(n, zo, out=n)
        fill = zi > n; np.maximum(n, zi, out=n)
        for out, c, look in zip(outs, best, looks):
            o = out[box]; o[ink] = (0, 0, 0, 255); o[fill, :3] = look.palette[c[fill]]; o[fill, 3] = 255
    gaps = outs[0][..., 3] == 0
    outside = np.zeros_like(gaps)
    outside[0], outside[-1], outside[:, 0], outside[:, -1] = True, True, True, True
    outside = flood(outside & gaps, gaps)
    holes = gaps & ~outside & ~grow(grow(gaps & ~outside & ~grow(~(gaps & ~outside)), 1))
    for out in outs: out[holes] = [0, 0, 0, 255]
    return np.concatenate(outs, 2)  # both looks travel through sprite() and mirror together
A.drawn = drawn

ch = looks[0]
write = A.write_png
def write_all(out, sheet): pass
# --- same order of work as animate.render
sc, rig = bpy.context.scene, bpy.data.objects["Rig"]
for ob in bpy.data.objects:
    if "drawing" in ob:
        ob.driver_remove("hide_viewport"); ob.hide_viewport = False
acts = [bpy.data.actions[n] for n in ch.anims if n in bpy.data.actions]
acts += [a for a in bpy.data.actions if a.name not in ch.anims and "frames" in a]
at = f"@{view}" if view else ""
for act in acts:
    if only and act.name not in only: continue
    A.VIEW = -view if act.get("mirror") else view
    for name, share in ch.cfg.get("view_yaw", {}).get(f"{act.name}@{view}", {}).items():
        for fc in act.layers[0].strips[0].channelbags[0].fcurves:
            if fc.data_path == f'pose.bones["{name}"].rotation_euler' and fc.array_index == 1:
                for kp in fc.keyframe_points: kp.co.y *= share
                fc.update()
    A.view_pose(ch, rig, act, view); A.momentum(rig, act); A.use_action(rig, act)
    most, more = int(act["frames"]) - (0 if act["loop"] else 1), A.pictures(ch)
    shown = [min(i / more, most) for i in range(int(act["frames"]) * more)]
    n = len(shown); cols = A.columns(n, ch.w)
    sheet = np.zeros((ch.h * -(-n // cols), ch.w * cols, 4 * len(looks)), np.uint8)
    for f, moment in enumerate(shown):
        sc.frame_set(int(moment), subframe=moment % 1)
        sp = A.sprite(ch, bpy.context.evaluated_depsgraph_get())
        if act.get("mirror"): sp = sp[:, ::-1]
        y, x = f // cols * ch.h, f % cols * ch.w
        sheet[y:y + ch.h, x:x + ch.w] = sp
        m = sp[..., 3] > 0
        if m[0].any() or m[-1].any() or m[:, 0].any() or m[:, -1].any(): print(f"{act.name} {f}  touches the cell edge")
    for i, look in enumerate(looks):
        s = sheet[..., i * 4:i * 4 + 4].copy()
        if look.cfg.get("overlay"):
            clean = np.round(A.read_image(look.path.with_name(f"{Path(look.cfg['base']).stem}_{act.name}{at}.png")) * 255).astype(np.uint8)
            s[(s == clean).all(2)] = 0
        A.write_png(look.path.with_name(f"{look.path.stem}_{act.name}{at}.png"), s)
    print(f"saved {act.name}{at}: {n} frames", flush=True)
if not view:
    for look in looks: A.preview(look, acts)
