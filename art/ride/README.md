# Lunapark!'s ride (2026-12-25)

One roller coaster through the whole fair, instead of six booths. What is where:

| | |
|---|---|
| **`ride.blend`** | the models: the car, balloons, bar, posts, station, big wheel, carousel and horses, tents, boats, lamps, the cart. **Change them by hand**, then run the text *Export to Tundu* in it, or `./run.sh --things`. Those that stand in the fair (station, tents, wheel's legs, lamps, cart) also need `./run.sh --world`. `./run.sh --make --again` writes it anew from `things.py` (hand-made changes are gone then) |
| `track.py` | the way: its points (`WAY`), how the car leans, its speed, **the camera behind it** (`view`) and the start screen's (`title`): `Scripts/RideTrack.cs` `View`, `Title` are the same: change both, then `--world` and `--clear` |
| `world_plan.py`, `scenery.py` | the land, where tents, paths, trees, flowers and people are |
| `models.py` | the rails and legs, the long tent, the loop's arch; plants from Vrapo!, people from `people.py` |
| `world.py` | the fair for the game: the camera is on rails too, so every 24 m has a mesh of its own with just what its cameras see (Cycles says which triangles), the light worked out in every corner |
| `shapes.py` | the boards' shapes (`--shapes`, then `python shapes.py`: `Scripts/RideShapes.cs`) |
| `togame.py` | what moves and what lies far away: `Art/ride_things.bytes` |

    ./run.sh --things          15 s: the models into the game
    ./run.sh --world           90 s: the fair into the game (--no-ground: without its painted ground)
    ./run.sh --clear           12 s: does anything stand between the camera and the two in the car, anywhere on the way? Run it after moving the way, the tent, a tree
    ./run.sh --look            every model in one picture (previews/)

Then in Unity *MoveIt -> Build Arcade Scene* (only after a change of materials or files), and look: `unity/captures/ride/unity.sh play "MoveIt.Games.Arcade.Tests.RidePicturesTests.TheWay"` with `RIDE_SHOTS=104,298` (metres), `RIDE_RIDE=1-12`, `RIDE_TWO=1`; `sheet.py out.jpg way_104 way_298`.

The screen's pictures: `tools/ride/hud.py`. Sounds and songs: `tools/music/ride_sfx.py`, `ride_songs.py`.
