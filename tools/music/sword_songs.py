"""Shpata!'s songs (2026-11-24, the overhaul). Original tunes, Wii-style like the rest of Tundu's music (see
music/README.md), with a duelling island festival's swagger: a galloping swashbuckler for the duel and an easy quest
stroll for the climb's map.

    sword      "Dueli mbi Ujë"       the duel: a galloping, swung swashbuckler (D minor lifting to F major, 150 BPM, 38
                                     bars, ~61 s) in sections so three rounds don't wear it out: a snare roll and the
                                     pizzicato's "en garde!" in, the whistle's tune over a galloping pizzicato, the tune
                                     again with the xylophone and the flute answering, the ocarina's brighter song over a
                                     harp and a walking bass, a breather of marimba and claves (the platform crumbling),
                                     the tune once more with everything
    sword_map  "Rruga e Kalorësit"   the climb's map: an easy quest stroll (F major, 104 BPM, 16 bars): the ocarina's tune
                                     over a harp, pizzicato on two and four, a walking bass, the flute answering, a light
                                     snare on brushes

The console polish (2026-11-25) gave each place of the climb its own arrangement of the duel's tune (the acclaimed
games' way: one theme, a new dress for every land, so the climb feels like a journey). "Dueli mbi Ujë" stays the lake's:

    sword_ship    "Dueli në Gji"     the cove at sunset: a pirates' hornpipe (D minor, 150 BPM, swung): the whistle over a
                                     nylon guitar's boom-chick and an upright bass, the steel drum answering and then taking
                                     the tune, the ocarina's song over guitar arpeggios, bongos and claves for the breather
    sword_castle  "Dueli në Kala"    the castle bridge at night: a noble minor march (D minor, 136 BPM, straight): the flute
                                     low over a dulcimer's running eighths and pizzicato, bells tolling the bars, a strings
                                     pad, a snare march; the ocarina's song lifts into F with the harp; a hushed breather
    sword_clouds  "Dueli mbi Re"     the ruins above the clouds, the last place: the tune a step higher (E minor, 158 BPM):
                                     the whistle and the xylophone in octaves over driving pizzicato, a choir pad,
                                     glockenspiel and celesta sparkling, the ocarina's song in G with harp sweeps, crashes

    python tools/music/compose.py --force sword sword_map sword_ship sword_castle sword_clouds
    python tools/music/render.py sword sword_map sword_ship sword_castle sword_clouds
"""

import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from compose import (BAR, BONGO_HI, BONGO_LO, BRUSH_KIT, CELESTA, CLAVES, CONGA_HI, CONGA_LO, CRASH, FINGER_BASS,  # noqa: E402
                     FLUTE, GLOCK, HARP, HAT, KICK, M, MARIMBA, NYLON, OCARINA, OPEN_HAT, PAD, PIZZ, RIDE, RIM, SHAKER, SNARE,
                     STEEL_DRUM, Song, TAMB, TRIANGLE, UPRIGHT, WHISTLE, WOOD_HI, WOOD_LO, XYLOPHONE, pitch)

NOTE_NAMES = ["C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B"]
STRINGS, CHOIR, DULCIMER, BELLS = 48, 52, 15, 14       # GM: a strings and a choir pad, the dulcimer, tubular bells


def shift(text, semitones):
    """A melody (M's shorthand) moved by semitones: 'D5:1 F5:2' + 2 -> 'E5:1 G5:2'."""
    out = []
    for tok in text.replace("|", " | ").split():
        if tok == "|":
            out.append(tok)
            continue
        name, _, d = tok.partition(":")
        if name == "r":
            out.append(tok)
            continue
        q = pitch(name) + semitones
        out.append(f"{NOTE_NAMES[q % 12]}{q // 12 - 1}" + (f":{d}" if d else ""))
    return " ".join(out)

A_CHORDS = "Dm | Bb | C | A7 | Dm | Gm C | F A7 | Dm"
A_TUNE = ("D5:1 F5:1 A5:2 A5:1 G5:1 F5:2 | Bb5:2 A5:1 G5:1 F5:2 D5:2 | E5:1 G5:1 C6:2 Bb5:1 A5:1 G5:2 | "
          "A5:3 G5:1 E5:2 C#5:2 | D5:1 F5:1 A5:2 D6:2 C6:1 A5:1 | Bb5:2 G5:1 D5:1 C6:2 E5:2 | "
          "F5:1 A5:1 C6:2 C#6:2 E6:2 | D6:4 r:2 A4:1 D5:1")
