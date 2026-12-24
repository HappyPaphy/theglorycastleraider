# 3D model to pixel art

Needs only Blender (found automatically in `Program Files\Blender Foundation`).

- **Convert everything** listed under `sources` in `settings.json`: double-click `convert.bat`.
- **Convert some models**: drag `.fbx`, `.obj`, `.glb`, `.gltf`, `.blend` files or folders onto `convert.bat`.
- Sprites go to `Output`, outside `Assets`, so Unity does not import them until you copy them over.
  `_preview.png` shows the latest run enlarged 4x.
- A sprite you edited by hand in `Output` is kept on the next run. Add `--force` to replace it.

## Settings

Put shared values in `defaults` and exceptions in `models` (`*` matches anything):

```json
"models": {
  "*HandSword": { "roll": 20 },
  "LongTongue*": { "size": 96, "frames": 6, "yaw": 200 }
}
```

| Setting | Meaning | Default |
|---|---|---|
| `size`, `margin` | Frame size and empty border, in pixels | 48, 4 |
| `colors` | Palette size, outline not counted | 12 |
| `outline`, `outline_color` | 1px outline | true, `#000000` |
| `trim`, `trim_below` | Removes dark edges painted in the texture so the outline is not doubled. 0 = off | 1, 0.2 |
| `yaw`, `pitch`, `roll` | Turn, look down, tilt on screen (degrees) | 20, 15, 0 |
| `angles` | Views around the model, one row each | 1 |
| `frames`, `action` | Animation frames, one column each; animation name | 1, first |
| `light`, `ambient` | Sun and fill light | 3, 0.6 |
| `brightness`, `contrast`, `saturation` | Final colour | 1, 1, 1 |

If you see the back of a model, add 180 to `yaw`.

To try a value once: `convert.bat "path\to\model.fbx" --set size=32 --set colors=8`

In Unity use Filter Mode **Point**, Compression **None**, and slice sheets by `size`.

# 2D character to animated sprite sheet

Cuts a drawn character into body parts, turns them into a 3D rig made of your own pixels, animates it and
renders a sheet with one row per animation. `Characters/Soldier` is a working example.

1. Make `Characters/<Name>/<Name>.json` with `image`, `cell` (frame size) and `frame` (column, row of the pose to use).
2. `animate.bat <Name>.json grid` saves the pose enlarged with coordinates, for tracing `parts` and placing `bones`.
3. Drop the `.json` on `animate.bat`. It writes `<Name>.blend`, `<Name>_sheet.png` and `<Name>_preview.html`.

To animate by hand, open the `.blend`, pick an action, pose the bones and save, then drop the **`.blend`** on
`animate.bat`. Dropping the `.json` again rebuilds the `.blend` and **replaces hand edits**.

- Parts: `area` is the outline, `depth` the layer (higher = in front), `under` lists parts that hide it,
  `refill` marks areas to repaint, `mirror` builds a hidden limb from a visible one.
- Bones: `at` / `to` are [x, y, depth]. Give each joint the depth of its part, or the part swings off it when tilted.
- Animation keys: `move` [right, up, **forward**] in pixels, where forward is towards the viewer. `rot` turns in the
  picture plane (counter-clockwise), `pitch` tilts the top towards the viewer, `yaw` turns left/right, all in degrees.
  `scale` resizes. Hands and feet follow the weapon and foot bones in all three directions.
- `camera` is the viewing distance in pixels (450). Smaller makes things coming forward grow more.
- Keep `pitch` on the body and head under about 20: there is only a front drawing to show.

# Version 2: animated characters from your own drawn parts

`v2/` replaces the character tool above. Outlines are redrawn evenly in every frame, sleeves are real 3D tubes, legs have
knees, the head and body have volume so they can turn, and heads, blades and hands swap between drawings.
`v2/Soldier`, `v2/Thief`, `v2/Archer`, `v2/Brute`, `v2/StrayDog`, `v2/BigKnight` and `v2/ShieldGuard` are realistic examples, `v2/Megaphone` a funny one.

- Drop `v2/Soldier/Soldier.json` on `v2/animate.bat` to build the rig and all sheets. This **replaces edits in the `.blend`**.
- Drop `v2/Soldier/Soldier.blend` on it to render animations you changed by hand in Blender.
- One sheet per animation, read left to right, top to bottom, in cells of the size set by `cell` [width, height] (312x312, Megaphone 512x512, BigKnight 412x362, ShieldGuard 412x372).
  They are brought into Unity by a menu command, see the end of this file.
- `motions.json` holds the key poses; frames in between are calculated. To change speed, change `fps`;
  to make a motion longer, spread its key numbers and raise `frames`.
