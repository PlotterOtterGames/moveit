"""Vishu!'s songs (2026-11-23, the console polish). Original tunes, Wii-style like the rest of Tundu's music (see
music/README.md), after the dress-up games' own sound: Style Savvy's boutique (breezy bossa nova and light jazz under easy,
catchy melodies) and a fashion show's strut.

    dress          "Butiku i Yjeve"  the mirror and the dressing room: a breezy bossa (F major, 112 BPM, 38 bars, ~81 s)
                                      in sections so a long dress-up doesn't wear it out: the celesta's call in, the tune on
                                      the vibraphone, the tune again on the flute with the glockenspiel sparkling, the
                                      electric piano's song over a walking bass, a breather on the nylon guitar, the tune
                                      once more with everything
    runway         "Sfilata"         the runway, the judges: a four-on-the-floor strut (A minor lifting to C major, 120 BPM,
                                      30 bars, ~60 s): the whistle's hook over octave bass and pizzicato stabs, the flute's
                                      brighter song, a break of claps and stabs for the poses, the hook again doubled
    jingle_cover   "Na Kopertinë"    the results' magazine cover: a snare roll, a run up the glockenspiel, a big chord
                                      with a crash, a sparkle

    python tools/music/compose.py --force dress runway jingle_cover     # rewrite them (your edits to the .mid are lost)
    python tools/music/render.py dress runway jingle_cover
"""

import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from compose import (BAR, CELESTA, CLAP, CONGA_HI, CONGA_LO, CONGA_MUTE, CRASH, E8, EPIANO, FINGER_BASS, FLUTE, GLOCK,  # noqa: E402
                     HAT, KICK, M, MARIMBA, NYLON, OPEN_HAT, PAD, PIZZ, PPQ, RIM, SHAKER, SNARE, TAMB, TRIANGLE, VIBES, WHISTLE,
                     XYLOPHONE, Song, chord, pitch)

A_CHORDS = "Fmaj7 | Dm7 | Gm7 | C7 | Am7 | Dm7 | Bbmaj7 | C7sus4 C7"
A_TUNE = ("C5:2 F5:1 G5:1 A5:3 G5:1 | F5:2 A5:2 C6:3 A5:1 | Bb5:2 A5:1 G5:1 F5:2 D5:2 | E5:3 G5:1 Bb5:4 | "
          "A5:2 C6:1 E6:1 D6:3 C6:1 | A5:2 F5:2 D6:3 C6:1 | D6:2 C6:1 Bb5:1 A5:2 G5:2 | F5:2 G5:2 E5:4")
A_END = ("C5:2 F5:1 G5:1 A5:3 G5:1 | F5:2 A5:2 C6:3 A5:1 | Bb5:2 A5:1 G5:1 F5:2 D5:2 | E5:3 G5:1 Bb5:4 | "
         "A5:2 C6:1 E6:1 D6:3 C6:1 | A5:2 F5:2 D6:3 C6:1 | D6:2 C6:1 Bb5:1 A5:1 G5:1 E5:2 | F5:6 r:2")
B_TUNE = ("D6:6 C6:2 | C6:4 A5:2 G5:2 | Bb5:6 A5:1 G5:1 | A5:4 F5:4 | D5:2 F5:2 Bb5:2 D6:2 | C6:4 F#5:4 | "
          "G5:2 Bb5:2 D6:2 F6:2 | E6:4 C6:2 Bb5:2")


