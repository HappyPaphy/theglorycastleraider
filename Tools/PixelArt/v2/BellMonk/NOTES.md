# The Bell Monk

Designed here like the Plague Doctor, from `Concepts/NewEnemyIdeas2.png`. `make_drawings.py` draws the parts for the three health versions and the
effect picture (face, legs and hands come from `people_draw.py`), `make_motions.py` writes the rig and the poses (skeleton, falls and hits come from
`people.py`, shared by the Torch Peasant, the Bell Monk and the Crossbowman). Then build the three `.json` files and run
**Tools > Enemies > Import Bell Monk Sheets (30 fps)** in Unity, outside Play mode. Cells are 412x372.

- `EnemyWithStates.cs` holds what the three have in common: distance, hits (0.433 s), kicked (0.867 s), stunned, executed (his head comes off
  after 0.3 s), death. The animator state always has the same name as the script's state.
- His timers are on `Enemy_BellMonk.prefab` (`EnemyBellMonk.cs`): the bell sounds 0.7 s into `ring` (1.5 s), the blow lands 0.533 s into `strike`
  (0.933 s), `parried` takes 0.933 s.
- `BellBlessing.cs` makes the others faster and takes it back. The golden ring is `Assets/003-Prefabs/BellRing.prefab`; its picture
  `PixelArt-BellRing.png` is a copy of `BellMonk_light.png` that was sliced once.
- `Assets/009-Sounds/SFX/Bell/HandBell.wav` was made by a script. Put another clip on the child `Bell Sound` of the prefab to change it.
- He spawns in the Courtyard only: the last entry of `EnemySpawner.prefab`, from floor index 3. Always add new enemies at the end of that list: several
  rooms override entries 1 and 2 by position, so an entry in the middle vanishes there and shifts the others.
