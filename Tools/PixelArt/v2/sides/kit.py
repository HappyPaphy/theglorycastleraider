"""Shared by the enemies' other sides (one file per enemy in this folder). An enemy keeps his rig and his motions; this adds
drawings for the sides 45, 90, 135 and 180 degrees (he turns to the right), as new cells below his own sheet, and writes the
rig, the motions and one sheet per health look to a work folder, where ../animate.py renders them with view=45 and so on.
The user's own files are only read. Numbers are pixels in the 312x312 drawing kit, the middle of the body at about x = 156."""
import copy, json, math, sys, zlib
from pathlib import Path
V = Path(__file__).resolve().parent.parent; PROJECT = V.parent.parent.parent
sys.path.insert(0, str(V)); sys.path.insert(0, str(V.parent / "Concepts/source")); sys.dont_write_bytecode = True
import draw as D
from draw import *
from people_draw import SOLDIER, SKIN, SKIN_D, BLOOD, FACES, box, P, neck
VIEWS = (45, 90, 135, 180)
KINDS = ("calm", "alert", "shout", "hurt")


def canvas(w, h):
    """a bigger drawing area than 312x312"""
    D.W, D.H = w, h; D.YY, D.XX = np.mgrid[0:h, 0:w]


def stains(px, level, name, size=1):
    """dried strokes of blood like the ones in the user's blood sheets; the same places every time; size < 1 for a small animal: shorter strokes, and fewer on its legs"""
    rng = np.random.default_rng(zlib.crc32(name.encode())); solid = px[..., 3] > 0; free = solid & (px[..., :3].max(2) >= 40); out = np.zeros_like(solid)
    n = solid.sum() / 1500 * size; ys, xs = np.where(free)
    for i in range(math.ceil(n) + math.ceil(n * 1.6 - (1 - size))):
        k = rng.integers(len(xs)); a = math.radians(rng.uniform(35, 75)) * (1 if rng.random() < .7 else -1); l, w = rng.uniform(6, 10) * size, rng.uniform(2.4, 4) * size
        f = lambda u, v: (xs[k] + u * math.cos(a) - v * math.sin(a), ys[k] + u * math.sin(a) + v * math.cos(a))
        if level > 1 or i < math.ceil(n): out |= poly([f(-l, -w * .4), f(-l * .3, -w), f(l * .8, -w * .8), f(l, w * .3), f(l * .2, w), f(-l * .8, w * .5)], False)
    return out & free


