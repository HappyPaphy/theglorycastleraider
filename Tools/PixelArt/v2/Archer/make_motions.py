"""Writes motions.json: his animations with the bow and both hands given as seen on screen. Change the poses here, not there.
Run with Blender's Python:  python make_motions.py"""
import sys; sys.dont_write_bytecode = True
from bow_pose import *
A = {}
hold = {"bow": {}, "fist": {}, "hand": {}}
def carry(x=0, y=0, d=0, rot=0, pitch=0, yaw=0): return {"bow": {"at": [84 + x, 163 - y, 46 + d], "turn": [pitch, yaw, rot]}, "fist": {}, "hand": {}}
A["idle"] = {"frames": 36, "fps": 30, "keys": {
 "0": {"hips": {"move": [0, -2, 0]}, "torso": {"pitch": 3}, "head": {"pitch": -2}, **carry(0, -3, 1, -1)},
 "10": {"head": {"pitch": 0, "yaw": 2}},
 "16": {"hips": {"move": [2, -1, 0]}, "torso": {"pitch": -1, "move": [0, 1, 0]}, "head": {"pitch": 1, "yaw": 0}, **carry(2, 1, 0, 1)},
 "20": {"hips": {"move": [2, -1, 0]}, "torso": {"pitch": -1, "move": [0, 1, 0]}, **carry(2, 1, 0, 1)}}}
