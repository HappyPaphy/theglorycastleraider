"""2D character -> 3D rig -> animated sprite sheet. Runs inside Blender; see README.md.

blender -b --factory-startup -P animate.py -- grid   character.json   enlarged art with coordinates, for tracing parts
blender -b --factory-startup -P animate.py -- build  character.json   build the rig (.blend) and render the sheet
blender -b --factory-startup -P animate.py -- render character.json   render again from the .blend you edited
Add animation names after the .json to render only those; view=45, 90, 135 or 180 renders him turned to the right (see sides/NOTES.md).
"""
import base64, json, math, sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
from convert import PROJECT, read_image, write_png

PX = 0.01    # Blender units per sprite pixel
SS = 4       # samples per sprite pixel, each way
DARK = 0.16  # brightest channel of an outline pixel
VIEW = 0     # degrees he is turned to the right; 0 = seen from the front
WIDE = 4096  # widest sheet, in pixels


def columns(n, w):
    """frames per row that leave the fewest empty cells"""
    return min((c for c in range(1, min(n, WIDE // w) + 1) if -(-n // c) <= c), key=lambda c: (c * -(-n // c), -c), default=WIDE // w)


def shift(m, dy, dx, fill):
    out = np.full_like(m, fill)
    h, w = m.shape
    out[max(dy, 0):h + min(dy, 0), max(dx, 0):w + min(dx, 0)] = m[max(-dy, 0):h + min(-dy, 0), max(-dx, 0):w + min(-dx, 0)]
    return out


CROSS = [(0, 1), (0, -1), (1, 0), (-1, 0)]
RING = CROSS + [(1, 1), (1, -1), (-1, 1), (-1, -1)]


def grow(m, n=1, around=CROSS):
    for _ in range(n):
        m = np.logical_or.reduce([m] + [shift(m, *d, False) for d in around])
    return m


def flood(seed, free):
    """everything in "free" that can be reached from "seed", going up, down, left and right"""
    count = -1
    while seed.sum() != count:
        count = seed.sum()
        for _ in range(2):  # whole stretches of a row at once, then of a column
            run = np.cumsum(np.diff(free, axis=1, prepend=False) | (np.arange(free.shape[1]) == 0)).reshape(free.shape)
            seed = (np.bincount(run[seed], minlength=run[-1, -1] + 1) > 0)[run] & free
            seed, free = seed.T, free.T
    return seed


def largest(m):
    """drop loose specks: keep only the biggest connected piece"""
    left, best = m.copy(), np.zeros_like(m)
    while left.any():
        piece = np.zeros_like(m)
        piece[tuple(np.argwhere(left)[0])] = True
        while True:
            more = grow(piece, 1, RING) & left
            if more.sum() == piece.sum():
                break
            piece = more
        left &= ~piece
        if piece.sum() > best.sum():
            best = piece
    return best


class Character:
    def __init__(self, path):
        self.path = Path(path).resolve()
        self.cfg = json.loads(self.path.read_text(encoding="utf-8"))
        if "base" in self.cfg:  # another look of the same character: everything from the base file, plus its own settings
            self.cfg = json.loads((self.path.parent / self.cfg["base"]).read_text(encoding="utf-8")) | self.cfg
        self.blend = self.path.with_suffix(".blend")
        self.sheet = read_image(PROJECT / self.cfg["image"])
        self.w, self.h = self.cfg["cell"]
        self.ox, self.oy = self.cfg.get("origin", [0, 0])
        self.mid = self.cfg["bones"]["master"]["at"][0] + self.ox - self.w / 2  # the middle of his body, from the middle of the cell
        self.far = self.cfg.get("camera", 450)  # camera distance in pixels; smaller = stronger perspective
        self.anims = json.loads((self.path.parent / self.cfg["animations"]).read_text(encoding="utf-8"))
        self.paint = read_image(PROJECT / self.cfg["paint"]) if "paint" in self.cfg else None
        if self.paint is not None and self.paint.shape != self.sheet.shape:
            raise SystemExit("paint: the sheet must have the same size as image")
        rgb = np.vstack([np.round(s[s[..., 3] > 0.5][:, :3] * 255).astype(np.uint8) for s in (self.sheet, self.paint) if s is not None])
        self.palette = np.unique(np.vstack([rgb, [[0, 0, 0]]]), axis=0)

    def cell(self, frame):
        c, r = frame
        a = self.sheet[r * self.h:(r + 1) * self.h, c * self.w:(c + 1) * self.w]
        return a[..., 3] > 0.5, np.round(a[..., :3] * 255).astype(np.uint8)

    def painted(self, frame):
        """what the paint sheet adds to this frame, for example blood: mask and colours"""
        solid, rgb = self.cell(frame)
        c, r = frame
        a = self.paint[r * self.h:(r + 1) * self.h, c * self.w:(c + 1) * self.w]
        new = np.round(a[..., :3] * 255).astype(np.uint8)
        return solid & (a[..., 3] > 0.5) & (new != rgb).any(2), new

    def world(self, p, depth=None):
        """traced pixel (with optional depth) -> Blender position; the camera looks along +Y"""
        depth = (p[2] if len(p) > 2 else 0) if depth is None else depth
        s = (self.far - depth) / self.far * PX  # nearer = modelled smaller, so the still pose matches the drawing
        return Vector(((p[0] + self.ox - self.w / 2) * s, -depth * PX, (self.h / 2 - p[1] - self.oy) * s))

    def polygon(self, pts):
        y, x = np.mgrid[:self.h, :self.w] + 0.5
        x, y, inside = x - self.ox, y - self.oy, np.zeros((self.h, self.w), bool)
        for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
            if y0 != y1:
                inside ^= ((y0 > y) != (y1 > y)) & (x < (x1 - x0) * (y - y0) / (y1 - y0) + x0)
        return inside

    def moved(self, a, patch):
        """the pixels a patch copies: shifted by [dx, dy], or first mirrored around the line x = mirror (the other side of the body)"""
        dx, dy = patch.get("shift", [0, 0])
        if "mirror" in patch:
            a = np.roll(a[:, ::-1], -(self.w - 1 - round(2 * (patch["mirror"] + self.ox))), 1)
        return np.roll(a, (-dy, -dx), (0, 1))

    def part(self, spec):
        """pixels of one drawing: the shape comes from the main sheet, the paint sheet only recolours it"""
        area, rgb, hidden = self.shape(spec)
        if self.paint is not None and spec.get("bone") not in self.cfg.get("clean", []):
            wet, new = self.painted(spec.get("frame", self.cfg.get("frame", [0, 0])))
            for patch in spec.get("patches", []):
                m = self.polygon(patch["area"])
                there, other = (self.moved(a, patch) for a in self.painted(patch["frame"]))
                wet, new = np.where(m, there, wet), np.where(m[..., None], other, new)
            wet = wet & area & ~hidden
            rgb[wet] = new[wet]
        return area, rgb

    def shape(self, spec):
        """pixels of one drawing without its outline, hidden areas painted in"""
        solid, rgb = self.cell(spec.get("frame", self.cfg.get("frame", [0, 0])))
        area, rgb = (self.polygon(spec["area"]) if "area" in spec else np.ones_like(solid)), rgb.copy()
        if "keep" in spec:  # a blade: its metal ("white" or a list of colours) plus the strokes inside it
            for patch in spec.get("patches", []):  # a clean stretch of blade copied over one that crosses the body
                m = self.polygon(patch["area"])
                there, other = (self.moved(a, patch) for a in self.cell(patch["frame"]))
                rgb[m], solid = other[m], np.where(m, there, solid)
            metal = rgb.min(2) > 200 if spec["keep"] == "white" else np.logical_or.reduce([(rgb == c).all(2) for c in spec["keep"]])
            m = largest(area & solid & metal)
            return ~grow(~grow(m, 3), 3) & area, rgb, np.zeros_like(m)
        for c in spec.get("without", []):  # colours of a neighbour that overlaps the traced area
            solid = solid & (rgb != c).any(2)
        hidden = np.zeros_like(solid)
        for pts in spec.get("hidden", []):
            hidden |= self.polygon(pts)
        for patch in spec.get("patches", []):  # areas another frame of the sheet shows uncovered
            m = self.polygon(patch["area"])
            there, other = (self.moved(a, patch) for a in self.cell(patch["frame"]))
            rgb[m], solid, hidden = other[m], np.where(m, there, solid), hidden & ~m
        if "fill" in spec:  # the drawn shapes around these points, cut along the drawing's own lines ("area" only limits them)
            ink, region = rgb.max(2) < DARK * 255, np.zeros_like(solid)
            free = solid & ~ink & area
            for sx, sy in spec["fill"]:
                seed = np.zeros_like(solid)
                seed[int(sy + self.oy), int(sx + self.ox)] = True
                if not (seed & free).any():
                    raise ValueError(f"fill point {sx}, {sy} is not inside a drawn shape")
                while True:
                    more = grow(seed) & free
                    if more.sum() == seed.sum():
                        break
                    seed = more
                region |= seed
            for _ in range(self.cfg.get("outline", 2) + 1):  # with the lines around it and inside it
                region |= grow(region) & ink & solid
            ys, xs = np.where(region)  # and whatever it encloses: eyes, teeth
            y0, y1, x0, x1 = max(ys.min() - 1, 0), ys.max() + 2, max(xs.min() - 1, 0), xs.max() + 2
            box = region[y0:y1, x0:x1]
            out = np.zeros_like(box)
            out[0, :], out[-1, :], out[:, 0], out[:, -1] = True, True, True, True
            out &= ~box
            while True:
                more = grow(out) & ~box
                if more.sum() == out.sum():
                    break
                out = more
            region[y0:y1, x0:x1] |= ~out & solid[y0:y1, x0:x1]
            area = region | hidden
        dark = rgb.max(2) < DARK * 255
        area &= solid | hidden
        good = area & ~hidden & ~dark
        cols = np.where(good.any(0))[0]
        for y, x in zip(*np.where(area & hidden)):
            c = cols[np.abs(cols - x).argmin()]
            ys = np.where(good[:, c])[0]
            rgb[y, x] = rgb[ys[np.abs(ys - y).argmin()], c]
        dark = rgb.max(2) < DARK * 255
        area = largest(area)
        for _ in range(self.cfg.get("outline", 2) + 1):  # peel the drawn outline
            area = area & ~(dark & grow(~area))
        area = largest(area)
        if spec.get("thickness", 5) > 12:  # leftovers of the outline would smear over the sides of a round shape
            left, known = dark & area & grow(~area, 3), area & ~dark
            if spec.get("thickness", 5) > 16:  # a head: never with the skin of the face
                known &= rgb[..., 0].astype(int) - rgb[..., 2] < 25
            for _ in range(12):
                for d in CROSS:
                    get = left & shift(known, *d, False)
                    rgb[get] = np.roll(rgb, d, (0, 1))[get]
                    left, known = left & ~get, known | get
        return area, rgb, hidden


# ---------- rig ----------

def add_mesh(name, verts, faces, colors, material, group):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    attr = me.color_attributes.new("Pixels", "BYTE_COLOR", "CORNER")
    c = np.ones((len(faces) * 4, 4), np.float32)
    c[:, :3] = np.repeat(np.array(colors, np.float32) / 255, 4, axis=0)
    attr.data.foreach_set("color_srgb", c.ravel())
    me.color_attributes.active_color = attr
    me.materials.append(material)
    ob = bpy.data.objects.new(name, me)
    ob["group"] = group
    bpy.context.scene.collection.objects.link(ob)
    return ob


def drawing_mesh(ch, name, spec, material):
    """a drawing as a rounded relief: one face per pixel, front and back"""
    mask, rgb = ch.part(spec)
    if spec.get("flip"):  # its mirror image, around the middle of the body
        shift_by = round(2 * (ch.cfg["bones"]["master"]["at"][0] + ch.ox)) - ch.w
        mask, rgb = np.roll(mask[:, ::-1], shift_by, 1), np.roll(rgb[:, ::-1], shift_by, 1)
    thick = spec.get("thickness", 5)
    inside, dist = mask.copy(), np.zeros(mask.shape)
    for _ in range(thick):
        dist += inside
        inside = inside & ~grow(~inside)
    d = np.pad(dist, 1)
    corner = np.minimum(np.minimum(d[:-1, :-1], d[1:, :-1]), np.minimum(d[:-1, 1:], d[1:, 1:]))
    bulge = thick * np.sqrt(1 - (1 - corner / thick) ** 2)
    sx, sy, dx, dy = spec.get("anchor", [0, 0, 0, 0])  # where this point of the drawing sits on the rig
    sc = spec.get("scale", 1)  # a drawing made bigger than the rest is shrunk around its anchor: one number, or [across, down]
    kx, ky = sc if isinstance(sc, list) else (sc, sc)
    verts, faces, colors, index = [], [], [], {}

    def vert(x, y, side):
        h = bulge[y, x]
        key = (x, y, side if h else 0)
        if key not in index:
            index[key] = len(verts)
            verts.append(ch.world(((x - ch.ox - sx) * kx + dx, (y - ch.oy - sy) * ky + dy), spec["depth"] + side * h * min(kx, ky)))
        return index[key]

    for side in (1, -1):
        for y, x in zip(*np.where(mask)):
            if side < 0 and not (bulge[y:y + 2, x:x + 2] > 0).any():
                continue
            f = [vert(x, y, side), vert(x, y + 1, side), vert(x + 1, y + 1, side), vert(x + 1, y, side)]
            faces.append(f if side > 0 else f[::-1])
            colors.append(rgb[y, x])
    return add_mesh(name, verts, faces, colors, material, spec.get("group", name))


def tube_mesh(ch, name, spec, material, rig):
    """a sleeve: a real 3D tube along two bones, with stripes running along it"""
    b0, b1 = (ch.cfg["bones"][n] for n in spec["bones"])
    a, e, w = (np.array((list(p) + [0])[:3], float) for p in (b0["at"], b0["to"], b1["to"]))
    la, lb, seg, soft = np.linalg.norm(e - a), np.linalg.norm(w - e), spec.get("segments", 26), spec.get("soft", 10)
    total = la + lb

    def path(s):
        if abs(s - la) < soft:  # rounded elbow
            t = (s - la + soft) / (2 * soft)
            p, q = e + (a - e) / la * soft, e + (w - e) / lb * soft
            return p * (1 - t) ** 2 + 2 * e * t * (1 - t) + q * t ** 2
        return a + (e - a) * s / la if s < la else e + (w - e) * (s - la) / lb

    ss = np.linspace(0, total - spec.get("short", 6), int(total))  # stops inside the fist, not through it
    pts = np.array([path(s) for s in ss])
    tang = np.gradient(pts, axis=0)
    tang /= np.linalg.norm(tang, axis=1)[:, None]
    u = np.cross(tang[0], [0, 0, 1.0])
    stripes, verts, faces, colors, weights = spec["stripes"], [], [], [], []
    r = spec["radius"]  # [at the shoulder, at the hand] or a shape: [[along, radius], ...]
    along, wide = zip(*(r if isinstance(r[0], list) else [[0, r[0]], [total, r[1]]]))
    for i, s in enumerate(ss):
        u = u - tang[i] * (u @ tang[i])
        u /= np.linalg.norm(u)
        v = np.cross(tang[i], u)
        r = np.interp(s, along, wide) * max(0.3, min(s / 16, 1) ** 0.5)  # the shoulder tapers
        for k in range(seg):
            q = pts[i] + r * (u * math.cos(k * math.tau / seg) + v * math.sin(k * math.tau / seg))
            verts.append(ch.world(q[:2], q[2]))
        t = min(max((s - la + soft) / (2 * soft), 0), 1)
        weights.append(t * t * (3 - 2 * t))
        if i:
            wobble = round(1.1 * math.sin(s / 9 + spec.get("seed", 0)))
            for k in range(seg):
                j, o = (i - 1) * seg, i * seg
                faces.append([j + k, o + k, o + (k + 1) % seg, j + (k + 1) % seg])
                color = stripes[(k + wobble) % len(stripes)]
                for k0, k1, s0, s1, mark in spec.get("marks", []) + ch.cfg.get("stains", {}).get(name, []):  # creases and shading: from/to around, from/to along
                    if k0 <= k < k1 and s0 <= s < s1:
                        color = mark
                colors.append(color)
    ob = add_mesh(name, verts, faces, colors, material, spec.get("group", name))
    g0, g1 = (ob.vertex_groups.new(name=n) for n in spec["bones"])
    for i, t in enumerate(weights):
        ids = list(range(i * seg, (i + 1) * seg))
        g0.add(ids, 1 - t, "REPLACE")
        g1.add(ids, t, "REPLACE")
    ob.parent = rig
    m = ob.modifiers.new("Rig", "ARMATURE")
    m.object, m.use_deform_preserve_volume = rig, True
    return ob


def bend(ch, ob, spec, rig):
    """let a drawing follow two bones, blending from the first to the second between two traced heights or points"""
    a, b = (np.array(p if isinstance(p, list) else [0, p], float) for p in spec["blend"])
    way = (b - a) / ((b - a) @ (b - a))
    g0, g1 = (ob.vertex_groups.new(name=n) for n in spec["bones"])
    for i, v in enumerate(ob.data.vertices):
        s = (ch.far + v.co.y / PX) / ch.far * PX
        t = min(max((np.array([v.co.x / s + ch.w / 2 - ch.ox, ch.h / 2 - ch.oy - v.co.z / s]) - a) @ way, 0), 1)
        t = t * t * (3 - 2 * t)
        g0.add([i], 1 - t, "REPLACE")
        g1.add([i], t, "REPLACE")
    ob.parent = rig
    m = ob.modifiers.new("Rig", "ARMATURE")
    m.object, m.use_deform_preserve_volume = rig, True


def pole_angle(base, tip, pole):
    axis = base.tail - base.head
    want = (tip.tail - base.head).cross(pole - base.head).cross(axis)
    ang = base.x_axis.angle(want)
    return -ang if base.x_axis.cross(want).angle(axis) < 1 else ang


def build(ch):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    data = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", data)
    sc.collection.objects.link(rig)
    rig.show_in_front = True
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    bones, angles = ch.cfg["bones"], {}
    for name, b in bones.items():
        e = data.edit_bones.new(name)
        e.head = ch.world(b["at"])
        # control bones point straight up: local X = right, Y = up, Z = towards the camera
        ax, az = b.get("axis", [0, 1])  # or along "axis" [right, up], for example to stretch a horn along its length
        e.tail = ch.world(b["to"]) if "to" in b else e.head + Vector((ax, 0, az)).normalized() * 12 * PX
        e.align_roll(Vector((0, -1, 0)))
        if "parent" in b:
            e.parent = data.edit_bones[b["parent"]]
    for name, b in bones.items():
        if "elbow" in b:
            e = data.edit_bones[name]
            # "pole": a fixed angle in degrees, for a chain that is nearly straight at rest (the calculated one can miss by 90)
            angles[name] = math.radians(b["pole"]) if "pole" in b else pole_angle(e.parent, e, data.edit_bones[b["elbow"]].head)
    bpy.ops.object.mode_set(mode="POSE")
    for name, b in bones.items():
        p = rig.pose.bones[name]
        p.rotation_mode = "XYZ"
        if "to" in b:
            p.ik_stretch = b.get("stretch", 0)
        if "reach" in b:
            k = p.constraints.new("IK")
            k.target, k.subtarget, k.chain_count, k.iterations = rig, b["reach"], 2, 500
            if "elbow" in b:
                k.pole_target, k.pole_subtarget, k.pole_angle = rig, b["elbow"], angles[name]
        if "stretch_to" in b:
            k = p.constraints.new("STRETCH_TO")
            k.target, k.subtarget, k.volume, k.keep_axis = rig, b["stretch_to"], "NO_VOLUME", "SWING_Y"
            k.rest_length = p.bone.length
    bpy.ops.object.mode_set(mode="OBJECT")

    mat = bpy.data.materials.new("Pixels")  # unlit, so the Material Preview shows the drawn colours
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    col, em, out = (nt.nodes.new("ShaderNode" + t) for t in ("VertexColor", "Emission", "OutputMaterial"))
    nt.links.new(col.outputs[0], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])
    choices = {}  # bone -> names of its alternative drawings
    for spec in ch.cfg["parts"].values():
        if "drawing" in spec:
            switch = spec.get("switch") or spec["bone"]
            names = choices.setdefault(switch, ["none"] if bones[switch].get("empty") else [])  # "empty": shows nothing unless a pose asks for it
            if spec["drawing"] not in names:
                names.append(spec["drawing"])
    for name, spec in ch.cfg["parts"].items():
        if "stripes" in spec:
            tube_mesh(ch, name, spec, mat, rig)
            continue
        ob = drawing_mesh(ch, name, spec, mat)
        if "face" in spec:  # a drawing for another side of the body: faces the viewer when he is turned by so many degrees
            t, mid = math.radians(spec["face"]), ch.cfg["bones"]["master"]["at"][0] + ch.ox - ch.w / 2
            for v in ob.data.vertices:
                near = -v.co.y / PX
                k = ch.far / (ch.far - near) / PX
                x, y = v.co.x * k - mid, v.co.z * k
                x, near = x * math.cos(t) - near * math.sin(t), x * math.sin(t) + near * math.cos(t)
                k = (ch.far - near) / ch.far * PX
                v.co = ((x + mid) * k, -near * PX, y * k)
        if "turn" in spec:  # a drawing of another side, for example a bow from the front: already turned [pitch, yaw, rot] on its bone
            a = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))  # right, up, towards the viewer -> Blender
            m = a @ Euler([math.radians(v) for v in spec["turn"]]).to_matrix() @ a.transposed()
            at = Matrix.Translation(ch.world(bones[spec["bone"]]["at"]))
            ob.data.transform(at @ m.to_4x4() @ at.inverted())
        if "bones" in spec:
            bend(ch, ob, spec, rig)
        else:
            ob.parent, ob.parent_type, ob.parent_bone = rig, "BONE", spec["bone"]
            b = data.bones[spec["bone"]]
            m = b.matrix_local.copy()
            m.translation = b.tail_local  # bone parenting is relative to the bone's tail
            ob.matrix_parent_inverse = m.inverted()
        if "outline" in spec:
            ob["outline"] = spec["outline"]
        ob["rubber"] = spec.get("rubber", True)
        ob["cloth"] = spec.get("cloth", False)
        ob["views"] = spec.get("views", [])
        for k in ("limb", "stiff", "flat", "leg", "face"):
            if k in spec:
                ob[k] = json.dumps(spec[k])
        if "drawing" in spec:
            ob["switch"] = spec.get("switch") or spec["bone"]
            ob["drawing"] = choices[ob["switch"]].index(spec["drawing"])
    for bone, names in choices.items():
        p = rig.pose.bones[bone]
        p["drawing"] = 0
        p.id_properties_ui("drawing").update(min=0, max=len(names) - 1, description=", ".join(f"{i} {n}" for i, n in enumerate(names)))
    for ob in bpy.data.objects:  # show only the chosen drawing in the viewport too
        if "drawing" in ob:
            d = ob.driver_add("hide_viewport").driver
            v = d.variables.new()
            v.name = "shown"
            v.targets[0].id, v.targets[0].data_path = rig, f'pose.bones["{ob["switch"]}"]["drawing"]'
            d.expression = f"shown != {ob['drawing']}"

    for name, b in bones.items():
        if "spring" in b:
            rig.pose.bones[name]["spring"] = json.dumps(b["spring"])
    controls = [n for n, b in bones.items() if "to" not in b and "spring" not in b]
    rig.animation_data_create()
    for anim, a in ch.anims.items():
        reset(rig)
        act = bpy.data.actions.new(anim)
        act.use_fake_user = True
        rig.animation_data.action = act
        keys = sorted((float(f), pose) for f, pose in a["keys"].items())
        if a.get("loop", True):  # repeat the cycle on both sides, so the motion flows through the seam
            keys = [(f + shift_by, pose) for shift_by in (-a["frames"], 0, a["frames"]) for f, pose in keys]
        for frame, pose in keys:
            unknown = set(pose) - set(controls)
            if unknown:
                raise SystemExit(f"{anim} frame {frame}: unknown control bones {sorted(unknown)}")
            for n in (controls if frame == 0 or a.get("loop", True) and frame % a["frames"] == 0 else pose):
                v, p = pose.get(n, {}), rig.pose.bones[n]
                x, y, z = (list(v.get("move", [0, 0])) + [0])[:3]
                ax, az = Vector(bones[n].get("axis", [0, 1])).normalized()  # "move" stays right/up, however the bone points
                p.location = ((x * az - y * ax) * PX, (x * ax + y * az) * PX, z * PX)
                p.rotation_euler = [math.radians(v.get(k, 0)) for k in ("pitch", "yaw", "rot")]
                s = v.get("scale", 1)
                p.scale = s if isinstance(s, list) else (s,) * 3
                for path in ("location", "rotation_euler", "scale"):
                    p.keyframe_insert(path, frame=frame)
                if n in choices:
                    p["drawing"] = choices[n].index(v["drawing"]) if "drawing" in v else 0
                    p.keyframe_insert('["drawing"]', frame=frame)
        for bag in (b for layer in act.layers for strip in layer.strips for b in strip.channelbags):
            for fc in bag.fcurves:
                for kp in fc.keyframe_points:
                    kp.interpolation = "CONSTANT" if "drawing" in fc.data_path else "BEZIER"
                    kp.handle_left_type = kp.handle_right_type = "AUTO_CLAMPED"
        act["frames"], act["fps"], act["loop"] = a["frames"], a.get("fps", 12), a.get("loop", True)
        act["mirror"] = a.get("mirror", False)  # rendered flipped left to right: the twin of a one-sided move
        momentum(rig, act)

    cam = bpy.data.objects.new("Sprite Camera", bpy.data.cameras.new("Sprite Camera"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location, cam.rotation_euler = (0, -ch.far * PX, 0), (math.pi / 2, 0, 0)
    cam.data.type, cam.data.angle = "PERSP", 2 * math.atan(max(ch.w, ch.h) / 2 / ch.far)
    cam.data.clip_start = 0.01
    sc.render.resolution_x, sc.render.resolution_y = ch.w, ch.h
    sc.view_settings.view_transform = "Standard"
    use_action(rig, bpy.data.actions[next(iter(ch.anims))])
    bpy.ops.wm.save_as_mainfile(filepath=str(ch.blend))


# ---------- momentum ----------

def burn_upwards(rig, name, x, fps, loop, most):
    n = len(x)
    x = np.concatenate([x[-2:], x, x[:2]]) if loop else np.pad(x, 2, "edge")
    speed = np.convolve((x[2:] - x[:-2]) / 2 * fps, [0.25, 0.5, 0.25], "valid")
    p = rig.pose.bones[name]
    for f, v in enumerate(speed):
        bpy.context.scene.frame_set(f)
        want = (Matrix.Rotation(-most * math.tanh(v / 500), 3, "Y") @ p.bone.matrix_local.to_3x3()).to_4x4()
        want.translation = p.matrix.translation
        p.matrix = want
        p.scale = (1, 1, 1)
        p.keyframe_insert("rotation_euler", frame=f)
        if loop and f == 0:
            p.keyframe_insert("rotation_euler", frame=n)  # for pictures between the last frame and the first
    p.location, p.rotation_euler = (0, 0, 0), (0, 0, 0)


def momentum(rig, act):
    """bones with a "spring" lag behind the body they hang on, swing past and settle; worked out for every frame"""
    springs = {p.name: json.loads(p["spring"]) for p in rig.pose.bones if "spring" in p}
    bag = act.layers[0].strips[0].channelbags[0]
    for fc in [fc for fc in bag.fcurves if any(f'"{n}"' in fc.data_path for n in springs)]:
        bag.fcurves.remove(fc)
    use_action(rig, act)
    n, fps, loop = int(act["frames"]), int(act["fps"]), bool(act["loop"])
    seen = {name: [] for name in springs}
    for f in range(n):
        bpy.context.scene.frame_set(f)
        for name in springs:
            m = rig.pose.bones[name].matrix
            seen[name].append([*(c / PX for c in m.translation), *m.col[1][:3]])
    for name, s in springs.items():
        if "upright" in s:  # a flame: always burns upwards on the screen and leans up to so many degrees behind the movement
            burn_upwards(rig, name, np.array(seen[name])[:, 0], fps, loop, math.radians(s["upright"]))
            continue
        a = np.array(seen[name])
        x, d, z, ux, ud, uz = a[:, 0], -a[:, 1], a[:, 2], a[:, 3], -a[:, 4], a[:, 5]  # d = towards the viewer
        roll = np.unwrap(np.arctan2(-ux, np.hypot(uz, ud) * np.where(uz < 0, -1, 1)))

        def accel(v):
            v = np.concatenate([v[-2:], v, v[:2]]) if loop else np.pad(v, 2, "edge")
            v = v[:-2] * 0.25 + v[1:-1] * 0.5 + v[2:] * 0.25
            return (v[:-2] - 2 * v[1:-1] + v[2:]) * fps ** 2

        ax, ad, az, turn = accel(x), accel(d), accel(z), accel(roll)
        side = -1 if s.get("hang") else 1  # does its weight hang below the joint or stand above it
        rx, rd, rz = side * ux, side * ud, side * uz
        gain, length, k, c = s.get("gain", 0.5), s.get("length", 25), s["stiff"], s.get("damp", 0.4)
        push = np.stack([(rz * ax - rx * az) / length * gain - turn * s.get("turn", 0.3), (rd * az - rz * ad) / length * gain], 1)
        rest = np.stack([-roll * s.get("fall", 0), np.zeros(n)], 1)
        ang, vel, top, steps = np.zeros(2), np.zeros(2), math.radians(s.get("limit", 10)), max(4, -(-240 // fps))
        for lap in range(5 if loop else 1):
            out = []
            for f in range(n):
                out.append(top * np.tanh(ang / top))
                for i in range(steps):
                    g = (f + 1) % n if loop else min(f + 1, n - 1)
                    t = i / steps
                    force = push[f] * (1 - t) + push[g] * t - k * k * (ang - rest[f]) - 2 * c * k * vel
                    vel = vel + force / fps / steps
                    ang = ang + vel / fps / steps
        p = rig.pose.bones[name]
        for f, (rot, pitch) in enumerate(out):
            p.rotation_euler = (pitch, 0, rot)
            p.keyframe_insert("rotation_euler", frame=f)
            if loop and f == 0:
                p.keyframe_insert("rotation_euler", frame=n)  # for pictures between the last frame and the first
        p.rotation_euler = (0, 0, 0)


# ---------- sprites ----------

def reset(rig):
    for p in rig.pose.bones:
        p.location, p.rotation_euler, p.scale = (0, 0, 0), (0, 0, 0), (1, 1, 1)
        if "drawing" in p:
            p["drawing"] = 0


def use_action(rig, act):
    reset(rig)
    rig.animation_data.action = act
    rig.animation_data.action_slot = act.slots[0]
    for fc in act.layers[0].strips[0].channelbags[0].fcurves:  # a thing that is put far out of the picture is gone at once, it does not fly there
        if fc.data_path.endswith("location"):
            for a, b in zip(fc.keyframe_points[:-1], fc.keyframe_points[1:]):
                if abs(a.co.y - b.co.y) > 1000 * PX:
                    a.interpolation = "CONSTANT"
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end, sc.render.fps = 0, int(act["frames"]) - 1, int(act["fps"])


def rubber(ch, co):
    """the "squash" bone deforms the finished pose as if it were rubber: its scale squashes and stretches everything from the
    ground up, its rot curves the body sideways (the angle is reached at the top of the cell). Not visible in the viewport."""
    p = bpy.data.objects["Rig"].pose.bones[ch.cfg["squash"]]
    foot, top = p.bone.head_local, (ch.oy + ch.cfg["bones"][ch.cfg["squash"]]["at"][1]) * PX
    x, z = (co[:, 0] - foot.x) * p.scale[0], (co[:, 2] - foot.z) * p.scale[1]
    curve = p.rotation_euler[2] / top
    if abs(curve) > 1e-6:
        ang = np.clip(z, 0, None) * curve
        x, z = x * np.cos(ang) - (1 - np.cos(ang)) / curve, np.where(z > 0, np.sin(ang) / curve, z) + x * np.sin(ang)
    co[:, 0], co[:, 2] = x + foot.x, z + foot.z
    if VIEW:  # from the side his depth is what shows as width
        co[:, 1] *= p.scale[0]
    return co


def turned(ch, co, k=None):
    """points of the scene as seen when he is turned: right and up on the picture, nearness (all in pixels)"""
    near = -co[:, 1] / PX
    k = np.clip(ch.far / np.maximum(ch.far - near, 1), 0, 1.6) if k is None else k
    t, x = math.radians(VIEW), co[:, 0] / PX * k - ch.mid
    up = co[:, 2] / PX * (1 if ch.cfg.get("level") else k)  # "level": the floor is a straight line, for a body that ends up flat on it
    return np.stack([x * math.cos(t) + near * math.sin(t) + ch.mid, up, near * math.cos(t) - x * math.sin(t)], 1)


def limb(ch, ob):
    """a drawn piece of an arm, laid flat between its two joints as they are seen from this side -> right, up, nearness"""
    global VIEW
    rig, (a, b, end, *keep) = bpy.data.objects["Rig"], json.loads(ob["limb"])
    co = np.empty(len(ob.data.vertices) * 3, np.float32)
    ob.data.vertices.foreach_get("co", co)
    now = turned(ch, np.array([rig.pose.bones[a].head, rig.pose.bones[b].head]))
    seen, VIEW = VIEW, 0
    rest, p = turned(ch, np.array([rig.data.bones[a].head_local, rig.data.bones[b].head_local])), turned(ch, co.reshape(-1, 3))
    VIEW = seen
    u, v = rest[1, :2] - rest[0, :2], now[1, :2] - now[0, :2]
    long, size = np.hypot(*u), max(np.hypot(*v), 1)
    u, v = u / long, v / size
    along, across = (p[:, :2] - rest[0, :2]) @ u, (p[:, :2] - rest[0, :2]) @ (-u[1], u[0])
    if abs(seen) > 90 and not keep:  # the other side of the arm
        across = -across
    f = np.clip(along / long, 0, 1)
    if end:  # the hand goes on from the wrist
        at = now[1, :2] + (along - long)[:, None] * v
    else:
        fit = max(size / long, 0.15 if keep == [2] else 0.6)  # 2 = a weapon: it may point straight at the viewer
        at = now[:, :2].mean(0) + ((along - long / 2) * fit)[:, None] * v
    at = at + across[:, None] * np.array((-v[1], v[0]))
    return np.column_stack([at, now[0, 2] + (now[1, 2] - now[0, 2]) * f + p[:, 2] - rest[:, 2].mean()])


def leg(ch, ob):
    """a leg from the sides, bent at the knee: when it reaches further it gets longer but not wider, as the bones would make it"""
    global VIEW
    bones, (a, b, top, low) = bpy.data.objects["Rig"].pose.bones, json.loads(ob["leg"])
    co = np.empty(len(ob.data.vertices) * 3, np.float32)
    ob.data.vertices.foreach_get("co", co)
    now = turned(ch, np.array([bones[a].head, bones[b].head, bones[b].tail]))
    seen, VIEW = VIEW, int(ob.get("face", 0))
    rest, p = turned(ch, np.array([bones[a].bone.head_local, bones[b].bone.head_local, bones[b].bone.tail_local])), turned(ch, co.reshape(-1, 3))
    turn = abs(seen) > 90 and not VIEW  # a front drawing seen from behind
    VIEW = seen
    out = []
    for i in (0, 1):
        u, v = rest[i + 1, :2] - rest[i, :2], now[i + 1, :2] - now[i, :2]
        long, size = np.hypot(*u), max(np.hypot(*v), 1)
        u, v = u / long, v / size
        along, across = (p[:, :2] - rest[i, :2]) @ u * max(size / long, 0.6), (p[:, :2] - rest[i, :2]) @ (-u[1], u[0]) * (-1 if turn else 1)
        at = now[i, :2] + along[:, None] * v + across[:, None] * np.array((-v[1], v[0]))
        out.append(np.column_stack([at, now[i, 2] + (now[i + 1, 2] - now[i, 2]) * np.clip(along / size, 0, 1) + p[:, 2] - rest[:, 2].mean()]))
    y = ch.cfg["bones"][b]["at"][1] + rest[1, 1] - p[:, 1]  # where it is in the drawing, as in "blend"
    f = np.clip((y - top) / (low - top), 0, 1)[:, None]
    return out[0] * (1 - f) + out[1] * f


def flat(ch, ob):
    """a drawing that turns like a picture on its joint, however his head is turned: a nod or a spin never shows it from its thin edge"""
    name = json.loads(ob["flat"])
    exact = isinstance(name, list)  # ["head"]: a nod shows from the side, less from half way; "head": as much from both
    b = bpy.data.objects["Rig"].pose.bones[name[0] if exact else name]
    co = np.empty(len(ob.data.vertices) * 3, np.float32)
    ob.data.vertices.foreach_get("co", co)
    now, rest, p = turned(ch, np.array([b.head]))[0], turned(ch, np.array([b.bone.head_local]))[0], turned(ch, co.reshape(-1, 3))
    axis, a = (b.matrix.to_3x3() @ b.bone.matrix_local.to_3x3().inverted()).to_quaternion().to_axis_angle()
    a *= -axis.y * (1 if abs(VIEW) < 180 else -1) - (axis.x if 0 < abs(VIEW) < 180 else 0) if not exact else -axis.y * math.cos(math.radians(VIEW)) - axis.x * math.sin(math.radians(VIEW))
    x, y = p[:, 0] - rest[0], p[:, 1] - rest[1]
    return np.column_stack([now[0] + x * math.cos(a) - y * math.sin(a), now[1] + x * math.sin(a) + y * math.cos(a), now[2] + p[:, 2] - rest[2]])


def splat(ch, obs, deps):
    """z-buffer of one outline group at SS x resolution -> colour index (-1 = empty), nearness, and the sprite pixel where
    these two arrays start: they only cover what is drawn"""
    W, H = ch.w * SS, ch.h * SS
    cells, zs, cols = [], [], []
    for ob in obs:
        ev = ob.evaluated_get(deps)
        me = ev.to_mesh()
        co = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", co)
        mw = np.array(ev.matrix_world)
        co = co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
        if "squash" in ch.cfg and ob.get("rubber", True):
            co = rubber(ch, co)
        idx = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get("vertex_index", idx)
        c = np.empty(len(me.loops) * 4, np.float32)
        me.color_attributes["Pixels"].data.foreach_get("color_srgb", c)
        ev.to_mesh_clear()
        c = np.round(c.reshape(-1, 4)[::4, :3] * 255).astype(int)
        near = -co[:, 1] / PX
        k = ch.far / np.maximum(ch.far - near, 1)
        if VIEW:  # where everything is seen from the front, turned around the middle of the body: feet stay on the same rows
            k = None
            if ob.get("stiff"):  # a long blade that points forward must not be bent by the perspective
                k = ch.far / (ch.far + bpy.data.objects["Rig"].pose.bones[json.loads(ob["stiff"])].head.y / PX)
            p = limb(ch, ob) if ob.get("limb") else leg(ch, ob) if ob.get("leg") else flat(ch, ob) if ob.get("flat") else turned(ch, co, k)
            co, near, k = np.stack([p[:, 0] * PX, co[:, 1], p[:, 1] * PX], 1), p[:, 2], 1
            if ob.get("cloth"):  # a long robe is heaped on the floor instead of hanging through it
                low = (ch.h / 2 - ch.oy - ch.cfg["bones"]["master"]["at"][1] + 10) * PX
                co[:, 2] = np.where(co[:, 2] < low, low - 14 * PX * np.tanh((low - co[:, 2]) / (14 * PX)), co[:, 2])
        scr = np.stack([(co[:, 0] / PX * k + ch.w / 2) * SS, (ch.h / 2 - co[:, 2] / PX * k) * SS, near], 1)
        q = scr[idx].reshape(-1, 4, 3)
        low, high = q[..., :2].min(1), q[..., :2].max(1)
        seen = (high >= 0).all(1) & (low[:, 0] < W) & (low[:, 1] < H)  # faces outside the picture cost time for nothing
        q, c = q[seen], c[seen]
        ci = ((c[:, None] - ch.palette[None].astype(int)) ** 2).sum(2).argmin(1)
        size = np.ceil((q[..., :2].max(1) - q[..., :2].min(1)).max(1)).astype(int) + 1
        across, along = (np.ceil(np.maximum(*(np.abs(q[:, i, :2] - q[:, j, :2]).max(1) for i, j in pairs))).astype(int) + 1
                         for pairs in (((0, 3), (1, 2)), ((0, 1), (3, 2))))
        across, along = np.where(size > 40, across, size), np.where(size > 40, along, size)  # long narrow faces of sleeves close to the camera
        for na, nb in np.unique(np.stack([across, along], 1), axis=0):
            n = na * nb
            f = (across == na) & (along == nb)
            a, b = (g.ravel()[None, :, None] for g in np.meshgrid((np.arange(na) + 0.5) / na, (np.arange(nb) + 0.5) / nb))
            p = q[f][:, None]
            pts = (p[:, :, 0] * (1 - a) + p[:, :, 3] * a) * (1 - b) + (p[:, :, 1] * (1 - a) + p[:, :, 2] * a) * b
            x, y = np.floor(pts[..., 0]).astype(int).ravel(), np.floor(pts[..., 1]).astype(int).ravel()
            ok = (x >= 0) & (x < W) & (y >= 0) & (y < H)
            cells.append(np.stack([x[ok], y[ok]]).astype(np.int32))
            zs.append(pts[..., 2].ravel()[ok])
            cols.append(np.repeat(ci[f], n)[ok])
    if not cells or not sum(len(z) for z in zs):
        return np.full((SS, SS), -1), np.full((SS, SS), -np.inf), (0, 0)
    (x, y), zs, cols = np.concatenate(cells, 1), np.concatenate(zs), np.concatenate(cols)
    x0, y0 = x.min() // SS, y.min() // SS
    W, H = (x.max() // SS + 1 - x0) * SS, (y.max() // SS + 1 - y0) * SS
    cells = (y - y0 * SS).astype(np.int64) * W + x - x0 * SS
    order = np.argsort(zs, kind="stable")
    col, z = np.full(W * H, -1), np.full(W * H, -np.inf)
    col[cells[order]], z[cells[order]] = cols[order], zs[order]
    return col.reshape(H, W), z.reshape(H, W), (y0, x0)


def blocks(a, h, w):
    return a.reshape(h, SS, w, SS).transpose(0, 2, 1, 3).reshape(h * w, SS * SS)


def layer(ch, col, z, start, width):
    """one outline group at sprite resolution: colour index, nearness, and its own clean outline"""
    full = (ch.h, ch.w)
    if not (col >= 0).any():
        return np.zeros(full, int), np.full(full, -np.inf), np.full(full, -np.inf)
    box, pad = [], []
    for s, n, size in zip(start, col.shape, full):  # some room for the outline
        a, b = max(s - 6, 0), min(s + n // SS + 6, size)
        box.append(slice(a, b))
        pad.append(((s - a + 2) * SS, (b - s + 2) * SS - n))
    box = tuple(box)
    col, z = np.pad(col, pad, constant_values=-1), np.pad(z, pad, constant_values=-np.inf)
    h, w = (s // SS for s in col.shape)
    cov = (col >= 0).astype(np.float32)
    kern = np.exp(-0.5 * (np.arange(-5, 6) / 1.9) ** 2)  # rounds off pixel steps left by rotation
    kern /= kern.sum()
    for ax in (0, 1):
        cov = sum(k * np.roll(cov, i - 5, ax) for i, k in enumerate(kern))
    solid = blocks(cov, h, w).mean(1).reshape(h, w) > 0.5
    n = len(ch.palette)
    b = blocks(col, h, w).ravel()
    rows = np.repeat(np.arange(h * w), SS * SS)[b >= 0]
    weight = np.ones(SS * SS)
    weight[SS // 2 * SS + SS // 2] = SS * SS  # the centre sample decides, so 1px details like stitches survive
    weight = np.tile(weight, h * w)
    votes = np.bincount(rows * n + b[b >= 0], weight[b >= 0], minlength=h * w * n).reshape(h, w, n)
    zmax = blocks(z, h, w).max(1).reshape(h, w)
    for _ in range(2):  # pixels gained by rounding take their neighbours' colour
        empty = votes.sum(2) == 0
        if not (empty & solid).any():
            break
        votes = np.where(empty[..., None], sum(np.roll(votes, d, (0, 1)) for d in RING), votes)
        zmax = np.where(np.isinf(zmax), np.maximum.reduce([shift(zmax, *d, -np.inf) for d in RING]), zmax)
    zi = np.where(solid, zmax, -np.inf)
    zo = zi
    for i in range(width):
        zo = np.maximum.reduce([zo] + [shift(zo, *d, -np.inf) for d in (CROSS if i % 2 == 0 else RING)])
    result = []
    for a, empty in ((votes.argmax(2), 0), (zi, -np.inf), (np.where(solid, -np.inf, zo), -np.inf)):
        out = np.full(full, empty, a.dtype)
        out[box] = a[2:-2, 2:-2]
        result.append(out)
    return result


def sprite(ch, deps):
    """one frame; when the whole body falls over he twists while falling, so that he lies across the picture from every side"""
    global VIEW
    seen, fall = VIEW, min(abs(math.degrees(bpy.data.objects["Rig"].pose.bones["master"].rotation_euler[2])) / 40, 1)
    end = 0 if abs(seen) <= 90 else math.copysign(180, seen)
    VIEW = seen + (end - seen) * fall * fall * (3 - 2 * fall)
    try:
        return drawn(ch, deps, round(VIEW / 45) * 45)
    finally:
        VIEW = seen


def drawn(ch, deps, side):
    rig, groups = bpy.data.objects["Rig"], {}
    for ob in bpy.data.objects:
        if "group" in ob and (not len(ob.get("views", [])) or side in list(ob["views"])) and ("drawing" not in ob or ob["drawing"] == rig.pose.bones[ob["switch"]]["drawing"]):
            groups.setdefault(ob["group"], []).append(ob)
    best = np.full((ch.h, ch.w), -np.inf)
    out = np.zeros((ch.h, ch.w, 4), np.uint8)
    done = {}
    for name, obs in groups.items():
        done[name] = layer(ch, *splat(ch, obs, deps), obs[0].get("outline", ch.cfg.get("outline", 2)))
    for name, (col, zi, zo) in done.items():
        for cloth in covers(ch, name):
            if cloth in done:
                zi, zo = (np.where(np.maximum(done[cloth][1], done[cloth][2]) > -np.inf, -np.inf, z) for z in (zi, zo))
        for z, rgb in ((zo, np.zeros((ch.h, ch.w, 3), np.uint8)), (zi, ch.palette[col])):
            front = z > best
            out[front, :3], out[front, 3] = rgb[front], 255
            best = np.maximum(best, z)
    gaps = out[..., 3] == 0
    outside = np.zeros_like(gaps)
    outside[0], outside[-1], outside[:, 0], outside[:, -1] = True, True, True, True
    outside = flood(outside & gaps, gaps)
    pinholes = gaps & ~outside & ~grow(grow(gaps & ~outside & ~grow(~(gaps & ~outside)), 1))
    out[pinholes] = [0, 0, 0, 255]  # slits of 1-2px between an arm and the body read as outline
    return out


def covers(ch, group):
    """the clothes that a leg can never be in front of, seen from the sides: "over" of the character"""
    return ch.cfg.get("over", {}).get(group, []) if VIEW else []


def view_pose(ch, rig, act, view):
    """small changes of the pose for one side, so that a torch does not seem to grow out of his hat or a hand to cover his face.
    "view_pose": {"90": [{"bone": "hand", "move": [0, 0, 40], "pitch": 10, ...}]}. A rule holds for all moves, or for "anims", or not for "not".
    "like": ["idle", 0] = the more the bone is as in that frame, the more it holds ("within": degrees, pixels); "clamp": {"yaw": 14} = no further than that"""
    curves = {(fc.data_path, fc.array_index): fc for fc in act.layers[0].strips[0].channelbags[0].fcurves}
    flip, turns = -1 if act.get("mirror") else 1, ("pitch", "yaw", "rot")
    done, rules = [], ch.cfg.get("view_pose", {}).get(str(view), [])
    for rule in rules:  # the poses to compare with, before any of them is changed
        if "like" in rule and "ref" not in rule:
            (anim, frame), at = rule["like"], f'pose.bones["{rule["bone"]}"].'
            bag = bpy.data.actions[anim].layers[0].strips[0].channelbags[0].fcurves
            rule["ref"] = [next(c for c in bag if c.data_path == at + path and c.array_index == i).evaluate(frame) for path in ("location", "rotation_euler") for i in range(3)]
    for rule in rules:
        if rule.get("anims") and act.name not in rule["anims"] or act.name in rule.get("not", []):
            continue
        at = f'pose.bones["{rule["bone"]}"].'
        loc, rot = ([curves[at + path, i] for i in range(3)] for path in ("location", "rotation_euler"))
        times = [k.co.x for k in rot[0].keyframe_points]
        now = np.array([[c.evaluate(t) for c in loc + rot] for t in times])
        share = (np.abs(now[:, :3]) < 1000 * PX).all(1).astype(float)  # not for things that are hidden far away
        if "like" in rule:
            ref = np.array(rule["ref"])
            degrees, pixels = rule.get("within", [80, 80])
            off = np.hypot(np.degrees(np.linalg.norm(now[:, 3:] - ref[3:], axis=1)) / degrees, np.linalg.norm(now[:, :3] - ref[:3], axis=1) / PX / pixels)
            share *= np.clip(1.5 * (1 - off), 0, 1)
        x, y, z = rule.get("move", [0, 0, 0])
        for c, d in zip(loc + rot, [x * flip * PX, y * PX, z * PX] + [math.radians(rule.get(t, 0)) * (1 if t == "pitch" else flip) for t in turns]):
            done.append((c, [d * s for s in share], None))
        for c, t in zip(rot, turns):
            if t in rule.get("clamp", {}):
                done.append((c, None, math.radians(rule["clamp"][t])))
    for c, more, most in done:  # all rules look at the pose as it was
        for i, k in enumerate(c.keyframe_points):
            k.co.y = k.co.y + more[i] if more else min(max(k.co.y, -most), most)
        c.update()


def pictures(ch):
    """how many pictures are drawn for every frame of motions.json: 2 turns 30 fps into 60 without touching poses, lengths or springs"""
    return ch.cfg.get("pictures", 1)


def render(ch, only=()):
    global VIEW
    view = VIEW
    sc, rig = bpy.context.scene, bpy.data.objects["Rig"]
    for ob in bpy.data.objects:  # drawings are chosen per frame below; hidden ones would not be evaluated
        if "drawing" in ob:
            ob.driver_remove("hide_viewport")
            ob.hide_viewport = False
    acts = [bpy.data.actions[n] for n in ch.anims if n in bpy.data.actions]
    acts += [a for a in bpy.data.actions if a.name not in ch.anims and "frames" in a]
    for act in acts:
        if only and act.name not in only:
            continue
        VIEW = -view if act.get("mirror") else view  # the twin of a one-sided move is seen from the other side, then flipped
        for name, share in ch.cfg.get("view_yaw", {}).get(f"{act.name}@{view}", {}).items():  # a swing that this side would hide behind the body
            for fc in act.layers[0].strips[0].channelbags[0].fcurves:
                if fc.data_path == f'pose.bones["{name}"].rotation_euler' and fc.array_index == 1:
                    for kp in fc.keyframe_points:
                        kp.co.y *= share
                    fc.update()
        view_pose(ch, rig, act, view)
        momentum(rig, act)  # again, in case the motion was changed by hand
        use_action(rig, act)
        most, more = int(act["frames"]) - (0 if act["loop"] else 1), pictures(ch)
        shown = [min(i / more, most) for i in range(int(act["frames"]) * more)]
        n = len(shown)
        cols = columns(n, ch.w)
        sheet = np.zeros((ch.h * -(-n // cols), ch.w * cols, 4), np.uint8)
        for f, moment in enumerate(shown):
            sc.frame_set(int(moment), subframe=moment % 1)
            sp = sprite(ch, bpy.context.evaluated_depsgraph_get())
            if act.get("mirror"):
                sp = sp[:, ::-1]
            y, x = f // cols * ch.h, f % cols * ch.w
            sheet[y:y + ch.h, x:x + ch.w] = sp
            note, m = "", sp[..., 3] > 0
            if m[0].any() or m[-1].any() or m[:, 0].any() or m[:, -1].any():
                note += "  touches the cell edge"
            for p in rig.pose.bones:
                for k in p.constraints:
                    gap = (p.tail - rig.pose.bones[k.subtarget].head).length / PX
                    if gap > 3:
                        note += f"  {p.name} misses {k.subtarget} by {gap:.0f}px"
            if note:
                print(f"{act.name} {f}{note}")
        if ch.cfg.get("overlay"):  # a layer on top of the base character: only the pixels that the paint sheet changed
            clean = np.round(read_image(ch.path.with_name(f"{Path(ch.cfg['base']).stem}_{act.name}{f'@{view}' if view else ''}.png")) * 255).astype(np.uint8)
            sheet[(sheet == clean).all(2)] = 0
        out = ch.path.with_name(f"{ch.path.stem}_{act.name}{f'@{view}' if view else ''}.png")
        write_png(out, sheet)
        print(f"saved {out.name}: {n} frames at {int(act['fps']) * pictures(ch)} fps, {cols} per row, {sheet.shape[1]}x{sheet.shape[0]}", flush=True)
    if not view:
        preview(ch, acts)


def preview(ch, acts):
    css, body = "", ""
    for i, act in enumerate(acts):
        png = ch.path.with_name(f"{ch.path.stem}_{act.name}.png")
        if not png.exists():
            continue
        more, a = pictures(ch), ch.anims.get(act.name, {})
        n, fps = int(act["frames"]) * more, int(act["fps"]) * more
        order, cols = list(range(n)), columns(n, ch.w)
        if "repeat" in a:  # an opening, then a part that repeats
            start, times = a["repeat"]
            order = order[:start * more] + order[start * more:] * times
        elif not a.get("loop", True):
            order += [n - 1] * round(fps * 0.7)  # rest before repeating
        total = len(order)
        steps = "".join(f"{100 * j / total:.3f}%{{background-position:{-(f % cols) * ch.w}px {-(f // cols) * ch.h}px}}"
                        for j, f in enumerate(order + order[-1:]))
        css += (f"@keyframes a{i}{{{steps}}}.a{i}{{animation:a{i} {total / fps:.3f}s step-end infinite;"
                f"background-image:url(data:image/png;base64,{base64.b64encode(png.read_bytes()).decode()})}}")
        body += f"<figure><div class='s a{i}'></div><figcaption>{act.name} - {n} frames, {fps} fps</figcaption></figure>"
    ch.path.with_name(ch.path.stem + "_preview.html").write_text(
        f"<!DOCTYPE html><meta charset=utf-8><title>{ch.path.stem}</title><style>body{{background:#4a5a4e;color:#fff;"
        f"font:16px sans-serif;display:flex;flex-wrap:wrap;gap:8px;margin:12px}}figure{{margin:0;text-align:center}}"
        f".s{{width:{ch.w}px;height:{ch.h}px;image-rendering:pixelated}}{css}</style>{body}", "utf-8")


def grid(ch):
    k = 6
    solid, rgb = ch.cell(ch.cfg.get("frame", [0, 0]))
    v = np.where(solid[..., None], rgb, np.uint8([140, 190, 140])).repeat(k, 0).repeat(k, 1)
    for i in range(0, ch.h, 10):
        v[i * k] = [255, 0, 255] if i % 50 == 0 else [200, 120, 200]
    for i in range(0, ch.w, 10):
        v[:, i * k] = [255, 0, 255] if i % 50 == 0 else [200, 120, 200]
    out = ch.path.with_name(ch.path.stem + "_grid.png")
    write_png(out, np.dstack([v, np.full(v.shape[:2], 255, np.uint8)]))
    print("saved", out, "- strong lines every 50 px, thin every 10, from the top left of the cell")


def main():
    mode, path, *only = sys.argv[sys.argv.index("--") + 1:]
    global VIEW
    for o in [o for o in only if o.startswith("view=")]:
        only.remove(o)
        VIEW = int(o[5:])
    ch = Character(path)
    if VIEW:
        ch.w += 160  # room for a weapon that points forward
    if mode == "grid":
        return grid(ch)
    if mode == "build":
        build(ch)
    elif mode == "render":
        bpy.ops.wm.open_mainfile(filepath=str(ch.blend))
    else:
        raise SystemExit("use grid, build or render")
    render(ch, only)


if __name__ == "__main__":
    main()
