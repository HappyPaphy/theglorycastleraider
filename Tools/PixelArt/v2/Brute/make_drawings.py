"""Puts each pair of the Brute's sheets (SetA above SetB) into one image, so the rig and the blood versions use the same layout.
Run: blender -b --factory-startup -P make_drawings.py   (SetB row r, column c is row r + 6 of the result)"""
import bpy, numpy as np
from pathlib import Path
art = Path(__file__).resolve().parents[4] / "Assets/001-Sprite/001A-MyAsset/Character/Brute"
for blood, name in (("0", "Brute_drawings.png"), ("33", "Brute_drawings_33.png"), ("67", "Brute_drawings_67.png")):
    parts = []
    for s in ("SetA", "SetB"):
        im = bpy.data.images.load(str(art / f"PixelArt-Brute_{blood}Blood_{s}.png")); w, h = im.size
        parts.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1])  # top row first
    W, H = max(p.shape[1] for p in parts), sum(p.shape[0] for p in parts)
    out = np.zeros((H, W, 4), np.float32); y = 0
    for p in parts:
        out[y:y + p.shape[0], :p.shape[1]] = p; y += p.shape[0]
    img = bpy.data.images.new(name, W, H, alpha=True); img.pixels = out[::-1].ravel()
    img.filepath_raw = str(Path(__file__).with_name(name)); img.file_format = "PNG"; img.save(); print("saved", name, W, H)