def foot(x, up, near, **turn): return {"move": [x, round(up + 0.249 * near, 1), near], **turn}  # stays on the floor line when it comes nearer or goes back
AIM = {"turn": [-90, 0, 90], "drawing": "aim"}
A["attack"] = {"frames": 60, "fps": 30, "loop": False, "repeat": [36, 2], "keys": {
 "0": {"hips": {"move": [0, -3, 0]}, "torso": {"pitch": 3, "yaw": -3}, "head": {"pitch": -2}, **carry(0, -2), "string": {}, "arrow": {}, "tip": {}, "elbowF": {}, "elbowB": {}, "footL": {}, "footR": {}},
 "1.5": {"hips": {"move": [1, -7, 0], "yaw": -3}, "torso": {"pitch": 5, "yaw": -8}, "head": {"yaw": 4}, "bow": {"at": [88, 146, 56], "turn": [-25, 0, 28]}, "fist": {"grip": 0.6}, "hand": {"at": [64, 124, 46], "turn": [0, 0, 20]}, "elbowF": {"move": [-10, 30, 0]}},
 "3": {"hips": {"move": [1, -6, 0], "yaw": -5}, "torso": {"pitch": 1, "yaw": -14}, "head": {"yaw": 8}, "bow": {"at": [97, 118, 66], "turn": [-66, 0, 66]}, "fist": {"grip": 0.2}, "hand": {"at": [36, 82, 8], "turn": [0, 0, 20], "drawing": "raise"}, "elbowF": {"move": [-40, 80, -40]}},
 "4": {"bow": {"at": [100, 104, 70], **AIM}, "fist": {"drawing": "aim"}, "arrow": {}},
 "4.6": {"hips": {"move": [1, -4, 0], "yaw": -6}, "torso": {"pitch": -3, "yaw": -17, "rot": -2}, "head": {"yaw": 6}, "bow": {"at": [100, 101, 70], **AIM}, "fist": {"drawing": "aim"}, "hand": {"at": [44, 52, -14], "turn": [0, 0, 10], "drawing": "raise"}, "arrow": {"to": [100, 72, -30], "back": 16, "drawing": "side"}, "elbowF": {"move": [-46, 95, -50]}},
 "6": {"hips": {"move": [1, -4, 1], "yaw": -5}, "torso": {"pitch": -1, "yaw": -14, "rot": -1}, "head": {"yaw": 4}, "bow": {"at": [99, 99, 70], **AIM}, "fist": {"drawing": "aim"}, "hand": {"at": [47, 34, 16], "drawing": "raise"}, "arrow": {"to": [104, 56, 20], "back": 14, "drawing": "side"}, "elbowF": {"move": [-46, 95, -30]}},
 "7.5": {"hips": {"move": [1, -6, 2], "yaw": -3}, "torso": {"pitch": 4, "yaw": -7}, "head": {"yaw": -2}, "bow": {"at": [98, 99, 70], **AIM}, "fist": {"drawing": "aim"}, "hand": {"at": [72, 70, 60], "turn": [0, 0, -30], "drawing": "raise"}, "arrow": {"to": [102, 102, 92], "back": 8, "drawing": "side"}, "tip": {}, "elbowF": {"move": [-40, 60, 0]}},
 "8.9": {"string": {}},
 "9": {"hips": {"move": [0, -6, 2], "yaw": -4}, "torso": {"pitch": 4, "yaw": -8}, "head": {"yaw": -10}, "bow": {"at": [94, 97, 72], **AIM}, "fist": {"drawing": "aim"}, "hand": {"at": [91, 97, 44], "drawing": "draw"}, "string": {"drawing": "drawn"}, "arrow": {"to": [93, 97, 140], "drawing": "side"}, "tip": {"drawing": "front"}, "elbowF": {"move": [-44, 70, -20]}, "footR": {}},
 "10.4": {"head": {"yaw": -16}},
 "10.5": {"head": {"drawing": "look", "yaw": 22, "move": [2, 0, 0]}, "hips": {"move": [1, -6, 3], "yaw": -5}, "torso": {"pitch": 1, "yaw": -13}, "bow": {"at": [74, 96, 72], **AIM}, "fist": {"drawing": "aim"}, "hand": {"at": [64, 95, 26], "drawing": "draw"}, "arrow": {"to": [69, 95, 140], "drawing": "side"}, "tip": {"drawing": "front"}, "footR": foot(0, 3, 10)},
 "12": {"head": {"drawing": "look", "yaw": 22, "rot": 1, "move": [4, 0, 0]}, "hips": {"move": [4, -8, 2], "yaw": -6}, "torso": {"pitch": -2, "yaw": -18, "rot": 1}, "bow": {"at": [52, 95, 68], **AIM}, "fist": {"drawing": "aim"}, "hand": {"at": [41, 94, 12], "drawing": "draw"}, "arrow": {"to": [47, 94.5, 140], "drawing": "side"}, "tip": {"drawing": "front"}, "elbowF": {"move": [-52, 96, -30]}, "footR": foot(1, 0, 18)},
 "13": {"head": {"drawing": "look", "yaw": 22, "rot": 1, "move": [4, 0, 0]}, "hips": {"move": [5, -9, 2], "yaw": -7}, "torso": {"pitch": -3, "yaw": -20, "rot": 2}, "bow": {"at": [50, 94, 68], **AIM}, "fist": {"drawing": "aim"}, "hand": {"at": [38, 93, 7], "drawing": "draw"}, "arrow": {"to": [45, 94, 140], "drawing": "side"}, "tip": {"drawing": "front"}},
 "13.9": {"hand": {"at": [37, 93, 6], "drawing": "draw"}, "string": {"drawing": "drawn"}, "arrow": {"to": [45, 94, 140], "drawing": "side"}, "tip": {"drawing": "front"}},
 "14": {"head": {"drawing": "look", "yaw": 22, "rot": 2, "move": [4, 0, 1]}, "hips": {"move": [4, -8, 4], "yaw": -8}, "torso": {"pitch": 0, "yaw": -23, "rot": 2}, "bow": {"at": [50, 92, 75], "turn": [-95, 0, 90], "drawing": "aim"}, "fist": {"drawing": "aim"}, "hand": {"at": [26, 88, 2], "turn": [0, 0, 20], "drawing": "raise"}, "string": {}, "arrow": {}, "tip": {}, "elbowF": {"move": [-56, 96, -40]}},
 "16": {"head": {"drawing": "look", "yaw": 23, "rot": 1, "move": [4, 0, 0]}, "hips": {"move": [4, -6, 3], "yaw": -8}, "torso": {"pitch": -2, "yaw": -24, "rot": 3}, "bow": {"at": [50, 99, 72], "turn": [-82, 0, 92], "drawing": "aim"}, "fist": {"drawing": "aim"}, "hand": {"at": [18, 92, -4], "turn": [0, 0, 35], "drawing": "raise"}},
 "20": {"head": {"drawing": "look", "yaw": 20, "move": [3, 0, 0]}, "hips": {"move": [3, -5, 2], "yaw": -6}, "torso": {"pitch": 0, "yaw": -19, "rot": 2}, "bow": {"at": [57, 103, 70], "turn": [-87, 0, 88], "drawing": "aim"}, "fist": {"drawing": "aim"}, "hand": {"at": [23, 106, 8], "turn": [0, 0, 40], "drawing": "raise"}, "elbowF": {"move": [-44, 70, -20]}, "footR": foot(1, 0, 18)},
 "23.4": {"head": {"drawing": "look", "yaw": 24}},
 "23.5": {"head": {"yaw": -14}, "bow": {"at": [76, 126, 66], "turn": [-56, 0, 56]}, "fist": {"grip": 0.3}, "hand": {"at": [50, 130, 34], "turn": [0, 0, 20]}, "footR": foot(1, 3, 10)},
 "28": {"head": {"yaw": -3}, "hips": {"move": [1, -6, 0], "yaw": -2}, "torso": {"pitch": 4, "yaw": -5}, **carry(0, -5, 0, -2), "elbowF": {}, "footR": {}},
 "36": {"head": {"pitch": -1}, "hips": {"move": [0, -3, 0]}, "torso": {"pitch": 3}, **carry(0, -3, 1, -1)},
 "48": {"head": {"pitch": 1}, "hips": {"move": [1, -1, 0]}, "torso": {"pitch": -1, "move": [0, 1, 0]}, **carry(1, 1, 0, 1)},
 "60": {"head": {"pitch": -1}, "hips": {"move": [0, -3, 0]}, "torso": {"pitch": 3}, **carry(0, -3, 1, -1)}}}

