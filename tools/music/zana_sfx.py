"""Zana!'s sounds, synthesised from scratch (2026-12-24): small wooden and glass things and a goat. The signs' notes are in G (zana_songs.py), the game plays
one sample at the steps of a pentatonic scale, higher with every sign in a run.

    python tools/music/zana_sfx.py               # writes unity/MoveItGames/Assets/Resources/Sfx/zana_*.ogg
    python tools/music/zana_sfx.py note bleat    # only those
    python tools/music/zana_sfx.py --look        # writes nothing: each one's length, brightness and decay
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import synth as S  # noqa: E402
from blade_sfx import chime, wood  # noqa: E402
from render import encode  # noqa: E402
from ring_sfx import hiss, look, secs, swoosh, thump  # noqa: E402
from sfx import OUT_DIR, env, mix, note, sweep  # noqa: E402
from synth import SR  # noqa: E402

G4, B4, D5, E5, FS5, G5, A5, B5, D6, E6, G6, B6, D7 = 67, 71, 74, 76, 78, 79, 81, 83, 86, 88, 91, 95, 98


def run(fn, pitches, step, vel=0.7, gain=0.45, start=0.0, dur=0.4):
    return [(start + step * i, note(fn, p, dur, vel), gain) for i, p in enumerate(pitches)]


def goat(f0, seconds, seed, tremble=13.0, depth=0.16, mouth=((620, 1.0, 150), (1450, 0.7, 220), (2700, 0.35, 380))):
    """A kid's "meh": a buzzing voice whose pitch and loudness shake, through a mouth that opens and closes."""
    n = secs(seconds)
    t = np.arange(n) / SR
    u = t / seconds
    rng = np.random.default_rng(seed)
    shake = np.sin(2 * np.pi * tremble * t + rng.uniform(0, 6.3))
    f = f0 * (1.0 + 0.16 * np.sin(np.pi * u ** 0.6) - 0.10 * u) * (1 + depth * 0.35 * shake * np.clip(u * 5, 0, 1))
    ph = 2 * np.pi * np.cumsum(f) / SR
    out = np.zeros(n)
    top = int(5500 / f0)
    for h in range(1, top + 1):
        fh = f0 * h
        g = sum(a * np.exp(-((fh - m) / w) ** 2) for m, a, w in mouth) + 0.05 / h
        out += g * np.sin(h * ph + rng.uniform(0, 6.3)) / h ** 0.25
    loud = np.clip(u / 0.08, 0, 1) * np.clip((1 - u) / 0.35, 0, 1) ** 0.8 * (1 - depth * 2.2 * (0.5 + 0.5 * shake) * np.clip(u * 4, 0, 1))
    return out * loud / np.max(np.abs(out))


def growl(seconds, f0, seed, rise=0.25):
    n = secs(seconds)
    t = np.arange(n) / SR
    u = t / seconds
    rng = np.random.default_rng(seed)
    wob = np.interp(t, np.linspace(0, seconds, 24), rng.uniform(-1, 1, 24))
    f = f0 * (1 + rise * np.sin(np.pi * u) + 0.05 * wob)
    ph = 2 * np.pi * np.cumsum(f) / SR
    x = sum(np.sin(h * ph + rng.uniform(0, 6)) * np.exp(-((h * f0 - 330) / 260.0) ** 2) for h in range(1, 14)) + 0.6 * np.sin(ph) + 0.5 * np.sin(2 * ph)
    x *= 1 + 0.35 * np.sin(2 * np.pi * 23 * t)
    return x * np.sin(np.pi * u ** 0.7) ** 0.8 / 3 + S.noise(n, 120, 900, seed) * np.sin(np.pi * u) * 0.35