class Sides:
    def __init__(self, name, out, at=(0, 0), looks=("67HP", "34HP"), mirrored=False, blood=1):
        """at = where the 312x312 drawing lies in his cell; mirrored = some of his moves are rendered flipped; blood = the size of its strokes on the new drawings"""
        self.blood = blood
        self.name, self.out, self.at, self.mirrored = name, Path(out) / name, at, mirrored
        self.cfg = json.loads((V / name / f"{name}.json").read_text(encoding="utf-8")); self.parts = self.cfg["parts"]; self.old = copy.deepcopy(self.parts)
        self.motions = json.loads((V / name / "motions.json").read_text(encoding="utf-8"))
        self.w, self.h = self.cfg["cell"]; self.ox, self.oy = self.cfg.get("origin", [0, 0]); self.mid = self.cfg["bones"]["master"]["at"][0]
        self.looks = [(f"{name}_{l}", json.loads((V / name / f"{name}_{l}.json").read_text(encoding="utf-8"))) for l in looks]
        load = lambda p: np.round(read_image(PROJECT / p) * 255).astype(np.uint8)
        self.sheets = [load(self.cfg["image"])] + [load(c["paint"]) for _, c in self.looks]
        self.columns = self.sheets[0].shape[1] // self.w; self.rows = -(-self.sheets[0].shape[0] // self.h); self.cells, self.seen = [], {}

    def draw(self, f, *arg, clean=False):
        """a new cell with this drawing (once, however often it is asked for) -> [column, row]; clean = never any blood"""
        key = (f.__name__, *map(str, arg))
        if key not in self.seen:
            a = Art(); f(a, *arg); self.cells.append((a.px, "|".join(key), clean)); n = len(self.cells) - 1; self.seen[key] = [n % self.columns, self.rows + n // self.columns]
        return self.seen[key]

    def place(self, v, x, z):
        """a point x to the right of his middle and z towards the viewer -> the same from side v"""
        t = math.radians(v); return x * math.cos(t) + z * math.sin(t), z * math.cos(t) - x * math.sin(t)

    def add(self, name, v, frame, at=None, near=0, **s):
        """a drawing for side v. at = (x, z): where on the body it belongs (the drawing itself is centred), else it is drawn in place and has a depth"""
        for sign in ((1, -1) if self.mirrored else (1,)):
            p = {"frame": list(frame), "views": [sign * v], "face": sign * v, "group": name, "thickness": 8, **copy.deepcopy(s)}
            if at is not None:
                x, d = self.place(sign * v, *at); y = s.get("y", 0); p.pop("y", None)
                p |= {"depth": round(d + near, 1), "anchor": [self.mid, y, round(self.mid + x, 1), y]}
            if sign < 0: p["flip"] = True
            self.parts[f"{name}@{sign * v}" + (f"#{s['drawing']}" if "drawing" in s else "")] = p

    def only(self, views, *names):
        for n in names:
            self.parts[n]["views"] = sorted({s * v for v in views for s in ((1, -1) if self.mirrored else (1,))})

    def turn(self, *names, views=VIEWS, near=0, hide=(), pull=1, z=None, flat=None, dx={}, dy=0):
        """round things (a fist, a bottle, a bell): the same drawing, always facing the viewer, at the right place; pull < 1 = closer to the body; z = how far in front of his middle, if not its depth"""
        for n in names:
            p = self.old[n]; self.only((0,), n); sx, sy, px, py = p.get("anchor", [0, 0, 0, 0]); bx, by, *bz = self.cfg["bones"][p["bone"]]["at"]
            for v in views:
                if v in hide: continue
                for sign in ((1, -1) if self.mirrored else (1,)):
                    x, d = self.place(sign * v, bx - self.mid, p["depth"] if z is None else z)  # its joint moves around the body, the drawing keeps its place on the joint
                    self.parts[f"{n}@{sign * v}"] = {**copy.deepcopy(p), "views": [sign * v], "face": sign * v, "group": p.get("group", n), "depth": round(d + near, 1), "anchor": [sx, sy, round(px - bx + self.mid + x * pull + dx.get(v, 0) * sign, 2), py + dy]} | ({"flat": flat} if flat else {})

    def limb(self, name, a, b, end=False):
        """a drawn piece of an arm: laid between its two joints as they are seen; end = the hand, which goes on from the wrist (joint b)"""
        self.only((0,), name)
        for v in VIEWS: self.parts[f"{name}@{v}"] = {**copy.deepcopy(self.old[name]), "views": [v], "group": self.old[name].get("group", name), "limb": [a, b, 1 if end else 0]}

    def same(self, *names, views=VIEWS, dx=0, **s):
        """a drawing that looks the same from other sides, at the same place"""
        for n in names:
            p = self.old[n]; self.only((0,), n); sx, sy, x, y = p.get("anchor", [0, 0, 0, 0])
            for v in views: self.parts[f"{n}@{v}"] = {**copy.deepcopy(p), "views": [v], "face": v, "group": p.get("group", n), "anchor": [sx, sy, x + dx, y], **s}

    def real(self, name, frame=None, drawings=(None,), depth=None, turn=None, **s):
        """a flat thing that is seen as it stands in the room from every side, for example a bow; turn = [pitch, yaw, rot] of its drawing"""
        for q in drawings:
            p = {k: x for k, x in copy.deepcopy(self.old.get(name, {})).items() if k != "turn"} | s
            if frame: p = {k: x for k, x in p.items() if k not in ("area", "anchor", "scale", "patches", "hidden", "fill")} | {"frame": list(frame)} | s
            if q: p["drawing"] = q
            if depth is not None: p["depth"] = depth
            if turn: p["turn"] = turn
            p["views"] = [t * v for v in VIEWS for t in ((1, -1) if self.mirrored else (1,))]; p.setdefault("group", name); self.parts[f"{name}@{q or ''}{turn or ''}"] = p

    def pose(self, views, *bones, **rule):
        """a small change of the pose for some sides, see view_pose in ../animate.py"""
        for v in views if isinstance(views, tuple) else (views,): self.cfg.setdefault("view_pose", {}).setdefault(str(v), []).extend({"bone": b, **rule} for b in bones)

    def write(self):
        groups = {p.get("group", n) for n, p in self.parts.items()}; cloth = [g for g in ("skirt", "robe", "hips", "belt") if g in groups]  # a raised leg never shows in front of them
        for g in groups & {"legs", "legL", "legR", "footL", "footR"}: self.cfg.setdefault("over", {}).setdefault(g, cloth)
        self.out.mkdir(parents=True, exist_ok=True); rows = -(-len(self.cells) // self.columns)
        for level, sheet in enumerate(self.sheets):
            full = np.zeros(((self.rows + rows) * self.h, sheet.shape[1], 4), np.uint8); full[:sheet.shape[0]] = sheet
            for n, (px, key, clean) in enumerate(self.cells):
                q = px.copy()
                if level and not clean: q[stains(px, level, self.name + key, self.blood)] = (*hexa(BLOOD), 255)
                y, x = (self.rows + n // self.columns) * self.h + self.at[1], n % self.columns * self.w + self.at[0]; full[y:y + q.shape[0], x:x + q.shape[1]] = q
            write_png(self.out / ("drawings.png" if not level else f"drawings_{level}.png"), full)
        self.cfg["image"] = str(self.out / "drawings.png")
        (self.out / f"{self.name}.json").write_text(json.dumps(self.cfg)); (self.out / "motions.json").write_text(json.dumps(self.motions))
        for n, (name, c) in enumerate(self.looks): (self.out / f"{name}.json").write_text(json.dumps(c | {"paint": str(self.out / f"drawings_{n + 1}.png")}))

    # ---------- what the people have in common ----------

    def person(self, cloth, shade, shoe="47331e", shoe_d="3c2915", foot=(-22, 22), kneel=True, leg=20):
        """legs and shoes; cloth = the colour of his trousers"""
        B, G = (self.ox - self.at[0], self.oy - self.at[1]); y = 250 - G
        for n in ("footL", "footR"): self.only((0,), n)
        for n in ("legL", "legR"): self.only((0, 45, 135, 180), n)
        for v in VIEWS:
            for side, x in zip("LR", foot): self.add("foot" + side, v, self.draw(shoe_side, v, shoe, shoe_d), at=(x, -4), y=y, bone="foot" + side, drawing="stand", switch="hips", thickness=6)
        self.parts["footR@180#stand"]["scale"] = [-1, 1]
        for side, d in (("L", leg), ("R", -leg)): self.add("leg" + side, 90, self.draw(leg_side, cloth, shade), depth=d, bones=["thigh" + side, "shin" + side], blend=self.old["leg" + side]["blend"], drawing="stand", switch="hips")
        if kneel:
            self.only((0,), "kneel"); self.parts["kneel@45"] = {**copy.deepcopy(self.old["kneel"]), "views": [45], "face": 45, "group": "kneel"}
            for v in (90, 135, 180): self.add("kneel", v, self.draw(kneel_side if v == 90 else kneel_back, cloth, shade, shoe, shoe_d), bone="hips", drawing="kneel", depth=8, thickness=10)
        self.stump()

    def stump(self, near=17):
        self.only((0,), "stump")
        for v in VIEWS: self.parts[f"stump@{v}"] = {**copy.deepcopy(self.old["stump"]), "views": [v], "face": v, "group": "stump", "depth": near}

    def skirts(self, left, right, bones, side):
        """a robe or coat that reaches his feet: one drawing on both thighs, which pull it only half as far as from the front"""
        self.only((0,), left, right)
        for v in VIEWS:
            for n, bone, near in ((left, bones[0], 1), (right, bones[1], 0)): self.add(n, v, side(v), depth=22 + near, thickness=8, bones=["hips", bone], blend=[194, 305], drawing="stand", switch="hips", cloth=True); self.parts[f"{n}@{v}#stand"]["group"] = "robe"

    def heads(self, table, side, depth=17, **s):
        """table: the name of each drawing on his head bone -> one of KINDS; side(v, kind) -> cell"""
        for part, p in self.old.items():
            if p.get("bone") == "head" and p.get("drawing") in table and "switch" not in p:
                self.only((0,), part)
                for v in VIEWS: self.add("head", v, side(v, table[p["drawing"]]), bone="head", drawing=p["drawing"], depth=depth, thickness=20, **{"flat": ["head"], **s})

    def body(self, name, side, depth=0, thickness=16, views=VIEWS, **s):
        """a part of the trunk that is drawn in place; depth is a number or one for each side"""
        p = self.old[name]; self.only((0,), name); keep = {k: p[k] for k in ("bone", "bones", "blend", "drawing", "switch") if k in p}
        for v in views: self.add(name, v, side(v), depth=depth[v] if isinstance(depth, dict) else depth, thickness=thickness, **{**keep, **s})

    def swing(self, table, bone="sword", names=("attack", "attack2"), alias=None, strip=("blade",)):
        """from the front a blade is drawn behind his head and gets bigger instead of coming closer. From the other sides that shows,
        so there it stays on its handle and really swings: table = frame -> pitch, yaw, rot of an attack; the second one is mirrored"""
        for name, a in self.motions.items():
            for f, k in a["keys"].items():
                for b in strip: k.pop(b, None)
                if bone in k:
                    k[bone].pop("drawing", None)
                    if name in names:
                        x = float(f); x = (alias or {}).get(x, x); m = 1 if names.index(name) == 0 else -1; pitch, yaw, rot = table[x]; k[bone] |= {"pitch": pitch, "yaw": yaw * m, "rot": rot * m}


def grain(i, spots, seed=1, wave=2, step=3, down=False):
    """uneven bands of light and shade, as the user paints metal and cloth: spots = [(from, to, colour)] as a share of the width
    (down = of the height); their edges jump by a pixel or two every few rows. For Art.shape(...): a.bands(i, spots)"""
    rng = np.random.default_rng(seed); m = i.T if down else i; out = []
    n = m.shape[0]; ys = np.where(m.any(1))[0]; x0, x1 = np.zeros(n), np.zeros(n); xx = np.arange(m.shape[1])
    for y in ys: x = np.where(m[y])[0]; x0[y], x1[y] = x[0], x[-1] + 1
    for f0, f1, c in spots:
        w0, w1 = (np.repeat(rng.integers(-wave, wave + 1, n // step + 1), step)[:n] for _ in (0, 1)); q = np.zeros_like(m)
        for y in ys: w = x1[y] - x0[y]; q[y] = (xx >= x0[y] + f0 * w + (w0[y] if f0 > 0 else 0)) & (xx < x0[y] + f1 * w + (w1[y] if f1 < 1 else 0))
        q &= m; out.append((q.T if down else q, c))
    return out


def paint(a, i, spots, **s):
    for m, c in grain(i, spots, **s): a.put(m, c)


def folds(a, i, c, strokes, w=1):
    """creases in the user's hand: short strokes that jump like steps; strokes = [(x, y, dx, dy)]"""
    for n, (x, y, dx, dy) in enumerate(strokes):
        a.put(i & line([(x, y), (x + dx * .3, y + dy * .15 + (1 if n % 2 else -1)), (x + dx * .6, y + dy * .7), (x + dx, y + dy)], w, False), c)


def shoe_side(a, v, c, d):  # beside the middle: the rig puts it under the right leg
    p = {45: [(151, 246, 0), (162, 246, 0), (163, 253), (172, 258), (175, 264), (172, 268, 0), (152, 268, 0), (149, 262)],
         90: [(147, 246, 0), (159, 246, 0), (160, 254), (171, 257), (179, 261), (180, 268, 0), (146, 268, 0), (145, 258)],
         135: [(152, 246, 0), (163, 246, 0), (164, 254), (171, 257), (173, 263), (169, 266, 0), (161, 268), (151, 267), (149, 258)],
         180: [(151, 246, 0), (163, 246, 0), (164, 254), (171, 259), (173, 265), (166, 267, 0), (150, 267, 0), (149, 257)]}[v]
    a.shape(poly(p), c, d, (2, 3), lines=[(d, [(154, 250), (155, 258), (160, 262)])] if v < 135 else [[(150, 263), (163, 263)]])


def leg_side(a, c, d):
    a.shape([(143, 192, 0), (159, 192, 0), (161, 208), (161, 220), (158, 232), (159, 252, 0), (147, 252, 0), (145, 236), (143, 224), (142, 210)], c, d, (4, 0),
            lines=[[(152, 214), (156, 220), (155, 224)], [(148, 222), (147, 232)], [(140, 206), (143, 214)], [(151, 236), (150, 244)]])


def kneel_side(a, c, d, shoe, shoe_d):
    a.shape([(141, 224), (142, 239, 0), (125, 239, 0), (122, 231), (128, 224)], shoe, shoe_d, (2, 3))
    a.shape([(144, 205, 0), (170, 205, 0), (177, 222), (177, 239, 0), (138, 239, 0), (137, 227), (149, 222)], c, d, (4, 3), lines=[[(152, 226), (164, 226)], [(168, 230), (171, 224)]])


def kneel_back(a, c, d, shoe, shoe_d):
    a.shape([(125, 205, 0), (188, 205, 0), (190, 222), (190, 238, 0), (123, 238, 0), (123, 222)], c, d, (4, 4), lines=[[(157, 212), (157, 238)], [(134, 214), (131, 224)], [(178, 214), (182, 224)]])
    for x in (139, 174): a.shape([(x - 11, 226), (x + 9, 226), (x + 11, 236), (x + 8, 240), (x - 9, 240), (x - 12, 236)], shoe, shoe_d, (3, 2), lines=[(shoe_d, [(x - 6, 233), (x + 6, 233)])])


def face45(a, kind, cx=172, rx=18, ry=19.5, shadow="b99e83", brow=94):
    """one of the Soldier's faces, half turned"""
    cell, rect, shift = FACES[kind]; a.put(oval(cx, 106, rx, ry), K); i = oval(cx, 106, rx - 2, ry - 2); a.put(i, SKIN); a.put(i & ~move(i, 3, -2), SKIN_D); a.put(i & box(130, 80, 200, brow), shadow)
    f = Art(); f.theirs(SOLDIER, rect, (shift[0] + cx - 156, shift[1] + 1), cell=cell); c = f.px[..., :3].astype(int)
    m = oval(cx, 106, rx - 3.5, ry - 3.5) & (f.px[..., 3] > 0) & ~((c[..., 0] - c[..., 2] > 25) & (c[..., 1] > 100)); a.px[m] = f.px[m]


def face90(a, kind, dx=0, shadow="b99e83", brow=94):
    """the same faces from the side"""
    s = lambda pts: [(x + dx, *r) for x, *r in pts]; b = lambda x0, y0, x1, y1: box(x0 + dx, y0, x1 + dx, y1)
    i = a.shape(s([(168, 86, 0), (184, 86, 0), (185, 100), (191, 108, 0), (186, 111, 0), (187, 117), (183, 124), (175, 126), (167, 122), (162, 110), (163, 96)]), SKIN, SKIN_D, (0, 3), marks=[(shadow, b(160, 86, 190, brow)), (SKIN_D, b(160, 94, 166, 118))])
    a.put(i & line(s([(173, 97), (182, 98)] if kind != "alert" else [(173, 95), (182, 94)]), 2, False), K)
    if kind == "alert": a.put(i & b(175, 99, 183, 105), K); a.put(i & b(176, 101, 183, 104), "ffffff"); a.put(i & b(180, 101, 182, 104), K)
    elif kind == "hurt": a.put(i & line(s([(175, 101), (180, 103), (175, 105)]), 2, False), K)
    else: a.put(i & line(s([(174, 102), (181, 102)]), 2, False), K); a.put(i & b(174, 104, 176, 105), K)
    if kind in ("shout", "hurt"): a.put(P(*s([(173, 113), (184, 113), (183, 122), (175, 121)])) & i, K); a.put(b(176, 115, 182, 117) & i, "ffffff"); a.put(b(176, 118, 182, 120) & i, "7c3131")
    else: a.put(i & b(177, 117, 187, 119), K)


def trunk(v, y0=126, y1=202, w=31, waist=3, deep=20, c=156):
    """the outline of a chest from side v"""
    k = {45: .93, 90: deep / w, 135: .93, 180: 1}[v] * w; c += {45: 1, 90: 1}.get(v, 0)
    return [(c - k + 8, y0), (c - k, y0 + 15), (c - k + .5, y0 + 40), (c - k + waist, y1 - 17), (c - k + waist, y1, 0), (c + k - waist, y1, 0), (c + k - waist, y1 - 17), (c + k - .5, y0 + 40), (c + k, y0 + 15), (c + k - 8, y0)]


def half(v, w, deep): return {45: .93 * w, 90: deep, 135: .93 * w, 180: w}[v]


def collar(a, v, c, d, l, y0=112, y1=146, w=31, deep=24, folds=3, shift=0):
    """a scarf or the lower end of a hood around the shoulders"""
    k = half(v, w, deep); m = 157 + shift + {45: 2, 90: 1}.get(v, 0); q = (y0 + y1) / 2
    lines = [[(m - k * f, q + 1 + 3 * n), (m - k * f * .3, q + 6 + 3 * n), (m + k * f * .8, q + 2 + 2 * n)] for n, f in enumerate((.75, .55, .8)[:folds])]
    a.shape([(m - k * .72, y0), (m - k * .95, q), (m - k, y1 - 4), (m - k * .4, y1), (m + k * .4, y1), (m + k, y1 - 4), (m + k * .95, q), (m + k * .72, y0)], c, d, (5, 4), l, (-3, -2), lines=lines)


def scarf_folds(a, v, c, d, l, ink=None, y0=114, y1=146, w=31, deep=25):
    """the loose cloth around the shoulders, with a ragged hem"""
    k = half(v, w, deep); m = 157 + {45: 2, 90: 1}.get(v, 0); q = (y0 + y1) / 2; ink = ink or K
    i = a.shape([(m - k * .72, y0), (m - k * .95, q), (m - k, y1 - 5), (m - k * .6, y1 - 1), (m - k * .2, y1 - 3), (m + k * .25, y1), (m + k * .7, y1 - 2), (m + k, y1 - 5), (m + k * .97, q), (m + k * .72, y0)], c)
    a.put(i & (D.YY < q + 2) & grain(i, [(.22, 1, d)], seed=v)[0][0], d); paint(a, i, [(0, .12, l)], seed=v, wave=1)
    folds(a, i, ink, [(m - k * .95, q + 1, k * .8, 4), (m - k * .45, q + 7, k * 1.3, -4), (m - k * .85, q + 9, k * .4, 3), (m + k * .35, q + 10, k * .5, -1), (m - k * .5, q - 5, k * .7, 3), (m + k * .3, q - 6, k * .5, 4)]); folds(a, i, l, [(m - k * .3, q + 11, k * .5, -1), (m + k * .1, q + 1, k * .6, -2)])


def hood_side(a, v, kind, c, d, l, inside, inside_d, top=64, chin=134, face=True, low=0):
    """a pointed hood with a face in it"""
    t = top
    if v == 45:
        a.shape([(160, t), (143, t + 5), (131, t + 21), (128, t + 42), (135, 126), (156, chin), (178, 128), (190, 114), (191, 94), (179, t + 9)], c, d, (4, 4), l, (-4, -3), lines=[[(160, t + 2), (152, t + 14)], [(136, t + 34), (135, 112)], [(143, t + 22), (141, t + 40)]])
        a.shape([(171, 78), (158, 84), (152, 100), (155, 117), (170, 126), (185, 119), (190, 103), (186, 86)], inside, inside_d, (0, 0)); face45(a, kind, 173, 15.5, 17.5, inside, 92)
    elif v == 90:
        face90(a, kind, -2, inside, 93)
        a.shape([(160, t), (143, t + 6), (132, t + 22), (129, t + 44), (137, 126), (156, chin), (174, 130), (172, 122, 0), (165, 114), (163, 102), (168, 90), (184, 88, 0), (182, t + 14), (173, t + 3)], c, d, (3, 5), l, (-4, -3), lines=[[(152, t + 8), (146, t + 24)], [(140, t + 36), (141, 116)], [(154, 96), (152, 116)]])
        a.put(line([(168, 90), (163, 102), (165, 114), (172, 122)], 3), K)
    else:
        s = 3 if v == 135 else 0
        a.shape([(156 - s, t), (139 - s, t + 7), (129 - s, t + 24), (127 - s, t + 45), (134 - s, 126), (156, chin), (178 + s, 126), (185 + s, t + 45), (183 + s, t + 24), (172 + s, t + 7)], c, d, (6, 5), l, (-4, -3),
                lines=[[(156 - 3 * s, t + 2), (157 - 3 * s, t + 30), (156 - 3 * s, 130)], [(139 - s, t + 30), (137 - s, 116)], [(174, t + 28), (177, 114)], [(146 - s, 112), (143 - s, 126)]])


def hood_folds(a, v, kind, c, d, l, inside, inside_d, ink=None, top=70, chin=132):
    """the Thief's and the Archer's hood as the user drew it from the front: a loose cloth with a light edge, steps of shade and short creases that jump; ink = colour of the creases"""
    ink = ink or K; t = top
    if v == 45:
        i = a.shape([(164, t + 1), (150, t + 3), (138, t + 11), (130, t + 24), (128, t + 42), (131, t + 52), (137, 126), (156, chin), (178, 128), (190, 116), (191, 95), (187, t + 14), (178, t + 3)], c)
        paint(a, i, [(0, .13, l), (.4, .62, d)], seed=3, wave=1); a.put(i & ~move(i, 2, 4), l); a.put(i & poly([(139, 121), (150, 112), (160, 124), (158, 132)]), d)
        folds(a, i, ink, [(146, t + 20, 14, -7), (163, t + 9, 11, 3), (141, t + 26, -5, 15), (137, t + 44, 4, 9), (140, 122, 8, 1), (149, t + 27, -4, 9), (170, t + 15, 9, 2)]); folds(a, i, d, [(152, t + 14, 10, -4), (134, t + 32, 1, 12), (145, t + 40, -3, 10)])
        a.shape([(171, 80), (159, 85), (153, 100), (155, 117), (169, 126), (184, 120), (190, 104), (186, 87)], inside, inside_d, (0, 0)); face45(a, kind, 173, 15.5, 17.5, inside, 92)
    elif v == 90:
        face90(a, kind, -2, inside, 93)
        i = a.shape([(164, t), (149, t + 3), (137, t + 13), (130, t + 28), (129, t + 46), (136, 124), (156, chin), (174, 130), (172, 122, 0), (165, 114), (163, 102), (168, 90), (184, 88, 0), (184, t + 12), (176, t + 3)], c)
        paint(a, i, [(0, .12, l), (.62, .8, d)], seed=5, wave=1); a.put(i & ~move(i, 2, 4), l); a.put(i & poly([(138, 122), (150, 116), (166, 124), (170, 133), (150, 136)]), d)
        folds(a, i, ink, [(146, t + 19, 15, -7), (165, t + 9, 12, 3), (141, t + 27, -5, 16), (150, t + 30, -4, 12), (138, t + 46, 5, 8), (157, 95, -4, 13), (143, 122, 11, 3), (152, 112, 7, 6)]); folds(a, i, d, [(153, t + 13, 11, -3), (134, t + 34, 1, 13), (146, t + 42, -2, 11), (168, t + 15, 9, -1)])
        a.put(line([(168, 90), (163, 102), (165, 114), (172, 122)], 3), K); a.put(i & line([(165, 91), (160, 102), (162, 113), (168, 121)]), d)
    else:
        s = 3 if v == 135 else 0
        i = a.shape([(158 - s, t), (143 - s, t + 4), (132 - s, t + 16), (127 - s, t + 34), (128 - s, t + 48), (135 - s, 125), (156, chin), (177 + s, 125), (184 + s, t + 46), (184 + s, t + 28), (180 + s, t + 14), (170 + s, t + 4)], c)
        x = 156 - 3 * s; paint(a, i, [(0, .1, l), (.86, 1, d)], seed=v, wave=1); a.put(i & ~move(i, 2, 4), l)
        for q in ([(x + 4, t + 14), (x + 15, t + 20), (x + 23, t + 36), (x + 22, t + 44), (x + 12, t + 30), (x + 2, t + 22)], [(x - 4, t + 26), (x - 14, t + 36), (x - 19, t + 50), (x - 12, t + 48), (x - 6, t + 38), (x, t + 32)], [(x + 3, t + 34), (x + 12, t + 42), (x + 14, t + 54), (x + 6, t + 46)]): a.put(i & poly(q), d)  # cloth that hangs from the crown in curved folds
        a.put(i & poly([(133 - s, 119), (150, 113), (170, 116), (183, 110), (181, 128), (156, 138), (135, 131)]), d)
        folds(a, i, ink, [(x, t + 3, -1, 9), (x + 3, t + 13, 14, 9), (x - 3, t + 24, -13, 14), (x + 20, t + 30, 5, 13), (x + 2, t + 32, 11, 13), (x - 8, t + 9, -13, 9), (x - 22, t + 22, -4, 13), (x - 5, t + 40, -9, 9), (142 - s, 120, 13, 4), (163, 121, 12, -5)])
        folds(a, i, d, [(x - 6, t + 17, -13, 11), (x - 17, t + 38, -3, 11), (x + 8, t + 6, 11, 7)]); folds(a, i, l, [(x + 6, t + 24, 10, 10), (x - 8, t + 36, -6, 10), (x + 22, t + 44, 2, 9)])


def coat_folds(a, v, c, d, l, seam, strap, strap_d, shirt):
    """the Thief's and the Archer's tunic: shade below the scarf, brown seams and creases, the strap of the bag"""
    q = trunk(v, 124, 195, 26, 1, 19, 157); i = a.shape(q, c); k = half(v, 26, 19)
    paint(a, i, [(0, .1, l), (.86, 1, d)], seed=v + 2, wave=1); a.put(i & (D.YY < 153), d); a.put(i & (D.YY < 150) & grain(i, [(.1, .34, c)], seed=v)[0][0], c); a.put(i & (D.YY > 181), d)
    for n, f in enumerate({45: (-.55, -.12), 90: (-.45, .4), 135: (-.55, .1, .6), 180: (-.6, 0, .55)}[v]):
        x = 157 + f * k; a.put(i & line([(x, 140), (x - 1, 158), (x + 1, 172), (x, 190)]), seam); folds(a, i, seam, [(x + 4, 156 + 5 * n, 2, 9), (x - 4, 170 - 4 * n, -2, 8)])
    if v == 45: a.put(i & box(169, 126, 176, 186), K); a.put(i & box(170, 126, 175, 186), shirt); a.put(i & box(170, 126, 172, 186), "b99e83"); [a.put(i & line([(170, y), (174, y + 3)], 1, False), K) for y in (150, 160, 170)]
    pts = {45: [(140, 126), (178, 178)], 90: [(150, 126), (168, 186)], 135: [(176, 126), (140, 180)], 180: [(176, 126), (137, 182)]}[v]
    a.put(tube(pts, [5, 5], False) & i, K); j = tube(pts, [3.2, 3.2], False) & i; a.put(j, strap); a.put(j & ~move(j, -1, -2), strap_d)
    for f in (.25, .5, .75): x, y = (pts[0][n] + (pts[1][n] - pts[0][n]) * f for n in (0, 1)); a.put(j & box(x - 1, y - 1, x + 1, y + 1), K)


def shorts_folds(a, v, c, d, crease, belt_c, belt_d, y0, y1):
    k = half(v, 26, 19); m = 157
    i = a.shape([(m - k, y0, 0), (m + k, y0, 0), (m + k + 2, y0 + 12), (m + k + 7, y1 - 3), (m + k * .5, y1), (m, y1 - 4), (m - k * .5, y1), (m - k - 7, y1 - 3), (m - k - 2, y0 + 12)], c)
    a.put(i & (D.YY < y0 + 14), d); a.put(i & ~move(i, 0, -5), d); paint(a, i, [(.9, 1, d)], seed=v, wave=1)
    folds(a, i, crease, [(m + f * k, y0 + 13, 2 * f, 9) for f in (-.75, -.45, -.12, .3, .62, .88)])
    if v != 90: x = m + {45: 12, 135: -8, 180: 0}[v]; a.put(i & line([(x, y0 + 10), (x + 1, y1)], 2), K)
    b = a.shape(box(m - k - 1, y0, m + k + 1, y0 + 9), belt_c, belt_d, (0, 3)); [a.put(b & line([(m + f * k, y0 + 3), (m + f * k + 6, y0 + 4)]), belt_d) for f in (-.7, -.1, .5)]
    if v == 45: a.shape(oval(173, y0 + 4.5, 7, 6), belt_c, belt_d, (2, 2)); a.put(box(169, y0 + 3, 177, y0 + 7), K); a.put(box(170, y0 + 4, 176, y0 + 5), "9b9b9b")


def pack_folds(a, v, c, d, l, flap, flap_d, straw=None):
    """the bag on his back, with a flap, seams, a buckle and a rolled blanket's worth of creases"""
    x0, x1 = {45: (114, 146), 90: (115, 145), 135: (119, 168), 180: (125, 189)}[v]; m = (x0 + x1) / 2; k = (x1 - x0) / 2
    i = a.shape([(m - k * .7, 134), (m - k, 148), (m - k, 170), (m - k * .7, 180), (m + k * .7, 180), (m + k, 170), (m + k, 148), (m + k * .7, 134)], c)
    paint(a, i, [(0, .1, l), (.8, 1, d)], seed=v, wave=1); a.put(i & ~move(i, 2, 3), l); a.put(i & ~move(i, 0, -4), d)
    if v == 45: folds(a, i, K, [(124, 146, -3, 12), (133, 156, 2, 12), (122, 166, 4, 7)]); folds(a, i, l, [(128, 142, 1, 11)]); return
    a.put(i & poly([(m - k, 150), (m, 158), (m + k, 150), (m + k, 156), (m, 164), (m - k, 156)], False), d); a.put(i & line([(m - k, 150), (m, 158), (m + k, 150)], 2), K); a.put(i & line([(m - k + 4, 147), (m, 154), (m + k - 4, 147)]), l)
    folds(a, i, K, [(m - k * .6, 140, -3, 6), (m + k * .5, 138, 4, 7), (m - k * .55, 162, 3, 9), (m + k * .6, 160, -2, 10), (m - k * .2, 169, 6, 4)]); folds(a, i, l, [(m - k * .35, 140, 6, 4), (m - k * .7, 158, 2, 8), (m + k * .3, 166, 5, 5)])
    a.put(i & box(m - 4, 144, m + 4, 168), K); b = i & box(m - 3, 144, m + 3, 166); a.put(b, flap); a.put(b & (D.XX > m), flap_d); a.shape(box(m - 5, 157, m + 5, 165), "818181", "5a5a5a", (2, 2), marks=[(K, box(m - 2, 160, m + 2, 162))])


def cape(a, v, c, d, l, y0=116, y1=157, w=40, deep=30, ragged=0):
    """a short cape over the shoulders"""
    k = half(v, w, deep); m = 156 + {45: 2, 90: 0}.get(v, 0); n = 8; hem = [(m + k * (1 - 2 * i / n) * .97, y1 - 6 * abs(1 - 2 * i / n) ** 2 - (ragged if i % 2 else 0)) for i in range(n + 1)]
    a.shape([(m - k * .45, y0), (m - k * .78, y0 + 10), (m - k, y1 - 14)] + hem[::-1] + [(m + k, y1 - 14), (m + k * .78, y0 + 10), (m + k * .45, y0)], c, d, (6, 4), l, (-3, -2),
            lines=[[(m + f * k * .75, y0 + 14), (m + f * k * .9, y1 - 10)] for f in (-.75, -.25, .3, .78)])


def belt(a, v, c, d, y0=183, y1=193, w=35, deep=24, buckle=None):
    k = half(v, w, deep); a.shape(box(156 - k, y0, 156 + k, y1), c, d, (0, 3))
    if buckle and v == 45: a.shape(box(168, y0 - 2, 178, y1 + 2), *buckle, (2, 2), marks=[(K, box(171, y0 + 3, 175, y1 - 3))])


def rope(a, v, c, d, y=186, w=32, deep=22, r=4.8):
    k = half(v, w, deep); a.shape(tube([(156 - k, y), (156, y + 4), (156 + k, y)], [r, r]), c, d, (0, 2), lines=[[(x, y - 4), (x + 4, y + 9)] for x in range(int(156 - k - 2), int(156 + k + 4), 7)])


def coif(a, v, kind=None, low=145, wide=36):
    """a hood of mail; the helmet or hat that covers its top is a drawing of its own"""
    c, d, l = "686868", "4a4a4a", "838383"; k = half(v, wide, wide * .8); m = 156 + {45: 2, 90: -1}.get(v, 0)
    mail = lambda x0, x1: [(d, [(x, y), (x + 2, y + 1), (x + 4, y)]) for y in range(97 if v > 90 else 112, low - 2, 5) for x in range(int(x0) + y % 2 * 3, int(x1), 7)]
    if v == 90: face90(a, kind, -3, SKIN_D, 93)
    a.shape([(m, 78), (m - 19, 86), (m - 24, 104), (m - 25, 120), (m - k, low - 14), (m - k * .56, low - 4), (m, low), (m + k * .56, low - 4), (m + k * .95, low - 14)] + ([(m + 19, 124), (m + 12, 118), (m + 9, 104), (m + 12, 90), (m + 16, 82)] if v == 90 else [(m + 25, 120), (m + 24, 104), (m + 19, 86)]), c, d, (5, 4), l, (-3, -2), lines=mail(m - k + 4, m + k - 3))
    if v == 45: face45(a, kind, 171, 17, 19, SKIN_D, 93)


def robe(a, v, c, d, l, y0=180, y1=247, top=31, hem=47, deep=(21, 34), folds=True):
    """a long coat or habit below the belt; closed, for a side without buttons"""
    k, e = (deep if v == 90 else (half(v, top, 0), half(v, hem, 0))); m = 156
    a.shape([(m - k, y0, 0), (m + k, y0, 0), (m + k + 2, y0 + 14), (m + (k + e) / 2 + 2, y0 + 36), (m + e, y1, 0), (m + e * .7, y1 + 3), (m + e * .36, y1), (m, y1 + 3), (m - e * .36, y1), (m - e * .7, y1 + 3), (m - e, y1, 0), (m - (k + e) / 2 - 2, y0 + 36), (m - k - 2, y0 + 14)], c, d, (7, 3), l, (-3, 0),
            lines=[[(m + f * k, y0 + 20), (m + f * (k + e) / 2, y0 + 42), (m + f * e, y1)] for f in ((-.62, -.2, .24, .66) if folds else ())])


def robe_kneel(a, v, c, d, l):
    k = {45: 45, 90: 38, 135: 45, 180: 48}[v]; t = {90: 21}.get(v, 30); s = 6 if v == 90 else 0
    a.shape([(156 - t, 180, 0), (156 + t, 180, 0), (160 + t, 198), (156 + k + s - 4, 214), (156 + k + s, 234, 0), (156 + k * .7 + s, 236), (156 + k * .35, 233), (157, 236), (156 - k * .35, 233), (156 - k * .7, 236), (156 - k, 234, 0), (160 - k, 214), (152 - t, 198)], c, d, (8, 4), l, (-3, -1),
            lines=[[(156 + f * t, 196), (156 + f * (t + k) / 2, 216), (156 + f * k, 234)] for f in (-.7, -.25, .2, .68)])


def main(make):
    """blender -b --factory-startup -P <enemy>.py -- <work folder>"""
    s = make(sys.argv[sys.argv.index("--") + 1]); s.write(); print("drew", s.name, len(s.cells), "cells")