THIEF = json.loads((HERE.parent / "Thief/motions.json").read_text(encoding="utf-8"))
def body(name, keep=None, drop=("sword", "blade", "elbowF", "elbowB", "sack")):  # the same body moves as the Thief, without his sword arm
    ks = {}
    for k, p in THIEF[name]["keys"].items():
        q = {b: dict(v) for b, v in p.items() if b not in drop}
        for b in ("footL", "footR"):
            if b in q and "move" in q[b]: m = (q[b]["move"] + [0])[:3]; q[b] = foot(m[0], m[1], m[2], **{x: y for x, y in q[b].items() if x != "move"})
        ks[k] = q
    return ks
w = body("walk")
for k, v in {"0": carry(2, 0, 2, 2), "2": carry(1, -3, 2, 1), "5": carry(-4, 2, 0, -2), "8": carry(-3, 1, 2, -2), "10": carry(-2, 0, 2, -2), "12": carry(-1, -3, 2, -1), "15": carry(4, 2, 0, 2), "18": carry(3, 1, 2, 2)}.items(): w.setdefault(k, {}).update(v)
A["walk"] = {"frames": 20, "fps": 30, "keys": w}
h = body("hit_left")
for k, v in {"0": carry(-1, 0, 2, 3), "1.56": {"bow": {"at": [80, 158, 50], "turn": [0, 0, 10]}, "fist": {}, "hand": {"at": [66, 134, 52], "turn": [0, 0, 10]}}, "3.89": {"bow": {"at": [76, 166, 50], "turn": [-10, 0, 17]}, "fist": {}, "hand": {"at": [52, 140, 48], "turn": [0, 0, 15]}, "elbowF": {"move": [-14, 20, 0]}}, "7": {"bow": {"at": [76, 170, 50], "turn": [-6, 0, 13]}, "fist": {}, "hand": {"at": [58, 146, 48], "turn": [0, 0, 8]}}, "12.44": {**carry(-5, -5, 2, 5), "elbowF": {}}}.items(): h.setdefault(k, {}).update(v)
A["hit_left"] = {"frames": 14, "fps": 40, "loop": False, "keys": h}
h = body("hit_right")
for k, v in {"0": carry(2, 0, 2, -3), "1.56": {"bow": {"at": [90, 158, 50], "turn": [0, 0, -9]}, "fist": {}, "hand": {"at": [86, 132, 54], "turn": [0, 0, -6]}}, "3.89": {"bow": {"at": [98, 166, 48], "turn": [-10, 0, -18]}, "fist": {}, "hand": {"at": [96, 140, 56], "turn": [0, 0, -12]}, "elbowB": {"move": [14, 20, 0]}}, "7": {"bow": {"at": [98, 170, 48], "turn": [-6, 0, -14]}, "fist": {}, "hand": {"at": [94, 146, 54], "turn": [0, 0, -10]}}, "12.44": {**carry(8, -5, 2, -5), "elbowB": {}}}.items(): h.setdefault(k, {}).update(v)
A["hit_right"] = {"frames": 14, "fps": 40, "loop": False, "keys": h}
k_ = body("kicked")
for p in k_.values():
    if p.get("head", {}).get("drawing") == "shout": p["head"]["drawing"] = "hurt"
    if p.get("head", {}).get("drawing") == "alert": del p["head"]["drawing"]
