"""2D character -> 3D cut-out rig -> animated sprite sheet. Runs inside Blender; see README.md.

blender -b --factory-startup -P animate.py -- grid   character.json   enlarged art with coordinates, for tracing parts
blender -b --factory-startup -P animate.py -- build  character.json   build the rig (.blend) and render the sheet
blender -b --factory-startup -P animate.py -- render character.json   render again from the .blend you edited
"""
import base64, json, math, sys, tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from convert import PROJECT, read_image, write_png

PX = 0.01   # Blender units per sprite pixel
SS = 5      # every sprite pixel is voted on by SS x SS rendered samples
DARK = 0.16  # brightest channel of an outline pixel


class Character:
    def __init__(self, path):
        self.path = Path(path).resolve()
        self.cfg = json.loads(self.path.read_text(encoding="utf-8"))
        self.blend = self.path.with_suffix(".blend")
        sheet = read_image(PROJECT / self.cfg["image"])
        self.w, self.h = self.cfg["cell"]
        col, row = self.cfg.get("frame", [0, 0])
        a = sheet[row * self.h:(row + 1) * self.h, col * self.w:(col + 1) * self.w]
        self.ox, self.oy = self.cfg.get("origin", [0, 0])
        self.solid = a[..., 3] > 0.5
        self.rgb = np.round(a[..., :3] * 255).astype(np.uint8)
        self.palette = np.unique(np.vstack([self.rgb[self.solid], [[0, 0, 0]]]), axis=0)
        self.far = self.cfg.get("camera", 450)  # camera distance in pixels; smaller = stronger perspective
        self.anims = json.loads((self.path.parent / self.cfg["animations"]).read_text(encoding="utf-8"))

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

    def part(self, spec):
        """pixels of one body part, with the areas hidden behind other parts painted in"""
        area = self.polygon(spec["area"])
        if "under" not in spec and "refill" not in spec:
            return area & self.solid, self.rgb
        hidden = np.zeros_like(self.solid)
        for name in spec.get("under", []):
            hidden = hidden | (self.polygon(self.cfg["parts"][name]["area"]) & self.solid)
        dark = self.rgb.max(2) < DARK * 255
        hidden |= grow(hidden & self.solid, 2) & dark
        for pts in spec.get("refill", []):
            hidden |= self.polygon(pts)
        area &= self.solid | hidden
        rgb, good = self.rgb.copy(), area & ~hidden & ~dark
        cols = np.where(good.any(0))[0]
        if not len(cols):
            raise SystemExit("nothing visible to paint from: " + str(spec["area"]))
        for y, x in zip(*np.where(area & hidden)):
            ys = np.where(good[:, cols[np.abs(cols - x).argmin()]])[0]
            below = ys[ys > y]
            rgb[y, x] = self.rgb[below[0] if len(below) else ys[-1], cols[np.abs(cols - x).argmin()]]
        rgb[area & hidden & grow(~area, 2)] = 0
        return area, rgb


def grow(m, n):
    for _ in range(n):
        p = np.pad(m, 1)
        m = m | p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    return m


def largest(m):
    """drop loose specks: keep only the biggest connected piece"""
    left, best = m.copy(), np.zeros_like(m)
    while left.any():
        piece = np.zeros_like(m)
        piece[tuple(np.argwhere(left)[0])] = True
        while True:
            more = grow(piece, 1) & left
            if more.sum() == piece.sum():
                break
            piece = more
        left &= ~piece
        if piece.sum() > best.sum():
            best = piece
    return best


# ---------- rig ----------

