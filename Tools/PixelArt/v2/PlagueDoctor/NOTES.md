# The Plague Doctor

Designed here like the Shield Guard, from idea 1 in `Concepts/NewEnemyIdeas.png`. `make_drawings.py` draws his parts for the three health
versions and the poison pictures, `make_motions.py` writes the poses. Then build the three `.json` files and run
**Tools > Enemies > Import Plague Doctor Sheets (30 fps)** in Unity, outside Play mode. Cells are 412x372.

- The bottle in his hand (`flask`), the one in the air (`toss`), the new one from the satchel (`second`) and the one he drops (`loose`) are
  separate parts; only one shows at a time.
- His timers are on `Enemy_PlagueDoctor.prefab` (`EnemyPlagueDoctor.cs`): the bottle leaves his hand 0.6 s into `throw` (1.5 s), `kicked`
  0.867 s, `parried` 0.933 s, hits 0.433 s, his head comes off 0.3 s into `executed`.
- The flying bottle and the cloud are `PoisonBottle.prefab` and `PoisonCloud.prefab` in `Assets/003-Prefabs`. Flight time, size, duration and
  damage are set there. Their pictures are `PixelArt-Poison.png`, a copy of `PlagueDoctor_poison.png` that was sliced once: the importer
  does not touch it.
- He spawns in the Courtyard only: the last entry of `EnemySpawner.prefab`, from floor index 3. The Prison and the Castle use
  `FloorEnemyTables.asset` instead.
