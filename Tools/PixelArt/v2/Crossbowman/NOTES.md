# The Crossbowman

Designed here like the Plague Doctor, from `Concepts/NewEnemyIdeas2.png`. `make_drawings.py` draws the parts for the three health versions and the
effect picture (face, legs and hands come from `people_draw.py`), `make_motions.py` writes the rig and the poses (skeleton, falls and hits come from
`people.py`, shared by the Torch Peasant, the Bell Monk and the Crossbowman). Then build the three `.json` files and run
**Tools > Enemies > Import Crossbowman Sheets (30 fps)** in Unity, outside Play mode. Cells are 412x372.

- `EnemyWithStates.cs` holds what the three have in common: distance, hits (0.433 s), kicked (0.867 s), stunned, executed (his head comes off
  after 0.3 s), death. The animator state always has the same name as the script's state.
- His timers are on `Enemy_Crossbowman.prefab` (`EnemyCrossbowman.cs`): the bolt leaves 1.0 s into `shoot` (1.4 s) and he stops following the
  player 0.25 s before that; `reload` takes 2.5 s, `parried` 0.933 s.
- The flying bolt is `Assets/003-Prefabs/CrossbowBolt.prefab` (`CrossbowBolt.cs`): the Archer's arrow, shorter and with a pale trail.
- He spawns in the Castle only: `Assets/Resources/Enemies/FloorEnemyTables.asset`.
