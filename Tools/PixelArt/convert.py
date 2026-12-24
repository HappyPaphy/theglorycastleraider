"""3D model -> pixel-art sprite converter. Runs inside Blender; see README.md.

blender -b --factory-startup -P convert.py -- [models or folders] [--set key=value] [--out DIR] [--force]
"""
import argparse, fnmatch, hashlib, json, math, struct, sys, tempfile, traceback, zlib
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parent.parent
MODEL_TYPES = {".fbx", ".obj", ".glb", ".gltf", ".blend"}

DEFAULTS = {
    "size": 48,           # sprite frame in pixels (square)
    "margin": 4,          # empty pixels on each side, outline included
    "colors": 12,         # palette size, outline not counted
    "outline": True,      # 1px outline around the shape
    "outline_color": "#000000",
    "trim": 1.0,          # dark texture edge removed before outlining, in sprite pixels
    "trim_below": 0.2,    # how dark (0-1) counts as an edge
    "yaw": 20,            # turn left/right from the model's widest side
    "pitch": 15,          # look down from above
    "roll": 0,            # tilt on screen, counter-clockwise
    "angles": 1,          # views around the model, one sheet row each
    "frames": 1,          # animation frames, one sheet column each
    "action": "",         # animation name; empty = first
    "light": 3.0,
    "ambient": 0.6,
    "brightness": 1.0,
    "contrast": 1.0,
    "saturation": 1.0,
}
SS = 6  # supersampling: every sprite pixel is voted on by SS x SS rendered pixels


# ---------- files ----------

def write_png(path, rgba):
    h, w = rgba.shape[:2]
    raw = b"".join(b"\0" + row.tobytes() for row in rgba)
    chunk = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def read_image(path):
    img = bpy.data.images.load(str(path))
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(h, w, 4)[::-1]  # top row first


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


# ---------- scene ----------

def load_model(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ext, f = path.suffix.lower(), str(path)
    if ext == ".fbx":
        bpy.ops.wm.fbx_import(filepath=f)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=f)
    elif ext == ".blend":
        with bpy.data.libraries.load(f) as (src, dst):
            dst.objects = src.objects
        for o in dst.objects:
            if o and o.type not in {"CAMERA", "LIGHT"}:
                bpy.context.scene.collection.objects.link(o)
    else:
        bpy.ops.import_scene.gltf(filepath=f)
    for o in [o for o in bpy.context.scene.objects if o.type in {"CAMERA", "LIGHT"}]:
        bpy.data.objects.remove(o)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and not o.hide_render]
    if not meshes:
        raise ValueError("no mesh in this file")
    return meshes


def prepare_materials(meshes, model_path):
    warnings = []
    for mat in {m for o in meshes for m in o.data.materials if m}:
        if not mat.node_tree:
            continue
        for n in mat.node_tree.nodes:
            if n.type == "TEX_IMAGE":
                n.interpolation = "Closest"
                img = n.image
                if img and img.size[0] == 0:
                    name = Path(img.filepath.replace("\\", "/")).name or img.name
                    # some exporters drop the file extension
                    found = next((f for e in ("", ".png", ".tga", ".jpg", ".jpeg")
                                  if (f := model_path.parent / (name + e)).is_file()), None)
                    if found:
                        n.image = bpy.data.images.load(str(found))
                    else:
                        warnings.append(f"texture not found: {name}")
            elif n.type == "BSDF_PRINCIPLED":  # matte, so no stray highlights
                for key, v in (("Metallic", 0), ("Roughness", 1), ("Specular IOR Level", 0)):
                    sock = n.inputs.get(key)
                    if sock:
                        for link in list(sock.links):
                            mat.node_tree.links.remove(link)
                        sock.default_value = v
    return warnings


