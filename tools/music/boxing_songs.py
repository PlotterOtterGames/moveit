"""Superboks!'s songs (2026-12-07, the general polish). Original tunes, Wii-style like the rest of Tundu's music (see
music/README.md). The fight itself has no music since Wii Boxing's mechanics came in (the crowd instead: box_crowd);
"Champion's Corner" (`boxing`, compose.py) plays on the intro and the results. Until now the climb's map borrowed
Fluturo!'s "Sky Patrol" (`fly.ogg`); now it has its own:

    boxing_map  "Rruga e Kampionit"   the climb's map: a training montage's swagger (G major, 112 BPM, lightly swung, 16
                                      bars, ~34 s): the whistle's tune over electric piano off-beats, pizzicato on two and
                                      four, a bouncing bass, the xylophone answering at each phrase's end, a skipping-rope
                                      hat and a tambourine; the tune opens with the fight's rising arpeggio turned major

    python tools/music/compose.py --force boxing_map
    python tools/music/render.py boxing_map
"""

import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
from compose import (BAR, CLAP, EPIANO, FINGER_BASS, HAT, KICK, M, PIZZ, SNARE, Song, TAMB, TRIANGLE,  # noqa: E402
                     WHISTLE, XYLOPHONE, pitch)


def boxing_map():
    """'Rruga e Kampionit': the climb's map, a training montage's swagger: the whistle over electric piano off-beats,
    pizzicato on two and four, a bouncing bass, the xylophone answering, a skipping-rope hat."""
    s = Song("boxing_map", "Rruga e Kampionit", 112,
             "G | Em7 | C | D7 | G | Bm7 Em7 | Am7 | D7 | C | D | Bm7 | Em7 | Am7 | D7 | G Em7 | Am7 D7",
             swing=0.35, seed=607)
    lead = s.track("Whistle", 0, WHISTLE, 100, 58, 45)
    xylo = s.track("Xylophone", 1, XYLOPHONE, 78, 80, 40)
    ep = s.track("Electric piano", 2, EPIANO, 64, 44, 35)
    pizz = s.track("Pizzicato", 3, PIZZ, 70, 70, 25)
    bass = s.track("Bass", 4, FINGER_BASS, 100, 64, 15)
    kit = s.track("Drums", 9, 0, 84, 64, 20)
    tune = M("D5:1 G5:1 B5:2 D6:2 B5:1 G5:1 | A5:2 G5:1 E5:1 G5:3 r:1 | E5:1 G5:1 C6:2 E6:2 D6:1 C6:1 | B5:2 A5:2 F#5:3 r:1 | "
             "D5:1 G5:1 B5:2 D6:2 G6:2 | F#6:2 D6:1 B5:1 E6:2 B5:2 | C6:2 A5:1 E5:1 G5:2 A5:1 B5:1 | A5:4 r:2 D5:1 E5:1 | "
             "E5:2 G5:2 C6:3 B5:1 | A5:2 F#5:2 D5:2 F#5:1 A5:1 | B5:2 D6:1 B5:1 F#5:2 A5:2 | G5:3 F#5:1 E5:2 B5:2 | "
             "C6:2 B5:1 A5:1 E5:2 G5:2 | F#5:2 A5:2 D6:2 C6:2 | B5:2 D6:2 E6:2 G6:2 | A6:3 G6:1 F#6:2 r:1 D5:1")
    s.melody(lead, tune, velocity=100, legato=0.74)
    # the xylophone answers where the whistle breathes
    for bar, notes in ((1, "r:7 B5:1"), (3, "r:6 D6:1 E6:1"), (7, "r:4 F#6:1 E6:1 D6:1 C6:1"),
                       (11, "r:6 G6:1 F#6:1")):
        s.melody(xylo, M(notes), velocity=66, legato=0.5, start=bar * BAR)
    s.melody(xylo, M("B5:2 D6:2 E6:2 G6:2 | A6:3 G6:1 F#6:2 r:2"), octave_shift=-1, velocity=52, legato=0.5, start=14 * BAR)
    s.comp(ep, [(0.5, 0.25), (1.5, 0.25), (2.5, 0.25), (3.5, 0.25)], low=pitch("D3"), high=pitch("B4"), velocity=54, size=3)
    s.comp(pizz, [(1, 0.25), (3, 0.25)], low=pitch("G3"), high=pitch("D5"), velocity=60, size=3)
    s.bass(bass, "bounce", low=pitch("E1"), velocity=94)
    s.drums(kit, {
        KICK:     "x.......x.x.....",
        SNARE:    "....x.......x..." + "....x.......x.oo",
        CLAP:     "............x...",
        HAT:      "x.o.x.o.x.o.x.o.",
        TAMB:     "....o.......o...",
        TRIANGLE: "x..............." + "................" * 3,
    })
    return s


SONGS = {"boxing_map": boxing_map}
