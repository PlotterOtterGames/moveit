# Changing Vishu!'s clothes by hand

Every garment, the hair, the hats, what goes in the hand and the doll herself are in **`wardrobe.blend`** (Blender 5.1), a collection each, side by side.
The file is the original: nothing writes over it.

1. Change what you like. Behind each garment stands a grey copy of the doll's body to fit it on (it can't be picked and isn't exported).
   - **Shape**: ordinary meshes. Move, sculpt, cut, add. Keep the object's name and its origin; leave its scale at 1 (Ctrl+A, *Scale*, if you scaled it).
     It must stay on this body: the game carries it over to the player's own.
   - **Stuffs**: ordinary materials. The ones called *(chosen colour)* are grey on purpose: the game gives them the colour the player picks (#D4D4D4 = exactly
     that colour, lighter or darker = lighter or darker). All others keep the colour you see. A new material that should take the chosen colour needs the
     custom property `tint` = 1.
   - **How it follows the body**: from its object's custom property `ties`: `torso`, `arm`, `frill` (a loose sleeve: follows a raised arm half the way), `skirt`,
     `tail`, `leg`, `head`, `hair`, `cape`, `wing`, `held`.
     New parts in a mesh follow the same way as the object; the vertex groups are there to look at, the export works them out again.
   - `both` = 1: a thin cloth seen from both sides. `alpha`: how see-through (the fairy wings).
2. *Scripting* tab, the text **Export to Tundu**, Alt+P. It saves the file and bakes only what you changed (about 10 seconds a garment).
3. Go to Unity: it takes the files in by itself.

## The doll and her face

She is the collection **`doll`** (her hair: **`dollhair`**), objects with ordinary names:

- **`doll.body`**: skin, white top, blue shorts, socks and shoes in one mesh. Every garment is cut for this body: move her face, hair, hands, legs and shoes as you
  like, but leave the trunk, the shoulders, the skull above the eyes and the places of the eyes, or the clothes, hats and glasses no longer sit.
- **`doll.eyes open`, `doll.eyes shut`, `doll.eyes happy`** (with the brows) and **`doll.mouth smile`, `doll.mouth grin`, `doll.mouth oh`**: the game shows one pair of
  eyes and one mouth at a time. Only the first of each is visible in the file: click the little eye next to a name in the outliner (top right) to see
  another, and hide the one it lies on. Keep the names. Which one shows when: `DollPoses.cs` (the poses' `Eyes` and `Mouth`, `Face` for blinking and "oh!").
- To change an eye or a mouth: pick the object, Tab, move the points (G). Keep the patches a hair in front of the skin, as they are, the shine in front of the brown
  and the brown in front of the black.
- **Colours**: the materials *Eye*, *Eye, brown*, *Eye shine*, *Brow*, *Lips*, *Mouth*, *Teeth*, *Tongue*: plain colours, shown exactly as you pick them (Base Color).
  *Skin* has two: the skin and, in the node called *Blush*, the pink of the cheeks.
- **Where she blushes** (cheeks, nose, ears, fingers, knees) is painted: pick `doll.body`, *Vertex Paint* mode, white = pink, black = skin. (The attribute "Blush".)
- Her hair takes its colour from the game (`DollHair` in `OutfitRenderer.cs`), the clip keeps its own (*Clip*).

If only `doll.body` changed, the export measures the shade of every garment on her again (a second each); their own pictures stay.
`redoll.py` makes her anew from `doll.py` and `hair.py` and leaves every garment alone: it throws away what was changed by hand **on her**.

What the export does (`export.py`): lays each garment out flat, bakes the studio's light into its picture (so the box works out no light at all), makes a lighter
mesh for the game (at most 6 500 triangles a piece, the doll about 12 000; the original keeps its detail), measures the soft shade it throws on the body. `pack.py` puts the
result into `Assets/Games/Dress/Art/Wardrobe`. The baked garments are kept in `baked/` (not in git).

    ./run.sh --export [items]      bake what changed (or these items) and pack
    ./run.sh --rooms [boutique|stage]   render the two rooms (room.py; the boutique's rail and shelves hold garments from the .blend)
    ./run.sh --remake <items> --again   make only these anew from the scripts (THEIR changes made by hand are gone, all the others stay)
    ./run.sh --make --again        start over from the scripts: THROWS THE CHANGES MADE BY HAND AWAY
    ./look.sh D:/out.png @doll @dollhair @top_fairy --doll --turns 0,40 --face happy,grin     a quick picture of what is in the .blend
    ./look.sh D:/out.png tops.top_fairy --doll --poses stand,up --turns 0,40,180 --colour top_fairy=#8FC3A2     a quick picture of a script's garment

**How long a top is** matters in the game: the player's own clothes show from its hem on, and their arm from the end of its sleeve. `pack.py` measures both (and a
skirt's hem) from the mesh, so they follow whatever you change.

**Does it still fit a real person?** `DressFitTests` (PlayMode, only when asked) puts every garment on a recording of somebody and takes a picture of each in sixteen poses.
The recordings show people at home: they and the pictures stay in `unity/captures` on this computer.

A new garment needs a line in `DressCatalog.cs` too (its name, colours, themes); its collection has the same name as its id there.

The scripts (`tops.py`, `bottoms.py`, `hair.py`, `extras.py`, `doll.py`; tools in `kit.py`) are how the wardrobe was first made: the folds of the gown and the
winter skirt are a real cloth simulation. `ties.py` says how things hang on the body's bones; `OutfitBody.cs` in the game is the same sum: after changing
either, run `python reference.py` and the test `OutfitBodyTests`.