def pick_frames(cfg):
    actions = list(bpy.data.actions)
    count = max(1, int(cfg["frames"]))
    if count == 1 and not cfg["action"]:
        return [bpy.context.scene.frame_current]
    if not actions:
        if cfg["action"]:
            raise ValueError("this model has no animation")
        return [bpy.context.scene.frame_current]
    act = actions[0]
    if cfg["action"]:
        act = next((a for a in actions if cfg["action"].lower() in a.name.lower()), None)
        if not act:
            raise ValueError(f"no animation like '{cfg['action']}'. Found: {', '.join(a.name for a in actions)}")
        for o in bpy.context.scene.objects:
            if o.animation_data:
                o.animation_data.action = act
                slots = o.animation_data.action_suitable_slots
                if slots:
                    o.animation_data.action_slot = slots[0]
    a, b = act.frame_range
    return [a + (b - a) * i / count for i in range(count)]  # last frame left out: it repeats the first in loops


def set_frame(f):
    bpy.context.scene.frame_set(math.floor(f), subframe=f - math.floor(f))


def world_points(meshes):
    deps = bpy.context.evaluated_depsgraph_get()
    out = []
    for o in meshes:
        ev = o.evaluated_get(deps)
        me = ev.to_mesh()
        co = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", co)
        ev.to_mesh_clear()
        m = np.array(ev.matrix_world)
        out.append(co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3])
    pts = np.concatenate(out)
    if not len(pts):
        raise ValueError("the model has no vertices")
    return pts


def camera_rotation(thin_axis, cfg, turn):
    yaw, pitch = cfg["yaw"] + turn, cfg["pitch"]
    if thin_axis == 0:
        yaw += 90
    elif thin_axis == 2:      # lying flat: look from the top
        pitch = 90 - pitch
    return (Matrix.Rotation(math.radians(yaw), 3, "Z")
            @ Matrix.Rotation(math.radians(90 - pitch), 3, "X")
            @ Matrix.Rotation(math.radians(-cfg["roll"]), 3, "Z"))


def render_views(meshes, cfg, tmp):
    sc = bpy.context.scene
    size = int(cfg["size"])
    frames = pick_frames(cfg)
    points = []
    for f in frames:
        set_frame(f)
        points.append(world_points(meshes))
    everything = np.concatenate(points)
    extent = np.ptp(points[0], axis=0)
    thin = int(extent.argmin()) if extent.min() < 0.6 * np.median(extent) else 1
    pivot = (everything.min(0) + everything.max(0)) / 2
    n = max(1, int(cfg["angles"]))
    rots = [camera_rotation(thin, cfg, 360 * i / n) for i in range(n)]

    # One scale and one centre for the whole sheet, so nothing jitters between frames.
    proj = np.concatenate([(everything - pivot) @ np.array(r) for r in rots])
    lo, hi = proj.min(0), proj.max(0)
    usable = size - 2 * cfg["margin"]
    if usable < 4:
        raise ValueError("margin leaves no room for the sprite")
    scale = max(hi[0] - lo[0], hi[1] - lo[1], 1e-6) * size / usable
    depth = max(hi[2] - lo[2], scale)

    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    for o in (cam, sun):
        o.rotation_mode = "QUATERNION"
        sc.collection.objects.link(o)
    sc.camera = cam
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = scale
    cam.data.clip_start, cam.data.clip_end = depth * 0.01, depth * 6
    sun.data.energy = cfg["light"]
    to_light = Vector((-0.6, 0.8, 1.0)).to_track_quat("Z", "Y")  # upper left, towards the viewer

    world = bpy.data.worlds.new("world")
    sc.world = world
    if not world.node_tree:
        world.use_nodes = True
    bg = next(x for x in world.node_tree.nodes if x.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (1, 1, 1, 1)
    bg.inputs["Strength"].default_value = cfg["ambient"]

    sc.render.engine = "BLENDER_EEVEE"
    sc.render.film_transparent = True
    sc.render.filter_size = 0
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x = sc.render.resolution_y = size * SS
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"

    grid = []
    for r, rot in enumerate(rots):
        centre = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, hi[2] + depth))
        cam.location = Vector(pivot) + rot @ centre
        cam.rotation_quaternion = rot.to_quaternion()
        sun.rotation_quaternion = rot.to_quaternion() @ to_light
        row = []
        for c, f in enumerate(frames):
            set_frame(f)
            sc.render.filepath = str(Path(tmp) / f"{r}_{c}.png")
            bpy.ops.render.render(write_still=True)
            row.append(read_image(sc.render.filepath))
        grid.append(row)
    return grid


