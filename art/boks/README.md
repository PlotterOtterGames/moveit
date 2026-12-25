# Changing Boks!'s boxers by hand

Everybody is in **`boxers.blend`** (Blender 5.1): you (`You`, red, and `You2`, blue, for two people) and the twelve opponents, each a collection of their own
name. They are all the same simple body in other colours, with another head of hair. The file is the original: nothing writes over it.

1. Open `boxers.blend` and change what you like:
   - **Colours**: the *Base Color* of each material. Rough = cloth, smooth = it shines (leather), metallic = gold. The colour of the gloves is also the colour of
     that boxer's health on the screen and of the trail behind their punches.
   - **Shape**: edit a part's mesh (Tab), sculpt it, or put your own mesh in its place. A part moves with what its name says: `Genti Head`, `Genti Body`,
     `Genti Hips`, `Genti Thigh.L`, `Shin.L`, `Shoe.L`, `Glove.L` and the same with `.R`. More parts are welcome: call them the same plus a word
     (`Genti Head hat`, `Genti Body chain`) and they go along. Leave the origin (the orange dot) of the main parts where it is: that is the joint.
   - **Faces**: `boks_faces.png` in the game's `Art` folder: a row a face, seven looks across (looking, blinking, hit, glad, punching, sorry, dizzy). Paint on
     it in any program.
2. In Blender's *Scripting* tab choose the text **Export to Tundu** and press play (Alt+P). It thins every part out by itself: model as finely as you like.
3. Go to Unity: it takes the new file in by itself. Press play in `Games/Ring/Ring.unity`.

**How an opponent boxes** is one line each in `RingRoster.cs` (`Opponents`): their name (a boxer's model has the same name), how good they are from 0 to 1, their
guards and a few habits. The order there is the ladder: four in the club, four by the sea, four on the big night, the last of each four with a belt.

From the command line: `art/boks/run.sh export` (the same export), `art/boks/run.sh portraits` (the small faces for the screen, then
`python tools/boks/hud.py --write`).

**The three places** are code: `scenes.py` puts them together from the things in `places.py`; `run.sh scenes sea|club|night` renders a finished picture,
`run.sh bake sea|club|night` works out all the light and writes them for the game (a minute or two each; one at a time). The faces: `tools/boks/faces.py`; the screen's sheet:
`tools/boks/hud.py`; the title's song: `tools/music/ring_songs.py`; the punches' sounds: `tools/music/ring_sfx.py`.
