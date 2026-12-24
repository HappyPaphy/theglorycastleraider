# The Torch Peasant

Designed here like the Plague Doctor, from `Concepts/NewEnemyIdeas2.png`. `make_drawings.py` draws the parts for the three health versions and the
effect picture (face, legs and hands come from `people_draw.py`), `make_motions.py` writes the rig and the poses (skeleton, falls and hits come from
`people.py`, shared by the Torch Peasant, the Bell Monk and the Crossbowman). Then build the three `.json` files and run
**Tools > Enemies > Import Torch Peasant Sheets (30 fps)** in Unity, outside Play mode. Cells are 412x372.

- `EnemyWithStates.cs` holds what the three have in common: distance, hits (0.433 s), kicked (0.867 s), stunned, executed (his head comes off
  after 0.3 s), death. The animator state always has the same name as the script's state.
- His timers are on `Enemy_TorchPeasant.prefab` (`EnemyTorchPeasant.cs`): in `pour` (1.5 s) oil runs from 0.2 to 0.7 s and the torch touches it at
  0.933 s. A hit or kick before that and nothing burns.
- The fire is `Assets/003-Prefabs/FireLine.prefab` (`FireLine.cs`): length, duration, damage pause and the `gap` that always stays free beside it.
  Its picture `PixelArt-FireLine.png` is a copy of `TorchPeasant_fire.png` that was sliced once: the importer does not touch it.
- He spawns in the Prison only: `Assets/Resources/Enemies/FloorEnemyTables.asset`.
- The flame of his torch uses `"spring": {"upright": 35}` (`burn_upwards` in `animate.py`): it always burns upwards on the screen and leans up to 35
  degrees behind the movement, whatever the torch does.
