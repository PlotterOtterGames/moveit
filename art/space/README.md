# Changing Yjet!'s models by hand

Everything that stands on the planets is in **`yjet.blend`** (Blender 5.1). There are only **eight** models, and the star that flings one on:

`Tree` `Pine` `Palm` `Cactus` `Rock` `Crystal` `Mushroom` `Lollipop` · `Star`

The file is the original: nothing writes over it.

1. Change what you like:
   - **Shape**: ordinary meshes. Keep the object's name, its origin (on the ground, in the middle of the foot; the star's in its middle) and its scale at 1
     (Ctrl+A, *Scale*). Keep surfaces closed and let the foot go a little into the ground: planets are round.
   - **Colours**: a material each: change its *Base Color*. The soft gradients are painted into the corners (*Vertex Paint*, the attribute `Paint`).
   - Keep one under about 1000 triangles (the export prints them).
2. *Scripting* tab, the text **Export to Tundu**, Alt+P.
3. Go to Unity: it takes the file in by itself.

## One model, several planets

The part with the material **`Main`** is what gets another colour on another planet: a pine is green at home and white on the ice, a crystal rose, blue or
glowing orange. So a change to `Pine` changes both. The colours are the table `COATS` in `kit.py`:

| Model | also as |
|---|---|
| Pine | `PineSnow` (ice) |
| Rock | `RockSand` (desert), `RockLava` (lava), `RockMoon` (moon) |
| Crystal | `CrystalRose` (crystal), `CrystalIce` (ice), `CrystalEmber` (lava) |
| Mushroom | `MushroomTeal` (the green planet) |
| Lollipop | `LollipopMint` (candy) |

## What stands where

One table in the game, `Growth.Of` in `Games/Space/Scripts/Growth.cs`: at most two things a planet, how many groups, how many in a group, how big. The gas and the
rainbow planets have nothing on them. If you make something much taller or wider, tell the game there: `Tall`, `Wide`, `Solid`.

## Pictures and starting over

`run.sh --preview [names]` makes pictures in `previews/` (every model from two sides, and in all its colours). `run.sh --make --again` starts over from the scripts
(`things.py`) and **throws the changes made by hand away**.

Not in here: the astronaut (`art/chibi`), the planets (`tools/space/heights.py` paints their maps, `cubes.py` puts them on a cube and shapes the ground), the
ground's brush strokes and the sea's glints (`tools/space/dabs.py`), the game's name and the little people (`tools/space/lettering.py`, `hud.py`), the sounds
(`tools/music/yjet_sfx.py`) and the song (`tools/music/voyage_songs.py`).