# the second time it climbs on into the ocarina's song in F
A_INTO_B = ("D5:1 F5:1 A5:2 A5:1 G5:1 F5:2 | Bb5:2 A5:1 G5:1 F5:2 D5:2 | E5:1 G5:1 C6:2 Bb5:1 A5:1 G5:2 | "
            "A5:3 G5:1 E5:2 C#5:2 | D5:1 F5:1 A5:2 D6:2 C6:1 A5:1 | Bb5:2 G5:1 D5:1 C6:2 E5:2 | "
            "F5:1 A5:1 C6:2 C#6:2 E6:2 | D6:4 r:2 C5:1 E5:1")
B_CHORDS = "F | C | Dm | Bbmaj7 | F | Am | Gm7 C7 | F"
B_TUNE = ("A5:3 C6:1 F6:2 E6:2 | E6:3 D6:1 C6:2 G5:2 | F5:2 A5:2 D6:2 C6:1 A5:1 | Bb5:4 A5:2 G5:2 | "
          "A5:3 C6:1 F6:2 G6:2 | E6:3 C6:1 A5:2 E5:2 | G5:2 Bb5:2 C6:2 E6:2 | F6:4 r:2 A4:1 D5:1")
# the last time round ends on the tonic and runs back into the intro's roll
A_END = ("D5:1 F5:1 A5:2 A5:1 G5:1 F5:2 | Bb5:2 A5:1 G5:1 F5:2 D5:2 | E5:1 G5:1 C6:2 Bb5:1 A5:1 G5:2 | "
         "A5:3 G5:1 E5:2 C#5:2 | D5:1 F5:1 A5:2 D6:2 C6:1 A5:1 | Bb5:2 G5:1 D5:1 C6:2 E5:2 | "
         "F5:1 A5:1 C6:2 C#6:2 E6:2 | D6:6 r:2")
GALLOP = [(0, 0.25), (0.5, 0.25), (1, 0.25), (2, 0.25), (2.5, 0.25), (3, 0.25)]