up = {"elbowF": {"move": [-46, 60, 0]}, "elbowB": {"move": [30, 50, 0]}}
for k, v in {"0": carry(0, -2, 6, 0), "2": {"bow": {"at": [84, 168, 62], "turn": [14, 0, -4]}, "fist": {}, "hand": {"at": [72, 148, 62], "turn": [0, 0, 10]}, "elbowF": {}, "elbowB": {}},
 "4.5": {"bow": {"at": [104, 140, 58], "turn": [-20, 0, 26]}, "fist": {"grip": 0.6}, "hand": {"at": [44, 124, 50], "turn": [0, 0, 30], "drawing": "raise"}, **up},
 "7.5": {"bow": {"at": [122, 108, 40], "turn": [-34, 0, 58]}, "fist": {"grip": 0.2}, "hand": {"at": [12, 88, 22], "turn": [0, 0, 48], "drawing": "raise"}, "elbowF": {"move": [-56, 90, 0]}, "elbowB": {"move": [40, 80, 0]}},
 "11": {"bow": {"at": [124, 112, 38], "turn": [-38, 0, 72]}, "fist": {"grip": 0.2}, "hand": {"at": [6, 98, 18], "turn": [0, 0, 62], "drawing": "raise"}, **up},
 "14": {"bow": {"at": [114, 134, 46], "turn": [-22, 0, 44]}, "fist": {"grip": 0.5}, "hand": {"at": [20, 126, 34], "turn": [0, 0, 50], "drawing": "raise"}, **up},
 "16.5": {"bow": {"at": [96, 164, 52], "turn": [-6, 0, 12]}, "fist": {}, "hand": {"at": [56, 150, 50], "turn": [0, 0, 16]}, "elbowF": {"move": [-10, 10, 0]}, "elbowB": {}}, "19": {**carry(4, -8, 4, 3), "elbowF": {}}, "23": carry(1, -5, 2, 0)}.items(): k_.setdefault(k, {}).update(v)
A["kicked"] = {"frames": 24, "fps": 30, "loop": False, "keys": k_}


def faces(ks, kneel):  # his own faces; his kneeling drawing sits higher than the Thief's
    for k, p in ks.items():
        d = p.get("head", {}).get("drawing")
        if d == "shout": p["head"]["drawing"] = "hurt"
        if d == "alert": del p["head"]["drawing"]
        if "hips" in p and "move" in p["hips"]:
            y = p["hips"]["move"][1]; p["hips"]["move"][1] = max(y + 10, -21.5) if p["hips"].get("drawing") == "kneel" else max(y, round(y * 0.72)) if y < -14 else y
    return ks
