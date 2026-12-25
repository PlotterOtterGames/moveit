# Iks!'s look (2026-12-25)

A photo booth, and the living paintbrush of Pikturo! (`art/paint/pal.blend`) painting on its mirror. Everything here is made by code; nothing is hand-made yet.

| What | Made by | Goes to `Assets/Games/Iks/Art` |
|---|---|---|
| The booth (frame, lamps, curtain, the photos' slot) | `booth.py` (Blender, Cycles): `bash art/iks/run.sh` (1-2 minutes; `--part 0.4 --samples 32 --out <absolute folder>` for a quick look) | `iks_booth.png`, `iks_lamps.png` (the lamps lit), `iks_booth.json` |
| The wet paint: strokes, splats, drops | `tools/iks/ink.py [--preview]` (10 s) | `iks_ink.png` (R shade, G gloss, B edge, A paint: the game gives the colour) |
| The screen's small pictures: digits, the white person, star, crown | `tools/iks/hud.py [--preview]` | `iks_ui.png` and `Scripts/IksSheet.cs` |

Previews go to `tools/iks/out` and `art/iks/previews` (not in git).

**Where things are**: booth pixels, a 1920 x 1080 screen with y down; the picture itself is 2240 wide, 160 more on each side for wider screens. The numbers stand in three places that must agree:
the top of `booth.py`, `IksKit` in the game (`Mirror`, `Lamps`, `Lamp`, `Slot`, `Stand`) and `iks_booth.json`. The strokes' places on `iks_ink.png` are in `ink.py`'s `main` and at the top of
`IksInk.cs`.

After new pictures: Unity imports them by itself (`Editor/IksArtImport.cs`); the scene is made by *MoveIt -> Build Iks Scene*.
