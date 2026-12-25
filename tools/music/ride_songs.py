"""Lunapark!'s songs (2026-12-25). Original, Wii-style like the rest of Tundu's music (music/README.md). In C: the balloons' pops climb its five-note scale (tools/music/ride_sfx.py ride_pop, C6).

    ride       "Xhiroja"        the ride: a cheeky whistle over a bouncing bass and off-beat plucks, a marimba that answers, a glockenspiel on top the last time round (C major, 138 BPM)
    ride_won   "Në stacion"     back at the station: the tune's end as a little fanfare (once)

    python tools/music/compose.py --force ride ; python tools/music/render.py ride ride_won
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import compose as C  # noqa: E402
from compose import BAR, CLAP, CRASH, FINGER_BASS, FLUTE, GLOCK, HAT, KICK, M, MARIMBA, NYLON, OCARINA, PIZZ, SHAKER, TAMB, TRIANGLE, VIBES, WOOD_HI, WOOD_LO, Song, pitch  # noqa: E402

A1 = ("G5:1 r:1 E5:1 G5:1 C6:2 G5:2 | A5:1 r:1 F5:1 A5:1 C6:2 A5:2 | G5:2 E5:1 F5:1 G5:2 C6:2 | D6:3 C6:1 D6:2 r:2 | "
      "E6:1 r:1 C6:1 E6:1 G6:2 E6:2 | D6:1 r:1 B5:1 D6:1 G6:2 D6:2 | C6:2 A5:1 B5:1 C6:2 D6:2 | C6:5 r:3")
A1C = "C | F | C | G7 | C | G | F G7 | C"
B1 = ("E6:3 D6:1 C6:2 A5:2 | B5:3 C6:1 D6:2 G5:2 | A5:3 B5:1 C6:2 F6:2 | E6:4 D6:2 C6:2 | "
      "D6:3 E6:1 F6:2 D6:2 | E6:3 D6:1 C6:2 G5:2 | A5:2 C6:2 B5:2 D6:2 | G5:2 A5:2 B5:4")
B1C = "Am7 | G | F | C | Dm7 | C | F G7 | G7"
ANSWER = ("r:8 | r:4 F5:1 A5:1 C6:2 | r:8 | r:2 B4:1 D5:1 F5:1 G5:1 B5:2 | r:8 | r:4 G5:1 B5:1 D6:2 | r:8 | r:2 C5:1 E5:1 G5:1 A5:1 C6:2")


def ride():
    s = Song("ride", "Xhiroja", 138, f"{A1C} | {A1C} | {B1C} | {A1C} | {B1C} | {A1C}", swing=0.16, seed=2511)
    lead = s.track("Ocarina", 0, OCARINA, 104, 58, 42)
    mar = s.track("Marimba", 1, MARIMBA, 92, 80, 38)
    glock = s.track("Glockenspiel", 2, GLOCK, 56, 84, 60)
    gtr = s.track("Guitar", 3, NYLON, 84, 42, 30)
    bass = s.track("Bass", 4, FINGER_BASS, 100, 64, 12)
    piz = s.track("Pizzicato", 5, PIZZ, 78, 90, 40)
    flute = s.track("Flute", 6, FLUTE, 74, 72, 50)
    kit = s.track("Drums", 9, 0, 86, 64, 22)
    s.melody(lead, M(A1), velocity=94, legato=0.72)
    s.melody(mar, M(ANSWER), velocity=84, legato=0.6)
    s.melody(lead, M(A1), velocity=98, legato=0.72, start=8 * BAR)
    s.melody(mar, M(A1), octave_shift=-1, velocity=72, legato=0.5, start=8 * BAR)
    s.melody(mar, M(B1), velocity=98, legato=0.66, start=16 * BAR)
    s.melody(flute, M("A5:8 | G5:8 | F5:8 | G5:8 | A5:8 | G5:8 | F5:4 G5:4 | B5:8"), velocity=62, legato=0.97, start=16 * BAR)
    s.melody(lead, M(A1), velocity=100, legato=0.72, start=24 * BAR)
    s.melody(glock, M(A1), velocity=46, legato=0.4, start=24 * BAR)
    s.melody(mar, M(ANSWER), velocity=84, legato=0.6, start=24 * BAR)
    s.melody(flute, M(B1), velocity=92, legato=0.88, start=32 * BAR)
    s.melody(piz, M("r:1 C5:1 E5:1 A5:1 r:1 E5:1 C5:1 E5:1 | r:1 B4:1 D5:1 G5:1 r:1 D5:1 B4:1 D5:1 | r:1 A4:1 C5:1 F5:1 r:1 C5:1 A4:1 C5:1 | r:1 G4:1 C5:1 E5:1 r:1 C5:1 G4:1 C5:1 | "
                    "r:1 A4:1 D5:1 F5:1 r:1 D5:1 A4:1 D5:1 | r:1 G4:1 C5:1 E5:1 r:1 C5:1 G4:1 C5:1 | r:1 A4:1 C5:1 F5:1 r:1 B4:1 D5:1 F5:1 | r:1 B4:1 D5:1 F5:1 G5:1 A5:1 B5:2"), velocity=72, legato=0.5, start=32 * BAR)
    s.melody(lead, M(A1), velocity=104, legato=0.72, start=40 * BAR)
    s.melody(glock, M(A1), octave_shift=1, velocity=48, legato=0.4, start=40 * BAR)
    s.melody(mar, M(ANSWER), velocity=88, legato=0.6, start=40 * BAR)
    s.comp(gtr, [(0.5, 0.28), (1.5, 0.28), (2.5, 0.28), (3.5, 0.28)], low=pitch("E3"), high=pitch("C5"), velocity=66, size=4)
    s.bass(bass, "bounce", low=pitch("E1"), velocity=92)
    s.drums(kit, {KICK: "x.......x..o....", CLAP: "....x.......x...", HAT: "o.x.o.x.o.x.o.xo", SHAKER: "................" * 8 + "o.o.o.o.o.o.o.o." * 8, TAMB: "................" * 16 + "..o...o...o...oo" * 8,
                  WOOD_HI: "..........x.x..." + "................" * 3, WOOD_LO: "..............x." + "................" * 3, CRASH: "x..............." + "................" * 7})
    return s


def ride_won():
    s = Song("ride_won", "Në stacion", 138, "F G7 | C | C", seed=2512)
    lead = s.track("Ocarina", 0, OCARINA, 104, 58, 42)
    glock = s.track("Glockenspiel", 1, GLOCK, 74, 82, 60)
    mar = s.track("Marimba", 2, MARIMBA, 96, 46, 38)
    vib = s.track("Vibraphone", 3, VIBES, 70, 64, 60)
    kit = s.track("Drums", 9, 0, 84, 64, 40)
    tune = M("C6:1 C6:1 A5:1 C6:1 D6:2 B5:1 D6:1 | C6:1 E6:1 G6:6")
    s.melody(lead, tune, velocity=100, legato=0.8)
    s.melody(glock, tune, velocity=70, legato=0.5)
    s.melody(mar, M("A4:1 A4:1 F4:1 A4:1 B4:2 G4:1 B4:1 | G4:1 C5:1 E5:1 G5:1 C6:1 r:3"), velocity=88, legato=0.6)
    s.comp(vib, [(0, 3.8)], low=pitch("C4"), high=pitch("E5"), velocity=60, size=4, span=(BAR, 2 * BAR))
    kit.note(BAR, C.PPQ, CRASH, 70)
    kit.note(BAR, C.PPQ, TRIANGLE, 96)
    return s


SONGS = {"ride": ride, "ride_won": ride_won}