def sword():
    """'Dueli mbi Ujë': the duel, in sections (intro 2, A 8, A' 8, B 8, breather 4, A'' 8 bars), swung to a gallop."""
    s = Song("sword", "Dueli mbi Ujë", 150,
             "Dm | A7 | " + A_CHORDS + " | " + A_CHORDS + " | " + B_CHORDS + " | Dm | Dm | Bb | A7 | " + A_CHORDS,
             swing=1.0, seed=301)
    intro, a1, a2, b, c, a3, end = (0, 2 * BAR, 10 * BAR, 18 * BAR, 26 * BAR, 30 * BAR, 38 * BAR)
    s.markers = [(intro, "En garde"), (a1, "A"), (a2, "A again"), (b, "B: the ocarina"), (c, "Breather"), (a3, "A last")]
    lead = s.track("Whistle", 0, WHISTLE, 104, 58, 45)
    xylo = s.track("Xylophone", 1, XYLOPHONE, 76, 84, 40)
    flute = s.track("Flute", 2, FLUTE, 78, 72, 55)
    ocarina = s.track("Ocarina", 3, OCARINA, 100, 52, 55)
    harp = s.track("Harp", 4, HARP, 70, 40, 55)
    pizz = s.track("Pizzicato", 5, PIZZ, 80, 48, 30)
    marimba = s.track("Marimba", 6, MARIMBA, 84, 70, 40)
    glock = s.track("Glockenspiel", 7, GLOCK, 58, 92, 60)
    bass = s.track("Bass", 8, FINGER_BASS, 104, 64, 15)
    kit = s.track("Drums", 9, 0, 96, 64, 22)

    # "en garde!": the pizzicato's stabs over a snare roll
    s.comp(pizz, [(0, 0.25), (1, 0.25), (2, 0.25), (3, 0.5)], low=pitch("D4"), high=pitch("A5"), velocity=86, size=3,
           span=(intro, a1))
    # the tune: the whistle over the gallop, then doubled by the xylophone with the flute answering
    s.melody(lead, M(A_TUNE), velocity=104, legato=0.78, start=a1)
    s.melody(lead, M(A_INTO_B), velocity=106, legato=0.78, start=a2)
    s.melody(xylo, M(A_INTO_B), octave_shift=1, velocity=62, legato=0.5, start=a2)
    for bar, notes in ((1, "r:5 D6 F6 D6"), (3, "r:4 E6:1 C#6:1 A5:2"), (5, "r:5 C6 Bb5 G5"), (7, "r:4 A5:1 C#6:1 E6:2")):
        s.melody(flute, M(notes), velocity=74, start=a2 + bar * BAR)
    # the ocarina's song in F over the harp, the glockenspiel catching its long notes
    s.melody(ocarina, M(B_TUNE), velocity=102, legato=0.92, start=b)
    s.arpeggio(harp, pitch("F3"), pitch("C5"), step=0.5, velocity=56, pattern=(0, 1, 2, 3, 2, 1, 2, 3), span=(b, c))
    for bar, notes in ((0, "r:6 F6:2"), (3, "r:4 D6:2 F6:2"), (4, "r:6 C7:2"), (7, "F6:4")):
        s.melody(glock, M(notes), velocity=60, start=b + bar * BAR)
    # the breather: a marimba ostinato and claves while the platform crumbles, rising into the last time round
    for bar in range(4):
        s.melody(marimba, M("D5:1 A4:1 D5:1 F5:1 A5:1 F5:1 D5:1 A4:1" if bar < 2 else
                            ("D5:1 Bb4:1 D5:1 F5:1 Bb5:1 F5:1 D5:1 Bb4:1" if bar == 2 else "C#5:1 E5:1 G5:1 A5:1 C#6:1 E6:1 G6:1 A6:1")),
                 velocity=78, legato=0.6, start=c + bar * BAR)
    s.melody(lead, M("r:4 A5:1 C#6:1 E6:1 G6:1"), velocity=86, start=a3 - BAR)
    # the last time round: everything
    s.melody(lead, M(A_END), velocity=108, legato=0.78, start=a3)
    s.melody(xylo, M(A_END), octave_shift=1, velocity=66, legato=0.5, start=a3)
    s.melody(flute, M(A_END), velocity=58, legato=0.85, start=a3)
    # the gallop under the tunes, the bass bouncing (walking under the ocarina, pumping in the breather)
    for span in ((a1, b), (a3, end)):
        s.comp(pizz, GALLOP, low=pitch("F3"), high=pitch("D5"), velocity=68, size=3, span=span)
    s.comp(pizz, [(1, 0.25), (3, 0.25)], low=pitch("A3"), high=pitch("F5"), velocity=60, size=3, span=(b, c))
    s.bass(bass, "pump", low=pitch("E1"), velocity=96, span=(intro, a1))
    s.bass(bass, "bounce", low=pitch("E1"), velocity=98, span=(a1, b))
    s.bass(bass, "walk", low=pitch("E1"), velocity=88, span=(b, c))
    s.bass(bass, "pump", low=pitch("E1"), velocity=80, span=(c, a3))
    s.bass(bass, "bounce", low=pitch("E1"), velocity=100, span=(a3, end))

    # drums: the roll in, a driving gallop (swung), lighter under the ocarina, claves and a tambourine in the breather
    s.drums(kit, {
        SNARE: "x.x.x.x.x.x.x.x." + "xxxxxxxxXxXxXXXX",
        KICK:  "x.......x......." + "x...x...x...x...",
        CRASH: "x..............." + "................",
    }, span=(intro, a1))
    groove = {
        KICK:  "x.......x.x.....",
        SNARE: "....x.......x..." + "....x.......x.ox",
        HAT:   "x.x.x.x.x.x.x.x.",
        TAMB:  "..o...o...o...o.",
        CRASH: "x..............." + "................" * 7,
    }
    s.drums(kit, groove, span=(a1, a2))
    groove2 = dict(groove)
    groove2[OPEN_HAT] = "..............o."
    s.drums(kit, groove2, span=(a2, b))
    s.drums(kit, {
        KICK:     "x.......x.......",
        RIM:      "....x.......x...",
        SHAKER:   "o.o.o.o.o.o.o.o.",
        TRIANGLE: "x..............." + "................" * 3,
        CRASH:    "x..............." + "................" * 7,
    }, span=(b, c))
    s.drums(kit, {
        CLAVES: "x..x..x...x.x...",
        TAMB:   "..o...o...o...o.",
        KICK:   "x.......x......." * 3 + "x...x...x.x.x.x.",
        SNARE:  "................" * 3 + "..o.o.o.x.x.xXXX",
    }, span=(c, a3))
    s.drums(kit, groove2, span=(a3, end))
    return s