- Parts: `frame` is the [column, row] of the sheet a drawing comes from, `drawing` names it, `anchor` is
  [x, y in the drawing, x, y on the rig], `switch` is the bone whose pose chooses it, `hidden` is repainted,
  `patches` copy areas another frame shows uncovered, `without` ignores colours of a neighbour,
  `keep` takes only the listed colours (a blade, a line without outline).
- `fill` [[x, y], …] cuts a part out along the drawn ink lines, starting from those points (`area` then only limits how far it may spread);
  it is how a body part is taken out of a drawing where it touches its neighbours. A patch can also be `shift`ed [dx, dy] or `mirror`ed around x,
  to copy a clean area from elsewhere or from the other side of the body. Patches work on `keep` parts too (a blade crossing the body).
- `scale` on a part shrinks a drawing made bigger than the rest around its anchor: one number, or [across, down].
- `outline` is the outline width in pixels, for the whole character (2) or for one part. 0 = none.
- Very long or near tubes: `segments` (26 unless set) adds steps along the length.
- Sleeves and hose legs: `radius` ([shoulder, hand], or a shape as [[along, radius], …]), `stripes` (26 colours around, number 19 faces the viewer) and `marks` [around from, to, along from, to, colour].
- `turn` [pitch, yaw, rot] is for a drawing made from another side, for example the bow from the front: it hangs on its bone already turned.
  `"empty": true` on a bone shows nothing until a pose picks a `drawing`, for example an arrow that comes out of the quiver.
- `thickness` is how far a part bulges, in pixels: more gives a rounder turn, 5 is nearly flat.
- `bones` with `blend` [from y, to y] bends one drawing over two bones, for example a leg over its thigh and shin.
- `pole` on a bone with `reach` fixes the direction its joint bends, in degrees: -90 bends knees towards the viewer (BigKnight, StrayDog).
  Check it with a squat seen from the side (`master` `yaw` 70), since from the front a knee bent backwards looks almost the same.
  With two points [[x, y], [x, y]] it blends along that line, for example the bell of a horn that flares.
- `axis` [right, up] tilts a control bone, so its `scale` stretches along that direction. `move` stays right/up.
- `"squash": "<bone>"` at the top makes that bone bend the finished picture like rubber: `scale` squashes the whole body from the
  ground up, `rot` curves it sideways. Blender's viewport does not show this. Parts with `"rubber": false` are left alone.
- `spring` on a bone makes it lag and swing after its parent by itself (hood, skirt, blade), so do not key it.
- `"loop": false` plays once. `"repeat": [start, times]` plays an intro and then repeats the rest, in the preview and in the Unity clip.
- `"mirror": true` renders an animation flipped left to right: the other side of a one-sided move (BigKnight `attack2`, `block_left`).
- The Soldier's `stunned` is an intro (sprites 0-14) and a loop (15-37). The Unity import plays the intro once
  and the loop five times, which makes the 4.333 s of the original clip. `kicked` (0.8 s) and `parried` (1.167 s) last as long as the recovery times
  on the Soldier prefab; turn Loop Time off for `kicked`, its original clip loops. `executed` starts from the stunned loop and the
  head comes off at 0.333 s, the same moment as `executeDuration` on the prefab.
- The Soldier's `death` (24 frames, 0.8 s) is longer than the original 0.333 s clip on purpose. Nothing in the code waits for it.
- The Soldier's attacks end on the strike on purpose: `EnemyThief.cs` deals damage 0.438 s after the attack starts and then
  switches to Run or the second attack, so anything drawn after that is never seen. Each is 14 frames at 32 fps = 0.4375 s, like the original clip.

- The Thief shares `EnemyThief.cs` with the Soldier, so his lengths follow the same timers. His block is his own drawn move,
  his hits last 0.35 s like his original clips (14 frames at 40 fps), and he has no second attack. `Thief_drawings.png` is his healthy
  drawings put together in the layout of his blood sheets; the two sword grips at the bottom left come from the Soldier's sheet.

## The Archer

- `make_drawings.py` puts his sheet and the parts that were covered (whole bow, shirt, bowstring, arrow) in `Archer_drawings.png`.
- His poses are in `make_motions.py`, not in `motions.json`: there the bow, the hands and the arrow are placed where they should be *seen*,
  and `bow_pose.py` calculates the joints, so the hands stay on bow and string while the body moves. Run it, then build.
- `EnemyArcher.cs` lets the arrow fly 0.5 s after the attack starts and switches to Run at once. The string is released at frame 14 (0.467 s);
  the lowering of the bow after that is only seen if the script stays in Attack longer.
