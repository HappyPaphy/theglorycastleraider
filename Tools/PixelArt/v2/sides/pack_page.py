"""Pictures for ../EightSides.html: front and four sides of each move, trimmed, in one picture out/page/<Name>_<move>.png, sizes in <Name>.json.
blender -b --factory-startup -P pack_page.py -- <Name> [move ...]     then "... -- <Name> blood [move ...]" for the pixels that blood changes at both health levels (<Name>_<move>_blood.png), then make_page.py. (The app's preview pane opens no more than 300 pictures for a page.)"""
import sys, json, zlib, struct
from pathlib import Path
sys.dont_write_bytecode = True
H = Path(__file__).resolve().parent; V = H.parent; sys.path.insert(0, str(V.parent))
import numpy as np
from convert import read_image
def save(path, o):
    """a PNG with a list of colours: a third of the size, the same pixels"""
    h, w = o.shape[:2]; flat = o.reshape(-1, 4).copy().view("<u4").ravel(); colours, at = np.unique(flat, return_inverse=True)
    chunk = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d)); few = len(colours) <= 256
    rows = at.astype(np.uint8).reshape(h, w) if few else o.reshape(h, -1); pal = colours.astype("<u4").view(np.uint8).reshape(-1, 4)
    Path(path).write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 3 if few else 6, 0, 0, 0)) + (chunk(b"PLTE", pal[:, :3].tobytes()) + chunk(b"tRNS", pal[:, 3].tobytes()) if few else b"")
                           + chunk(b"IDAT", zlib.compress(np.concatenate([np.zeros((h, 1), np.uint8), rows], 1).tobytes(), 6)) + chunk(b"IEND", b""))
    return len(colours)


name, *only = sys.argv[sys.argv.index("--") + 1:]; P = H / "out/page"; P.mkdir(exist_ok=True); LOOKS = {"Brute": ("33Blood", "67Blood")}.get(name, ("67HP", "34HP"))
sheet = lambda a, v, look="": np.round(read_image(H / f"out/{name}/{name}_{look}{a}@{v}.png" if v else V / name / f"{name}_{look}{a}.png") * 255).astype(np.uint8)


def blood(a, n):
    """only the pixels that differ from the clean picture, cut out for each frame: [width, height, columns, top, x and y of each frame], the frames of the second level follow the first"""
    blocks, info, y = [], [], 0
    for v in (0, 45, 90, 135, 180):
        w = w0 + 160 if v else w0; clean = sheet(a, v); k = clean.shape[1] // w; diffs = []
        for look in LOOKS:
            s = sheet(a, v, look + "_"); assert s.shape == clean.shape, (name, a, v, look); on = (s[..., 3] > 0) & (s != clean).any(-1); s[~on] = 0; diffs.append(s)
            odd = int((on & ((s[..., 3] < 255) | (clean[..., 3] < 255))).sum()); odd and print("ODD", name, a, v, look, odd, "changed pixels outside the clean shape")
        cells = [[d[i // k * h:i // k * h + h, i % k * w:i % k * w + w] for i in range(n)] for d in diffs]; at = []
        for i in range(n):
            on = cells[0][i][..., 3].any(-1) | cells[1][i][..., 3].any(-1); ys = np.where(on)[0]; xs = np.where(cells[0][i][..., 3].any(0) | cells[1][i][..., 3].any(0))[0]
            at.append((int(xs[0]), int(ys[0]), int(xs[-1]) + 1, int(ys[-1]) + 1) if len(ys) else (0, 0, 1, 1))
        cw = max(b[2] - b[0] for b in at); ch = max(b[3] - b[1] for b in at); k = min(2 * n, 4000 // cw); o = np.zeros((-(-2 * n // k) * ch, k * cw, 4), np.uint8)
        for l in (0, 1):
            for i, (x0, y0, x1, y1) in enumerate(at): j = l * n + i; o[j // k * ch:j // k * ch + y1 - y0, j % k * cw:j % k * cw + x1 - x0] = cells[l][i][y0:y1, x0:x1]
        blocks.append(o); info.append([cw, ch, k, y, [q for b in at for q in (b[0] - w // 2, b[1])]]); y += o.shape[0]
    W = max(b.shape[1] for b in blocks); o = np.concatenate([np.pad(b, ((0, 0), (0, W - b.shape[1]), (0, 0))) for b in blocks]); save(P / f"{name}_{a}_blood.png", o); print("BLOOD", name, a, W, o.shape[0], flush=True); return info


m = json.loads((V / name / "motions.json").read_text(encoding="utf-8")); c = json.loads((V / name / f"{name}.json").read_text(encoding="utf-8")); w0, h = c["cell"]
what = "blood" if "blood" in only else ""; only = [a for a in only if a != "blood"]; f = P / f"{name}{what and "_blood"}.json"; meta = json.loads(f.read_text()) if f.exists() else {}
for a in m:
    if a in ("head", "cup") or only and a not in only: continue
    n = m[a]["frames"] * c.get("pictures", 1)
    if what: meta[a] = blood(a, n); continue
    blocks = []; info = []; y = 0
    for v in (0, 45, 90, 135, 180):
        w = w0 + 160 if v else w0; s = sheet(a, v); k = s.shape[1] // w
        q = np.stack([s[i // k * h:i // k * h + h, i % k * w:i % k * w + w] for i in range(n)]); on = q[..., 3].any(0); ys, xs = np.where(on.any(1))[0], np.where(on.any(0))[0]
        x0, y0, x1, y1 = int(xs[0]), int(ys[0]), int(xs[-1]) + 1, int(ys[-1]) + 1; q = q[:, y0:y1, x0:x1]; cw, ch = x1 - x0, y1 - y0; k = min(n, 4000 // cw); r = -(-n // k)
        o = np.zeros((r * ch, k * cw, 4), np.uint8)
        for i in range(n): o[i // k * ch:i // k * ch + ch, i % k * cw:i % k * cw + cw] = q[i]
        blocks.append(o); info.append([x0 - w // 2, y0, cw, ch, k, y]); y += o.shape[0]
    W = max(b.shape[1] for b in blocks); o = np.concatenate([np.pad(b, ((0, 0), (0, W - b.shape[1]), (0, 0))) for b in blocks]); o[o[..., 3] == 0] = 0
    save(P / f"{name}_{a}.png", o); meta[a] = info
    print("PACK", name, a, W, o.shape[0])
f.write_text(json.dumps(meta, separators=(",", ":")))