def sword_map():
    """'Rruga e Kalorësit': the climb's map, an easy quest stroll: the ocarina's tune over the harp, pizzicato on two
    and four, a walking upright bass, the flute answering, brushes."""
    s = Song("sword_map", "Rruga e Kalorësit", 104,
             "F | C | Dm | Bb | F | Gm7 | C7sus4 | C7 | Dm | Bb | F | C | Bb | C | Dm Gm7 | C7", seed=303)
    lead = s.track("Ocarina", 0, OCARINA, 104, 58, 55)
    flute = s.track("Flute", 1, FLUTE, 76, 78, 60)
    harp = s.track("Harp", 2, HARP, 72, 42, 55)
    pizz = s.track("Pizzicato", 3, PIZZ, 76, 50, 35)
    bass = s.track("Upright bass", 4, UPRIGHT, 96, 64, 25)
    kit = s.track("Drums", 9, BRUSH_KIT, 74, 64, 35)
    tune = M("C5:2 F5:2 A5:3 G5:1 | G5:2 E5:2 C5:4 | D5:2 F5:2 A5:2 D6:2 | C6:3 Bb5:1 A5:2 F5:2 | "
             "A5:2 C6:2 F6:3 E6:1 | D6:2 Bb5:2 G5:2 A5:1 Bb5:1 | C6:4 F5:2 G5:2 | E5:4 r:2 C5:2 | "
             "D5:3 E5:1 F5:2 A5:2 | Bb5:3 A5:1 G5:2 F5:2 | A5:3 G5:1 F5:2 C5:2 | E5:4 G5:4 | "
             "F5:2 Bb5:2 D6:3 C6:1 | E6:2 C6:2 G5:2 E5:2 | F5:2 A5:2 Bb5:2 D6:2 | C6:4 r:2 A4:1 Bb4:1")
    s.melody(lead, tune, velocity=100, legato=0.9)
    for bar, notes in ((3, "r:6 C6:1 D6:1"), (7, "r:4 G5:1 A5:1 Bb5:2"), (11, "r:4 C6:1 D6:1 E6:2"), (15, "r:4 E6:1 F6:1 G6:2")):
        s.melody(flute, M(notes), velocity=72, start=bar * BAR)
    s.arpeggio(harp, pitch("F3"), pitch("C5"), step=0.5, velocity=54, pattern=(0, 1, 2, 3, 2, 1, 2, 3))
    s.comp(pizz, [(1, 0.25), (3, 0.25)], low=pitch("A3"), high=pitch("F5"), velocity=62, size=3)
    s.bass(bass, "walk", low=pitch("E1"), velocity=84)
    s.drums(kit, {
        KICK:     "x.......x.......",
        SNARE:    "....o.......o..." + "....o.......o.oo",
        SHAKER:   "o.o.o.o.o.o.o.o.",
        TRIANGLE: "x..............." + "................" * 3,
    })
    return s


def _sections(s):
    """The duel's sections (intro 2, A 8, A' 8, B 8, breather 4, A'' 8 bars), as the lake's song has them."""
    return 0, 2 * BAR, 10 * BAR, 18 * BAR, 26 * BAR, 30 * BAR, 38 * BAR