- `stunned` is an intro (0-15) and a loop (16-45) played three times: 3.3125 s like the original. The head comes off at 0.3 s in `executed`,
  when the loose head appears. `kicked` is 0.8 s (`kickRecoveryTime`), `death` 0.8 s.

## The Brute, the stray dog and the Big Knight

- **Brute** (`EnemyThief.cs` + `BruteGrab.cs`): `make_drawings.py` stacks his SetA and SetB sheets into `Brute_drawings*.png`, one per blood
  look, and `Brute_33Blood.json` / `Brute_67Blood.json` paint them. All lengths are his originals' except `death` (0.8 s). The hit clips keep
  "Damaged" in their names: the script reads his hit length from that clip.
- **Stray dog** (`EnemyDog.cs`): one version, no blood sheets. `kicked` is 1 s and `parried` 1.5 s, the recovery times on his prefab
  (the original clips are 0.333 s and 2.5 s). His controller plays the Died clip in its Executed state, so `executed` is only seen if you
  set that state's Motion to `011-StrayDog_Executed`.
- **Big Knight** (`EnemyBigKnight.cs`): only the armoured look, which is the one the prefab uses. Poses are in `make_motions.py`.
  The hands hold the sword, so one bone moves sword and both fists; his bottom hand reaches little, so the moves to his right are the
  left ones rendered mirrored, as in his drawings. `hit_left` / `hit_right` are the blow and then panting for 6.8 s, like his clips.
  The attacks end on the blow (damage lands at 0.5 s); `kick` lands at 0.4 s with the boot-sole drawing; `death` 0.8 s.
  In the blocks the hands (`gripF`, `gripB`) sit 14 px behind the sword, so blade and crossguard stay in front of his arms, as drawn.
  `stride()` makes `run` and `flank` (his walk): each leg has its own hip bone (`hipL`, `hipR`), so the near leg is drawn bigger and the
  far one smaller. Its numbers are the length of the step, knee lift, bob and size; keep the soles above row 325, where the game's floor starts.
- The dog's and the Knight's `stunned` is an intro, then a loop repeated for 2 minutes: their stun has no timer and lasts until they are
  executed, and a clip that ended would freeze.

## The Shield Guard

A new enemy that was designed here, not drawn by hand first. `v2/ShieldGuard/make_drawings.py` draws his parts (tunic, helmet, shield from the front
and the back, spear) with the Soldier's legs and faces, and the two blood versions. Change colours or shapes there, or paint over the three
`ShieldGuard_drawings_*HP.png`, then build `ShieldGuard.json`, `ShieldGuard_67HP.json` and `ShieldGuard_34HP.json`.

- Poses are in `make_motions.py`. Shield, spear hand and spear are placed where they should be *seen* ([x, y, depth] in the cell) and the arms reach for them.
  `aim` points the spear at a spot on the screen, `planted` stands its end on the floor, `lying` lays the shield down.
- His timers are on `Enemy_ShieldGuard.prefab` (`EnemyShieldGuard.cs`): the spear hits 0.6 s into `attack` (1.2 s); `kicked` and `parried` 0.867 s,
  `recover`, `hit_left` and `hit_right` 0.433 s, `block` 0.467 s; the head comes off at 0.3 s in `executed`. `opened` loops until `guardOpenTime` is over.

## The player's hands

`v2/PlayerHand` holds the first-person hands: one rig per grip (`Sword1H`, `Sword2H`, `Dagger`, `Spear1H`, `Spear2H`, `Shield1H`, `Shield2H`,
`Fire1H`, `Fire2H`) and the kicking leg (`Kick`). `make_drawings.py` collects the parts from your hand sheets into `PlayerHand_drawings.png`,
`make_hands.py` writes every rig (`<Set>.json`) and its poses (`<Set>_motions.json`), and `bash PlayerHand/render_all.sh [Set …]` (run it in `v2`)
builds and renders everything, or only the sets you name.