def build_mesh(ch, name, spec, material):
    mask, rgb = ch.part(spec)
    mask = largest(mask)
    thick = spec.get("thickness", 5)
    inside, dist = mask.copy(), np.zeros(mask.shape)
    for _ in range(thick + 2):
        dist += inside
        inside = inside & ~grow(~inside, 1)
    ys, xs = np.where(mask)
    # corner height: lowest neighbouring pixel, so the relief closes at the silhouette
    d = np.pad(dist, 1)
    corner = np.minimum(np.minimum(d[:-1, :-1], d[1:, :-1]), np.minimum(d[:-1, 1:], d[1:, 1:]))
    # the 2px drawn outline stays nearly flat, so it does not turn into a black wall when a part tilts
    rim = np.minimum(corner, 2) / 2
    bulge = rim + (thick - 1) * np.sqrt(1 - (1 - np.maximum(corner - 2, 0) / thick) ** 2)
    src_x, src_y, dst_x, dst_y = spec.get("mirror", [0, 0, 0, 0])
    verts, faces, colors, index = [], [], [], {}

    def vert(x, y, side):
        h = bulge[y, x]
        key = (x, y, side if h else 0)
        if key not in index:
            px, py = x - ch.ox, y - ch.oy
            if "mirror" in spec:
                px, py = dst_x + src_x - px, dst_y + py - src_y
            index[key] = len(verts)
            verts.append(ch.world((px, py), spec["depth"] + side * h))
        return index[key]

    for side in (1, -1):
        for y, x in zip(ys, xs):
            f = [vert(x, y, side), vert(x, y + 1, side), vert(x + 1, y + 1, side), vert(x + 1, y, side)]
            if side < 0 and len({index.get((x + i, y + j, 0)) for i in (0, 1) for j in (0, 1)} - {None}) == 4:
                continue  # flat pixel, already closed by the front
            faces.append(f if side > 0 else f[::-1])
            colors.append(rgb[y, x])
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    attr = me.color_attributes.new("Pixels", "BYTE_COLOR", "CORNER")
    c = np.ones((len(faces) * 4, 4), np.float32)
    c[:, :3] = np.repeat(np.array(colors, np.float32) / 255, 4, axis=0)
    attr.data.foreach_set("color_srgb", c.ravel())
    me.color_attributes.active_color = attr
    me.materials.append(material)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def build(ch):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    data = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", data)
    sc.collection.objects.link(rig)
    rig.show_in_front = True
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    bones = ch.cfg["bones"]
    for name, b in bones.items():
        e = data.edit_bones.new(name)
        e.head = ch.world(b["at"])
        # control bones point straight up: local X = right, Y = up, Z = towards the camera
        e.tail = ch.world(b["to"]) if "to" in b else e.head + Vector((0, 0, 12 * PX))
        e.align_roll(Vector((0, -1, 0)))
        if "parent" in b:
            e.parent = data.edit_bones[b["parent"]]
    bpy.ops.object.mode_set(mode="POSE")
    for name, b in bones.items():
        p = rig.pose.bones[name]
        p.rotation_mode = "XYZ"
        if "to" in b:
            p.ik_stretch = b.get("stretch", 0.1)
        if "reach" in b:
            k = p.constraints.new("IK")
            k.target, k.subtarget, k.chain_count, k.iterations = rig, b["reach"], 2, 500
    bpy.ops.object.mode_set(mode="OBJECT")

    mat = bpy.data.materials.new("Pixels")  # unlit, so the Material Preview shows the drawn colours
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    col, em, out = (nt.nodes.new("ShaderNode" + t) for t in ("VertexColor", "Emission", "OutputMaterial"))
    nt.links.new(col.outputs[0], em.inputs[0])
    nt.links.new(em.outputs[0], out.inputs[0])
    for name, spec in ch.cfg["parts"].items():
        ob = build_mesh(ch, name, spec, mat)
        ob.parent, ob.parent_type, ob.parent_bone = rig, "BONE", spec["bone"]
        # bone parenting is relative to the bone's tail
        b = data.bones[spec["bone"]]
        m = b.matrix_local.copy()
        m.translation = b.tail_local
        ob.matrix_parent_inverse = m.inverted()

    controls = [n for n, b in bones.items() if "to" not in b]
    rig.animation_data_create()
    for anim, a in ch.anims.items():
        for p in rig.pose.bones:
            p.location, p.rotation_euler, p.scale = (0, 0, 0), (0, 0, 0), (1, 1, 1)
        act = bpy.data.actions.new(anim)
        act.use_fake_user = True
        rig.animation_data.action = act
        for frame, pose in sorted(a["keys"].items(), key=lambda kv: float(kv[0])):
            unknown = set(pose) - set(controls)
            if unknown:
                raise SystemExit(f"{anim} frame {frame}: unknown control bones {sorted(unknown)}")
            for n in (controls if float(frame) == 0 else pose):
                v, p = pose.get(n, {}), rig.pose.bones[n]
                x, y, z = (list(v.get("move", [0, 0])) + [0])[:3]
                p.location = (x * PX, y * PX, z * PX)
                p.rotation_euler = [math.radians(v.get(k, 0)) for k in ("pitch", "yaw", "rot")]
                p.scale = (v.get("scale", 1),) * 3
                for path in ("location", "rotation_euler", "scale"):
                    p.keyframe_insert(path, frame=float(frame))
        act["frames"] = a["frames"]
    sc.render.fps = 10

    cam = bpy.data.objects.new("Sprite Camera", bpy.data.cameras.new("Sprite Camera"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location, cam.rotation_euler = (0, -ch.far * PX, 0), (math.pi / 2, 0, 0)
    cam.data.type, cam.data.angle = "PERSP", 2 * math.atan(max(ch.w, ch.h) / 2 / ch.far)
    cam.data.clip_start = 0.01
    r = sc.render
    r.engine = "BLENDER_WORKBENCH"
    r.resolution_x, r.resolution_y, r.resolution_percentage = ch.w * SS, ch.h * SS, 100
    r.film_transparent = True
    r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGBA"
    s = sc.display.shading
    s.light, s.color_type, s.show_cavity, s.show_shadows = "FLAT", "VERTEX", False, False
    sc.display.render_aa = "OFF"
    sc.view_settings.view_transform = "Standard"
    use_action(rig, bpy.data.actions[next(iter(ch.anims))])
    bpy.ops.wm.save_as_mainfile(filepath=str(ch.blend))


# ---------- sprites ----------

def use_action(rig, act):
    for p in rig.pose.bones:
        p.location, p.rotation_euler, p.scale = (0, 0, 0), (0, 0, 0), (1, 1, 1)
    rig.animation_data.action = act
    rig.animation_data.action_slot = act.slots[0]
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, int(act["frames"]) - 1


def to_sprite(ch, a):
    """majority vote per sprite pixel, using only colours from the drawing"""
    flat = np.round(a[..., :3] * 255).astype(np.int64)
    code = np.where(a[..., 3] > 0.5, flat[..., 0] << 16 | flat[..., 1] << 8 | flat[..., 2], -1)
    uniq, inv = np.unique(code, return_inverse=True)
    rgb = np.stack([uniq >> 16 & 255, uniq >> 8 & 255, uniq & 255], 1)
    near = ((rgb[:, None] - ch.palette[None].astype(np.int64)) ** 2).sum(2).argmin(1) + 1
    near[uniq < 0] = 0
    idx = near[inv.reshape(code.shape)]
    blocks = idx.reshape(ch.h, SS, ch.w, SS).transpose(0, 2, 1, 3).reshape(ch.h * ch.w, SS * SS)
    n = len(ch.palette) + 1
    votes = np.bincount((blocks + np.arange(len(blocks))[:, None] * n).ravel(), minlength=len(blocks) * n).reshape(-1, n)
    solid = votes[:, 0] * 2 < SS * SS
    votes[:, 0] = 0
    out = np.zeros((ch.h * ch.w, 4), np.uint8)
    out[solid, :3], out[solid, 3] = ch.palette[votes.argmax(1) - 1][solid], 255
    out = out.reshape(ch.h, ch.w, 4)
    m = out[..., 3] > 0  # close the outline where a moving joint exposed a cut
    out[m & grow(~m, 1) & (out[..., :3].max(2) >= DARK * 255), :3] = 0
    return out


def render(ch):
    sc, rig = bpy.context.scene, bpy.data.objects["Rig"]
    acts = [bpy.data.actions[n] for n in ch.anims if n in bpy.data.actions]
    acts += [a for a in bpy.data.actions if a.name not in ch.anims and "frames" in a]
    cols = max(int(a["frames"]) for a in acts)
    sheet = np.zeros((ch.h * len(acts), ch.w * cols, 4), np.uint8)
    with tempfile.TemporaryDirectory() as tmp:
        for row, act in enumerate(acts):
            use_action(rig, act)
            for f in range(int(act["frames"])):
                sc.frame_set(f)
                sc.render.filepath = str(Path(tmp) / "f.png")
                bpy.ops.render.render(write_still=True)
                sp = to_sprite(ch, read_image(sc.render.filepath))
                sheet[row * ch.h:(row + 1) * ch.h, f * ch.w:(f + 1) * ch.w] = sp
                note = ""
                m = sp[..., 3] > 0
                if m[0].any() or m[-1].any() or m[:, 0].any() or m[:, -1].any():
                    note += "  touches the cell edge"
                for p in rig.pose.bones:
                    for k in p.constraints:
                        gap = (p.tail - rig.pose.bones[k.subtarget].head).length / PX if k.type == "IK" else 0
                        if gap > 3:
                            note += f"  {p.name} misses {k.subtarget} by {gap:.0f}px"
                print(f"{act.name} {f}{note}")
            print(f"row {row}: {act.name}, {int(act['frames'])} frames")
    out = ch.path.with_name(ch.path.stem + "_sheet.png")
    write_png(out, sheet)
    print("saved", out)
    preview(ch, out, [(a.name, int(a["frames"]), ch.anims.get(a.name, {}).get("loop", True)) for a in acts], cols)


def preview(ch, png, rows, cols):
    data = base64.b64encode(png.read_bytes()).decode()
    css, body = "", ""
    for i, (name, n, loop) in enumerate(rows):
        hold = 1 if loop else 1.8  # one-shot animations rest on their last frame before repeating
        end = 100 / hold
        css += (f"@keyframes a{i}{{0%{{background-position:0 {-i * ch.h}px;animation-timing-function:steps({n},jump-none)}}"
                f"{end:.2f}%,100%{{background-position:{-(n - 1) * ch.w}px {-i * ch.h}px}}}}"
                f".a{i}{{animation:a{i} {n / 10 * hold:.2f}s infinite}}")
        body += f"<figure><div class='s a{i}'></div><figcaption>{name}</figcaption></figure>"
    png.with_name(ch.path.stem + "_preview.html").write_text(
        f"<!DOCTYPE html><meta charset=utf-8><title>{ch.path.stem}</title><style>body{{background:#4a5a4e;color:#fff;"
        f"font:16px sans-serif;display:flex;flex-wrap:wrap;gap:8px;margin:12px}}figure{{margin:0;text-align:center}}"
        f".s{{width:{ch.w}px;height:{ch.h}px;background:url(data:image/png;base64,{data});image-rendering:pixelated}}"
        f"{css}</style>{body}", "utf-8")


def grid(ch):
    k = 6
    v = np.where(ch.solid[..., None], ch.rgb, np.uint8([140, 190, 140])).repeat(k, 0).repeat(k, 1)
    for i in range(0, ch.h, 10):
        v[i * k] = [255, 0, 255] if i % 50 == 0 else [200, 120, 200]
    for i in range(0, ch.w, 10):
        v[:, i * k] = [255, 0, 255] if i % 50 == 0 else [200, 120, 200]
    out = ch.path.with_name(ch.path.stem + "_grid.png")
    write_png(out, np.dstack([v, np.full(v.shape[:2], 255, np.uint8)]))
    print("saved", out, "- strong lines every 50 px, thin every 10, from the top left of the cell")


def main():
    mode, path = sys.argv[sys.argv.index("--") + 1:][:2]
    ch = Character(path)
    if mode == "grid":
        return grid(ch)
    if mode == "build":
        build(ch)
    elif mode == "render":
        bpy.ops.wm.open_mainfile(filepath=str(ch.blend))
    else:
        raise SystemExit("use grid, build or render")
    render(ch)


if __name__ == "__main__":
    main()
