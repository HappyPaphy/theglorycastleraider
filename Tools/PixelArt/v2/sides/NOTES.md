# The enemies from eight sides

Five sides are pictures (front, 45, 90, 135 and 180 degrees, turned to the right), the other three are the same ones mirrored.

1. `bash render_all.sh` (several hours) or `bash render_all.sh Thief Archer`: draws the parts for the other sides, builds the rigs and renders
   every health look to `out/<Name>/<look>_<animation>@<side>.png`. `out/` is not committed.
2. Unity: **Tools > Enemies > Import Eight Sides (all enemies)** makes for each look the textures (`..._30fps_sides1.png`, 2 ...) and one asset in
   `Assets/Resources/EnemySides`, named after the texture with the front. Prefabs, clips and controllers stay as they are.
3. `make_page.py` (Blender's own python) writes `../EightSides.html`, where every animation can be turned by hand.

**In the game** the animator always plays the front. `FaceToCamera` swaps each frame for the same frame seen from the camera's side, so nothing restarts
when he turns. The sides of a look are loaded when an enemy first shows that look, and freed on a floor without him.
To go back to front only, move his assets out of `Resources/EnemySides`. After changing a front animation, do steps 1 and 2 for that enemy
again: the frames must match.

**60 fps**: `"pictures": 2` in `<Name>.json` draws two pictures for every frame of motions.json, for the front and the sides. Poses, clip lengths and springs stay the
same, every second picture is exactly the old 30 fps one. Moves that were 27 to 40 fps to fit the length of a clip become 54 to 80 (one of the Brute's 48). File names still say `_30fps`,
because everything refers to them. Memory per look in the game (one byte a pixel): 10 to 70 MB for the front, 20 to 200 MB for the sides.

**Files**: `kit.py` has what they share, `<name>.py` one enemy each. An enemy keeps his front rig and motions; his file adds drawings for the sides.
- `draw(fn, side)` is a new drawing, `add` puts it on a bone, `turn` is a round thing that always faces the viewer (fist, bell, hat), `real` is a flat thing seen as it
  stands in the room (bow, spear point), `limb` lays a drawn piece of an arm between two joints.
- `../animate.py` with `view=45` renders a side. Parts have `views` (sides that show them) and `face` (the side they were drawn for).
  `cloth` keeps a robe above the floor, `stiff` keeps a blade straight, `flat` turns a head like a picture.
- Side cells are 160 px wider (a sword that points forward) with the same middle. They have the same frames as the front.
- Many front poses cheat (a blade that grows instead of coming closer). That shows from the side, so the Soldier, the Thief, the Big Knight and the Megaphone man
  get other numbers for those bones in their files, and the Stray Dog, who only had a chest and two legs, has a skeleton and poses of his own.
- Blood on the side drawings is placed automatically (`stains`), at the same spots every time.

**No parts in front of each other that should not be** (all written by `kit.py`, read by `../animate.py`, only for the sides):
- `over`: which clothes a group can never be in front of, so a raised thigh stays under the skirt.
- `view_pose`, written with `s.pose(side, bone, move=, yaw=, ...)`: a small change of the pose for one side, such as a torch held further forward so that it does not
  seem to grow out of his hat. `like=[animation, frame]` = only as far as the bone is as in that frame, so attacks still end where they did.
- `"flat": ["head"]`: heads, hats and beaks nod and tilt like a picture and are never seen from their thin edge.
- `"leg"`: the Big Knight's legs get longer when he reaches far, not fatter.
After a change look at every move from all four sides, not only at idle: most faults were in hits and kicks.

## Blood for the Big Knight, the Stray Dog and the Megaphone
They have no drawn blood sheets, so `../make_blood.py` paints strokes on their drawings (one list of numbers for each enemy) and writes `<Name>_67HP.json` and `_34HP.json`.
These are layers with only the blood. Order: `make_blood.py`, then `render_all.sh BigKnight StrayDog Megaphone`, the fronts with `fast.py`, then in Unity **Tools > Enemies > Import Blood Layers**.
In the game `FaceToCamera` lays the layer over whatever picture the body shows, so there are no extra clips, controllers or prefab children. The Castle Lord uses the Big Knight's.
Weapons, hands and shoes stay clean on purpose: every layer is a box around its strokes, and strokes far apart cost much memory.

## The page
`pack_page.py -- <Name>` (in Blender) puts the front and the four sides of each move into one small picture in `out/page`, `pack_page.py -- <Name> blood` puts only the pixels that blood changes (both health levels) into a second one, then `make_page.py` writes `../EightSides.html` with all three versions. Now 294 pictures, 88 MB. The preview pane of the app opens at most 300 pictures and about 100 MB for a page, so do not link the loose sheets.

## A weapon turned on its own axis
From the front a crossbow turned 48 degrees away or towards you looks the same; from the side it points backwards. Check such keys in the side views and turn them round with `pose(..., like=["shoot", 8])` (`crossbowman.py`).

## Faster renders
`fast.py -- <look A>.json <look B>.json ... [anim ...] [view=45]` (in Blender) makes the same pictures as `animate.py render` for looks that differ only in colour, all at once. It stops when the shapes are not the same.

## Testing in a copy of the project
The project has about 70 editor scripts that set something up once and remember it per folder (`EditorPrefs`, `AutoKey + Application.dataPath`). In a copy they all run again as soon as
Unity stays open for a moment, and put rooms, prefabs and data back to old values. Start tests there with those marks set, or copy the changed files back afterwards.
The sprite is drawn as seen from behind in Unity, so in `FaceToCamera` the sides to the right are the ones that are flipped. Test with a mark in front of the enemy, not by eye.
