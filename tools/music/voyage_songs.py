"""Yjet!'s song for the open sky (2026-12-24): "Valsi i planeteve", a waltz for a small orchestra. Flute and celesta over a harp in the first part, the strings take
the tune, a middle part that climbs from Bb and C into D (the open night), then everybody. Our own tune.

    python tools/music/voyage_songs.py            writes music/midi/voyage.mid and renders it to Resources/Music/voyage.ogg
                                                  (it doesn't touch a .mid that is there: --force; the user edits those)"""
import os
import random
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import midi  # noqa: E402
from compose import CELESTA, E8, FLUTE, GLOCK, HARP, KICK, M, MIDI_DIR, PIZZ, PPQ, TRIANGLE, UPRIGHT, CRASH, RIDE, chord, pitch  # noqa: E402

BAR3 = PPQ * 3
STRINGS, CELLOS, HORN = 48, 42, 79

A = "Dmaj7 | Dmaj7 | Bm7 | Bm7 | Gmaj7 | A7sus4 | F#m7 | Bm7 | Gmaj7 | A7 | F#m7 | B7 | Em7 | A7 | D | A7sus4"
A2 = "Dmaj7 | Dmaj7 | Bm7 | Bm7 | Gmaj7 | A7sus4 | F#m7 | Bm7 | Gmaj7 | A7 | F#m7 | B7 | Em7 | A7 | D | D"
B = "Bb | C | D | D | Bb | C | F#m7 | Bm7 | G | Gm6 | D | B7 | Em7 | Em7 | A7sus4 | A7"
TUNE_A = """F#5:4 E5:2 | D5:2 A4:4 | B4:2 D5:2 F#5:2 | E5:6 | G5:4 F#5:2 | E5:2 B4:4 | C#5:2 E5:2 A5:2 | F#5:6
            | B5:4 A5:2 | G5:2 E5:4 | A5:4 G5:2 | F#5:2 D#5:4 | G5:2 F#5:2 E5:2 | D5:2 C#5:2 E5:2 | """
END_A = "D5:6 | r:2 A4:2 D5:2"
END_A2 = "D5:6 | r:2 D5:2 E5:2"
TUNE_B = """F5:4 D5:2 | E5:4 G5:2 | A5:6 | A5:4 F#5:2 | F5:4 Bb5:2 | A5:2 G5:4 | A5:4 C#6:2 | D6:6
            | B5:4 D6:2 | Bb5:4 G5:2 | A5:4 F#5:2 | D#5:2 F#5:2 A5:2 | G5:6 | B5:2 A5:2 G5:2 | E5:6 | C#5:2 E5:2 G5:2"""


def tones(name, low, high):
    root, iv = chord(name)
    pcs = {(root + i) % 12 for i in iv}
    return [n for n in range(low, high + 1) if n % 12 in pcs]