def put(ks, more):
    for k, v in more.items(): ks.setdefault(k, {}).update(v)
    return ks
LAP = {"bow": {"at": [86, 184, 52], "turn": [-6, 0, -7]}, "fist": {}, "hand": {"at": [56, 188, 46], "turn": [0, 0, 14]}}
LAP2 = {"bow": {"at": [86, 182, 52], "turn": [-6, 0, -5]}, "fist": {}, "hand": {"at": [56, 187, 46], "turn": [0, 0, 12]}}
s = faces(body("stunned"), True); s = {{"15": "16", "25": "29", "28": "33", "38": "46"}.get(k, k): v for k, v in s.items()}
put(s, {"0": {**carry(0, -3, 2, -5), "elbowF": {}, "elbowB": {}}, "3": {"bow": {"at": [82, 172, 54], "turn": [-8, 0, -12]}, "fist": {}, "hand": {"at": [58, 152, 50], "turn": [0, 0, 10]}},
 "6": {"bow": {"at": [90, 176, 54], "turn": [-8, 0, -4]}, "fist": {}, "hand": {"at": [62, 168, 48], "turn": [0, 0, 18]}}, "9": {"bow": {"at": [87, 186, 54], "turn": [-10, 0, -11]}, "fist": {}, "hand": {"at": [57, 182, 48], "turn": [0, 0, 16]}},
 "11": {"bow": {"at": [86, 188, 54], "turn": [-8, 0, -9]}, "fist": {}, "hand": {"at": [56, 191, 46], "turn": [0, 0, 16]}}, "16": LAP, "29": LAP2, "33": LAP2, "46": LAP})
A["stunned"] = {"frames": 46, "fps": 32, "loop": False, "repeat": [16, 3], "keys": s}
e = faces(body("executed"), True); e = {{"9": "8", "9.9": "8.9", "10": "9", "12": "11.5"}.get(k, k): v for k, v in e.items()}
LIE = lambda f: {"fist": {"at": [98, 191, 46], "turn": [0, 0, 70]}, "hand": {"at": [68, 208, 46], "turn": [0, 0, 100]}, "elbowF": {"move": [88, -4, 45]}, "elbowB": {"move": [-22, -10, 100]}}
put(e, {"0": {**LAP, "elbowF": {}, "elbowB": {}}, "5": LAP2, "8": LAP, "9": {"bow": {"at": [87, 184, 54], "turn": [-6, 0, -9]}, "fist": {}, "hand": {"at": [54, 186, 46], "turn": [0, 0, 10]}},
 "10.5": {"bow": {"at": [89, 190, 54], "turn": [-10, 0, -14]}, "fist": {}}, "12": {"bow": {"at": [90, 212, 54], "turn": [-6, 0, -18]}, "fist": {"at": [104, 182, 34]}, "hand": {"at": [50, 190, 36], "turn": [0, 0, 6]}},
 "13.5": {"bow": {"at": [88, 236, 54], "turn": [0, 0, -6]}}, "14": {"fist": {"at": [98, 186, 40], "turn": [0, 0, 10]}, "hand": {"at": [42, 194, 34], "turn": [0, 0, 14]}}, "15": {"bow": {"at": [86, 231, 54], "turn": [0, 0, 7]}}, "16.5": {"bow": {"at": [85, 238, 54], "turn": [0, 0, -2]}}, "19": {"bow": {"at": [85, 239, 54]}, **LIE(0)},
 "15.5": {"fist": {"at": [94, 186, 44], "turn": [0, 0, 24]}, "hand": {"at": [48, 206, 44], "turn": [0, 0, 40]}}, "17.5": {"fist": {"at": [98, 186, 46], "turn": [0, 0, 64]}, "hand": {"at": [67, 204, 46], "turn": [0, 0, 96]}, "elbowF": {"move": [88, -4, 45]}, "elbowB": {"move": [-22, -10, 100]}}, "14": {"fist": {"at": [98, 186, 40], "turn": [0, 0, 10]}, "hand": {"at": [42, 194, 34], "turn": [0, 0, 14]}, "elbowF": {}, "elbowB": {}}})
