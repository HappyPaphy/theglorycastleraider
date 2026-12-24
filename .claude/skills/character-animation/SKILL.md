---
name: character-animation
description: Turns the user's hand-drawn 2D characters into 30 fps pixel-art animation for this game, realistic or funny and cartoony. Covers tracing a drawing into a 3D rig in Blender (Tools/PixelArt/v2), posing it, rendering sprite sheets, blood-damaged health versions, and importing clips and controllers into Unity. Use it whenever the user sends or mentions a character or enemy drawing to animate (Soldier, Thief, Megaphone, Archer, Brute, BigKnight, StrayDog, ShieldGuard, the player's first-person hands, or a new one, also a pasted image or GIF), asks for a sprite sheet, or wants an existing animation changed, such as smoother, more realistic, funnier, longer, shorter, more frames, a new attack or death, 67%/34% health versions, or "import and build the clips", even if they do not mention Blender.
---

# Character animation: drawing → Blender rig → sprite sheet → Unity

The user draws a character. You cut the drawing into parts, hang them on a 3D rig, animate the rig, and render it back to
pixel art that looks hand-drawn. Their drawings decide the **look**. The **motion** should be better than their own sheets:
that is the reason this pipeline exists.

Finished so far: the **Soldier** and the **Thief** (realistic, same body, same `EnemyThief.cs`), the **Archer** (the Thief's body with a bow,
blood as overlay layers), the **Brute** (big bare-chested grabber, three blood looks), the **Stray Dog** (four legs, tail), the **Big Knight**
(full armour, two-handed sword, 412x362 cells), the **Megaphone** man (funny, rubber-hose limbs, a drawing that came as a 4-frame GIF) and the
**Shield Guard** (a new enemy designed here in the user's style: shield, spear, his own script).
Start from the nearest one: bones are plain data, so any body shape works.

| What | Where |
|---|---|
| Engine | `Tools/PixelArt/v2/animate.py`, or `animate.bat` by drag and drop |
| Worked examples | `Tools/PixelArt/v2/Soldier/`: `Soldier.json` (rig), `motions.json` (poses), `Soldier_67HP.json`, `Soldier_34HP.json`. Likewise `Thief/`, `Archer/`, `Brute/`, `StrayDog/`, `BigKnight/`, `ShieldGuard/` (poses written by `make_motions.py`) and `Megaphone/` |
| Every JSON setting | `Tools/PixelArt/README.md`, sections "2D character to animated sprite sheet" and "Version 2" |
| Unity import | `Assets/002-Scripts/Editor/CharacterSheetImporter.cs`, menu **Tools > Enemies > Import Soldier / Thief / Archer / Brute / Stray Dog / Big Knight / Megaphone / Shield Guard Sheets (30 fps)** |
| Side-by-side pictures | `scripts/contact_sheet.py` in this skill (`cell=412x362` for other cell sizes) |
| A part's cut-out alone | `scripts/part_cutout.py`: shows what a part takes from the drawing, with a grid in cell coordinates |

`Tools/PixelArt/animate.py`, one level up, is the old version that the user scored 2/10. Do not use it.
`convert.bat` is a different tool: it turns 3D models into sprites.

## What the user expects

- **Clean, even outlines and their own drawn parts.** Swap in the faces, blades, hands and kneeling legs they already drew.
  The first attempt bent one drawing like a paper puppet: ragged outlines, a faked arm and a dead face.
- **Many frames.** 30 fps, with frames added inside the same time.
- **The same clip lengths as their originals**, because the enemy code times its damage, not the clip. The Soldier's death
  is the approved exception (0.333 s to 0.8 s), since no code waits for it, and the Thief's follows it. Ask before changing another length.
- **Realistic motion**: anticipation, weight shifting before a step, bending knees, the body turning, follow-through, settling. Unless they ask for **funny**: then exaggerate everything, see section 3.
- **Their files stay untouched.** Never overwrite their sheets, clips or controllers. Make new files with `_30fps` in the name.
- **Few assets.** One packed texture per health version.
- Do not commit or push unless asked.

## 1. Study the character first

1. Look at the whole sheet. Note the cell size, columns, which frames belong to which action, and which faces, weapons and
   hands exist. Every drawing you can reuse is one you do not have to fake.
2. Read the original `.anim` files for lengths and loop settings, and the controller for states and bool names.
3. Read the enemy script and prefab for timers. Those used by the Soldier and the Thief (`Assets/002-Scripts/EnemyThief.cs`):

   | Timer | Value | Effect on the animation |
   |---|---|---|
   | `preAttackDuration` | 0.438 s | Damage lands here and the state changes, so attacks **end on the strike**: 14 frames at 32 fps |
   | `kickRecoveryTime` | 0.8 s | Length of `kicked` |
   | `parryRecoveryTime` | 1.167 s | Length of `parried` |
   | `executeDuration` | 0.333 s | The moment the head comes off in `executed` |
   | Health ≤ 67% / ≤ 34% | | Swaps to another animator controller in the middle of the fight |

4. Check which side "left" and "right" mean in their clips. Do not guess from the name.
   Check which clip each state really plays (the dog's Executed state plays its Died clip) and which states can be left out
   (the Big Knight's script never enters Parried).
5. A pasted image can be an enlarged or animated GIF. Read all its frames and their timing, find the real pixel size (his were drawn 4x),
   and reduce it before tracing. The frames they drew are the motion they have in mind.
6. Check whether each state's timer runs. The dog's and the Big Knight's stun has none: it lasts until they are executed, so their
   `stunned` is an intro plus a loop repeated for 2 minutes (`"repeat"`), otherwise the clip ends and the picture freezes.

## 2. Build the rig

Copy `Soldier.json` and `motions.json` to `Tools/PixelArt/v2/<Name>/` (as `<Name>.json` and `motions.json`; every command needs both).
Set `image`, `cell` and `frame` (column, row of the standing pose), then trace the new drawing. The Soldier's coordinates and
poses are only a starting point.

```bash
B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"   # use the installed version
cd "/d/Game Project/theglorycastleraider/Tools/PixelArt/v2"
"$B" -b --factory-startup --python-exit-code 1 -P animate.py -- grid  <Name>/<Name>.json          # enlarged drawing with coordinates
"$B" -b --factory-startup --python-exit-code 1 -P animate.py -- build <Name>/<Name>.json [anim …]  # rig + sheets, or only the named animations
```

- The grid counts from the top left of the cell. `area`, `at` and `to` are relative to `origin`, so subtract `origin`,
  or remove it for a new character and trace everything in plain cell coordinates.
- A part traced from another frame needs `frame`, plus `anchor` [x, y in that drawing, x, y on the rig].
- Several `drawing`s on one bone (faces, blades) are chosen in the poses with `"drawing"`. Feet and legs `switch` on the hips,
  so one `"drawing": "kneel"` there changes the whole lower body.
- Sleeves are tubes (`radius`, `stripes`), legs `blend` over two bones, and hands and feet pull the limbs with `reach` and `elbow`.
- Drawings spread over several sheets? Put them in one image with the layout of the blood sheets first, so `paint` works (see `Thief_drawings.png`).
- A thick drawn outline needs `outline` set to its width. Lines without outline, such as shout lines, are parts with `"outline": 0` and `keep`.
- Hood, skirt and weapon weight are `spring` bones. They swing by themselves, so do not key them.
- A thing seen from another side (the bow from the front) is its own drawing with `turn`; a thing that appears and disappears (the arrow)
  hangs on a bone with `"empty": true`.
- A lifted thigh pokes through the shorts when it starts too high: trace the leg from just above the hem and give the shorts more `depth`.
- A scrap of a neighbouring part in the picture means the traced area is too wide. Tighten it, or list the neighbour's colours in `without`.
- Where parts touch in the drawing, cut them along the drawn ink lines with `fill` seed points instead of tracing polygons; check every
  part with `scripts/part_cutout.py`. A smear where something crossed the body is repaired with `patches` from another frame, `shift`ed
  or `mirror`ed from the other side of a symmetric body.
- Knees and elbows can bend the wrong way without it showing from the front. Set `pole` (-90 bends knees towards the viewer) and
  test with a squat seen from the side (`master` `yaw` 70). Limbs with `stretch` reach any target, so the build never reports `misses`
  for them: judge in the pictures whether an arm got too long, and keep two-handed grips within reach of the shorter arm.
- A drawing made close up (the Knight's blade, his boot sole) gets `scale` [across, down] to match the body. Anything moved towards the
  camera is drawn bigger *and lower* (perspective), so place it by looking at the render, not by the numbers.

`build` **replaces the `.blend`**. If the `.blend` is newer than its newest sheet, the user may have
animated in it by hand: ask first.
To render their edits, use `render` instead of `build`.

## 3. Animate

Poses live in `motions.json`, by frame number (decimals are fine). The frames in between are calculated.

```json
"death": {"frames": 24, "fps": 30, "loop": false, "keys": {
  "0": {"hips": {"move": [3,-12,-4]}, "torso": {"rot": -5, "pitch": 4}, "head": {"drawing": "hurt", "yaw": 8}},
  "4": {"hips": {"move": [0,-34,0], "drawing": "kneel"}, "torso": {"pitch": 27}}
}}
```

- `move` is [right, up, towards the viewer] in pixels. `rot` is counter-clockwise, `pitch` tips the top towards the viewer, `yaw` turns.
- A key only affects the bones it names, but for those bones everything left out goes back to 0. Frame 0 sets every bone.
- `master` moves the whole body, for example when falling over.
- Keep head and body `pitch` under about 20 for long poses. There is only a front drawing, so more looks squashed.
- Walking and running need more leg than feels right: from the front a stride only shows as size, height and knee bend. Give each leg a hip
  bone and scale it with its distance (`stride()` in `BigKnight/make_motions.py`); the user found small steps too stiff.
- An arm that covers the weapon is a depth problem: move the hands (`grip` bones) back behind the blade instead of changing the pose.
- Timing sells weight: quick into a hit, a short hang at the top, fast down, then a small bounce and a settle.
- A drawing that already shows the head tilted or turned needs its angle subtracted in the poses, or it tilts twice.
- Work in a scratch copy and build only the animation you are changing. A full build takes about 2 minutes per version;
  the three versions can run at the same time. One character goes faster with `build <json> none` once, then one `render <json> <anim>` process per animation.

**One-sided moves**: when the user's sheet has a move and its mirror image (the Big Knight's attack rows, his blocks), pose one side and
add `"mirror": true` to the other animation. It is what they drew, and it avoids poses the shorter arm cannot reach.

**Two hands on one thing** (bow, spear, two-handed sword): do not key the hands by feel. `Archer/make_motions.py` states where the bow, hands and
arrow are seen on screen, and `bow_pose.py` solves the bones through the moving body. For a fall, `bake` solves every frame, so that a dropped
bow stays on the ground while the body turns. Lying down, check elbows and backpack: they are the first to sink into the floor.

**Big things held in front** (shield): make them root bones placed in screen coordinates and let the arm `reach` a grip on them (`ShieldGuard/make_motions.py`).
Draw the back as a second part a few px behind the front, for the moments it swings round. Keep his eyes visible over the rim, and check that the arm
is not longer in one pose than in another.

**Funny instead of realistic** (`Megaphone/motions.json`):

- Add the `squash` bone. It deforms the whole finished pose, so a body can flatten, stretch and bend like rubber while the joints keep working.
  Squash wide and low before every action, stretch tall and thin into it: about 1.15/0.85, then 0.9/1.13.
- Give limbs `stretch` and hose tubes, tilt bones with `axis` so that a horn or snout stretches along its length, and let `spring` heads wobble.
- Shake every second frame while something is loud or about to burst. Spin, pop off, pause, then pay it off: the pause makes the joke.
- New clothes do not need new animations: paint them as extra rows in the drawing, hang them on `spring` bones (`hang` for cloth) and render again
  (`Megaphone`, cape, skirt and pouch). Then check the lowest row of every frame, since skirts and long shoes reach further down, and keep
  the colours of neighbours apart: a red hood vanished against his red head.
- Leave room in the cell. Jumps, stretching and flying lines need about 100 px on each side of a 312 px drawing.

## 4. Judge the result with your eyes

A build without errors says nothing about quality. Make a contact sheet after every change and open it
(from the project root):

```bash
"$B" -b --factory-startup -P .claude/skills/character-animation/scripts/contact_sheet.py -- out.png 2 \
  "Tools/PixelArt/v2/Soldier/Soldier_death.png:0,4,9,15,17,23" \
  "Assets/001-Sprite/001A-MyAsset/Character/Soldier/PixelArt-Soldier_100HP.png:81-84"
```

Put your frames above the user's own drawings of the same action and check:

- Outlines are even, no loose scraps, hands stay on the weapon, the face fits the moment.
- Feet, knees and weapon rest on the ground. The script prints the lowest row of each frame; the Soldier stands at about 268, the Big Knight
  at 317 (measure the user's own frames for a new cell size).
  Anything lower is hidden by the floor in game. This is how a sword tip ended up 15 pixels underground.
- The build log has no `touches the cell edge` or `misses` lines.
- After a small change, compare file hashes: only the animations you meant to change should differ.

Show the user `<Name>_preview.html`, which plays every animation, before touching Unity if the look is new to them.

**A new enemy without a drawing**: show one picture with a few ideas first and let the user pick (`Tools/PixelArt/Concepts`). Draw his parts with the
same kit, in the Soldier's palette and 2 px outline, and reuse the user's faces, hands and legs. Then decide the behaviour before the poses, because its
timers set the lengths. One clear rule per enemy ("kick the shield aside, then strike"), and running past him must stay possible.

## 5. Health versions

The game swaps the Soldier's and the Thief's art at 67% and 34% health. The other enemies handle blood differently, so read their
script and prefab first. Do not animate again for a health version. `Soldier_34HP.json` is the whole recipe:

```json
{"base": "Soldier.json", "paint": "Assets/…/PixelArt-Soldier_33HP.png", "clean": ["blade", "weight"]}
```

`paint` only recolours pixels, so it needs a sheet with exactly the same drawings plus blood. Check that first by comparing
both sheets pixel by pixel. `clean` lists the bones whose parts stay free of paint, here the sword, which had a stray streak of blood in one drawing.
The Archer's blood is drawn as transparent layers on child objects instead. Add `"overlay": true` and the version saves only the painted pixels.
His layers have their own animators, so all three need the same clip lengths and loops or the blood slides off.

Rebuild all versions whenever the rig or motions change, then confirm that their outlines are still identical.

## 6. Bring it into Unity

The importer trims and packs all frames of a version into one texture, keeps every pivot at the centre of the cell, builds the
clips from `motions.json`, and makes an `AnimatorOverrideController` on top of the user's controller, so states and transitions
stay theirs. Running it again updates the same files and keeps their GUIDs. Three versions take 85 MB this way, where separate
untrimmed sheets took 108 MB for one.

Each character is one menu command at the top of the file: its name, its health versions and which animation replaces which original clip.
Add another one for a new character. Without original clips (`original` empty, like Megaphone) it makes a plain controller, one state per animation.
Such a character needs its own enemy script: see `EnemyMegaphone.cs` or `EnemyShieldGuard.cs` (three health versions), which play the state with the same name as their `State`.
Many large frames get heavy: set `compress` on the version (Megaphone, 450 frames: about 35 MB). A `null` clip name imports only the sprites.
Test in Play mode with a temporary editor script, and back up `meta.json` (the save) first, because a run changes it.
The main camera does not draw enemies, a second one does, so a test picture needs its own camera with all layers.

1. **Check whether Unity is open**: `tasklist | grep -i unity.exe`, and `Temp/UnityLockfile` in the project. Do not print Unity's
   command line, it contains the user's login token. If the user has the project open, do not start a second
   Unity, copy files into `Assets` or close theirs. Ask them to run the menu command outside Play mode.
   Set `prefab` on the character, as for the Archer, and the same click connects the new controllers.
2. If it is closed, try the import in a throwaway project in the scratchpad first. It needs the importer, the user's sheets and
   clip folders with their `.meta` files, the rendered sheets and `motions.json` at the same relative paths, and `com.unity.2d.sprite`.
   ```bash
   "/c/Program Files/Unity/Hub/Editor/6000.3.10f1/Editor/Unity.exe" -batchmode -quit -projectPath "<project>" \
     -executeMethod CharacterSheetImporter.ImportThief -logFile "<log>"
   ```
3. Check there with a small editor script: play every state through its bool, and compare every rendered frame with the sheet.
   Confirm clip lengths, loop settings and that no sprite is missing.
4. Take an md5 snapshot of changed and untracked files, install, and compare afterwards. Only your files should differ.
5. The Soldier and Thief prefabs have one line per health slot (`animationController_100HP`, `_67HP`, `_34HP`). An override controller is
   `{fileID: 22100000, guid: …, type: 2}`; a normal one is `fileID: 9100000`. Edit only those lines and keep the line endings.
   Others differ: the dog and the Big Knight have `animController_Front` plus the Animator; the Brute's three slots already held his own
   override controllers, so his new ones override his base controller (`controller`) and replace each old one (`replaces`).
   A variant prefab (the Castle Lord) follows its base: leave it alone and check it in the test.
6. Test with the game's own code: put the prefab at several health values and call `HandleGoreAnimController`.
   Set the state's bool and `lastStateHash` as well, because that method restores the running state. Write the report outside the project:
   Unity empties `Temp` when it closes. Remove the temporary script and its `.meta` afterwards.

**The player's hands** (`Tools/PixelArt/v2/PlayerHand`, menu **Tools > Player > Import Smooth Hands**, `HandSheetImporter.cs`) differ from the enemies:

- They are UI Images, so clips bind `UnityEngine.UI.Image`, and an Image stretches a trimmed sprite over its whole rect. `HandSpriteImage` on
  LeftHand, RightHand and Foot in `Player.prefab` puts it back in its full 722x543 cell.
- The left hand is the right one mirrored. Only the middle of the cell is on screen: judge the motion inside that window.
- `AnyState -> Idle` would interrupt a separate resting state, so the Idle clip is the raise followed by a minute of breathing.
- New controllers (copies of the originals: an override would keep the old clips and textures in memory) sit in `Assets/004-Animations/Hands/Smooth`, in the One/Two Handed slots of the five weapon prefabs, and on `Foot`.
- One blade drawing is turned in 3D, so a swing needs no new drawings. Attacks start on the swing: the damage is dealt on the click.

## 7. Finish

- Delete `__pycache__` folders under `Tools/PixelArt`.
- Update `Tools/PixelArt/README.md` if a setting, length or step changed.
- Tell the user what changed, which of their files you touched (normally only the prefab), how to go back (their original
  controllers in the prefab slots), and what was not tested. A batch test is not a real fight, so ask them to play one.
