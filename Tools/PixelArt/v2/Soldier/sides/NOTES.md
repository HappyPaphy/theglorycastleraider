Trial: the Soldier from eight sides (five drawn, three mirrored). Not in the game yet.
1. `blender -b --factory-startup -P draw_sides.py` draws his head, coat, belt, legs and shoes from the other sides below his own sheet, and writes `Soldier/Soldier.json` here.
2. `blender -b --factory-startup -P animate_sides.py -- build Soldier/Soldier.json none`, then `... -- render Soldier/Soldier.json [animations] view=45` (also 90, 135, 180). Uses the same motions.json as the front.
3. `make_page.py` (Blender's own python) writes `../Soldier_8sides.html`.
In the rig a part has `views` (sides that show it) and `face` (the side it was drawn for). A falling body twists so that it lies across the picture.
Size, trimmed: front 7.2 million pixels, the four other sides together 27 million, per health look.
The front hides the blade behind his head and makes it bigger instead of nearer (`blade` keys). From the other sides that shows, so draw_sides.py removes those keys and gives the two attacks a real swing (`SWING`). `view_yaw` turns a swing that one side would hide behind the body. Side cells are 160 px wider (472x312), same middle.
