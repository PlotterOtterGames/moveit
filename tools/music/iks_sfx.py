"""Iks!'s sounds, synthesised from scratch (2026-12-25): a wet brush, a photo booth's lamps and shutter, paint that lands on somebody. In D minor / F like its song.

    python tools/music/iks_sfx.py               # writes unity/MoveItGames/Assets/Resources/Sfx/iks_*.ogg
    python tools/music/iks_sfx.py splat lamp    # only those
    python tools/music/iks_sfx.py --look        # writes nothing: each one's length, brightness and decay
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

F4, A4, C5, D5, F5, G5, A5, C6, D6, F6, A6, C7, D7, F7 = 65, 69, 72, 74, 77, 79, 81, 84, 86, 89, 93, 96, 98, 101


def run(fn, pitches, step, vel=0.7, gain=0.45, start=0.0, dur=0.4):
    return [(start + step * i, note(fn, p, dur, vel), gain) for i, p in enumerate(pitches)]


def wet(seconds, seed, f=(420, 900), grain=26.0):
    """A brush full of paint dragged over glass: a low rush whose loudness crackles a little, bubbles in it."""
    n = secs(seconds)
    t = np.arange(n) / SR
    u = t / seconds
    rng = np.random.default_rng(seed)
    rough = np.interp(t, np.linspace(0, seconds, max(4, int(seconds * grain))), rng.uniform(0.35, 1.0, max(4, int(seconds * grain))))
    x = S.noise(n, f[0], f[1] * 3.2, seed) * rough + 0.5 * S.noise(n, 1800, 5200, seed + 1) * rough ** 2 * 0.5
    x *= np.clip(u / 0.12, 0, 1) * np.clip((1 - u) / 0.45, 0, 1) ** 1.1
    return x / np.max(np.abs(x))


def blob(f0, f1, seconds, start=0.0):
    """A bubble's "blup": a sine that slides up quickly."""
    return env(sweep(f0, f1, seconds, 0.6, ((1, 1), (2, 0.25))), 0.003, seconds * 0.45)


def make():
    o = {}
    for i, (d, f) in enumerate(((0.30, (380, 820)), (0.26, (460, 1000)), (0.34, (330, 760)))):
        o[f"stroke_{i + 1}"] = mix(d + 0.1, (0, wet(d, 31 + i, f), 0.9), (0, thump(210 + 25 * i, 130, 0.04, 0.12), 0.35))
    o["ring"] = mix(0.62, (0, wet(0.42, 41, (520, 1200), 34), 0.6), *run(S.marimba, (D5, F5, A5), 0.09, 0.6, 0.30, 0.04, 0.25))
    # a lamp comes on: a relay's click and a clear note (the game plays the third one a fourth higher)
    o["lamp"] = mix(0.5, (0, wood(2300, 0.03, 0.006), 0.30), (0, note(S.celesta, A5, 0.35, 0.8), 0.6), (0, note(S.marimba, A5, 0.25, 0.8), 0.45), (0, note(S.glockenspiel, A6, 0.2, 0.3), 0.10))
    # the shutter: two curtains, and the flash's soft breath with its whine dying away
    whine = env(sweep(5200, 7600, 0.7, 0.8, ((1, 1),)), 0.05, 0.28)
    o["shutter"] = mix(0.95, (0, wood(1700, 0.03, 0.007), 0.75), (0, hiss(0.05, 1500, 7000, 0.010, 51), 0.7), (0.012, thump(320, 110, 0.05, 0.25), 0.65), (0.075, wood(1250, 0.03, 0.008), 0.55),
                       (0.075, hiss(0.05, 1200, 6000, 0.012, 52), 0.45), (0.0, swoosh(0.45, 500, 5200, 900, 0.12, 53), 0.45), (0.14, whine, 0.035))
    # paint lands on somebody
    rng = np.random.default_rng(6)
    drops = [(0.10 + float(rng.uniform(0, 0.42)), blob(float(rng.uniform(500, 900)), float(rng.uniform(1000, 1700)), 0.05), 0.20) for _ in range(7)]
    o["splat"] = mix(0.95, (0, thump(190, 62, 0.10, 0.45), 0.9), (0, hiss(0.22, 250, 3400, 0.045, 61), 0.85), (0.01, wet(0.30, 62, (260, 700), 44), 0.65), (0.05, blob(170, 420, 0.13), 0.55), *drops)
    o["squelch"] = mix(0.26, (0, blob(240, 520, 0.09), 0.7), (0, wet(0.14, 63, (300, 800), 60), 0.35), (0.07, blob(330, 640, 0.06), 0.35))
    # a clean photo, a golden one, a hand on an O
    o["clean"] = mix(0.95, *run(S.marimba, (F5, A5, C6), 0.075, 0.8, 0.45), (0.15, note(S.glockenspiel, C7, 0.5, 0.5), 0.18), (0.15, note(S.celesta, F6, 0.5, 0.6), 0.25))
    o["gold"] = mix(1.9, *run(S.harp, (F5, A5, C6, F6, A6, C7), 0.05, 0.75, 0.30), *[(0.32, note(S.vibraphone, p, 1.1, 0.8), 0.28) for p in (F5, A5, C6)], *run(S.glockenspiel, (F6, A6, C7, F7), 0.08, 0.6, 0.17, 0.34),
                    (0.32, note(S.celesta, F6, 0.9, 0.7), 0.25))
    o["touch"] = mix(0.6, *run(S.celesta, (D6, A6), 0.06, 0.65, 0.42), (0.06, note(S.glockenspiel, D7, 0.3, 0.3), 0.12))
    # a print slides out: paper and a little motor
    n = secs(0.42)
    t = np.arange(n) / SR
    motor = np.sign(np.sin(2 * np.pi * 96 * t)) * 0.4 + np.sin(2 * np.pi * 192 * t)
    motor *= np.clip(t / 0.03, 0, 1) * np.clip((0.42 - t) / 0.08, 0, 1)
    o["slide"] = mix(0.62, (0, motor, 0.10), (0, swoosh(0.40, 1400, 6500, 2600, 0.5, 71), 0.55), (0.40, wood(900, 0.06, 0.012), 0.35))
    # a run begins: the booth's curtain; it is over: the photos are laid out
    o["begin"] = mix(1.0, (0, swoosh(0.42, 500, 4200, 1300, 0.5, 81), 0.40), *run(S.marimba, (A4, D5, F5, A5), 0.085, 0.85, 0.42, 0.10), (0.36, note(S.vibraphone, D6, 0.5, 0.7), 0.25))
    o["over"] = mix(2.2, *run(S.vibraphone, (A5, F5, G5, D5 - 0), 0.17, 0.8, 0.36, 0.0, 0.5), *[(0.68, note(S.vibraphone, p, 1.2, 0.75), 0.24) for p in (F4, A4, C5, F5)],
                    *run(S.marimba, (F5, A5, C6, F6), 0.07, 0.7, 0.26, 0.70), (0.95, chime((S.mtof(F7),), decay=0.5, kind="bell"), 0.12))
    return o


LOUD = {"stroke_1": 0.55, "stroke_2": 0.55, "stroke_3": 0.55, "ring": 0.6, "lamp": 0.75, "squelch": 0.6, "touch": 0.6, "slide": 0.6}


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
        out = encode(np.stack([x, x]), os.path.join(OUT_DIR, f"iks_{name}.ogg"))
        print(f"  iks_{name:10s} {len(x) / SR:4.2f} s  {os.path.getsize(out) // 1024} KB")


if __name__ == "__main__":
    main()