def make():
    o = {}
    # a sign reaches its shadow: glass over wood, G5
    o["note"] = mix(0.9, (0, note(S.celesta, G5, 0.5, 0.85), 0.7), (0, note(S.marimba, G5, 0.3, 0.8), 0.55), (0, note(S.glockenspiel, G6, 0.3, 0.4), 0.16), (0, wood(1500, 0.06, 0.010), 0.10))
    # the wand's swish as a sign leaves it: air with seeds in it
    rng = np.random.default_rng(3)
    seeds = [(float(rng.uniform(0.04, 0.30)), note(S.glockenspiel, int(p) + 12, 0.15, 0.35), 0.07) for p in rng.choice([G5, A5, B5, D6, E6], 7)]
    o["swish"] = mix(0.55, (0, swoosh(0.30, 700, 5200, 2400, 0.4, 4), 0.55), *seeds)
    # a shadow bursts and somebody small is in it
    pop = env(sweep(260, 900, 0.09, 0.6, ((1, 1), (2, 0.3))), 0.002, 0.03)
    o["free"] = mix(0.8, (0, thump(300, 140, 0.05, 0.25), 0.55), (0, hiss(0.2, 300, 2600, 0.035, 5), 0.5), (0.03, pop, 0.55), *run(S.harp, (D6, G6, B6), 0.045, 0.6, 0.26, 0.07))
    # a kid is grabbed: a soft low "whup" from under it
    o["grab"] = mix(0.6, (0, env(sweep(130, 330, 0.24, 0.7, ((1, 1), (2, 0.6), (3, 0.3))), 0.01, 0.1), 0.6), (0, swoosh(0.35, 200, 1500, 500, 0.4, 6), 0.7), (0.02, wood(300, 0.2, 0.05), 0.3))
    o["bleat"] = mix(0.62, (0, goat(430, 0.55, 11), 1.0))
    # carried out of the picture: two notes down, far away
    o["gone"] = mix(1.6, (0, note(S.vibraphone, G4, 0.6, 0.7), 0.5), (0.22, note(S.vibraphone, E5 - 12, 0.9, 0.7), 0.5), (0.25, goat(400, 0.6, 12), 0.10))
    # home again: a little bell on a collar
    o["bell"] = mix(0.8, (0, chime((S.mtof(D7),), decay=0.22, kind="bell"), 0.5), (0.09, chime((S.mtof(D7 + 2),), decay=0.28, kind="bell"), 0.4))
    # the clock is full of seeds
    o["full"] = mix(1.3, *run(S.celesta, (G5, B5, D6, G6), 0.07, 0.75, 0.4), *run(S.harp, (G5, B5, D6, G6, B6), 0.05, 0.7, 0.25, 0.10), (0.3, note(S.glockenspiel, D7, 0.6, 0.6), 0.22))
    # blown: a big breath, seeds everywhere, a chord
    wind = swoosh(1.3, 300, 4200, 900, 0.28, 9, 2.2)
    sprinkle = [(0.10 + float(rng.uniform(0, 0.9)) ** 1.3, note(S.glockenspiel, int(p) + 12, 0.2, 0.45), 0.10) for p in rng.choice([G5, A5, B5, D6, E6, G6], 22)]
    o["blow"] = mix(2.2, (0, wind, 0.9), (0.08, thump(180, 70, 0.2, 0.8), 0.5), *[(0.16, note(S.vibraphone, p, 1.2, 0.8), 0.30) for p in (G4, B4, D5, G5, B5)],
                    *run(S.harp, (G4, B4, D5, G5, B5, D6, G6, B6), 0.035, 0.75, 0.25, 0.12), *sprinkle)
    # a firefly caught
    o["catch"] = mix(0.7, *run(S.celesta, (B5, E6, G6), 0.055, 0.8, 0.42), (0.12, note(S.glockenspiel, B6, 0.4, 0.5), 0.2))
    # a great shadow comes; it calls; it is free
    o["great"] = mix(2.0, (0, growl(1.7, 62, 21), 0.9), (0, thump(110, 44, 0.35, 1.2), 0.6), *[(0.05, note(S.vibraphone, p, 1.0, 0.7), 0.20) for p in (E5 - 24, B4 - 12, G4)], (0.5, note(S.vibraphone, FS5 - 12, 1.0, 0.6), 0.18))
    o["growl"] = mix(1.1, (0, growl(0.95, 74, 22, 0.4), 1.0), (0, thump(130, 60, 0.15, 0.6), 0.35))
    o["greatfree"] = mix(2.6, *run(S.marimba, (G4, B4, D5, G5, B5, D6, G6), 0.06, 0.9, 0.34), *[(0.45, note(S.vibraphone, p, 1.4, 0.85), 0.28) for p in (G4, D5, G5, B5)],
                         *run(S.glockenspiel, (G6, B6, D7, G6 + 12), 0.07, 0.6, 0.2, 0.5), (0.0, swoosh(0.7, 300, 3800, 1500, 0.5, 23), 0.35))
    # the hour turns: a slow run through the scale
    o["turn"] = mix(3.2, *run(S.harp, (G4, A5 - 12, B4, D5, E5, G5, A5, B5, D6, E6, G6, A5 + 12, B6), 0.17, 0.62, 0.30), (0, swoosh(2.8, 300, 2200, 700, 0.5, 24, 2.0), 0.25), (2.25, note(S.glockenspiel, D7, 0.8, 0.5), 0.2))
    # a night begins; it is lost
    o["begin"] = mix(1.5, *run(S.celesta, (D5, G5, B5, D6), 0.11, 0.75, 0.38), (0.44, note(S.vibraphone, G5, 0.9, 0.7), 0.3), (0.44, note(S.vibraphone, D6, 0.9, 0.7), 0.25))
    o["lost"] = mix(2.4, *[(0.26 * i, note(S.marimba, p, 0.5, 0.75), 0.42) for i, p in enumerate((B4, A5 - 12, G4, E5 - 12))], *[(1.04, note(S.vibraphone, p, 1.2, 0.6), 0.25) for p in (E5 - 12, G4, B4)])
    return o


LOUD = {"note": 0.62, "swish": 0.42, "bleat": 0.60, "bell": 0.45, "grab": 0.75, "growl": 0.8, "gone": 0.6}


def main():
    names = [a for a in sys.argv[1:] if not a.startswith("--")]
    for name, x in make().items():
        if names and name not in names:
            continue
        x = env(x, 0.0003, 0.02)
        x = x / (np.max(np.abs(x)) + 1e-9) * LOUD.get(name, 0.9)
        if "--look" in sys.argv:
            look(name, x)
            continue
        out = encode(np.stack([x, x]), os.path.join(OUT_DIR, f"zana_{name}.ogg"))
        print(f"  zana_{name:10s} {len(x) / SR:4.2f} s  {os.path.getsize(out) // 1024} KB")


if __name__ == "__main__":
    main()
