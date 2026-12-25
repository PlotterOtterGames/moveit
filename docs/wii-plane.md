# Wii Sports Resort's plane, read from its code, and Yjet!'s (2026-12-24)

**Since 2026-12-25 this is the astronaut's jetpack** (`Flyer`, `WingReader`): the little plane is gone (`D:\Backups\yjet-plane-main-2026-12-25`), its way of flying stayed. What is said below
about stars, rings, balloons and 92-124 m worlds is the plane's game.

The user asked for Yjet! to take "some inspirations for the physics and flying" from the plane game (Air Sports: Island Flyover and Dogfight).
This is what the code says, in our own words and numbers, and what Yjet! took. **It was read, not watched**: unlike Swordplay (docs/wii-sword.md) nobody ran
it in Dolphin with a scripted remote, so what follows are its constants, not measurements of the picture. Nothing of Nintendo's is in the repository:
the decompiled scene is `D:\WiiStudy\pln` (`pln_v.c`: with the constants put in), the scripts `D:\WiiStudy\scripts8` (`r13init.py`, `subst_pln.py`), the
way of reading as in docs/wii-tennis.md and docs/wii-sword.md. Addresses are in Resort's `WiiSports2P.dol` (the `PlnScene`).

## How it flies

| | Wii Sports Resort | where |
|---|---|---|
| **Input** | the remote is held like a paper plane: its own roll and pitch are the plane's; full at 126° of roll, 90° of pitch; smoothed 0.1, then 0.8 a frame | `0x80434334` |
| **What one sees** | the drawn plane takes the remote's attitude at once (0.15 a frame, 0.08 near level); the way it flies comes after it | `0x80431C78` |
| **Turning** | the roll yaws it: 0.0024 a frame² at full, damped 0.99; pitching 0.0012 | `0x8043112C` |
| **Speed** | thrust 0.035, drag 1 % a frame; faster (B) +0.03, slower (A held) -0.02: about 1 : 1.86 : 0.43; side slip halved every frame | `0x8043112C` |
| **Climb and dive** | a dive adds 0.03 × how steep; a climb costs nothing | `0x8043112C` |
| **Let go** | it levels itself | `0x8043112C` |
| **Tricks** | a flick of the remote is a barrel roll, one to three by how hard | `0x8042F7A4` |
| **The camera** | behind and 9° above, 50° of view, further back and wider with pitch, leans with 0.4 of the roll, its "up" follows slowly | `0x8043300C` |

What there is to do: 80 "i" points to fly near to, balloons to pop, a guide plane to follow, three times of day, five minutes on the clock; two players chase
each other's balloons. White threads at the wingtips in hard turns, spray, sand and leaves when one flies low.

## What Yjet! took

The arms held out are the wings: their tilt is the roll, both higher or lower the pitch. No remote, a camera that is ~60 ms behind, and small children; so:

- **The plane tips with the arms at once, the way it flies follows** (`Flyer`: `SeenFollows` 0.055 s, `FollowTurn` 0.13, `FollowClimb` 0.16). This is the part of
  Wii's that makes the plane feel like one's own hand, and it matters more behind a camera than with a remote.
- **It flies on by itself, levels itself, a dive makes it quicker, a climb costs nothing.** Cruise 17 m/s, 9 to 34. No buttons for faster and slower: dust, rings
  and dives do it.
- **The arms flung over = a barrel roll** (`WingReader.TakeFling`), for the fun of it.
- **The camera**: behind, a little above, after the turns a moment later, leaning 0.3 of the roll, wider with speed. It looks down by as much as the horizon of so
  small a world lies below.
- **Threads at the wingtips, spray and dust when low**, in the ground's own colour.
- Full at **30° of the arms' line** (the remote's 126° are a wrist's; nobody holds their arms at that).

Not taken: the clock, the points to tick off (there are only the five stars), the map, the dogfight.

## Ours

- **Round worlds** of 92-124 m radius: half a minute round, no edge to turn back at, the horizon always near. The planets are the old Yjet!'s own (the user likes
  them): the same maps and colours, now ground that is really there (`Ground`: 6 × 129 × 129 corners).
- **One can't crash**: the ground pushes back softly (`Flyer.Cushion`), a hard touch is a bump. In 57 600 random steps 3 bumps.
- **Help one doesn't notice** (`Visit.Help`): near a goal the arms' wish is nudged toward it; a ring turns to who comes for it, balloons and clouds drift to the
  plane. Arms that hang for a second: the plane keeps to the trail by itself.
- **How long a world takes** (`FlightTests`, simulated people with a camera's lag): a good player 103 s, a child 120, a small child 209; all 24 worlds 41 / 48 / 84 min.
