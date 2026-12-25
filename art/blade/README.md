# Changing Dueli!'s people by hand

Everybody is in **`people.blend`** (Blender 5.1): ten people, each in a collection of their own name, and the wooden sword. All of them have the same
simple body and the same skeleton, standing with their arms out. The file is the original: nothing writes over it.

1. Open `people.blend` and change what you like:
   - **Shape**: edit the mesh (Tab), sculpt it, or put your own mesh in its place. Your own mesh needs the same bone names as
     vertex groups (`Hips`, `Chest`, `Head`, `UpperArm.L`, `LowerArm.L`, `Hand.L`, `UpperLeg.L`, `LowerLeg.L`, `Foot.L` and the same with `.R`); parent it to
     the person's rig *With Automatic Weights* and Blender makes them. Keep the object's name (`Ari`, `Bora`, ...).
   - **Colours**: the *Base Color* of each material. A word in the material's name says how it shines: `Skin`, `Hair`, `Shoes`; everything else is
     cloth. The sword's `Team` (the painted flat of the blade) takes its owner's colour, `Trim` is the edge of a shirt.
   - **Faces**: `blade_faces.png` in the game's `Art` folder, a row a person, four looks across (looking, blinking, hurt, glad). Paint on it in any
     program. Only the material with `Face` in its name shows it.
   - Leave the bones where they are: the game moves them by itself.
2. In Blender's *Scripting* tab choose the text **Export to Tundu** and press play (Alt+P).
3. Go to Unity: it takes the new file in by itself. Press play in `Games/Blade/Blade.unity`.

A new person: duplicate one (mesh and rig), give both a new name, then add the name in `BladeLooks.cs` (`Ladder`).
Around 10,000 to 13,000 triangles a person is fine.

From the command line: `art/blade/run.sh --people --export` (the same export), `--people --preview` (pictures and the small portraits for the
screen, then `python tools/blade/hud.py`). The field is code: **`field.py`** (the two old cherry trees, the way between them,
the grass, the hills; the stump things are cut on), with the light worked out by rays and painted into the corners, so the TV box works out none:

    art/blade/run.sh --field --preview behind wide     pictures as the game shows it (art/blade/previews; half a minute)
    art/blade/run.sh --field --ground --export         the way from above (blade_ground.png) and the models (BladeField.fbx) into the game

`TREE` there and `BladeRules.TreeAt` are the same place. What gets cut: `things.py`. The first three looks this was chosen from: `looks/`.
The menu's two pictures are taken in the game: the play test `BladePicturesTests.Cards`, then `python tools/blade/hud.py --cards`.
