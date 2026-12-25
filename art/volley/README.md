# Changing Volejboll!'s people by hand

Everybody is in **`players.blend`** (Blender 5.1): eighteen players and the umpire, each in a collection of their own name. All of them have the same
simple body and the same skeleton, standing with their arms out. The file is the original: nothing writes over it.

1. Open `players.blend` and change what you like:
   - **Shape**: edit the mesh (Tab), sculpt it, or put your own mesh in its place. Your own mesh needs the bones' names as vertex groups (`Hips`, `Chest`,
     `Head`, `Tail`, `UpperArm.L`, `LowerArm.L`, `Hand.L`, `UpperLeg.L`, `LowerLeg.L`, `Foot.L` and the same with `.R`); parent it to the person's rig *With
     Automatic Weights* and Blender makes them. Keep the object's name (`You`, `Drita`, ...).
   - **Colours**: the *Base Color* of each material. A word in the material's name says how it shines (`Skin`, `Hair`, `Gloss`); everything else is cloth.
     `Team` takes the colour of the side they play for.
   - **Faces and numbers**: `volley_faces.png` in the game's `Art` folder: a row a face, five looks across (looking, blinking, straining, glad, sorry). Paint on
     it in any program.
   - Leave the bones where they are: the game moves them by itself.
2. In Blender's *Scripting* tab choose the text **Export to Tundu** and press play (Alt+P).
3. Go to Unity: it takes the new file in by itself. Press play in `Games/Volley/Volley.unity`.

The names of the fourteen opponents are `VolleyLevel.Names`: a person's model has the same name.

From the command line: `art/volley/run.sh --players --export` (the same export), `--players --preview` (pictures and the small portraits for the screen, then
`python tools/volley/hud.py`).

**The beach** is code: `beach.py` (`run.sh --beach --preview --export`, about 12 seconds): the court, the sea and the bay, the parasols, the bar, the palms, the people who
watch, and the light on all of it, worked out beforehand. The sand's and the sea's pictures: `tools/volley/sand.py`; the ball: `tools/volley/ball.py`; the light
everybody stands in: `tools/volley/light.py`; the screen: `tools/volley/hud.py`; the sounds: `tools/music/volley_sfx.py`.
