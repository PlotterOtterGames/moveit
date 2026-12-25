"""Iks!'s song (2026-12-25): "Fotokabina", a sneaky little cha-cha for a photo booth where somebody paints on you. Original, Wii-style like the rest of Tundu's music
(music/README.md). D minor for the tiptoeing, F major when it opens up; the sounds (iks_sfx.py) are in the same key.

    python tools/music/compose.py --force iks ; python tools/music/render.py iks
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from compose import (BAR, BONGO_HI, BONGO_LO, CELESTA, CLAP, HAT, KICK, M, MARIMBA, OCARINA, PIZZ, RIM, SHAKER, TRIANGLE, UPRIGHT, VIBES, WOOD_HI, WOOD_LO, Song, pitch)  # noqa: E402

A = ("D5:1 r:1 A4:1 D5:1 F5:2 E5:1 D5:1 | C#5:1 r:1 A4:1 r:1 D5:3 r:1 | G5:1 r:1 F5:1 E5:1 D5:2 A#4:2 | A4:2 C#5:2 E5:3 r:1 | "
     "D5:1 r:1 A4:1 D5:1 F5:2 A5:2 | G#5:3 F5:1 D5:2 A#4:2 | A4:1 C#5:1 E5:1 G5:1 F5:1 E5:1 C#5:2 | D5:2 r:1 A5:1 D5:2 r:2")
B = ("A5:3 C6:1 A5:2 F5:2 | G5:2 A#5:1 A5:1 G5:2 D5:2 | E5:3 G5:1 A#5:2 G5:2 | A5:4 F5:1 r:1 C5:2 | "
     "F5:1 r:1 A5:1 D6:1 C6:2 A5:2 | A#5:3 A5:1 G5:2 F5:2 | E5:2 G#5:2 B5:2 D6:2 | C#6:2 A5:1 r:1 E5:2 r:2")
AC, BC = "Dm | Dm | Gm | A7 | Dm | A#7 | A7 | Dm", "F | Gm7 | C7 | F | Dm | Gm7 | E7 | A7"


def iks():
    s = Song("iks", "Fotokabina", 118, f"{AC} | {BC} | {AC}", swing=0.16, seed=2501)
    mar = s.track("Marimba", 0, MARIMBA, 104, 56, 40)
    oca = s.track("Ocarina", 1, OCARINA, 84, 78, 55)
    piz = s.track("Pizzicato", 2, PIZZ, 84, 44, 35)
    vib = s.track("Vibraphone", 3, VIBES, 62, 84, 60)
    cel = s.track("Celesta", 4, CELESTA, 60, 90, 60)
    bass = s.track("Bass", 5, UPRIGHT, 98, 64, 15)
    kit = s.track("Drums", 9, 0, 74, 64, 25)
    s.melody(mar, M(A), velocity=96, legato=0.6)
    s.melody(oca, M("r:8 | r:5 A5:1 F5:1 D5:1 | r:8 | r:4 r:1 A5:1 G5:1 E5:1 | r:8 | r:8 | r:8 | r:3 D6:1 A5:2 r:2"), velocity=68, legato=0.85)
    s.melody(oca, M(B), velocity=84, legato=0.9, start=8 * BAR)
    s.melody(mar, M("F4:1 A4:1 C5:2 r:4 | r:4 G4:1 A#4:1 D5:2 | G4:1 A#4:1 E5:2 r:4 | r:4 A4:1 C5:1 F5:2 | "
                    "A4:1 D5:1 F5:2 r:4 | r:4 A#4:1 D5:1 G5:2 | G#4:1 B4:1 E5:2 r:4 | r:4 A4:1 C#5:1 G5:2"), velocity=70, legato=0.5, start=8 * BAR)
    s.melody(mar, M(A), velocity=98, legato=0.6, start=16 * BAR)
    s.melody(cel, M("r:4 A5:1 D6:1 F6:2 | r:4 A5:1 D6:1 E6:2 | r:4 A#5:1 D6:1 G6:2 | r:2 E6:1 G6:1 A6:2 r:2 | "
                    "r:4 A5:1 D6:1 F6:2 | r:4 G#5:1 D6:1 F6:2 | r:4 C#6:1 E6:1 G6:2 | r:3 A6:1 D6:2 r:2"), velocity=54, legato=0.7, start=16 * BAR)
    s.comp(piz, [(0.5, 0.3), (1.5, 0.3), (2.0, 0.25), (2.5, 0.3), (3.5, 0.3)], low=pitch("F3"), high=pitch("C5"), velocity=60, size=3)
    s.melody(vib, M("C6:8 | A#5:8 | A#5:8 | A5:8 | F5:8 | G5:8 | G#5:8 | G5:4 C#6:4"), velocity=48, legato=0.97, start=8 * BAR)
    s.bass(bass, "bossa", low=pitch("D1"), velocity=88)
    s.drums(kit, {KICK: "x.....o.x.....o.", RIM: "....x.......x.x.", SHAKER: "o.o.x.o.o.o.x.o.", BONGO_LO: "..........x.....", BONGO_HI: "......o.....o.o.",
                  WOOD_HI: "................" * 3 + "........o.o.x...", CLAP: "................" * 3 + "............x.x."})
    return s


SONGS = {"iks": iks}
