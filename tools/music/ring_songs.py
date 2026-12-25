"""Boks!'s music (2026-12-25). Original, Wii-style like the rest of Tundu's (see music/README.md). A bout has none: the crowd and the punches
(ring_sfx.py). These play round it:

    ring               "Rruga për te Brezi"   the title: somebody skipping rope in the club before anybody else is there (G major with a bluesy
                                              flat third now and then, 112 BPM, a real shuffle, 24 bars, ~51 s): a marimba's bouncing riff
                                              over an upright bass, claps on two and four, a whistle's cocky little tune that the xylophone
                                              answers; in the middle eight bars only rope, bass and electric piano, then all of it again
    jingle_ring_win    "Fitove!"              a bout won: three steps up and a bright chord, short
    jingle_ring_belt   "Brezi"                a boss beaten: a snare roll, the title's first bar as a fanfare, a big chord that glitters

    python tools/music/compose.py --force ring jingle_ring_win jingle_ring_belt
    python tools/music/render.py ring jingle_ring_win jingle_ring_belt
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import compose as C  # noqa: E402
from compose import (BAR, CLAP, CRASH, EPIANO, GLOCK, HAT, KICK, M, MARIMBA, PIZZ, PPQ, SHAKER, SNARE, Song, TRIANGLE, UPRIGHT, VIBES, WHISTLE,  # noqa: E402
                     XYLOPHONE, pitch)


def ring():
    s = Song("ring", "Rruga për te Brezi", 112,
             "G | G | C7 | G | Em7 | A7 | D7 | D7 | G | G | C7 | G | Em7 | A7 | D7 | G | Em7 | Bm7 | C | G | Em7 | A7 | D7sus4 | D7", swing=0.32, seed=2512)
    riff = s.track("Marimba", 0, MARIMBA, 100, 50, 35)
    lead = s.track("Whistle", 1, WHISTLE, 98, 70, 45)
    xylo = s.track("Xylophone", 2, XYLOPHONE, 82, 86, 40)
    ep = s.track("Electric piano", 3, EPIANO, 70, 42, 35)
    bass = s.track("Bass", 4, UPRIGHT, 104, 64, 12)
    kit = s.track("Drums", 9, 0, 84, 64, 20)
    # the rope's bounce: the riff everything hangs on
    one = "G4:1 B4:1 D5:1 E5:1 D5:1 B4:1 G4:1 r:1"
    four = "C5:1 E5:1 G5:1 A5:1 G5:1 E5:1 C5:1 r:1"
    for at in (0, 8):
        s.melody(riff, M(f"{one} | {one} | {four} | {one} | E4:1 G4:1 B4:1 D5:1 B4:1 G4:1 E4:1 r:1 | A4:1 C#5:1 E5:1 G5:1 E5:1 C#5:1 A4:1 r:1 | "
                         "D4:1 F#4:1 A4:1 C5:1 A4:1 F#4:1 D4:1 r:1"), velocity=78, legato=0.6, start=at * BAR)
    s.melody(riff, M("D5:1 C5:1 A4:1 F#4:1 D4:2 r:2"), velocity=80, legato=0.6, start=7 * BAR)
    s.melody(riff, M("G4:1 B4:1 D5:1 G5:1 r:4"), velocity=84, legato=0.6, start=15 * BAR)
    tune = "D6:2 B5:1 D6:1 E6:2 D6:1 B5:1 | r:1 G5:1 Bb5:1 B5:1 D6:4 | E6:2 G6:1 E6:1 D6:1 C6:1 Bb5:2 | B5:3 G5:1 D5:2 r:2 | "
    s.melody(lead, M(tune + "G5:1 B5:1 E6:2 D6:1 B5:1 G5:2 | A5:1 C#6:1 E6:2 G6:3 E6:1 | F#6:2 D6:1 A5:1 C6:2 A5:1 F#5:1 | D5:4 r:4"), velocity=96, legato=0.85)
    s.melody(lead, M(tune + "G5:1 B5:1 E6:2 G6:1 E6:1 B5:2 | A5:1 C#6:1 E6:2 G6:3 E6:1 | F#6:2 A6:1 F#6:1 D6:2 C6:1 A5:1 | G5:3 r:1 G6:2 r:2"), velocity=100, legato=0.85, start=8 * BAR)
    for bar, notes in ((3, "r:6 D6:1 E6:1"), (7, "r:3 D6:1 F#6:1 A6:1 C7:1 A6:1"), (11, "r:6 D6:1 E6:1"), (15, "r:4 D6:1 B5:1 G5:2")):
        s.melody(xylo, M(notes), velocity=74, legato=0.5, start=bar * BAR)
    # the middle: catching one's breath
    s.melody(xylo, M("r:2 G5:1 B5:1 E6:2 B5:2 | r:2 F#5:1 B5:1 D6:2 B5:2 | r:2 G5:1 C6:1 E6:2 C6:2 | D6:2 B5:2 G5:4 | r:2 G5:1 B5:1 E6:2 B5:2 | "
                     "r:2 A5:1 C#6:1 G6:2 E6:2 | r:2 G5:1 A5:1 D6:2 G6:2 | F#6:2 D6:2 C6:1 A5:1 F#5:1 D5:1"), velocity=80, legato=0.7, start=16 * BAR)
    s.comp(ep, [(0.5, 0.3), (1.5, 0.3), (2.5, 0.3), (3.5, 0.3)], low=pitch("D3"), high=pitch("B4"), velocity=54, size=3)
    s.bass(bass, "walk", low=pitch("E1"), velocity=96)
    s.drums(kit, {
        KICK: "x.......x..x....",
        CLAP: "....x.......x...",
        HAT: "x..xx..xx..xx..x",
        SHAKER: "o.o.o.o.o.o.o.o.",
        SNARE: "................" * 7 + "........o.o.xxxx",
    })
    return s


def jingle_ring_win():
    s = Song("jingle_ring_win", "Fitove!", 144, "G | Gmaj7", seed=2513)
    mar = s.track("Marimba", 0, MARIMBA, 110, 54, 50)
    whi = s.track("Whistle", 1, WHISTLE, 88, 76, 50)
    glock = s.track("Glockenspiel", 2, GLOCK, 70, 84, 70)
    pizz = s.track("Pizzicato", 3, PIZZ, 92, 44, 40)
    kit = s.track("Drums", 9, 0, 92, 64, 35)
    s.melody(mar, M("G4:1 B4:1 D5:1 G5:1 r:1 D5:1 G5:1 B5:1"), velocity=100, legato=0.7)
    s.melody(whi, M("r:4 r:1 D6:1 E6:1 F#6:1 | G6:6 r:2"), velocity=92, legato=0.9)
    for n in ("G4", "B4", "D5", "F#5"):
        mar.note(BAR, BAR * 0.9, pitch(n), 98)
    for n in ("D6", "F#6", "B6"):
        glock.note(BAR + 40, BAR * 0.9, pitch(n), 78)
    for n in ("G2", "D3", "B3"):
        pizz.note(BAR, PPQ, pitch(n), 104)
    for k in (0, 2, 3):
        kit.note(k * PPQ, PPQ // 2, CLAP, 90)
    kit.note(BAR, PPQ, KICK, 104)
    kit.note(BAR, PPQ, CRASH, 74)
    return s


def jingle_ring_belt():
    s = Song("jingle_ring_belt", "Brezi", 126, "G | C G | D7 | Gmaj7 | Gmaj7", seed=2514)
    kit = s.track("Drums", 9, 0, 100, 64, 40)
    whi = s.track("Whistle", 0, WHISTLE, 92, 74, 50)
    xylo = s.track("Xylophone", 1, XYLOPHONE, 96, 50, 45)
    mar = s.track("Marimba", 2, MARIMBA, 106, 56, 45)
    pizz = s.track("Pizzicato", 3, PIZZ, 94, 40, 40)
    glock = s.track("Glockenspiel", 4, GLOCK, 80, 84, 70)
    vib = s.track("Vibraphone", 5, VIBES, 70, 64, 60)
    tune = M("D6:2 B5:1 D6:1 E6:2 D6:1 B5:1 | E6:1 G6:1 E6:2 D6:1 B5:1 G5:2 | A5:1 D6:1 F#6:2 A6:2 F#6:2 | G6:7 r:1")
    s.melody(whi, tune, velocity=100, legato=0.9)
    s.melody(xylo, tune, octave_shift=-1, velocity=86, legato=0.7)
    s.comp(mar, [(0, 0.5), (1, 0.5), (2, 0.5), (3, 0.5)], low=pitch("G3"), high=pitch("D5"), velocity=78, size=3)
    for bar, notes in ((0, "G2 D3"), (1, "C3 G3"), (2, "D3 A3"), (3, "G2 D3 B3")):
        for n in notes.split():
            pizz.note(bar * BAR, PPQ * (1 if bar < 3 else 2), pitch(n), 104)
    for k in range(16):
        kit.note(2 * BAR + k * PPQ // 4, PPQ // 4, SNARE, 46 + k * 4)
    for bar in range(3):
        kit.note(bar * BAR, PPQ, KICK, 104)
        for beat in (1, 3):
            kit.note(bar * BAR + beat * PPQ, PPQ // 2, CLAP, 84)
    kit.note(0, PPQ, CRASH, 80)
    kit.note(3 * BAR, PPQ, CRASH, 104)
    kit.note(3 * BAR, PPQ, KICK, 112)
    kit.note(3 * BAR, PPQ, TRIANGLE, 100)
    for n in ("G4", "B4", "D5", "F#5"):
        vib.note(3 * BAR, BAR * 1.6, pitch(n), 84)
    s.melody(glock, M("G6:0.5 B6:0.5 D7:0.5 G7:0.5 F#7:0.5 D7:0.5 B6:0.5 G6:0.5 B6:0.5 D7:0.5 G7:2 r:1"), velocity=66, start=3 * BAR + PPQ)
    return s


SONGS = {"ring": ring, "jingle_ring_win": jingle_ring_win, "jingle_ring_belt": jingle_ring_belt}