def sword_ship():
    """'Dueli në Gji': the cove at sunset, a pirates' hornpipe: the duel's tune on a tin whistle over a nylon guitar's
    boom-chick, an upright bass, the steel drum answering (then taking the tune), the ocarina's song over guitar
    arpeggios; bongos, claves and a tambourine."""
    s = Song("sword_ship", "Dueli në Gji", 150,
             "Dm | A7 | " + A_CHORDS + " | " + A_CHORDS + " | " + B_CHORDS + " | Dm | Dm | Bb | A7 | " + A_CHORDS,
             swing=0.85, seed=311)
    intro, a1, a2, b, c, a3, end = _sections(s)
    s.markers = [(intro, "Anchors up"), (a1, "A"), (a2, "A: the steel drum"), (b, "B: the ocarina"), (c, "Breather"), (a3, "A last")]
    lead = s.track("Whistle", 0, WHISTLE, 104, 56, 45)
    steel = s.track("Steel drum", 1, STEEL_DRUM, 84, 82, 45)
    guitar = s.track("Guitar", 2, NYLON, 86, 46, 35)
    ocarina = s.track("Ocarina", 3, OCARINA, 98, 60, 55)
    marimba = s.track("Marimba", 4, MARIMBA, 70, 76, 40)
    pad = s.track("Squeezebox pad", 5, PAD, 46, 64, 50)
    bass = s.track("Upright bass", 8, UPRIGHT, 102, 64, 20)
    kit = s.track("Drums", 9, 0, 92, 64, 25)
    # anchors up: the guitar's strums and the steel drum's call
    s.comp(guitar, [(0, 0.25), (1.5, 0.25), (2, 0.25), (3, 0.5)], low=pitch("D3"), high=pitch("A4"), velocity=84, size=4, span=(intro, a1))
    s.melody(steel, M("r:2 A5:1 D6:1 F6:2 E6:1 C#6:1 | A5:4 r:2 A4:1 D5:1"), velocity=86, start=intro)
    # the tune: the whistle, then the steel drum with the whistle a third over it in places
    s.melody(lead, M(A_TUNE), velocity=104, legato=0.7, start=a1)
    s.melody(steel, M(A_INTO_B), velocity=88, legato=0.6, start=a2)
    s.melody(lead, M(A_INTO_B), octave_shift=1, velocity=70, legato=0.6, start=a2 + 4 * BAR)
    for bar, notes in ((1, "r:5 D6 F6 A6"), (3, "r:4 E6:1 C#6:1 A5:2"), (5, "r:5 C6 Bb5 G5"), (7, "r:4 A5:1 C#6:1 E6:2")):
        s.melody(steel, M(notes), velocity=70, start=a1 + bar * BAR)
    # the ocarina's song over the guitar's arpeggios, the squeezebox pad breathing under it
    s.melody(ocarina, M(B_TUNE), velocity=100, legato=0.92, start=b)
    s.arpeggio(guitar, pitch("F3"), pitch("C5"), step=0.5, velocity=60, pattern=(0, 1, 2, 3, 2, 1, 2, 3), span=(b, c))
    s.comp(pad, [(0, 4)], low=pitch("A3"), high=pitch("F5"), velocity=56, length=0.98, size=3, span=(b, c))
    # the breather: the marimba rocking like the ship, rising into the last time round
    for bar in range(4):
        s.melody(marimba, M("D5:2 A4:1 D5:1 F5:2 A4:2" if bar < 2 else ("Bb4:2 F5:1 Bb5:1 D6:2 F5:2" if bar == 2 else "A4:1 C#5:1 E5:1 G5:1 A5:1 C#6:1 E6:1 G6:1")),
                 velocity=76, legato=0.6, start=c + bar * BAR)
    s.melody(lead, M(A_END), velocity=108, legato=0.72, start=a3)
    s.melody(steel, M(A_END), velocity=74, legato=0.5, start=a3)
    # the hornpipe's boom-chick (bass on one and three, the guitar's chop on two and four), walking under the ocarina
    for span in ((a1, b), (a3, end)):
        s.comp(guitar, [(1, 0.25), (3, 0.25), (3.5, 0.25)], low=pitch("D4"), high=pitch("A5"), velocity=72, size=3, span=span)
        s.bass(bass, "pump", low=pitch("E1"), velocity=98, span=span)
    s.bass(bass, "walk", low=pitch("E1"), velocity=88, span=(b, c))
    s.bass(bass, "pump", low=pitch("E1"), velocity=82, span=(intro, a1))
    s.bass(bass, "pump", low=pitch("E1"), velocity=76, span=(c, a3))
    s.drums(kit, {
        KICK:  "x.......x.......",
        TAMB:  "....x.......x...",
        CRASH: "x..............." + "................",
        BONGO_HI: "..............x.",
    }, span=(intro, a1))
    groove = {
        KICK:     "x.......x.......",
        TAMB:     "....x.......x...",
        SHAKER:   "o.o.o.o.o.o.o.o.",
        BONGO_HI: "..x.....x.x.....",
        BONGO_LO: "......x.......x.",
        CRASH:    "x..............." + "................" * 7,
    }
    s.drums(kit, groove, span=(a1, b))
    s.drums(kit, {
        KICK:     "x.......x.......",
        CLAVES:   "x..x..x...x.x...",
        SHAKER:   "o.o.o.o.o.o.o.o.",
        TRIANGLE: "x..............." + "................" * 3,
    }, span=(b, c))
    s.drums(kit, {
        CONGA_HI: "x..x..x.x..x..x.",
        CONGA_LO: "..x.....x.......",
        KICK:     "x.......x......." * 3 + "x...x...x.x.x.x.",
        TAMB:     "................" * 3 + "....x...x.x.xxxx",
    }, span=(c, a3))
    s.drums(kit, groove, span=(a3, end))
    return s


