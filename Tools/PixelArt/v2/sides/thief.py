"""The Thief from the other sides. blender -b --factory-startup -P thief.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
M, D_, L, IN = "6e6e6e", "535353", "8a8a8a", "2b2626"
Y = (185, 214)
SWING = {0: (-10, 0, 20), 2: (-45, 0, 26), 5: (-58, 0, 26), 6.5: (-50, 0, 24), 8: (20, -4, 12), 10: (66, -18, 0), 12: (84, -30, 0), 13: (87, -34, 0)}  # pitch, yaw, rot


SACK = {45: -16, 90: -6, 135: 14, 180: 20}


def make(out):
    s = Sides("Thief", out)
    s.person(M, "3c3b3b")
    s.heads({"calm": "calm", "alert": "alert", "shout": "shout", "dazed": "calm", "hurt": "hurt", "hurt_right": "hurt"}, lambda v, k: s.draw(hood_folds, v, k if v < 135 else "", M, D_, L, IN, "1c1818"))
    s.body("scarf", lambda v: s.draw(scarf_folds, v, M, D_, L), 14, 9)
    s.body("torso", lambda v: s.draw(coat_folds, v, "7e664d", "644f38", "8f765a", "432f1b", "47331e", "32230f", "e0ccaa"))
    s.body("hips", lambda v: s.draw(shorts_folds, v, "7e664d", "644f38", "432f1b", "473e34", "3c3125", *Y), {45: 24, 90: 24, 135: 24, 180: 11}, 10)
    s.body("pack", lambda v: s.draw(pack_folds, v, IN, "1c1818", "3d3636", "644f38", "47331e"), SACK, 12)
    s.turn("pouch", pull=.75); s.swing(SWING, alias={2.5: 2}, names=("attack",)); s.cfg["view_yaw"] = {"attack@45": {"sword": -1.1}}
    s.pose(135, "sword", pitch=38, move=[0, 0, 8], like=["idle", 0], within=[90, 80], **{"not": ["attack", "attack2"]})  # else the blade seems to grow out of his head
    return s


if __name__ == "__main__": main(make)
