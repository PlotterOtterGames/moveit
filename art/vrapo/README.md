# Changing Vrapo!'s models by hand

Everything is in **`vrapo.blend`** (Blender 5.1): Dino with his skeleton and clips, the obstacles, the plants (and beside them their plainer twins
for the distance), the clouds. The file is the original: nothing writes over it.

1. Change what you like:
   - **Shape**: Dino and the obstacles are low cages of quads with a *Subdivision* modifier: edit the cage (Tab). The plants are plain quads. Keep the
     object's name, its origin on the ground and its scale at 1 (Ctrl+A, *Scale*, if you scaled it).
   - **Colours**: the soft gradients (dark teal under a crown, lime on top) are painted into the corners: *Vertex Paint* mode, the attribute
     `Paint`. Small things of one colour (petals, eyes, claws, egg spots) have a material: change its *Base Color*. Dino's skin is both: the material's
     colour times the paint.
   - **A plant's twin** (`Palm Far`) is what one sees from about 30 m on (and in the forest's back rows). Everything else between fine and plain the
     export makes itself: beside the path it keeps about half of a plant's triangles (`export.py` `pieces`; flowers and ferns more, `FINE`: thinned
     like a bush they are in tatters), in the second row fewer, beyond 50 m only what's big. So model as fine as you like to work. If you change a plant's shape much, change its twin too, or delete the
     twin: then the plant itself is drawn there.
   - **Dino's clips** are his actions (`Run`, `Jump`, ...). Keep their names and lengths. His bones' names are used by Vishu! and Gara! too.
2. *Scripting* tab, the text **Export to Tundu**, Alt+P.
3. Go to Unity: it takes the files in by itself.

The game's rules use the models as they are: an obstacle's height, width and depth are measured and written to `RunnerSizes.cs`.
Something to jump over has to stay under 0.75 m, something to duck under has to leave 1.1 m free, something to go round has to be higher than 1.8 m
(`RunnerTrackTests` checks).

What stands where is in `valley.py`: `HEROES` are the things placed by hand (six stretches of 24 m, a line a thing: what, x, z, turn, size; and where
the clearing is), `VERGE`, `EDGE` and `BACK` what grows between them. Then `art/vrapo/run.sh --export`.

The light, the shadows and the thin warm rim are worked out by the export (`bake.py`) and stored in the corners; the game only multiplies them with the
hour's colours. So a new plant costs the box its corners and nothing else: half a near stretch (12 m) has 9 500 to 12 500 of them, and shouldn't get more (the export prints them).

`run.sh --preview` makes pictures as the game shows it, in `previews/`. `run.sh --make --again` starts over from the scripts (`dino.py`, `rig.py`,
`pieces.py`, `plants.py`) and **throws the changes made by hand away**.
