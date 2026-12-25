# Zana!'s art

Everything one sees in Zana! and on its cover (2026-12-25: the fairy of the night sky, the wood's mischief with its runes, the magic wood). Two Blender files, made once by the scripts beside them,
are **yours to change by hand**.

| File | What | Changing it |
|---|---|---|
| **`zana.blend`** | Zana on her bones, her wings, her faces | by hand; then the text *Export to Tundu* (Alt+P) or `run.sh --export` |
| **`folk.blend`** | everybody else, one object each: the three kids with golden horns, their mother, the animals; the mischief: `Imp`, `Snapper` (the biting flower), `Lump` (the young troll), `TrollMoss`, `TrollCrystal`, `TrollBlossom`; the `Rune ...` they wear | by hand; then its text *Export to Tundu* or `run.sh --export --folk` |

`run.sh --make [--folk] --again` writes a file anew from the scripts (`zana.py`; `folk.py`, `foes.py`; shared tools `shapes.py`): **what you changed in it by hand is lost**. Without `--again` it refuses.
The first look (24 December, the dandelion fairy and the ink shadows) is in `D:\Backups\zana-garden-look-2026-12-25`.

## Changing Zana by hand

- Keep the **names** of the bones (`Head`, `Arm.L`, `TailA` .. `TailD` the ponytail, `LockA.L` the locks before her ears, `Skirt.F`, `RibbonA.R`, `Wing.L`, `Winglet.R` ...) and of the faces
  (`eyes open | shut | happy`, `mouth smile | grin | oh | brave`, `brows calm | brave | worried`): the game poses her and chooses her face by them (`Assets/Games/Fairy/Scripts/ZanaFairy.cs`).
  In the file one face shows, the others are behind the little eye in the outliner.
- A new part: give it a material whose name says what it is made of (`Zana Skin`, `Zana Hair`, `Zana Dress`, `Zana Boot`, `Zana Gold` ...: how much it shines comes from there, `build.py` `GLOSS`)
  and hang it on a bone (a vertex group with the bone's name).
- Colours are the materials' own, times the corner colours called `Paint`.
- **Her wings** are flat panes with a picture: `Assets/Games/Fairy/Art/zana_wings.png` (the upper wing above, the lower one below), drawn by `tools/zana/wings.py`; paint over it as you like.
- She has about 24 000 triangles, all her faces included; the exporter prints it. Up to ~30 000 is fine.

## Changing the mischief by hand

- Bones by name here too (`Head`, `Arm.L`, `Ear.R`, `Leaf.L`, `Rune` = where the sign hangs ...): `ZanaFolk.cs` `ShadowView`.
- What is made of `Folk Hide` takes the **colour of the sign it wears**, `Folk Accent` (crest, eyes) a second colour that goes with it; both are painted in white and grey, the game gives the colour.

## Changing the wood

`garden.py` says where everything stands (x right, y up, z away from us; the kids at 0). A small look: `run.sh --garden --hour night --layer back --part 0.5 --samples 24 --out <folder>` (20 seconds).
The game's pictures: `run.sh --garden --hour dusk --samples 64`, the same for `night` and `dawn` (a minute and a half each, into `out`), then `tools/zana/plates.py` (glow, beams of light;
writes `zana_garden_<hour>.png` and `zana_front_<hour>.png`, what stands before everybody), `tools/zana/light.py` (`zana_light.png`: the hour's light on everybody, from a white and a black ball)
and in Unity *MoveIt -> Build Fairy Scene*.

## Pictures for a cover

`run.sh --pictures poster square hero poses foes family --samples 96` renders them into `brand/zana` (posed in the wood itself; `poster` and `square` print where her wand's star is), then
`motion-service-py/.venv/Scripts/python tools/zana/poster.py --tip <poster's> --tip2 <square's>` draws the light in the air and puts the name on:

- `zana-poster.png`, `zana-poster-named.png` (16:9), `zana-square.png`, `zana-square-named.png` (1:1)
- `zana-hero.png`, `zana-pose-*.png`, `zana-foes.png` on nothing (transparent), `zana-poses.png` all six poses, `zana-logo.png` the name alone
- `tundu-family.png`: Dino, Pikturo!'s brush, Zana and Vishu!'s doll

Another pose: a function in `pictures.py` (`to(x, y, z)` = a direction as one sees her from in front) and its name in `POSES`. `run.sh --wands <folder>` renders the wand the player holds.