# ---------- pixels ----------

def grow(m):
    p = np.pad(m, 1)
    return p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]


def trim_dark_edge(img, cfg):
    """Remove the dark border painted into the texture; the outline replaces it."""
    solid = img[..., 3] > 0.5
    steps = round(cfg["trim"] * SS)
    if not cfg["outline"] or steps <= 0:
        return solid
    dark = img[..., :3].max(-1) < cfg["trim_below"]
    left = solid.copy()
    for _ in range(steps):
        left &= ~(grow(~left) & dark)
    return left


def make_palette(px, k):
    """Deterministic k-means over the distinct colours."""
    cols, counts = np.unique((px * 63).round().astype(np.uint8), axis=0, return_counts=True)
    cols = cols.astype(np.float32) / 63
    k = min(k, len(cols))
    weight = np.sqrt(counts)  # keeps small accents from being swallowed
    centres = [cols[counts.argmax()]]
    d = ((cols - centres[0]) ** 2).sum(1)
    while len(centres) < k:
        centres.append(cols[(d * weight).argmax()])
        d = np.minimum(d, ((cols - centres[-1]) ** 2).sum(1))
    centres = np.array(centres)
    for _ in range(25):
        near = nearest(cols, centres)
        for i in range(k):
            hit = near == i
            if hit.any():
                centres[i] = np.average(cols[hit], axis=0, weights=weight[hit])
    return centres


def nearest(px, pal):
    return ((px[:, None] - pal[None]) ** 2).sum(2).argmin(1)


def grade(rgb, cfg):
    grey = rgb @ np.array([0.299, 0.587, 0.114], np.float32)
    rgb = grey[..., None] + (rgb - grey[..., None]) * cfg["saturation"]
    return np.clip(((rgb - 0.5) * cfg["contrast"] + 0.5) * cfg["brightness"], 0, 1)


