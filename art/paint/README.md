# Pikturo!'s character, room and tools: changing them by hand

## The living paintbrush: `pal.blend`

Its body is the brush's handle, the gold ring its headband, its hair the bristles: the tip is always in the colour one paints with. The file is the
original: nothing writes over it.

1. Open `pal.blend` (Blender 5.1) and change what you like:
   - **Shape**: low cages of quads with a *Subdivision* modifier (Tab). It stands at the origin, 1.17 m tall; keep the objects' names.
   - **Colours**: the materials (`Pal Blue`, `Pal Gold`, ...): their *Base Color*, times what is painted into the corners (*Vertex Paint*). On `Bristles` the
     painted alpha says how much of the paint is on the hair there: 1 = it takes the game's colour.
   - **The face**: `eyes open`, `eyes shut`, `eyes happy`, `mouth smile`, `mouth grin`, `mouth oh`: the game shows one of each.
   - **The skeleton**: `Root`, `Body`, `Hair1-3`, `Arm`, `Fore`, `Hand`, `Leg`, `Foot` (`.L`, `.R`). The game bends them by name, so keep the names; there are no clips.
2. *Scripting* tab, the text **Export to Tundu**, Alt+P.
3. Go to Unity: it takes the file in by itself.

`./run.sh --make --again` starts over from the script (`pal.py`) and **throws the changes made by hand away**.

## The rest, made by scripts

| | |
|---|---|
| `./run.sh --room` | the room behind the paper (`studio.py`) → `paint_room.png`. The board is exactly round the game's paper (`PAPER`), the two empty frames exactly where the game hangs the child's photos (`FRAMES`; the same numbers are in `PaintGame.Room.cs`) |
| `./run.sh --things [names]` | the tools and the pot of paint (`things.py`) → `things/*.png`, each with a second picture of only what takes the chosen colour |
| `./run.sh --pictures [names]` | pictures for marketing (`pictures.py`) → `brand/pikturo`: `hero`, `poses`, `poster`, `square`, `family` (with Dino and Vishu!'s doll). Then `tools/paint/poster.py` puts the name on |
| `tools/paint/hud_art.py` | the screen's sheet from all this, the name's strokes, the character's light (`--mock` lays the whole screen out for a look) |

After a change: Unity, *MoveIt → Build Paint Scene* (only if a file is new), and look at the pictures of `PaintGameTests` in `unity/captures`.