def sword_castle():
    """'Dueli në Kala': the castle bridge at night, a noble minor march: the duel's tune on the flute, low, over a
    dulcimer's running eighths and pizzicato, bells tolling the bars, a strings pad; the ocarina's song lifts into F with
    the harp; a hushed breather; the snare's march under it all."""
    s = Song("sword_castle", "Dueli në Kala", 136,
             "Dm | A7 | " + A_CHORDS + " | " + A_CHORDS + " | " + B_CHORDS + " | Dm | Gm | Bb | A7 | " + A_CHORDS, seed=313)
    intro, a1, a2, b, c, a3, end = _sections(s)
    s.markers = [(intro, "The gate"), (a1, "A"), (a2, "A: the celesta"), (b, "B: the ocarina"), (c, "Hush"), (a3, "A last")]
    lead = s.track("Flute", 0, FLUTE, 100, 56, 55)
    celesta = s.track("Celesta", 1, CELESTA, 70, 84, 55)
    dulcimer = s.track("Dulcimer", 2, DULCIMER, 74, 40, 45)
    ocarina = s.track("Ocarina", 3, OCARINA, 98, 60, 60)
    harp = s.track("Harp", 4, HARP, 70, 44, 55)
    pizz = s.track("Pizzicato", 5, PIZZ, 82, 74, 35)
    strings = s.track("Strings", 6, STRINGS, 52, 64, 60)
    bells = s.track("Bells", 7, BELLS, 54, 90, 70)
    bass = s.track("Bass", 8, UPRIGHT, 104, 64, 20)
    kit = s.track("Drums", 9, 0, 88, 64, 30)
    # the gate: the strings swell, the bells toll, a low pizzicato knocks
    s.comp(strings, [(0, 4)], low=pitch("D3"), high=pitch("A4"), velocity=64, length=0.98, size=3, span=(intro, a1))
    s.melody(bells, M("D5:4 r:4 | A4:4 r:2 A4:1 D5:1"), velocity=70, start=intro)
    s.comp(pizz, [(0, 0.25), (2, 0.25)], low=pitch("D3"), high=pitch("A4"), velocity=78, size=2, span=(intro, a1))
    # the tune: the flute an octave down over the dulcimer, then the celesta doubling it high, the flute answering
    s.melody(lead, M(A_TUNE), octave_shift=-1, velocity=104, legato=0.85, start=a1)
    s.melody(lead, M(A_INTO_B), octave_shift=-1, velocity=104, legato=0.85, start=a2)
    s.melody(celesta, M(A_INTO_B), velocity=64, legato=0.5, start=a2)
    s.arpeggio(dulcimer, pitch("A3"), pitch("D5"), step=0.5, velocity=62, pattern=(0, 2, 1, 2, 0, 2, 1, 3), span=(a1, b))
    s.comp(strings, [(0, 4)], low=pitch("D3"), high=pitch("A4"), velocity=50, length=0.98, size=3, span=(a2, b))
    # the ocarina's song in F, the harp under it, the bells catching its long notes
    s.melody(ocarina, M(B_TUNE), velocity=100, legato=0.92, start=b)
    s.arpeggio(harp, pitch("F3"), pitch("C5"), step=0.5, velocity=56, pattern=(0, 1, 2, 3, 2, 1, 2, 3), span=(b, c))
    for bar, notes in ((0, "r:6 F5:2"), (3, "r:4 D5:2 F5:2"), (4, "r:6 C6:2"), (7, "F5:4")):
        s.melody(bells, M(notes), velocity=60, start=b + bar * BAR)
    # hush: only the pizzicato's footsteps and the strings, a bell, rising
    s.comp(pizz, [(0, 0.25), (1, 0.25), (2, 0.25), (3, 0.25)], low=pitch("D3"), high=pitch("A4"), velocity=66, size=2, span=(c, a3))
    s.comp(strings, [(0, 4)], low=pitch("D3"), high=pitch("A4"), velocity=58, length=0.98, size=3, span=(c, a3))
    s.melody(bells, M("D5:8 | r:8 | Bb4:8 | A4:4 C#5:2 E5:2"), velocity=56, start=c)
    s.melody(lead, M(A_END), octave_shift=-1, velocity=108, legato=0.85, start=a3)
    s.melody(celesta, M(A_END), velocity=68, legato=0.5, start=a3)
    s.arpeggio(dulcimer, pitch("A3"), pitch("D5"), step=0.5, velocity=66, pattern=(0, 2, 1, 2, 0, 2, 1, 3), span=(a3, end))
    s.comp(strings, [(0, 4)], low=pitch("D3"), high=pitch("A4"), velocity=56, length=0.98, size=3, span=(a3, end))
    for bar in range(0, 8, 2):
        s.melody(bells, M("D5:4"), velocity=58, start=a3 + bar * BAR)
    # the march: pizzicato on the beats, the bass in half notes, the snare's rolls
    for span in ((a1, b), (a3, end)):
        s.comp(pizz, [(0, 0.25), (1, 0.25), (2, 0.25), (3, 0.25)], low=pitch("F3"), high=pitch("D5"), velocity=64, size=3, span=span)
    for span in ((intro, b), (c, end)):
        s.bass(bass, "pump", low=pitch("E1"), velocity=94, span=span)
    s.bass(bass, "walk", low=pitch("E1"), velocity=84, span=(b, c))
    s.drums(kit, {
        KICK:  "x.......x.......",
        SNARE: "................" + "..........x.xXXX",
        CRASH: "x..............." + "................",
    }, span=(intro, a1))
    march = {
        KICK:  "x.......x.......",
        SNARE: "....x.x.....x.xx",
        HAT:   "x...x...x...x...",
        CRASH: "x..............." + "................" * 7,
    }
    s.drums(kit, march, span=(a1, b))
    s.drums(kit, {
        KICK:     "x.......x.......",
        RIM:      "....x.......x...",
        TRIANGLE: "x..............." + "................" * 3,
    }, span=(b, c))
    s.drums(kit, {
        KICK:  "x...............",
        SNARE: "................" * 3 + "x.x.x.x.xxxxXXXX",
    }, span=(c, a3))
    s.drums(kit, march, span=(a3, end))
    return s


