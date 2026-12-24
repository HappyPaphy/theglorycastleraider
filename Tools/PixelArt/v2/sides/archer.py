"""The Archer from the other sides. blender -b --factory-startup -P archer.py -- <work folder>"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from kit import *
M, D_, L, IN = "325016", "21390a", "4b692f", "1a2e06"
Y = (190, 218)


SACK = {45: -16, 90: -6, 135: 14, 180: 20}


def make(out):
    s = Sides("Archer", out)
    s.person("4b692f", M, "974444", "7c3131")
    s.heads({"calm": "calm", "hurt": "hurt", "hurt_right": "hurt", "dazed": "calm", "look": "calm"}, lambda v, k: s.draw(hood_folds, v, k if v < 135 else "", M, D_, L, IN, "10200a", D_), 20)
    s.body("scarf", lambda v: s.draw(scarf_folds, v, L, M, "5d7d3d", D_, 114, 145), 14, 9)
    s.body("torso", lambda v: s.draw(coat_folds, v, "974444", "7c3131", "a85555", "581313", "47331e", "32230f", "e0ccaa"))
    s.body("hips", lambda v: s.draw(shorts_folds, v, "974444", "7c3131", "581313", "473e34", "3c3125", *Y), {45: 24, 90: 24, 135: 24, 180: 14}, 10)
    s.body("cloak", lambda v: s.draw(pack_folds, v, IN, "10200a", M, "644f38", "47331e"), SACK, 12)
    s.turn("pouch", pull=.75); s.turn("fist", "fist_aim", "hand", "hand_raise", "hand_draw")
    # the bow and the arrow really turn in his hands, so their drawings from the side do for every side
    s.only((0,), "bow_aim", "tip"); s.real("bow", drawings=("aim",)); s.real("arrow", drawings=("front",), bone="tip"); s.parts["arrow@front"] |= {"anchor": s.old["arrow"]["anchor"]}
    s.pose(135, "bow", move=[0, -9, 0], anims=["kicked"])  # its tip would look out of his hood
    return s


if __name__ == "__main__": main(make)