def dress():
    """'Butiku i Yjeve': intro 2, A 8, A' 8, B 8, breather 4, A'' 8 bars."""
    s = Song("dress", "Butiku i Yjeve", 112,
             "Bbmaj7 | C7sus4 C7 | " + A_CHORDS + " | " + A_CHORDS + " | "
             "Bbmaj7 | Am7 | Gm7 | Fmaj7 | Bbmaj7 | Am7 D7 | Gm7 | C7sus4 C7 | "
             "Dm7 | Bbmaj7 | Gm7 | C7sus4 C7 | "
             "Fmaj7 | Dm7 | Gm7 | C7 | Am7 | Dm7 | Bbmaj7 C7 | F6", swing=0.15, seed=231)
    intro, a1, a2, b, c, a3, end = (0, 2 * BAR, 10 * BAR, 18 * BAR, 26 * BAR, 30 * BAR, 38 * BAR)
    s.markers = [(intro, "Intro"), (a1, "A: the vibraphone"), (a2, "A: the flute"), (b, "B: the electric piano"),
                 (c, "Breather"), (a3, "A: everything")]
    vib = s.track("Vibraphone", 0, VIBES, 104, 58, 55)
    cel = s.track("Celesta", 1, CELESTA, 70, 76, 65)
    flute = s.track("Flute", 2, FLUTE, 92, 66, 60)
    glock = s.track("Glockenspiel", 3, GLOCK, 60, 88, 70)
    ep = s.track("Electric piano", 4, EPIANO, 84, 46, 45)
    guitar = s.track("Nylon guitar", 5, NYLON, 74, 40, 40)
    pad = s.track("Pad", 6, PAD, 40, 64, 80)
    bass = s.track("Bass", 7, FINGER_BASS, 98, 64, 18)
    kit = s.track("Drums", 9, 0, 84, 64, 30)

    # the call in: a celesta run over the intro's two chords
    s.melody(cel, M("F5:1 A5:1 C6:1 E6:1 F6:2 E6:1 C6:1 | Bb5:1 C6:1 E6:1 G6:1 Bb6:4"), velocity=80, legato=0.7, start=intro)
    # A: the vibraphone's tune, the celesta an octave up and softer
    s.melody(vib, M(A_TUNE), velocity=100, legato=0.86, start=a1)
    s.melody(cel, M(A_TUNE), octave_shift=1, velocity=52, legato=0.6, start=a1)
    # A': the flute's turn, the glockenspiel answering in the gaps
    s.melody(flute, M(A_TUNE), velocity=96, legato=0.95, start=a2)
    for bar, notes in ((1, "r:6 C6:1 F6:1"), (3, "r:6 Bb5:1 E6:1"), (5, "r:6 F6:1 A6:1"), (7, "r:4 E6:1 G6:1 C7:2")):
        s.melody(glock, M(notes), velocity=64, start=a2 + bar * BAR)
    # B: the electric piano sings over a walking bass, the vibraphone comping
    s.melody(ep, M(B_TUNE), velocity=96, legato=0.92, start=b)
    s.comp(vib, [(0, 1.5), (2, 1.5)], low=pitch("E3"), high=pitch("D5"), velocity=52, size=4, span=(b, c))
    # the breather: guitar and celesta arpeggios
    s.arpeggio(cel, pitch("C5"), pitch("F6"), step=0.5, velocity=58, pattern=(0, 1, 2, 3, 2, 1, 2, 3), span=(c, a3))
    # A'': the tune on the vibraphone and the flute a third above, the glockenspiel at the top
    s.melody(vib, M(A_END), velocity=104, legato=0.86, start=a3)
    s.melody(flute, M(A_END), octave_shift=1, velocity=66, legato=0.9, start=a3)
    s.melody(glock, M(A_END), octave_shift=1, velocity=48, legato=0.5, start=a3)
    # comping: the electric piano's offbeats in the A sections, the guitar's bossa under B and the breather
    for span in ((a1, b), (a3, end)):
        s.comp(ep, [(0.5, 0.25), (1.5, 0.5), (2.5, 0.25), (3.5, 0.5)], low=pitch("E3"), high=pitch("C5"), velocity=54, size=3, span=span)
    s.comp(guitar, [(0, 1.5), (1.5, 0.5), (2.5, 1.0), (3.5, 0.5)], low=pitch("E3"), high=pitch("D5"), velocity=60, size=4, span=(b, a3))
    s.comp(pad, [(0, 4)], low=pitch("A3"), high=pitch("F5"), velocity=40, length=0.98)
    s.bass(bass, "bossa", low=pitch("E1"), velocity=86, span=(intro, a1))
    s.bass(bass, "bounce", low=pitch("E1"), velocity=90, span=(a1, b))
    s.bass(bass, "walk", low=pitch("E1"), velocity=86, span=(b, c))
    s.bass(bass, "bossa", low=pitch("E1"), velocity=80, span=(c, a3))
    s.bass(bass, "bounce", low=pitch("E1"), velocity=92, span=(a3, end))

    s.drums(kit, {SHAKER: "oxoxoxoxoxoxoxox", TRIANGLE: "x...............", RIM: "............x..."}, span=(intro, a1))
    groove = {
        KICK:      "x.....x.x.......",
        CLAP:      "....x.......x...",
        SHAKER:    "oxoxoxoxoxoxoxox",
        HAT:       "..o...o...o...o.",
        CONGA_HI:  "..........x...x." + "......x.....x.x.",
        TRIANGLE:  "x..............." + "................" * 7,
    }
    s.drums(kit, groove, span=(a1, a2))
    groove2 = dict(groove)
    groove2[TAMB] = "..o...o...o...o."
    s.drums(kit, groove2, span=(a2, b))
    s.drums(kit, {
        KICK:       "x.......x.......",
        RIM:        "...x..x....x..x.",
        SHAKER:     "oxoxoxoxoxoxoxox",
        CONGA_MUTE: "........x.......",
        CONGA_LO:   "..............x.",
    }, span=(b, c))
    s.drums(kit, {SHAKER: "o.o.o.o.o.o.o.o.", CONGA_MUTE: "....x.......x...", TRIANGLE: "x..............."}, span=(c, a3))
    s.drums(kit, groove2, span=(a3, end))
    return s


