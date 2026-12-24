# Archer_drawings.png = the user's sheet (rows 0-8) + row 9: his own parts, uncovered. The same copies are made of the sheets with blood.
# Run:  blender -b --factory-startup -P make_drawings.py
import sys; from pathlib import Path; R = Path(__file__).resolve().parents[4]; sys.path.insert(0, str(R / "Tools/PixelArt")); sys.dont_write_bytecode = True; import numpy as np
from convert import read_image, write_png
C = R / "Assets/001-Sprite/001A-MyAsset/Character/Archer"; OUT = R / "Tools/PixelArt/v2/Archer"
L = lambda n: np.round(np.array(read_image(C / n)) * 255).astype(np.uint8)
base, arrow = L("PixelArt-Archer.png"), L("Arrow.png")
DARK, WOOD, BONE = (41, 28, 18), [(143, 86, 59), (107, 60, 37)], [(238, 195, 154), (180, 152, 125)]
def grow(m, n=1, ring=False):
    for _ in range(n):
        p = np.pad(m, 1); o = p[1:-1, 1:-1] | p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
        if ring: o = o | p[:-2, :-2] | p[:-2, 2:] | p[2:, :-2] | p[2:, 2:]
        m = o
    return m
def poly(pts):
    y, x = np.mgrid[:312, :312] + 0.5; inside = np.zeros((312, 312), bool)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
        if y0 != y1: inside ^= ((y0 > y) != (y1 > y)) & (x < (x1 - x0) * (y - y0) / (y1 - y0) + x0)
    return inside
def framed(rgb, m):  # cut-out with a 2 px outline
    out = np.zeros((312, 312, 4), np.uint8); ring = grow(grow(m, 1), 1, True); out[ring, 3] = 255; out[m, :3] = rgb[m]; out[m, 3] = 255; return out
def extended(sheet, healthy):
    cell = lambda s, i: s[i//12*312:i//12*312+312, i%12*312:i%12*312+312]
    out = np.zeros((10 * 312, 3744, 4), np.uint8); out[:2808] = sheet
    put = lambda c, a: out.__setitem__((slice(2808, 3120), slice(c * 312, c * 312 + 312)), a)
    put(0, cell(sheet, 0)[:, ::-1])  # the head looking the other way, like his aiming frames
    # the bow, whole: its own colours, the gaps between its bindings closed
    for c, i, area in ((1, 75, [(92, 224), (112, 224), (150, 247), (172, 247), (212, 224), (226, 224), (226, 234), (196, 262), (174, 266), (140, 266), (118, 256), (92, 234)]), (2, 35, [(130, 50), (150, 50), (150, 180), (130, 180)])):
        h, a = cell(healthy, i), cell(sheet, i); m = poly(area) & np.logical_or.reduce([(h[..., :3] == k).all(2) for k in WOOD + BONE]) & (h[..., 3] > 127); rgb = h[..., :3].copy()  # never with blood: it would stick out of his body
        if c == 2:  # the grip behind his fist
            hand = np.zeros_like(m); hand[108:124, 139:142] = True; rgb[hand & ~m] = BONE[0]; rgb[108:124, 141][~m[108:124, 141]] = BONE[0]; m |= hand
        solid = ~grow(~grow(m, 3), 3); solid &= poly(area); rgb[solid & ~m] = DARK; put(c, framed(rgb, solid))
    # the torso without arms and bow: left half from frame 30, right half from 35, the collar from the beheaded frame 88
    t = np.zeros((312, 312, 4), np.uint8)
    for i, dx, dy, (x0, y0, x1, y1) in ((30, 0, -2, (124, 144, 160, 196)), (35, 0, -4, (160, 144, 190, 196)), (88, 1, -21, (134, 126, 182, 144))):
        a = np.roll(cell(sheet, i), (dy, dx), (0, 1)); t[y0:y1, x0:x1] = a[y0:y1, x0:x1]
    shirt = t[133:150, 133:139]; shirt[:] = (124, 49, 49, 255); t[136:146, 135, :3] = (88, 19, 19)  # his shoulder covered the shirt here
    edge = t[127:144, 176:181]; green = edge[..., 1] > edge[..., 0]; edge[green] = (0, 0, 0, 255)
    put(3, t)
    s = np.zeros((312, 312, 4), np.uint8); s[150:153, 100:221, 3] = 255; s[180:183, 100:161, 3] = 255; put(4, s)  # the bowstring: whole, and one half
    a = np.zeros((312, 312, 4), np.uint8); side, tip = arrow[:, :80], arrow[:, 160:240]; a[100:180, 100:180] = side; a[100:180, 200:280] = tip
    wood = (side[..., :3] == (107, 60, 37)).all(2); up = np.roll(wood, -1, 0) & (side[..., :3].max(2) < 40); a[100:180, 100:180][up, :3] = (143, 86, 59); put(5, a)  # shaft 2 px wide, 1 px disappears when turned
    return out
def over(b, o):
    b = b.copy(); m = (o[..., 3] > 127) & (b[..., 3] > 127); b[m, :3] = o[m, :3]; return b
write_png(OUT / "Archer_drawings.png", extended(base, base))
write_png(OUT / "Archer_drawings_blood67.png", extended(over(base, L("PixelArt-Archer-Blood67.png")), base)); write_png(OUT / "Archer_drawings_blood34.png", extended(over(base, L("PixelArt-Archer-Blood34.png")), base))
print("ok", np.unique(arrow[33:47, 3:79][arrow[33:47, 3:79, 3] > 127][:, :3], axis=0).tolist())