- Cells are 722x543 like your originals, and everything sits where it was in them. Only about x 95-627, y 97-404 is on screen.
- Moves: `raise` (weapon comes up), `rest` (half a breath), `slash1` to `slash3` (attacks, or the spell throw), `guard`, `kick`.
  Attacks are 120 fps because they last about 0.2 s, `raise`, `guard` and `kick` 60 fps (the dagger's guard 120), `rest` 12 fps.
- The damage comes on the click and the kick hits after 0.213 s, both set in code, so keep the lengths.
- In Unity: **Tools > Player > Import Smooth Hands** (`HandSheetImporter.cs`).

## The funny one

`v2/Megaphone` was drawn as a 4-frame loop. `shout` keeps its beat (0.4 s) and does four different shouts, 1.6 s in total.
`idle` (2 s), `walk` (0.8 s), `dance` (1.6 s), `hit` (0.73 s) and `death` (2.13 s) are invented. His cells are 512x512 to leave room for jumps and
stretching, with the drawing in the middle, so his feet stand on the same height as in a 312x312 cell.
For the fights there are also `attack`, `kicked`, `parried`, `stunned`, `executed` and `cup` (only the head, which flies off).

His medieval clothes are the second row of `Megaphone_drawings.png`: tunic, cape with hood, skirt, then belt, pouch, scroll and shoes.
Repaint them there and render again. Draw cape, skirt and pouch to their full shape, because they swing on their own `spring` bones.
The bracers and leg wraps are `marks` in `Megaphone.json`. `Megaphone_plain.json` is the old outfit: the green sweater and blue trousers.

## Damaged versions

`Soldier_67HP.json`, `Soldier_34HP.json`, `Thief_67HP.json` and `Thief_34HP.json` are the same characters with blood.
Drop them on `animate.bat` like `Soldier.json`.

- `base` takes everything from another file, so rig and motions are shared. Render all three after changing either.
- `paint` is a sheet with the same drawings plus something painted on top. Only the colours come from it, so every version
  has exactly the same outline. `clean` lists bones whose parts stay unpainted (here the sword).
- `"overlay": true` saves only the painted pixels, as a transparent layer on top of the base character. The Archer's blood works like this in
  the game (`Archer_67HP.json`, `Archer_34HP.json`). Render the base character first.
- They are built from `motions.json`. Changes made by hand in the `.blend` do not reach them.

## In Unity

- After rendering, run **Tools > Enemies > Import Soldier / Thief / Archer / Brute / Stray Dog / Big Knight / Megaphone / Shield Guard Sheets (30 fps)**, outside Play mode. It reads the sheets in
  `v2/<Name>` (also ones you touched up by hand) and updates the sprites, clips and controllers below. It never changes your originals,
  but it does replace changes made by hand to the `_30fps` clips.
- Sprites: one packed texture per health version, for example `PixelArt-Soldier_66HP_30fps` or `PixelArt-Thief_67HP_30fps` (about 28 MB each).
- Clips and controllers: the `Enemy_Soldier_Front_..._30fps` and `Enemy_Thief_Front_..._30fps` folders. The controllers are
  override controllers: they use the states and transitions of the originals and only swap the clips.
- To go back, put the original controllers in the three `Animation Controller` slots on the `Enemy_Soldier (1)` or `Enemy_Thief (1)` prefab.
- The Archer's command also connects the new controllers in `Enemy_Archer (1).prefab`. His blood is two extra layers, the `BloodStain` children:
  from 67% health down Blood67 (clips in the folder `34%`), from 34% down Blood34 as well (folder `67%`). The folder names are the originals'.
  To go back, put the original controllers on `Sprite` (Animator, and Anim Controller Front of Face To Camera) and on both `BloodStain` children.
- The Brute, Stray Dog and Big Knight commands connect their prefabs too (`Enemy_Brute`, `Enemy_Stray Dog (1)`, `Enemy_BigKnight (1)`;
  the Castle Lord is a variant of the Big Knight and follows it). The Brute's three versions are override controllers of `Enemy_Brute_0Blood`,
  in `Enemy_Brute/0Blood_30fps`, `33Blood_30fps` and `67Blood_30fps`. To go back, put the originals in the prefab's `Animation Controller`
  slots and Animator again (Brute: `Enemy_Brute_0Blood`, `_33Blood`, `_67Blood`; dog and Knight: the `000-…_Front_…` controller).
- Megaphone is an enemy (`EnemyMegaphone.cs`, `Enemy_Megaphone.prefab`). He has no original clips, so his import makes a plain controller
  in `Enemies/Enemy_Megaphone` whose state names must equal the `State` names in the script. `cup` is only a sprite: the head that flies off.
  His texture is compressed (about 35 MB in the game). He spawns in all three
  areas: Prison and Castle through `Resources/Enemies/FloorEnemyTables`, Courtyard through `EnemySpawner.prefab` (last in its list, because
  the Courtyard variant replaces entry 2 by number).
- The Shield Guard works the same way (`EnemyShieldGuard.cs`, `Enemy_ShieldGuard.prefab`), with one plain controller per health version in
  `Enemies/Enemy_ShieldGuard`; the prefab's three `Animation Controller` slots hold them. `head` is only a sprite. He spawns
  only in the Castle (the Castle list in `FloorEnemyTables`).
- Another character: add a menu command to `CharacterSheetImporter.cs` like the ones that are there. A version can also name the controller
  to override (`controller`), the one the prefab used (`replaces`), the new controller's path (`made`) and how clip names change (`rename`). With `prefab` set, it also swaps the controllers in that prefab.
