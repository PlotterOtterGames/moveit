"""Dueli!'s menu tune (2026-12-25, for the cherry field; the one by the sea before it, "Shpata në Diell", is in D:/Backups/dueli-platform-look-2026-12-25/music).
Original, Wii-style like the rest of Tundu's music (see music/README.md). A duel has no tune, only drums (blade_sfx.py); this one plays
over the menu's slow look along the field:

    blade   "Fusha me Lule"   a still morning, the wind in the grass (G major without its fourth most of the time, 84 BPM, straight, 20
                              bars, ~57 s): a harp in slow broken chords, a flute's long simple tune, plucked strings and a few
                              bells answering, a soft bass, a shaker like dry grass, two sticks of wood; in the middle the ocarina has it

    python tools/music/compose.py --force blade
    python tools/music/render.py blade
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import compose as C  # noqa: E402
from compose import BAR, FINGER_BASS, FLUTE, GLOCK, HARP, KICK, M, OCARINA, PAD, PIZZ, RIM, SHAKER, Song, WOOD_HI, WOOD_LO, pitch  # noqa: E402


def blade():
    s = Song("blade", "Fusha me Lule", 84,
             "G | Em7 | C | D | G | Em7 | C | D | Em7 | Bm7 | C | G | Am7 | D | G | G | C | D | Em7 | D", swing=0.0, seed=1225)
    lead = s.track("Flute", 0, FLUTE, 98, 58, 60)
    mid = s.track("Ocarina", 1, OCARINA, 86, 70, 60)
    harp = s.track("Harp", 2, HARP, 88, 46, 55)
    pizz = s.track("Pizzicato", 3, PIZZ, 70, 80, 40)
    bell = s.track("Bells", 4, GLOCK, 54, 88, 60)
    pad = s.track("Strings", 5, PAD, 50, 64, 60)
    bass = s.track("Bass", 6, FINGER_BASS, 78, 64, 15)
    kit = s.track("Drums", 9, 0, 56, 64, 30)
    s.melody(lead, M("D5:3 E5:1 G5:4 | B5:3 A5:1 G5:2 E5:2 | G5:3 A5:1 E5:4 | D5:6 r:2 | "
                     "D5:3 E5:1 G5:2 B5:2 | D6:3 B5:1 A5:2 G5:2 | A5:3 G5:1 E5:2 G5:2 | A5:6 r:2"), velocity=90, legato=0.95)
    s.melody(mid, M("B4:2 E5:2 G5:3 A5:1 | F#5:3 E5:1 D5:4 | E5:2 G5:2 A5:3 B5:1 | G5:6 r:2 | "
                    "C5:2 E5:2 A5:3 G5:1 | F#5:2 A5:2 D6:4 | B5:8 | r:8"), velocity=84, legato=0.95, start=8 * BAR)
    s.melody(lead, M("E5:3 G5:1 A5:2 G5:2 | F#5:3 A5:1 D6:4 | B5:3 A5:1 G5:2 E5:2 | D5:2 E5:2 A5:4"), velocity=88, legato=0.95, start=16 * BAR)
    # the harp: each chord slowly upward, two notes high at its end
    for bar, notes in enumerate(("G3 D4 G4 B4 D5 B4 G4 D4", "E3 B3 G4 B4 D5 B4 G4 B3", "C3 G3 E4 G4 C5 G4 E4 G3", "D3 A3 D4 F#4 A4 F#4 D4 A3",
                                 "G3 D4 G4 B4 D5 B4 G4 D4", "E3 B3 G4 B4 E5 B4 G4 B3", "C3 G3 E4 A4 C5 G4 E4 G3", "D3 A3 D4 A4 D5 A4 F#4 A3",
                                 "E3 B3 E4 G4 B4 G4 E4 B3", "B2 F#3 D4 F#4 A4 F#4 D4 F#3", "C3 G3 E4 G4 B4 G4 E4 G3", "G2 D3 B3 D4 G4 D4 B3 D3",
                                 "A2 E3 C4 E4 G4 E4 C4 E3", "D3 A3 C4 F#4 A4 F#4 C4 A3", "G3 D4 G4 B4 D5 G5 B5 G5", "D5 B4 G4 D4 G3 D4 G4 B4",
                                 "C3 G3 E4 G4 C5 G4 E4 G3", "D3 A3 D4 F#4 A4 F#4 D4 A3", "E3 B3 G4 B4 D5 B4 G4 B3", "D3 A3 D4 F#4 A4 D5 A4 F#4")):
        s.melody(harp, M(" ".join(n + ":1" for n in notes.split())), velocity=64, legato=1.6, start=bar * BAR)
    for bar, notes in ((3, "r:4 A4:1 D5:1 F#5:1 A5:1"), (7, "r:4 D5:1 A4:1 F#4:1 D4:1"), (11, "r:6 D5:1 B4:1"), (14, "r:4 D5:1 B4:1 G4:1 B4:1"), (15, "G4:1 r:1 D5:1 r:1 B4:1 r:3"), (19, "r:6 A4:1 C5:1")):
        s.melody(pizz, M(notes), velocity=70, legato=0.5, start=bar * BAR)
    for bar, notes in ((1, "r:6 D6:2"), (5, "r:7 G6:1"), (9, "r:6 A6:1 F#6:1"), (13, "r:7 D6:1"), (15, "r:4 G6:1 D6:1 B6:2"), (18, "r:6 B6:1 G6:1")):
        s.melody(bell, M(notes), velocity=60, legato=1.2, start=bar * BAR)
    s.comp(pad, [(0.0, 3.8)], low=pitch("G3"), high=pitch("E5"), velocity=44, size=3)
    for bar, notes in enumerate("G1 E1 C2 D2 G1 E1 C2 D2 E1 B1 C2 G1 A1 D2 G1 G1 C2 D2 E1 D2".split()):
        s.melody(bass, M(f"{notes}:5 r:1 {notes}:2"), velocity=72, legato=0.9, start=bar * BAR)
    s.drums(kit, {
        SHAKER: "o...x...o...x.o.",
        WOOD_HI: "................" + "............x..." + "................" + "..........x.x...",
        WOOD_LO: "................" + "..............x." + "................" + "..............x.",
        KICK: "x.........o.....",
    })
    return s


SONGS = {"blade": blade}
