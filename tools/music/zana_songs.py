"""Zana!'s songs (2026-12-24): one tune through a night, so the hours belong together. Original, Wii-style like the rest of Tundu's music (music/README.md).
All in G (or its E minor), the scale the signs' notes are played in (zana_sfx.py: zana_note).

    zana_dusk    "Luleshurdha"          dusk, and the title: a celesta sings the tune over a harp, a plucked bass and a shaker (G major, 100 BPM)
    zana_night   "Me Majë të Gishtave"  the same tune on tiptoe: marimba and pizzicato in E minor, rim clicks, a clarinet-like ocarina answering (112 BPM)
    zana_dawn    "Agimi"                the sun comes: flute and glockenspiel, a bouncing bass, claps (G major, 120 BPM)
    zana_great   "Hija e Madhe"         a great shadow: low marimba in driving eighths, congas, the tune's first notes as a warning (E minor, 138 BPM)
    zana_won     "Tre Këmbana"          a night won: the tune's end as a fanfare with bells (once)

    python tools/music/compose.py --force zana_dusk ; python tools/music/render.py zana_dusk zana_night zana_dawn zana_great zana_won
"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import compose as C  # noqa: E402
from compose import (BAR, BONGO_HI, BONGO_LO, CELESTA, CLAP, CONGA_HI, CONGA_LO, CONGA_MUTE, CRASH, FINGER_BASS, FLUTE, GLOCK, HARP, HAT, KICK, M, MARIMBA,  # noqa: E402
                     NYLON, OCARINA, PAD, PIZZ, RIM, SHAKER, TAMB, TRIANGLE, UPRIGHT, VIBES, WOOD_HI, WOOD_LO, Song, pitch)

A1 = ("D5:2 G5:3 A5:1 B5:2 | D6:4 B5:2 G5:2 | A5:3 B5:1 A5:2 E5:2 | D5:6 r:2 | "
      "D5:2 G5:3 A5:1 B5:2 | E6:4 D6:2 B5:2 | A5:2 B5:1 A5:1 G5:2 E5:2 | G5:6 r:2")
B1 = ("E6:3 D6:1 C6:2 E6:2 | D6:4 B5:2 G5:2 | C6:3 B5:1 A5:2 C6:2 | B5:5 r:1 B5:1 C6:1 | "
      "D6:2 G6:3 F#6:1 D6:2 | E6:3 D6:1 B5:2 G5:2 | A5:2 C6:2 F#5:2 A5:2 | G5:6 r:2")
A1C, B1C = "G | Bm7 | Am7 | D7 | G | Cmaj7 | Am7 D7 | G", "Cmaj7 | Bm7 | Am7 | G | Bm7 | Em7 | Am7 D7 | G"
A2 = ("B4:2 E5:3 F#5:1 G5:2 | B5:4 G5:2 E5:2 | F#5:3 G5:1 F#5:2 C5:2 | B4:4 r:4 | "
      "B4:2 E5:3 F#5:1 G5:2 | C6:4 B5:2 G5:2 | F#5:2 G5:1 F#5:1 D#5:2 B4:2 | E5:5 r:3")
B2 = ("r:1 G5:1 A5:1 r:1 B5:2 r:2 | r:1 A5:1 G5:1 r:1 E5:2 r:2 | r:1 F#5:1 G5:1 r:1 A5:2 C6:2 | B5:4 r:4 | "
      "r:1 G5:1 A5:1 r:1 B5:2 D6:2 | C6:3 B5:1 G5:2 E5:2 | F#5:2 A5:2 D#5:2 F#5:2 | E5:5 r:3")
A2C, B2C = "Em | Em | Am6 | B7 | Em | Cmaj7 | B7 | Em", "Em | Cmaj7 | Am7 | B7 | Em | Cmaj7 | B7 | Em"


def zana_dusk():
    s = Song("zana_dusk", "Luleshurdha", 100, f"{A1C} | {B1C} | {A1C}", swing=0.12, seed=2401)
    cel = s.track("Celesta", 0, CELESTA, 106, 58, 60)
    flute = s.track("Flute", 1, FLUTE, 84, 76, 55)
    harp = s.track("Harp", 2, HARP, 74, 42, 55)
    vib = s.track("Vibraphone", 3, VIBES, 60, 84, 60)
    bass = s.track("Bass", 4, UPRIGHT, 88, 64, 15)
    kit = s.track("Drums", 9, 0, 62, 64, 30)
    s.melody(cel, M(A1), velocity=94, legato=0.9)
    s.melody(flute, M(B1), velocity=84, legato=0.94, start=8 * BAR)
    s.melody(cel, M("r:4 G5:1 B5:1 E6:2 | r:4 F#5:1 B5:1 D6:2 | r:4 E5:1 A5:1 C6:2 | r:4 D5:1 G5:1 B5:2 | "
                    "r:4 F#5:1 A5:1 D6:2 | r:4 G5:1 B5:1 E6:2 | r:4 E5:1 F#5:1 A5:2 | r:2 D5:1 G5:1 B5:1 D6:1 G6:2"), velocity=66, legato=0.8, start=8 * BAR)
    s.melody(cel, M(A1), velocity=96, legato=0.9, start=16 * BAR)
    s.melody(vib, M("r:4 D6:4 | r:4 F#6:4 | r:4 E6:4 | r:2 C6:2 A5:2 F#5:2 | r:4 D6:4 | r:4 G6:4 | r:4 F#6:4 | r:2 B5:2 D6:2 G6:2"), velocity=58, legato=0.95, start=16 * BAR)
    s.arpeggio(harp, pitch("G3"), pitch("D5"), step=0.5, velocity=56, pattern=(0, 2, 1, 3, 2, 3, 1, 2))
    s.bass(bass, "bossa", low=pitch("D1"), velocity=80)
    s.drums(kit, {SHAKER: "o.o.x.o.o.o.x.o.", WOOD_LO: "................" + "..........o.o...", TRIANGLE: "x..............." + "................" * 3})
    return s


def zana_night():
    s = Song("zana_night", "Me Majë të Gishtave", 112, f"{A2C} | {B2C} | {A2C}", swing=0.3, seed=2402)
    mar = s.track("Marimba", 0, MARIMBA, 104, 56, 45)
    oca = s.track("Ocarina", 1, OCARINA, 78, 78, 60)
    piz = s.track("Pizzicato", 2, PIZZ, 82, 44, 40)
    cel = s.track("Celesta", 3, CELESTA, 62, 86, 70)
    bass = s.track("Bass", 4, UPRIGHT, 98, 64, 15)
    kit = s.track("Drums", 9, 0, 72, 64, 30)
    s.melody(mar, M(A2), velocity=94, legato=0.6)
    s.melody(oca, M("r:8 | r:8 | r:8 | r:4 F#5:1 G5:1 A5:2 | r:8 | r:8 | r:8 | r:3 B5:1 G5:2 E5:2"), velocity=70, legato=0.9)
    s.melody(oca, M(B2), velocity=80, legato=0.85, start=8 * BAR)
    s.melody(mar, M(A2), velocity=98, legato=0.6, start=16 * BAR)
    s.melody(cel, M("r:4 G6:2 E6:2 | r:4 B6:2 G6:2 | r:4 A6:2 E6:2 | r:2 D#6:2 F#6:2 B6:2 | r:4 G6:2 E6:2 | r:4 G6:2 E6:2 | r:4 A6:2 F#6:2 | r:4 G6:2 E6:2"), velocity=52, legato=0.8, start=16 * BAR)
    s.comp(piz, [(0.5, 0.3), (1.5, 0.3), (2.5, 0.3), (3.5, 0.3)], low=pitch("E3"), high=pitch("B4"), velocity=62, size=3)
    s.bass(bass, "walk", low=pitch("E1"), velocity=88)
    s.drums(kit, {RIM: "....x.......x...", HAT: "o...o.o.o...o.o.", BONGO_LO: "x.......o.......", BONGO_HI: "..........o...o.", KICK: "x......." * 2})
    return s


def zana_dawn():
    s = Song("zana_dawn", "Agimi", 120, f"{A1C} | {B1C} | {A1C}", swing=0.1, seed=2403)
    flute = s.track("Flute", 0, FLUTE, 100, 58, 45)
    glock = s.track("Glockenspiel", 1, GLOCK, 58, 82, 60)
    mar = s.track("Marimba", 2, MARIMBA, 78, 80, 40)
    gtr = s.track("Guitar", 3, NYLON, 78, 44, 35)
    bass = s.track("Bass", 4, FINGER_BASS, 94, 64, 12)
    kit = s.track("Drums", 9, 0, 78, 64, 25)
    s.melody(flute, M(A1), velocity=96, legato=0.86)
    s.melody(glock, M(A1), octave_shift=1, velocity=50, legato=0.5)
    s.melody(mar, M(B1), velocity=94, legato=0.7, start=8 * BAR)
    s.melody(flute, M("G5:8 | F#5:8 | E5:8 | D5:4 G5:4 | A5:8 | G5:8 | E5:4 F#5:4 | G5:6 r:2"), velocity=66, legato=0.97, start=8 * BAR)
    s.melody(flute, M(A1), velocity=100, legato=0.86, start=16 * BAR)
    s.melody(mar, M("B4:1 D5:1 G5:2 r:4 | r:2 F#5:1 D5:1 B4:2 r:2 | C5:1 E5:1 A5:2 r:4 | r:2 F#5:1 A5:1 C6:2 A5:2 | "
                    "B4:1 D5:1 G5:2 r:4 | r:2 G5:1 E5:1 C5:2 r:2 | C5:1 E5:1 A5:2 F#5:2 C5:2 | B4:1 D5:1 G5:1 B5:1 D6:2 r:2"), velocity=74, legato=0.55, start=16 * BAR)
    s.melody(glock, M(A1), octave_shift=1, velocity=54, legato=0.5, start=16 * BAR)
    s.comp(gtr, [(0, 0.4), (1.5, 0.4), (2.5, 0.4), (3.5, 0.3)], low=pitch("D3"), high=pitch("B4"), velocity=60, size=4)
    s.bass(bass, "bounce", low=pitch("D1"), velocity=88)
    s.drums(kit, {KICK: "x.....o.x.......", CLAP: "....x.......x...", SHAKER: "o.o.o.o.o.o.o.o.", TAMB: "................" * 3 + "..o...o...o.o.o."})
    return s


def zana_great():
    chords = "Em | Em | Cmaj7 | B7 | Em | Em | Am6 | B7 | Cmaj7 | D7 | Em | Em | Am6 | Cmaj7 | B7 | B7"
    s = Song("zana_great", "Hija e Madhe", 138, chords, seed=2404)
    low = s.track("Marimba", 0, MARIMBA, 108, 52, 35)
    lead = s.track("Ocarina", 1, OCARINA, 98, 74, 50)
    piz = s.track("Pizzicato", 2, PIZZ, 92, 84, 40)
    pad = s.track("Pad", 3, PAD, 56, 64, 70)
    bass = s.track("Bass", 4, FINGER_BASS, 104, 64, 12)
    kit = s.track("Drums", 9, 0, 94, 64, 25)
    s.arpeggio(low, pitch("E3"), pitch("C5"), step=0.5, velocity=78, pattern=(0, 0, 2, 0, 1, 0, 2, 1))
    s.melody(lead, M("r:8 | B4:2 E5:3 F#5:1 G5:2 | B5:4 G5:2 E5:2 | F#5:6 r:2 | r:8 | B4:2 E5:3 F#5:1 G5:2 | C6:4 B5:2 A5:2 | B5:6 r:2 | "
                     "E6:3 D6:1 B5:2 G5:2 | F#5:2 A5:2 D6:2 C6:2 | B5:4 G5:2 E5:2 | r:8 | C6:3 B5:1 A5:2 E5:2 | G5:3 A5:1 B5:2 C6:2 | B5:4 D#6:4 | F#6:4 r:4"), velocity=96, legato=0.86)
    s.comp(piz, [(0, 0.3), (1.5, 0.3), (3, 0.3)], low=pitch("E4"), high=pitch("C6"), velocity=74, size=3)
    s.comp(pad, [(0, 3.9)], low=pitch("C3"), high=pitch("G4"), velocity=50, length=1.0, size=4)
    s.bass(bass, "pump", low=pitch("E1"), velocity=98)
    s.drums(kit, {KICK: "X..o..x.X..o..x.", CONGA_LO: "..x...x...x...x.", CONGA_HI: "x...o.o.x...o.oo", CONGA_MUTE: "....x.......x...", SHAKER: "o.o.o.o.o.o.o.o.", CRASH: "x..............." + "................" * 7})
    return s


def zana_won():
    s = Song("zana_won", "Tre Këmbana", 126, "G | Cmaj7 D7 | G | G", seed=2405)
    cel = s.track("Celesta", 0, CELESTA, 112, 58, 60)
    glock = s.track("Glockenspiel", 1, GLOCK, 78, 80, 70)
    flute = s.track("Flute", 2, FLUTE, 92, 70, 50)
    piz = s.track("Pizzicato", 3, PIZZ, 96, 44, 40)
    harp = s.track("Harp", 4, HARP, 84, 50, 60)
    kit = s.track("Drums", 9, 0, 84, 64, 40)
    tune = M("D5:1 G5:1 A5:1 B5:1 D6:2 B5:1 D6:1 | E6:2 D6:1 C6:1 A5:2 F#5:2 | G5:1 B5:1 D6:1 G6:5")
    s.melody(cel, tune, velocity=100, legato=0.85)
    s.melody(flute, tune, velocity=84, legato=0.9)
    for i, n in enumerate(("G5", "B5", "D6")):
        glock.note(2 * BAR + BAR // 2 + i * PPQ_, BAR, pitch(n) + 12, 88)
    s.comp(piz, [(0, 0.5), (2, 0.5)], low=pitch("G3"), high=pitch("D5"), velocity=86, size=3, span=(0, 2 * BAR))
    s.arpeggio(harp, pitch("G3"), pitch("G5"), step=0.25, velocity=70, pattern=(0, 1, 2, 3), span=(2 * BAR, 3 * BAR))
    kit.note(2 * BAR, PPQ_, CRASH, 74)
    kit.note(2 * BAR, PPQ_, TRIANGLE, 100)
    return s


PPQ_ = C.PPQ
SONGS = {"zana_dusk": zana_dusk, "zana_night": zana_night, "zana_dawn": zana_dawn, "zana_great": zana_great, "zana_won": zana_won}