HOOK = ("E5:2 A5:1 C6:1 B5:2 A5:2 | C6:3 A5:1 F5:2 A5:2 | D6:2 C6:1 A5:1 F5:2 D5:2 | E5:2 G#5:2 B5:2 D6:2 | "
        "E6:2 D6:1 C6:1 B5:2 A5:2 | C6:2 A5:2 F5:2 A5:2 | D6:2 F6:2 E6:2 D6:1 B5:1 | A5:6 r:2")
LIFT = ("A5:2 C6:2 E6:4 | D6:2 B5:2 G5:4 | G5:2 B5:2 E6:2 D6:2 | C6:4 A5:4 | F5:2 A5:2 D6:2 C6:2 | B5:2 D6:2 G6:2 F6:2 | "
        "E6:4 G6:2 E6:2 | G#5:2 B5:2 E6:2 D6:2")


def runway():
    """'Sfilata': intro 2, the hook 8, the lift 8, the poses' break 4, the hook again 8 bars."""
    hook_chords = "Am7 | Fmaj7 | Dm7 | E7 | Am7 | Fmaj7 | Dm7 E7 | Am7"
    s = Song("runway", "Sfilata", 120,
             "Am7 | Am7 | " + hook_chords + " | Fmaj7 | G | Em7 | Am7 | Dm7 | G | Cmaj7 | E7 | Am7 | Am7 | Fmaj7 | E7 | " + hook_chords,
             seed=233)
    intro, a1, b, c, a2, end = (0, 2 * BAR, 10 * BAR, 18 * BAR, 22 * BAR, 30 * BAR)
    s.markers = [(intro, "Intro"), (a1, "The hook"), (b, "The lift"), (c, "The poses' break"), (a2, "The hook again")]
    whistle = s.track("Whistle", 0, WHISTLE, 96, 62, 50)
    flute = s.track("Flute", 1, FLUTE, 92, 70, 55)
    vib = s.track("Vibraphone", 2, VIBES, 72, 50, 55)
    pizz = s.track("Pizzicato", 3, PIZZ, 84, 40, 30)
    glock = s.track("Glockenspiel", 4, GLOCK, 58, 90, 65)
    xylo = s.track("Xylophone", 5, XYLOPHONE, 66, 80, 40)
    pad = s.track("Pad", 6, PAD, 50, 64, 75)
    bass = s.track("Bass", 7, FINGER_BASS, 106, 64, 12)
    kit = s.track("Drums", 9, 0, 98, 64, 22)

    s.melody(whistle, M(HOOK), velocity=100, legato=0.85, start=a1)
    s.melody(flute, M(LIFT), velocity=98, legato=0.9, start=b)
    s.melody(vib, M(LIFT), octave_shift=-1, velocity=58, legato=0.7, start=b)
    s.melody(whistle, M(HOOK), velocity=104, legato=0.85, start=a2)
    s.melody(xylo, M(HOOK), octave_shift=1, velocity=62, legato=0.5, start=a2)
    s.melody(glock, M("r:4 E6:1 A6:1 C7:1 E7:1"), velocity=60, start=a1 - BAR)
    s.melody(glock, M("r:4 E6:1 G#6:1 B6:1 E7:1"), velocity=60, start=a2 - BAR)
    # pizzicato stabs on the offbeats, the poses' break stabbing the downbeats
    for span in ((a1, c), (a2, end)):
        s.comp(pizz, [(0.5, 0.25), (1.5, 0.25), (2.5, 0.25), (3.5, 0.25)], low=pitch("G3"), high=pitch("E5"), velocity=68, size=3, span=span)
    s.comp(pizz, [(0, 0.25), (1.5, 0.25), (3, 0.25)], low=pitch("G3"), high=pitch("E5"), velocity=84, size=3, span=(c, a2))
    s.comp(pad, [(0, 4)], low=pitch("E3"), high=pitch("C5"), velocity=46, length=0.98, size=3)
    s.comp(vib, [(0, 0.5), (1.5, 0.5), (2.5, 0.5)], low=pitch("E4"), high=pitch("E5"), velocity=48, size=3, span=(a2, end))
    # the bass: disco octaves, an eighth each
    for start, length, name in s.chords:
        root_pc, _ = chord(name)
        low = pitch("E1")
        root = low + (root_pc - low) % 12
        for k in range(length // E8):
            note = root if k % 2 == 0 else root + 12
            bass.note(s.at(start + k * E8, 2), E8 * 0.8, note, s.vel(98 if k % 2 == 0 else 84))
    s.drums(kit, {
        KICK:     "x...x...x...x...",
        HAT:      "o.o.o.o.o.o.o.o.",
        SNARE:    "................" + "............xxxx",
    }, span=(intro, a1))
    groove = {
        KICK:     "x...x...x...x...",
        CLAP:     "....x.......x...",
        OPEN_HAT: "..x...x...x...x.",
        HAT:      "o.o.o.o.o.o.o.o.",
        CRASH:    "x..............." + "................" * 7,
    }
    s.drums(kit, groove, span=(a1, b))
    lift = dict(groove)
    lift[TAMB] = "..o...o...o...o."
    s.drums(kit, lift, span=(b, c))
    s.drums(kit, {
        KICK:     "x.......x.......",
        CLAP:     "x..x..x...x.x...",
        HAT:      "o.o.o.o.o.o.o.o.",
        CONGA_HI: "..x...x...x..xx.",
    }, span=(c, a2))
    s.drums(kit, lift, span=(a2, end))
    return s


def jingle_cover():
    """'Na Kopertinë': the results' magazine cover. A snare roll, a run up the glockenspiel and xylophone, a big Cmaj9
    with a crash and a triangle, a sparkle of celesta at the end."""
    s = Song("jingle_cover", "Na Kopertinë", 132, "C | Cmaj9 | Cmaj9", seed=235)
    kit = s.track("Drums", 9, 0, 100, 64, 40)
    glock = s.track("Glockenspiel", 0, GLOCK, 84, 80, 70)
    xylo = s.track("Xylophone", 1, XYLOPHONE, 96, 50, 50)
    mar = s.track("Marimba", 2, MARIMBA, 104, 56, 50)
    pizz = s.track("Pizzicato", 3, PIZZ, 92, 40, 40)
    cel = s.track("Celesta", 4, CELESTA, 80, 70, 70)
    for k in range(16):
        kit.note(k * PPQ // 4, PPQ // 4, SNARE, 50 + k * 4)
    s.melody(xylo, M("C5:0.5 D5:0.5 E5:0.5 G5:0.5 A5:0.5 C6:0.5 D6:0.5 E6:0.5 G6:0.5 A6:0.5 C7:0.5 r:2.5"), velocity=96, legato=0.8)
    s.melody(glock, M("r:4 E6:0.5 G6:0.5 C7:0.5 E7:0.5"), velocity=70)
    for n in ("C4", "E4", "G4", "B4", "D5"):
        mar.note(BAR, BAR * 0.9, pitch(n), 100)
    for n in ("E6", "G6", "B6", "D7"):
        glock.note(BAR + 30, BAR * 0.9, pitch(n), 82)
    for n in ("C3", "G3", "E4"):
        pizz.note(BAR, PPQ, pitch(n), 104)
    kit.note(BAR, PPQ, CRASH, 100)
    kit.note(BAR, PPQ, TRIANGLE, 100)
    kit.note(BAR, PPQ, KICK, 110)
    s.melody(cel, M("G6:0.5 B6:0.5 D7:0.5 G7:0.5 r:6"), velocity=70, start=BAR + 2 * PPQ)
    return s


SONGS = {"dress": dress, "runway": runway, "jingle_cover": jingle_cover}