for p in e.values():
    if p.get("master", {}).get("rot", 0) > 60: p["master"]["move"][1] += 5
put(e, {"14": {"sack": {}}, "17": {"sack": {"move": [6, 0, 0]}}, "18.3": {"sack": {"move": [6, 0, 0]}}, "19": {"sack": {"move": [11, 0, 0]}}})
A["executed"] = {"bake": [12, 19], "frames": 20, "fps": 30, "loop": False, "keys": e}
d = faces(body("death"), True)
put(d, {"0": {"bow": {"at": [88, 166, 52], "turn": [-6, 0, -8]}, "fist": {}, "hand": {"at": [82, 142, 54], "turn": [0, 0, -6]}, "elbowF": {}, "elbowB": {}}, "2": {"bow": {"at": [87, 176, 54], "turn": [-8, 0, -12]}, "fist": {}, "hand": {"at": [64, 160, 54], "turn": [0, 0, 8]}},
 "4": {"bow": {"at": [86, 188, 54], "turn": [-8, 0, -10]}, "fist": {}, "hand": {"at": [60, 168, 50], "turn": [0, 0, 12]}}, "6.5": {"bow": {"at": [86, 183, 54], "turn": [-6, 0, -7]}, "fist": {}, "hand": {"at": [66, 162, 48], "turn": [0, 0, 8]}},
 "8.5": {"bow": {"at": [88, 188, 54], "turn": [-8, 0, -12]}, "fist": {}}, "10.5": {"bow": {"at": [90, 214, 54], "turn": [-6, 0, -18]}, "fist": {"at": [104, 180, 36]}, "hand": {"at": [64, 166, 44]}}, "12": {"bow": {"at": [88, 236, 54], "turn": [0, 0, -6]}}, "13.5": {"bow": {"at": [86, 231, 54], "turn": [0, 0, 7]}}, "15": {"bow": {"at": [85, 238, 54], "turn": [0, 0, -2]}}, "17": {"bow": {"at": [85, 239, 54]}},
 "13": {"fist": {"at": [100, 186, 40], "turn": [0, 0, 8]}, "hand": {"at": [56, 178, 42], "turn": [0, 0, 8]}, "elbowF": {}, "elbowB": {}}, "15.5": {"fist": {"at": [94, 186, 44], "turn": [0, 0, 24]}, "hand": {"at": [50, 202, 44], "turn": [0, 0, 40]}}, "18": {"fist": {"at": [98, 186, 46], "turn": [0, 0, 64]}, "hand": {"at": [67, 204, 46], "turn": [0, 0, 96]}, "elbowF": {"move": [88, -4, 45]}, "elbowB": {"move": [-22, -10, 100]}}, "20.8": {"fist": {"at": [98, 191, 46], "turn": [0, 0, 70]}, "hand": {"at": [68, 208, 46], "turn": [0, 0, 100]}}, "23": {"bow": {"at": [85, 239, 54]}, **LIE(0)}})
for p in d.values():
    if p.get("master", {}).get("rot", 0) > 60: p["master"]["move"][1] += 5
d["9.5"]["master"]["move"][1] = 1; d["17"]["master"] = {"rot": 67, "move": [60, 33, 0]}
put(d, {"15.5": {"sack": {}}, "18": {"sack": {"move": [9, 0, 0]}}, "19.3": {"sack": {"move": [5, 0, 0]}}, "20.8": {"sack": {"move": [11, 0, 0]}}, "23": {"sack": {"move": [11, 0, 0]}}})
A["death"] = {"bake": [12, 23], "frames": 24, "fps": 30, "loop": False, "keys": d}
if __name__ == "__main__":
    for a in A.values(): a["keys"] = finish(a["keys"], a.pop("bake", None))
    dump(A, HERE / "motions.json"); print(", ".join(f"{n} {a['frames']}" for n, a in A.items()))
