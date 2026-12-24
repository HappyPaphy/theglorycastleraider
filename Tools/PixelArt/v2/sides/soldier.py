"""The Soldier from the other sides. blender -b --factory-startup -P soldier.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
DARK, MID, COAT, SHADE = "31363a", "36495a", "41515f", "2f3e4b"
H1, H2, H3, C1, C2 = "b9b9b9", "9b9b9b", "d1d1d1", "686868", "5a5a5a"
SHOE, SHOE_D, BELT = "47331e", "3c2915", "292621"

def quilt(a, m, x0, x1, y0, y1, flare=0, seam=None, gap=6):
    """his quilted coat: dark wavy stripes that spread towards the hem"""
    i = a.shape(m, COAT); mid = (x0 + x1) / 2
    for n, x in enumerate(np.arange(x0 + 2, x1, gap)):
        w = 1.2 * np.sin(n * 2.1); f = flare * (x - mid) / (x1 - x0) * 2
        for dx, c, t in ((0, DARK, 2), (3, MID, 2)): a.put(i & line([(x + dx, y0), (x + dx + w, y0 * .6 + y1 * .4), (x + dx + f - w, y1)], t), c)
    if seam is not None:
        s = i & line([(seam, y0), (seam + 1, (y0 + y1) / 2), (seam + 2 + flare * (seam - mid) / (x1 - x0) * 2, y1)], 2)
        a.put(s, "949494"); a.put(s & (YY % 5 == 0), K)
    return i

def torso(a, v):
    box_ = {45: (134, 183), 90: (142, 181), 135: (134, 182), 180: (131, 184)}[v]; x0, x1 = box_
    i = quilt(a, poly([(x0 + 9, 126), (x0 + 1, 138), (x0, 160), (x0 + 1, 194, 0), (x1 - 1, 194, 0), (x1, 160), (x1 - 1, 138), (x1 - 9, 126)]), x0, x1, 126, 194, seam={45: 171}.get(v))
    if v == 45:
        b = i & P((174, 134), (184, 134), (184, 150), (180, 161)); a.put(b, "530e0e"); a.put(i & P((177, 141), (183, 141), (183, 143), (177, 143)), "8f4e4e"); a.put(i & P((180, 138), (182, 138), (182, 152), (180, 152)), "8f4e4e")
    if v in (135, 180): a.put(i & line([({135: 148, 180: 158}[v], 126), ({135: 146, 180: 158}[v], 160), ({135: 148, 180: 158}[v], 194)], 1), K)

def hips(a, v):
    x0, x1 = {45: (133, 183), 90: (140, 180), 135: (133, 182), 180: (130, 184)}[v]
    quilt(a, poly([(x0 + 2, 186, 0), (x1 - 2, 186, 0), (x1 - 1, 197), (x1 + 6, 215, 0), (157, 217), (x0 - 6, 215, 0), (x0 + 1, 197)]), x0, x1, 186, 217, flare=6, seam={45: 171}.get(v))
    a.shape(poly([(x0 - 1, 187, 0), (x1 + 1, 187, 0), (x1 + 1, 196, 0), (x0 - 1, 196, 0)]), BELT, marks=[("c0c0c0", (abs(YY - 191) < 1) & (XX % 5 < 2) & (XX > x0 + 2) & (XX < x1 - 2))])

def helm(a, i, seed, seam=None):
    """polished metal as in his front view: clear bands of light and shade, a rim and rivets"""
    paint(a, i, [(0, .16, H3), (.16, .24, "c6c6c6"), (.5, .68, "a9a9a9"), (.68, 1, H2), (.92, 1, "868686")], seed=seed, wave=1); a.put(i & ~move(i, 0, 3), H3); a.put(i & ~move(i, 0, -3), H2)
    if seam: a.put(i & line([(x + 2, y) for x, y in seam], 2), H3); a.put(i & line(seam, 2), "1f2020")


def mail(a, i, seed):
    paint(a, i, [(0, .1, "767676"), (.36, .5, C2), (.8, 1, C2), (.92, 1, "4b4b4b")], seed=seed, wave=1); a.put(i & ~move(i, 0, -3), C2)


def head45(a, kind):
    i = a.shape([(139, 98), (138, 116), (134, 129), (141, 139), (160, 142), (182, 138), (193, 131), (188, 122), (189, 98)], C1); mail(a, i, 2); folds(a, i, "4b4b4b", [(142, 122, 3, 10), (152, 132, 16, 4), (146, 114, -2, 8)])
    i = a.shape([(137, 112), (135, 94), (140, 82), (153, 74), (168, 73), (181, 79), (188, 90), (189, 101, 0), (180, 92), (168, 94), (164, 104, 0), (153, 107), (143, 114, 0)], H1); helm(a, i, 4, [(172, 74), (176, 82), (178, 90)]); a.put(i & line([(141, 107), (150, 103), (161, 100)]), "868686")
    face45(a, kind)

def head90(a, kind):
    i = a.shape([(142, 96), (140, 116), (135, 128), (142, 139), (160, 142), (178, 138), (184, 131), (177, 122), (176, 98)], C1); mail(a, i, 5); folds(a, i, "4b4b4b", [(144, 122, 3, 11), (154, 131, 14, 5), (158, 121, -2, 7)])
    face90(a, kind)
    i = a.shape([(139, 112), (137, 94), (142, 82), (155, 74), (170, 74), (182, 80), (188, 91, 0), (170, 92), (161, 98), (154, 108), (148, 114, 0)], H1); helm(a, i, 6, [(160, 74), (163, 82), (162, 92)]); a.put(i & line([(147, 104), (156, 92), (169, 85), (186, 85)]), "868686"); a.put(i & line([(150, 106), (158, 95), (170, 88), (186, 88)]), K); [a.put(i & box(x, y, x + 2, y + 2), "5a5a5a") for x, y in ((148, 100), (158, 88), (172, 82))]
    a.put(line([(145, 119), (153, 113), (160, 104)], 2), K)

def head135(a):
    a.shape(poly([(182, 96), (188, 104), (187, 116), (180, 120), (174, 104)]), SKIN, SKIN_D, (3, 2))
    i = a.shape([(138, 100), (137, 118), (131, 130), (139, 140), (158, 143), (178, 139), (186, 130), (180, 118), (181, 98)], C1); mail(a, i, 7); folds(a, i, "4b4b4b", [(148, 121, -4, 14), (161, 122, 2, 15), (172, 120, 4, 13), (140, 128, 3, 8)])
    i = a.shape([(135, 111), (134, 94), (140, 82), (153, 74), (168, 74), (180, 80), (187, 93), (187, 102, 0), (178, 108), (160, 115), (144, 115)], H1); helm(a, i, 8, [(148, 76), (143, 92), (146, 113)]); a.put(i & line([(134, 104), (146, 108), (162, 107), (188, 95)]), "868686"); a.put(i & line([(134, 107), (146, 111), (162, 110), (188, 98)]), K); [a.put(i & box(x, y, x + 2, y + 2), "5a5a5a") for x, y in ((138, 102), (154, 105), (168, 102), (181, 96))]

def head180(a):
    i = a.shape([(135, 100), (134, 118), (128, 129), (136, 140), (157, 143), (178, 140), (187, 129), (180, 118), (180, 100)], C1); mail(a, i, 9); folds(a, i, "4b4b4b", [(145, 121, -4, 14), (157, 122, 1, 16), (169, 121, 4, 13), (137, 128, 3, 8)])
    i = a.shape([(132, 111), (131, 94), (137, 82), (149, 74), (165, 74), (177, 82), (183, 94), (182, 111), (170, 116), (157, 117), (144, 116)], H1); helm(a, i, 10, [(158, 74), (159, 94), (158, 116)]); a.put(i & line([(130, 104), (144, 109), (157, 110), (171, 109), (185, 104)]), "868686"); a.put(i & line([(130, 107), (144, 112), (157, 113), (171, 112), (185, 107)]), K); [a.put(i & box(x, y, x + 2, y + 2), "5a5a5a") for x, y in ((136, 102), (147, 106), (167, 106), (177, 102))]

SWING = {0: (-10, 0, 20), 2: (-45, 0, 26), 5: (-58, 0, 26), 6.5: (-50, 0, 24), 8: (20, -4, 12), 10: (66, -18, 0), 12: (84, -30, 0), 13: (87, -34, 0)}  # pitch, yaw, rot


def make(out):
    s = Sides("Soldier", out)
    s.person(COAT, SHADE)
    s.heads({k: {"hurt_right": "hurt"}.get(k, k) for k in ("calm", "alert", "shout", "hurt", "hurt_right")}, lambda v, k: s.draw(head45, k) if v == 45 else s.draw(head90, k) if v == 90 else s.draw(head135 if v == 135 else head180))
    s.body("torso", lambda v: s.draw(torso, v)); s.body("hips", lambda v: s.draw(hips, v), {45: 24, 90: 24, 135: 24, 180: 11}, 10)
    s.swing(SWING, alias={2.5: 2}); s.cfg["view_yaw"] = {"attack@45": {"sword": -1.1}, "attack2@135": {"sword": -1.3}}
    s.pose(135, "sword", pitch=38, move=[0, 0, 8], like=["idle", 0], within=[90, 80], **{"not": ["attack", "attack2"]})  # else the blade seems to grow out of his head
    return s


if __name__ == "__main__": main(make)
