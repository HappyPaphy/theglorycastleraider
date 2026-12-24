# a small pixel drawing kit in the style of the user's characters: 2 px black outline, flat colour, one darker band, 1 px creases
import sys
sys.path.insert(0, "D:/Game Project/theglorycastleraider/Tools/PixelArt"); sys.dont_write_bytecode = True
from pathlib import Path
import numpy as np
from convert import read_image, write_png

C = Path("D:/Game Project/theglorycastleraider/Assets/001-Sprite/001A-MyAsset/Character")
W, H = 312, 312
YY, XX = np.mgrid[0:H, 0:W]
K = (0, 0, 0)


def hexa(s): return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4)) if isinstance(s, str) else s


def curve(pts, closed=True, n=10):
    """a smooth line through the points; a point given as (x, y, 0) is a sharp corner"""
    p = [np.array(q[:2], float) for q in pts]; sharp = [len(q) > 2 for q in pts]; out = []
    N = len(p)
    for i in range(N if closed else N - 1):
        a, b = p[i], p[(i + 1) % N]
        pa = p[i - 1] if (closed or i > 0) else a
        pb = p[(i + 2) % N] if (closed or i + 2 < N) else b
        ta = (b - a) * 0.0 if sharp[i] else (b - pa) / 2
        tb = (b - a) * 0.0 if sharp[(i + 1) % N] else (pb - a) / 2
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append((2 * t**3 - 3 * t**2 + 1) * a + (t**3 - 2 * t**2 + t) * ta + (3 * t**2 - 2 * t**3) * b + (t**3 - t**2) * tb)
    if not closed: out.append(p[-1])
    return np.array(out)


def poly(pts, smooth=True):
    q = curve(pts) if smooth else np.array([p[:2] for p in pts], float)
    inside = np.zeros((H, W), bool)
    for (x0, y0), (x1, y1) in zip(q, np.roll(q, -1, 0)):
        if y0 == y1: continue
        c = (y0 <= YY + 0.5) != (y1 <= YY + 0.5)
        inside ^= c & (XX + 0.5 < (x1 - x0) * (YY + 0.5 - y0) / (y1 - y0) + x0)
    return inside


def oval(x, y, rx, ry=None, rot=0):
    a = np.radians(rot); dx, dy = XX + 0.5 - x, YY + 0.5 - y
    u, v = dx * np.cos(a) + dy * np.sin(a), -dx * np.sin(a) + dy * np.cos(a)
    return (u / rx) ** 2 + (v / (ry or rx)) ** 2 <= 1


def tube(pts, r, smooth=True):
    """a limb: circles along the line, r = [start, ..., end] radius"""
    q = curve(pts, False, 24) if smooth else np.concatenate([np.linspace(p, r, 80) for p, r in zip(np.array(pts, float), np.array(pts[1:], float))])
    rr = np.interp(np.linspace(0, 1, len(q)), np.linspace(0, 1, len(r)), r)
    m = np.zeros((H, W), bool)
    for (x, y), k in zip(q, rr): m |= (XX + 0.5 - x) ** 2 + (YY + 0.5 - y) ** 2 <= k * k
    return m


def move(m, dx, dy):
    out = np.zeros_like(m)
    out[max(dy, 0):H + min(dy, 0), max(dx, 0):W + min(dx, 0)] = m[max(-dy, 0):H + min(-dy, 0), max(-dx, 0):W + min(-dx, 0)]
    return out


def erode(m, n=2):
    for i in range(n):
        e = m & move(m, 1, 0) & move(m, -1, 0) & move(m, 0, 1) & move(m, 0, -1)
        if i % 2: e &= move(m, 1, 1) & move(m, -1, 1) & move(m, 1, -1) & move(m, -1, -1)
        m = e
    return m


def line(pts, w=1, smooth=True):
    q = curve(pts, False, 16) if smooth else np.array([p[:2] for p in pts], float)
    m = np.zeros((H, W), bool)
    for (x0, y0), (x1, y1) in zip(q, q[1:]):
        for t in np.linspace(0, 1, int(max(abs(x1 - x0), abs(y1 - y0)) * 2) + 2):
            x, y = int(round(x0 + (x1 - x0) * t)), int(round(y0 + (y1 - y0) * t))
            m[max(y, 0):y + w, max(x, 0):x + w] = True
    return m


class Art:
    def __init__(self): self.px = np.zeros((H, W, 4), np.uint8)

    def put(self, m, c): self.px[m] = (*hexa(c), 255)

    def shape(self, m, fill, dark=None, side=(5, 4), light=None, lside=(-3, -3), lines=(), ol=2, marks=()):
        """outline, flat fill, a darker band on the side the light does not reach, an optional light band, crease lines"""
        if not isinstance(m, np.ndarray): m = poly(m)
        self.put(m, K); i = erode(m, ol); self.put(i, fill)
        if light: self.put(i & ~move(i, -lside[0], -lside[1]), light)
        if dark: self.put(i & ~move(i, -side[0], -side[1]), dark)
        for c, what in marks: self.put(i & what, c)
        for l in lines:
            c, pts, w = (l + (1,))[:3] if isinstance(l, tuple) else (K, l, 1)
            self.put(i & line(pts, w), c)
        return i

    def theirs(self, file, box, at=(0, 0), colors=None, cell=(0, 0), keep=None):
        """a piece of the user's own drawing, optionally recoloured; at = shift, keep = a mask in the drawing's coordinates"""
        a = np.round(np.array(read_image(C / file)) * 255).astype(np.uint8)
        a = a[cell[1] * 312:cell[1] * 312 + 312, cell[0] * 312:cell[0] * 312 + 312].copy()
        m = np.zeros((H, W), bool); x0, y0, x1, y1 = box; m[y0:y1, x0:x1] = True; m &= a[..., 3] > 127
        if keep is not None: m &= keep
        for k, v in (colors or {}).items(): a[(a[..., :3] == hexa(k)).all(-1)] = (*hexa(v), 255)
        ys, xs = np.where(m); ty, tx = ys + at[1], xs + at[0]; ok = (ty >= 0) & (ty < H) & (tx >= 0) & (tx < W)
        self.px[ty[ok], tx[ok]] = a[ys[ok], xs[ok]]

    def glyph(self, m, fill, dark=None):
        """a small thing: the outline goes around it instead of into it"""
        g = m.copy()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)): g |= move(m, dx, dy)
        self.put(g, K); self.put(m, fill)
        if dark: self.put(m & ~move(m, -1, 0), dark)

    def fist(self, x, y, c, d, rot=0, s=1.0):
        a = np.radians(rot); f = lambda u, v: (x + s * (u * np.cos(a) - v * np.sin(a)), y + s * (u * np.sin(a) + v * np.cos(a)))
        self.shape([f(-9, -4), f(-4, -7), (*f(5, -7),), f(9, -3), f(9, 3), f(5, 7), f(-4, 7), f(-9, 4)], c, d, (2, 3),
                   lines=[[f(1, -3), f(8, -4)], [f(0, 0), f(8, 0)], [f(1, 3), f(7, 4)]])

    def save(self, p): write_png(Path(p), self.px)
