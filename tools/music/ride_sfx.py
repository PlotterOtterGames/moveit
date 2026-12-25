"""Lunapark!'s ride, its own sounds, synthesised from scratch (2026-12-25): rubber balloons (their pop has a note, C6, the game climbs the song's scale with it), a padded bar, a foam board, the lift's
chain, wheels on steel, the wind, the sea, people who scream for fun, a camera, a bell.

    python tools/music/ride_sfx.py            # writes unity/MoveItGames/Assets/Resources/Sfx/ride_*.ogg
    python tools/music/ride_sfx.py pop chain  # only those
    python tools/music/ride_sfx.py --look     # writes nothing: each one's length, brightness and decay
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import synth as S  # noqa: E402
from blade_sfx import chime, clap, wood  # noqa: E402
from render import encode  # noqa: E402
from ring_sfx import AH, hiss, look, secs, swoosh, thump, voices  # noqa: E402
from sfx import OUT_DIR, env, mix, seamless  # noqa: E402
from synth import SR  # noqa: E402

C6 = 1046.5


def even(x):
    return x / (np.max(np.abs(x)) + 1e-9)


def tone(f, seconds, decay, parts=((1, 1.0), (2, 0.25), (3.0, 0.08)), drop=0.0):
    """A soft struck note."""
    t = np.arange(secs(seconds)) / SR
    k = 1 + drop * np.exp(-t / 0.02)
    ph = 2 * np.pi * np.cumsum(f * k) / SR
    return sum(g * np.sin(ph * m) * np.exp(-t / (decay / m ** 0.7)) for m, g in parts) * np.clip(t / 0.002, 0, 1) * np.clip((seconds - t) / 0.03, 0, 1)


def spring(f0, f1, seconds, wobble=26.0):
    """A padded bar that swings: a note that bends and wobbles away."""
    t = np.arange(secs(seconds)) / SR
    f = f0 + (f1 - f0) * np.clip(t / seconds, 0, 1) + 38 * np.sin(2 * np.pi * wobble * t) * np.exp(-t / 0.18)
    ph = 2 * np.pi * np.cumsum(f) / SR
    return (np.sin(ph) + 0.35 * np.sin(2 * ph) + 0.12 * np.sin(3 * ph)) * np.exp(-t / 0.16) * np.clip(t / 0.004, 0, 1)


def make():
    out = {}
    # a balloon: the crack of the rubber, the air that comes out, a marimba-like note on it
    out["pop"] = mix(0.34, (0, even(hiss(0.030, 900, 7000, 0.0055, 301)), 0.85), (0, even(thump(420, 170, 0.014, 0.1, ((1, 1.0), (2, 0.3)), 0.004)), 0.55), (0.004, even(tone(C6, 0.30, 0.085)), 0.62))
    out["big"] = mix(0.9, (0, even(hiss(0.09, 400, 5200, 0.018, 302)), 1.0), (0, even(thump(190, 62, 0.07, 0.4, ((1, 1.0), (2, 0.35)), 0.012)), 0.9), (0.02, chime([C6 / 2, C6 * 0.63, C6 * 0.75, C6], 0.045, 0.5, 0.8, "wood"), 0.8))
    out["bonk"] = mix(0.7, (0, even(thump(190, 84, 0.05, 0.3, ((1, 1.0), (1.6, 0.4)), 0.008)), 1.0), (0, even(hiss(0.05, 300, 1800, 0.014, 303)), 0.4), (0.03, even(spring(230, 170, 0.6)), 0.42))
    out["under"] = swoosh(0.34, 320, 1500, 480, 0.55, 304)
    out["through"] = mix(0.9, (0, swoosh(0.26, 600, 2600, 1200, 0.4, 305), 0.6), (0.03, chime([C6 * 0.75, C6, C6 * 1.26], 0.075, 0.55, 0.8, "glass"), 0.8), *[(0.05 + 0.03 * i, clap(0.6, i), 0.10) for i in range(9)])
    rng = np.random.default_rng(306)
    out["crash"] = mix(0.8, (0, even(thump(140, 66, 0.06, 0.35, ((1, 1.0), (2, 0.4)), 0.01)), 0.9), (0, even(hiss(0.20, 250, 2400, 0.045, 307)), 0.75),
                       *[(0.05 + 0.4 * float(rng.uniform(0, 1)) ** 1.4, even(thump(float(rng.uniform(170, 330)), 110, 0.03, 0.12, ((1, 1.0), (2, 0.3)), 0.004)), 0.22) for _ in range(9)])

    # the bell in the station: twice
    def bell(f, seconds):
        t = np.arange(secs(seconds)) / SR
        return sum(g * np.sin(2 * np.pi * f * m * t) * np.exp(-t / d) for m, g, d in ((1, 1.0, 0.55), (2.0, 0.55, 0.4), (2.76, 0.42, 0.28), (5.4, 0.2, 0.12), (8.9, 0.1, 0.05))) * np.clip(t / 0.0015, 0, 1)
    out["bell"] = mix(1.5, (0, even(bell(1318, 1.3)), 0.75), (0.24, even(bell(1318, 1.2)), 0.85))
    out["splash"] = mix(1.5, (0, even(hiss(1.2, 500, 5200, 0.30, 308, attack=0.05)), 0.9), (0, even(thump(160, 60, 0.12, 0.5, ((1, 1.0), (2, 0.3)), 0.02)), 0.5), (0.18, even(hiss(1.1, 2500, 9000, 0.34, 309, attack=0.08)), 0.45),
                        *[(0.35 + 0.9 * float(rng.uniform(0, 1)), even(tone(float(rng.uniform(700, 1700)), 0.08, 0.02, drop=-0.35)), 0.10) for _ in range(14)])
    # the two of them and a few behind them, down the drop
    out["woo"] = mix(2.3, (0, env(voices(1.9, lambda u: 9 * np.sin(np.pi * np.minimum(u * 1.15, 1)) + 3, AH, 7, 310, breath=0.25, spread=0.35), 0.10, 0.75), 0.9), (0.12, env(voices(1.7, lambda u: 12 - 7 * u, AH, 4, 311, breath=0.3, spread=0.3), 0.16, 0.7), 0.4))
    roar = env(voices(1.4, lambda u: 3 * np.sin(np.pi * np.minimum(u * 1.4, 1)), AH, 18, 312, breath=0.35, spread=0.24), 0.05, 0.5)
    out["cheer"] = mix(1.9, (0, even(roar), 0.7), *[(float(rng.uniform(0, 1)) ** 1.3 * 1.5, clap(float(rng.uniform(0.5, 1.0)), int(rng.integers(8))), 0.4 * float(rng.uniform(0.4, 1.0))) for _ in range(46)])
    out["shutter"] = mix(0.42, (0, even(hiss(0.02, 1800, 8000, 0.004, 313)), 0.9), (0, wood(900, 0.05, 0.008), 0.5), (0.075, even(hiss(0.03, 1200, 7000, 0.007, 314)), 0.7), (0.075, wood(620, 0.06, 0.01), 0.5), (0.0, even(tone(3200, 0.4, 0.12, ((1, 1.0),))), 0.10))
    out["star"] = chime([C6, C6 * 1.5], 0.06, 0.5, 0.9, "glass")
    out["pick"] = mix(0.12, (0, wood(640, 0.1, 0.018), 0.8))
    k = secs(1.8)
    t = np.arange(k) / SR
    out["brake"] = mix(1.9, (0, even(S.noise(k, 1400, 5200, seed=315) * np.clip(t / 0.12, 0, 1) * np.exp(-t / 0.6)), 0.6), (1.35, even(hiss(0.4, 700, 4000, 0.12, 316, attack=0.02)), 0.5))

    # loops
    n = 16
    chain = [(0.02 + i * 0.125, mix(0.12, (0, wood(300 + 40 * (i % 2), 0.08, 0.012), 0.8), (0, even(hiss(0.03, 1500, 6000, 0.006, 320 + i)), 0.4), (0.012, wood(820, 0.05, 0.006), 0.35)), 0.8 + 0.2 * (i % 2)) for i in range(n)]
    k = secs(2.0)
    out["chain"] = mix(2.0, *[(a, x[:max(1, secs(2.0 - a))], g) for a, x, g in chain])[:k]
    k = secs(6.0)
    t = np.arange(k) / SR
    hum = S.noise(k, 60, 260, seed=330) * 0.8 + S.noise(k, 700, 2100, seed=331) * 0.22
    for i in range(24):
        a = secs(i * 0.24 + 0.01 * (i % 3))
        x = thump(150, 80, 0.018, 0.09, ((1, 1.0), (2.3, 0.4)), 0.004) * 0.5
        hum[a:a + len(x)] += x[:max(0, k - a)]
    out["wheels"] = seamless(hum, 0.4)
    k = secs(8.0)
    t = np.arange(k) / SR
    out["wind"] = seamless(S.noise(k, 260, 1500, seed=332) * (0.72 + 0.20 * np.sin(2 * np.pi * t / 2.7) + 0.08 * np.sin(2 * np.pi * t / 1.1)), 0.5)
    # the fair far off: people, now and then a laugh, the carousel's little tune is the song's business
    k = secs(12.5)
    t = np.arange(k) / SR
    talk = S.noise(k, 220, 1300, seed=333) * (0.55 + 0.25 * np.sin(2 * np.pi * t / 5.1) * np.sin(2 * np.pi * t / 3.3 + 1))
    out["fair"] = seamless(mix(12.5, (0, talk, 0.5), (0, voices(12.5, lambda u: 2 * np.sin(u * 40), AH, 12, 334) * (0.5 + 0.5 * np.sin(2 * np.pi * t / 4.3 + 2)) ** 2, 0.14)), 0.5)
    return {f"ride_{k}": v for k, v in out.items()}


LEVEL = {"pop": 0.62, "big": 0.9, "bonk": 0.8, "under": 0.42, "through": 0.62, "crash": 0.85, "bell": 0.42, "splash": 0.75, "woo": 0.55, "cheer": 0.6, "shutter": 0.6, "star": 0.45, "pick": 0.4, "brake": 0.5, "chain": 0.6, "wheels": 0.6,
         "wind": 0.6, "fair": 0.4}


def main():
    args = sys.argv[1:]
    only = [a for a in args if not a.startswith("--")]
    for name, x in make().items():
        if only and not any(name[5:].startswith(o) for o in only):
            continue
        x = np.asarray(x, dtype=float)
        x = x / (np.max(np.abs(x)) + 1e-9) * 0.92 * LEVEL.get(name[5:], 0.7)
        look(name, x)
        if "--look" not in args:
            encode(np.stack([x, x]), os.path.join(OUT_DIR, f"{name}.ogg"))


if __name__ == "__main__":
    main()