def song():
    rng = random.Random(7)
    v = lambda x, s=5: max(1, min(127, x + rng.randint(-s, s)))
    parts = [("a", A, TUNE_A + END_A), ("a2", A2, TUNE_A + END_A2), ("b", B, TUNE_B), ("a3", A, TUNE_A + END_A)]
    t = {n: midi.Track(n, ch, prog, vol, pan, rev) for n, ch, prog, vol, pan, rev in (
        ("Flute", 0, FLUTE, 102, 58, 62), ("Celesta", 1, CELESTA, 70, 84, 70), ("Strings", 2, STRINGS, 100, 50, 80), ("Harp", 3, HARP, 84, 92, 62), ("Cellos", 4, CELLOS, 78, 72, 70),
        ("Bass", 5, UPRIGHT, 88, 64, 24), ("Pizzicato", 6, PIZZ, 66, 40, 48), ("Bells", 7, GLOCK, 58, 78, 78), ("Horn", 8, HORN, 72, 46, 74), ("Percussion", 9, 0, 70, 64, 55))}
    tick, clash = 0, 0
    for k, (what, progression, tune) in enumerate(parts):
        names = [b.strip() for b in progression.split("|")]
        notes = M(tune)
        assert sum(d for _, d in notes) == 6 * len(names), (what, sum(d for _, d in notes), 6 * len(names))
        # the tune
        at = tick
        for name, d in notes:
            long = int(d * E8)
            if name != "r":
                p = pitch(name)
                beat = (at - tick) % BAR3 == 0
                loud = v(92 + (8 if beat else 0))
                if what in ("a", "a3"):
                    t["Flute"].note(at, long * 0.95, p, loud)
                if what in ("a2", "b", "a3"):
                    t["Strings"].note(at, long * 1.02, p, v(84 if what == "a3" else 96))
                    if what != "a2":
                        t["Strings"].note(at, long * 1.02, p - 12, v(70))
                if what == "a" and d >= 2:
                    t["Celesta"].note(at, long, p + 12, v(54))
                if what == "a2":
                    t["Horn"].note(at, long * 0.95, p - 12, v(66))
                if what == "b" and d >= 4:
                    t["Flute"].note(at, long * 0.95, p, v(78))
                if what == "a3":
                    t["Bells"].note(at, long, p + 12, v(62))
                if d >= 4 and p % 12 not in {n % 12 for n in tones(names[(at - tick) // BAR3], 0, 127)}:
                    clash += 1
            at += long
        for b, name in enumerate(names):
            start = tick + b * BAR3
            root, iv = chord(name)
            low = pitch("D2") + (root - pitch("D2")) % 12
            # the bass: the bar's one; the pizzicato answers on two and three
            t["Bass"].note(start, PPQ * 1.6, low, v(88))
            if b % 2 == 1:
                t["Bass"].note(start + 2 * PPQ, PPQ * 0.9, low + 7 if low + 7 < pitch("D3") + 6 else low - 5, v(66))
            mid = tones(name, pitch("A3"), pitch("G4"))[:4]
            if what != "a" or b >= 8:
                for q in (1, 2):
                    for n in mid[-3:]:
                        t["Pizzicato"].note(start + q * PPQ, PPQ * 0.4, n, v(66 if q == 1 else 58))
            # the harp runs up and comes back
            run = tones(name, pitch("D3") + (root - pitch("D3")) % 12, pitch("D6"))
            shape = (0, 2, 4, 6, 5, 3) if b % 2 == 0 else (0, 2, 4, 5, 4, 2)
            for i, s in enumerate(shape):
                t["Harp"].note(start + i * E8, E8 * 1.8, run[min(s, len(run) - 1)], v(70 if i == 0 else 56))
            # the low strings hold the chord
            held = [low + 12] + tones(name, low + 16, low + 28)[:2]
            for n in held:
                t["Cellos"].note(start, BAR3 * 1.02, n, v(60 if what == "a" else 74))
            if what in ("b", "a3"):
                t["Percussion"].note(start, PPQ, TRIANGLE, v(40)) if b % 2 == 0 else None
                t["Percussion"].note(start, PPQ, KICK, v(48))
            if what == "a3":
                for q in (1, 2):
                    t["Percussion"].note(start + q * PPQ, E8, RIDE, v(30))
        if what in ("b", "a3"):
            t["Percussion"].note(tick, PPQ * 3, CRASH, 52)
            up = tones(names[0], pitch("D4"), pitch("D7"))
            for i, n in enumerate(up[:8]):      # a run of the harp into the new part
                t["Harp"].note(tick - (8 - i) * PPQ // 8 if tick else 0, E8, n, 60 + 3 * i)
        tick += len(names) * BAR3
    return list(t.values()), tick, clash


if __name__ == "__main__":
    tracks, length, clash = song()
    path = os.path.join(MIDI_DIR, "voyage.mid")
    if os.path.exists(path) and "--force" not in sys.argv:
        print("keeps", path)
    else:
        midi.write(path, tracks, 152, loop_end_tick=length, numerator=3, title="Valsi i planeteve")
        print("wrote", path, f"{length / PPQ / 152 * 60:.0f} s, {clash} long notes of the tune outside their chord")
    sys.exit(subprocess.call([sys.executable, os.path.join(HERE, "render.py"), "voyage"]))