def pixelate(grid, cfg):
    size = int(cfg["size"])
    shots = [(r, c, grade(img[..., :3], cfg), trim_dark_edge(img, cfg))
             for r, row in enumerate(grid) for c, img in enumerate(row)]
    if not any(m.any() for *_, m in shots):
        raise ValueError("nothing visible was rendered (try trim=0)")
    pal = make_palette(np.concatenate([rgb[m] for *_, rgb, m in shots]), int(cfg["colors"]))
    line = [int(cfg["outline_color"].lstrip("#")[i:i + 2], 16) for i in (0, 2, 4)]
    sheet = np.zeros((size * len(grid), size * len(grid[0]), 4), np.uint8)
    for r, c, rgb, m in shots:
        votes = np.zeros((size, size, len(pal)), np.int32)
        y, x = np.nonzero(m)
        np.add.at(votes, (y // SS, x // SS, nearest(rgb[m], pal)), 1)
        solid = votes.sum(2) >= SS * SS * 0.4
        cell = np.zeros((size, size, 4), np.uint8)
        cell[solid, :3] = (pal[votes.argmax(2)[solid]] * 255).round()
        cell[solid, 3] = 255
        if cfg["outline"]:
            cell[grow(solid) & ~solid] = (*line, 255)
        sheet[r * size:(r + 1) * size, c * size:(c + 1) * size] = cell
    return sheet


def contact_sheet(sheets, path, zoom=4, width=1200):
    """All sprites, enlarged on mid grey, for a quick look."""
    tiles = [s.repeat(zoom, 0).repeat(zoom, 1) for s in sheets]
    width, gap = max(width, max(t.shape[1] for t in tiles) + 16), 8
    spots, x, y, row = [], gap, gap, 0
    for t in tiles:
        if x + t.shape[1] + gap > width:
            x, y, row = gap, y + row + gap, 0
        spots.append((x, y))
        x, row = x + t.shape[1] + gap, max(row, t.shape[0])
    out = np.full((y + row + gap, width, 4), 255, np.uint8)
    out[..., :3] = 120
    for t, (x, y) in zip(tiles, spots):
        area = out[y:y + t.shape[0], x:x + t.shape[1]]
        area[t[..., 3] > 0] = t[t[..., 3] > 0]
    write_png(path, out)


# ---------- settings ----------

def check(values, where):
    for k, v in values.items():
        if k not in DEFAULTS:
            raise SystemExit(f"Unknown setting '{k}' in {where}. Known: {', '.join(DEFAULTS)}")
        want = DEFAULTS[k]
        if isinstance(want, bool) or isinstance(want, str):
            ok = type(v) is type(want)
        else:
            ok = isinstance(v, (int, float)) and not isinstance(v, bool)
        if not ok:
            raise SystemExit(f"Setting '{k}' in {where} has a wrong value: {v!r}")
    return values


def parse_set(items):
    out = {}
    for it in items:
        k, sep, v = it.partition("=")
        if not sep:
            raise SystemExit(f"--set needs key=value, got '{it}'")
        try:
            out[k] = v if isinstance(DEFAULTS.get(k), str) else json.loads(v)
        except json.JSONDecodeError:
            raise SystemExit(f"Cannot read the value in '{it}'")
    return check(out, "--set")


def find_models(sources):
    out = []
    for s in sources:
        p = Path(s)
        p = p if p.is_absolute() or p.exists() else PROJECT / p
        if p.is_dir():
            out += sorted(q for q in p.rglob("*") if q.suffix.lower() in MODEL_TYPES)
        elif p.is_file() and p.suffix.lower() in MODEL_TYPES:
            out.append(p)
        else:
            raise SystemExit(f"Not a model or folder: {s}")
    return list(dict.fromkeys(q.resolve() for q in out))


def main():
    ap = argparse.ArgumentParser(prog="convert")
    ap.add_argument("models", nargs="*")
    ap.add_argument("--set", action="append", default=[], metavar="KEY=VALUE")
    ap.add_argument("--out", type=Path)
    ap.add_argument("--force", action="store_true", help="also replace sprites you edited by hand")
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

    conf = json.loads((HERE / "settings.json").read_text("utf-8"))
    base = {**DEFAULTS, **check(conf.get("defaults", {}), "settings.json defaults")}
    rules = conf.get("models", {})
    for pat, v in rules.items():
        check(v, f"settings.json models '{pat}'")
    cli = parse_set(args.set)

    models = find_models(args.models or conf.get("sources", []))
    if not models:
        raise SystemExit("No models found.")
    out = (args.out or HERE / "Output").resolve()
    out.mkdir(parents=True, exist_ok=True)
    log = out / "generated.json"
    made = json.loads(log.read_text("utf-8")) if log.is_file() else {}

    sheets, lines, failed, names = [], [], 0, set()
    for path in models:
        name = path.stem
        if name in names:
            name = f"{path.parent.name}_{name}"
        names.add(name)
        target = out / f"{name}.png"
        if target.exists() and not args.force and made.get(name) != digest(target):
            lines.append(f"KEPT    {name}: edited by hand, not replaced (use --force)")
            continue
        cfg = dict(base)
        for pat, v in rules.items():
            if fnmatch.fnmatch(path.stem.lower(), pat.lower()):
                cfg.update(v)
        cfg.update(cli)
        try:
            meshes = load_model(path)
            warn = prepare_materials(meshes, path)
            with tempfile.TemporaryDirectory() as tmp:
                sheet = pixelate(render_views(meshes, cfg, tmp), cfg)
        except Exception as e:
            traceback.print_exc()
            failed += 1
            lines.append(f"FAILED  {name}: {str(e).strip()}")
            continue
        write_png(target, sheet)
        made[name] = digest(target)
        sheets.append(sheet)
        lines.append(f"OK      {name}: {sheet.shape[1]}x{sheet.shape[0]}" + "".join(f"  ! {w}" for w in warn))
    log.write_text(json.dumps(made, indent=1), "utf-8")
    if sheets:
        contact_sheet(sheets, out / "_preview.png")
    print("\n==== RESULT ====", *lines, f"Saved in {out}", sep="\n", flush=True)
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