def sword_clouds():
    """'Dueli mbi Re': the ruins above the clouds, the climb's last place: the duel's tune a step higher, the whistle and
    the xylophone in octaves over driving pizzicato and a choir pad, the glockenspiel and the celesta sparkling; the
    ocarina's song in G with harp sweeps; crashes; the breather a heartbeat under the choir."""
    up = 2
    chords_a = "Em | C | D | B7 | Em | Am D | G B7 | Em"
    chords_b = "G | D | Em | Cmaj7 | G | Bm | Am7 D7 | G"
    s = Song("sword_clouds", "Dueli mbi Re", 158,
             "Em | B7 | " + chords_a + " | " + chords_a + " | " + chords_b + " | Em | Em | C | B7 | " + chords_a, seed=317)
    intro, a1, a2, b, c, a3, end = _sections(s)
    s.markers = [(intro, "Above the clouds"), (a1, "A"), (a2, "A: octaves"), (b, "B: the ocarina"), (c, "Heartbeat"), (a3, "A last")]
    tune, into_b, tune_b, tune_end = shift(A_TUNE, up), shift(A_INTO_B, up), shift(B_TUNE, up), shift(A_END, up)
    lead = s.track("Whistle", 0, WHISTLE, 104, 58, 50)
    xylo = s.track("Xylophone", 1, XYLOPHONE, 74, 80, 45)
    ocarina = s.track("Ocarina", 2, OCARINA, 100, 56, 60)
    glock = s.track("Glockenspiel", 3, GLOCK, 60, 92, 65)
    celesta = s.track("Celesta", 4, CELESTA, 62, 36, 60)
    harp = s.track("Harp", 5, HARP, 72, 46, 60)
    pizz = s.track("Pizzicato", 6, PIZZ, 80, 50, 35)
    choir = s.track("Choir", 7, CHOIR, 50, 64, 70)
    bass = s.track("Bass", 8, FINGER_BASS, 104, 64, 15)
    kit = s.track("Drums", 9, 0, 96, 64, 28)
    # above the clouds: the choir swells, the harp sweeps, the glockenspiel twinkles
    s.comp(choir, [(0, 4)], low=pitch("E3"), high=pitch("B4"), velocity=66, length=0.98, size=3, span=(intro, a1))
    s.melody(harp, M("E4:0.5 G4:0.5 B4:0.5 E5:0.5 G5:0.5 B5:0.5 E6:0.5 G6:0.5 B6:2 r:2 | "
                     "D#4:0.5 F#4:0.5 A4:0.5 B4:0.5 D#5:0.5 F#5:0.5 A5:0.5 B5:0.5 r:2 B4:1 E5:1"), velocity=70, start=intro)
    s.melody(glock, M("r:4 B6:1 E7:1 G7:2 | r:8"), velocity=58, start=intro)
    # the tune: the whistle, then with the xylophone an octave up, the celesta answering
    s.melody(lead, M(tune), velocity=106, legato=0.8, start=a1)
    s.melody(lead, M(into_b), velocity=108, legato=0.8, start=a2)
    s.melody(xylo, M(into_b), octave_shift=1, velocity=64, legato=0.5, start=a2)
    for bar, notes in ((1, "r:5 E6 G6 E6"), (3, "r:4 F#6:1 D#6:1 B5:2"), (5, "r:5 D6 C6 A5"), (7, "r:4 B5:1 D#6:1 F#6:2")):
        s.melody(celesta, M(notes), velocity=70, start=a1 + bar * BAR)
    s.comp(choir, [(0, 4)], low=pitch("E3"), high=pitch("B4"), velocity=50, length=0.98, size=3, span=(a2, b))
    # the ocarina's song in G, harp sweeps, the glockenspiel on its long notes
    s.melody(ocarina, M(tune_b), velocity=102, legato=0.92, start=b)
    s.arpeggio(harp, pitch("G3"), pitch("D5"), step=0.5, velocity=60, pattern=(0, 1, 2, 3, 2, 1, 2, 3), span=(b, c))
    for bar, notes in ((0, "r:6 G6:2"), (3, "r:4 E6:2 G6:2"), (4, "r:6 D7:2"), (7, "G6:4")):
        s.melody(glock, M(notes), velocity=60, start=b + bar * BAR)
    s.comp(choir, [(0, 4)], low=pitch("G3"), high=pitch("D5"), velocity=54, length=0.98, size=3, span=(b, c))
    # the heartbeat: the choir and a kick, the harp climbing
    s.comp(choir, [(0, 4)], low=pitch("E3"), high=pitch("B4"), velocity=60, length=0.98, size=3, span=(c, a3))
    for bar in range(4):
        s.melody(harp, M("E4:1 B4:1 E5:1 G5:1 B5:1 G5:1 E5:1 B4:1" if bar < 2 else
                         ("C5:1 G5:1 C6:1 E6:1 G6:1 E6:1 C6:1 G5:1" if bar == 2 else "D#5:1 F#5:1 A5:1 B5:1 D#6:1 F#6:1 A6:1 B6:1")),
                 velocity=66, legato=0.7, start=c + bar * BAR)
    s.melody(lead, M("r:4 B5:1 D#6:1 F#6:1 A6:1"), velocity=88, start=a3 - BAR)
    # the last time round: everything, the glockenspiel doubling
    s.melody(lead, M(tune_end), velocity=110, legato=0.8, start=a3)
    s.melody(xylo, M(tune_end), octave_shift=1, velocity=68, legato=0.5, start=a3)
    s.melody(glock, M(tune_end), octave_shift=1, velocity=44, legato=0.5, start=a3)
    s.comp(choir, [(0, 4)], low=pitch("E3"), high=pitch("B4"), velocity=56, length=0.98, size=3, span=(a3, end))
    # driving eighths, a bouncing bass
    for span in ((a1, b), (a3, end)):
        s.comp(pizz, [(k * 0.5, 0.25) for k in range(8)], low=pitch("G3"), high=pitch("E5"), velocity=62, size=3, span=span)
        s.bass(bass, "bounce", low=pitch("E1"), velocity=100, span=span)
    s.bass(bass, "walk", low=pitch("E1"), velocity=88, span=(b, c))
    s.bass(bass, "pump", low=pitch("E1"), velocity=80, span=(intro, a1))
    s.bass(bass, "pump", low=pitch("E1"), velocity=72, span=(c, a3))
    s.drums(kit, {
        KICK:  "x...x...x...x...",
        SNARE: "................" + "........xxXxXXXX",
        CRASH: "x..............." + "................",
    }, span=(intro, a1))
    drive = {
        KICK:     "x.....x.x.......",
        SNARE:    "....x.......x...",
        RIDE:     "x.x.x.x.x.x.x.x.",
        OPEN_HAT: "..............o.",
        CRASH:    "x..............." + "................",
    }
    s.drums(kit, drive, span=(a1, b))
    s.drums(kit, {
        KICK:     "x.......x.......",
        RIM:      "....x.......x...",
        SHAKER:   "o.o.o.o.o.o.o.o.",
        CRASH:    "x..............." + "................",
    }, span=(b, c))
    s.drums(kit, {
        KICK:  "x..x............",
        SNARE: "................" * 3 + "x.x.x.x.xxxxXXXX",
    }, span=(c, a3))
    s.drums(kit, drive, span=(a3, end))
    return s


SONGS = {f.__name__: f for f in (sword, sword_map, sword_ship, sword_castle, sword_clouds)}
