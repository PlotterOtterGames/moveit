"""Volejboll!'s own sounds, synthesised from scratch (2026-12-25): a leather ball on forearms, on fingers, under a flat hand; a block, the net's cord, sand; the sea and
the few dozen people along the court (they gasp at a dive, clap for a long rally, cheer for a point). No tune while the ball is up.

    python tools/music/volley_sfx.py             # writes unity/MoveItGames/Assets/Resources/Sfx/volley_*.ogg
    python tools/music/volley_sfx.py smack net   # only those
    python tools/music/volley_sfx.py --look      # writes nothing: each one's length, brightness and decay
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import synth as S  # noqa: E402
from blade_sfx import chime, clap, wood  # noqa: E402
from render import encode  # noqa: E402
from ring_sfx import AH, OO, hiss, look, secs, swoosh, thump, voices  # noqa: E402
from sfx import OUT_DIR, env, mix, seamless  # noqa: E402
from synth import SR  # noqa: E402


def even(x):
    return x / (np.max(np.abs(x)) + 1e-9)


def leather(f, body, slap, seconds=0.32, ring=0.055, seed=0, bright=1.0):
    """A ball full of air: a short low note that drops, the skin's slap on top (that's what tells a dig from a smash)."""
    return mix(seconds, (0, even(thump(f * 1.45, f, ring, min(seconds, ring * 6), ((1, 1.0), (1.59, 0.45), (2.3, 0.25)), 0.004)), body),
               (0, even(hiss(0.07, 500 * bright, 2600 * bright, 0.013, 200 + seed)), slap), (0, even(hiss(0.02, 2600 * bright, 8500, 0.004, 210 + seed)), slap * 0.5))


def make():
    out = {}
    out["bump"] = leather(150, 1.0, 0.55, seed=1, bright=0.8)
    out["set"] = leather(265, 0.7, 0.42, 0.24, 0.035, seed=2, bright=1.2)
    out["smack"] = mix(0.4, (0, leather(172, 0.75, 1.0, 0.36, 0.05, seed=3, bright=1.3), 1.0), (0.010, even(hiss(0.08, 500, 2200, 0.026, 222)), 0.35))
    out["smash"] = mix(0.55, (0, leather(142, 0.8, 1.0, 0.5, 0.075, seed=4, bright=1.35), 1.0), (0.006, even(hiss(0.12, 600, 3000, 0.032, 223)), 0.6), (0, even(thump(120, 58, 0.10, 0.45, ((1, 1.0), (2, 0.3)), 0.02)), 0.5))
    out["block"] = mix(0.5, (0, leather(128, 0.9, 1.0, 0.45, 0.06, seed=5), 1.0), (0.014, leather(190, 0.6, 0.9, 0.3, 0.04, seed=6), 0.7), (0, even(wood(420, 0.15, 0.02)), 0.25))
    out["shank"] = mix(0.35, (0, leather(118, 0.9, 0.7, 0.3, 0.045, seed=7, bright=0.7), 0.9), (0.02, leather(205, 0.5, 0.5, 0.2, 0.03, seed=8), 0.5))
    out["net"] = mix(0.6, (0, even(hiss(0.30, 900, 5200, 0.075, 230, attack=0.012)), 0.9), (0, even(thump(210, 130, 0.05, 0.25, ((1, 1.0), (2.7, 0.3)), 0.01)), 0.4), (0.05, even(hiss(0.4, 1800, 6000, 0.12, 231, attack=0.05)), 0.3))
    out["sand"] = mix(0.5, (0, even(thump(150, 62, 0.05, 0.3, ((1, 1.0), (2, 0.25)), 0.006)), 0.8), (0, even(hiss(0.35, 500, 3600, 0.060, 232, attack=0.004)), 0.8), (0.02, even(hiss(0.4, 2500, 9000, 0.11, 233, attack=0.02)), 0.25))
    out["slide"] = mix(0.7, (0, even(thump(120, 55, 0.06, 0.3, ((1, 1.0),), 0.01)), 0.5), (0, even(hiss(0.6, 700, 5200, 0.17, 234, attack=0.03)), 0.8))
    out["step"] = mix(0.16, (0, hiss(0.12, 900, 5000, 0.030, 235, attack=0.008), 0.7), (0, thump(110, 70, 0.02, 0.12, ((1, 1.0),), 0.004), 0.3))
    out["swing"] = swoosh(0.26, 500, 1800, 700, 0.5, 236)

    # a referee's whistle: two reeds a little apart, the pea rattling
    def whistle(d, seed):
        n = secs(d)
        t = np.arange(n) / SR
        pea = 0.62 + 0.38 * np.sin(2 * np.pi * 34 * t + 1.1 * np.sin(2 * np.pi * 5 * t))
        x = (np.sin(2 * np.pi * 2350 * t) + 0.8 * np.sin(2 * np.pi * 2480 * t) + 0.12 * np.sin(2 * np.pi * 4700 * t)) * pea
        x += 0.10 * S.noise(n, 1800, 5200, seed=seed)
        return x * np.clip(t / 0.012, 0, 1) * np.clip((d - t) / 0.03, 0, 1)
    out["whistle"] = mix(0.34, (0, whistle(0.30, 240), 0.8))
    out["whistle_long"] = mix(1.0, (0, whistle(0.20, 241), 0.7), (0.27, whistle(0.65, 242), 0.8))

    # the people along the court
    def bunch(seconds, count, seed, late=1.3, g=0.35):
        rng = np.random.default_rng(seed)
        return [(float(rng.uniform(0, 1) ** late * seconds), clap(float(rng.uniform(0.5, 1.0)), int(rng.integers(8))), g * float(rng.uniform(0.4, 1.0))) for _ in range(count)]
    roar = env(voices(1.7, lambda u: 3 * np.sin(np.pi * np.minimum(u * 1.4, 1)), AH, 24, 250, breath=0.35, spread=0.24), 0.05, 0.55)
    out["cheer"] = mix(2.1, (0, even(roar), 0.8), *bunch(1.7, 70, 252, 1.2, 0.45))
    out["clap"] = mix(1.7, *bunch(1.4, 60, 253, 1.4, 0.4))
    out["ooh"] = env(voices(1.0, lambda u: 3.5 * np.sin(np.pi * np.minimum(u * 1.5, 1)) - 3 * u, OO, 20, 254), 0.07, 0.42)
    out["aww"] = env(voices(1.1, lambda u: 1.5 - 5.5 * u, AH, 20, 256, breath=0.12), 0.06, 0.42)
    k = secs(12.5)
    t = np.arange(k) / SR
    talk = S.noise(k, 220, 1300, seed=258) * (0.55 + 0.25 * np.sin(2 * np.pi * t / 5.1) * np.sin(2 * np.pi * t / 3.3 + 1))
    out["people"] = seamless(mix(12.5, (0, talk, 0.5), (0, voices(12.5, lambda u: 1.5 * np.sin(u * 40), AH, 10, 259) * (0.5 + 0.5 * np.sin(2 * np.pi * t / 4.3 + 2)) ** 2, 0.10), *bunch(12.0, 9, 260, 1.0, 0.10)), 0.5)

    # small waves on sand: one every four seconds, drawn out
    k = secs(16.5)
    t = np.arange(k) / SR
    wave = sum(np.clip((t - a) / 1.3, 0, 1) ** 2 * np.exp(-np.clip(t - a - 1.3, 0, None) / 1.2) * g for a, g in ((-3.0, 0.8), (0.6, 1.0), (4.9, 0.75), (8.7, 0.95), (12.9, 0.85)))
    out["sea"] = seamless(S.noise(k, 180, 900, seed=261) * (0.22 + 0.55 * wave) + S.noise(k, 1500, 7000, seed=262) * (0.04 + 0.30 * wave ** 2), 0.5)

    # the screen
    out["pick"] = mix(0.12, (0, wood(640, 0.1, 0.018), 0.8))
    out["choose"] = mix(0.3, (0, leather(300, 0.8, 0.2, 0.2, 0.05, seed=9), 0.7), (0.05, leather(400, 0.8, 0.2, 0.2, 0.05, seed=10), 0.7))
    out["point"] = chime([784, 1047], 0.075, 0.22, 0.8, "wood")
    return {f"volley_{k}": v for k, v in out.items()}


LEVEL = {"volley_bump": 0.75, "volley_set": 0.45, "volley_smack": 0.85, "volley_smash": 1.0, "volley_block": 0.95, "volley_shank": 0.6, "volley_net": 0.55, "volley_sand": 0.6, "volley_slide": 0.5,
         "volley_step": 0.16, "volley_swing": 0.30, "volley_whistle": 0.38, "volley_whistle_long": 0.42, "volley_cheer": 0.62, "volley_clap": 0.42, "volley_ooh": 0.42, "volley_aww": 0.42,
         "volley_people": 0.32, "volley_sea": 0.42, "volley_pick": 0.4, "volley_choose": 0.6, "volley_point": 0.4}


def main():
    args = sys.argv[1:]
    only = [a for a in args if not a.startswith("--")]
    for name, x in make().items():
        if only and not any(name[7:].startswith(o) for o in only):
            continue
        x = np.asarray(x, dtype=float)
        x = x / (np.max(np.abs(x)) + 1e-9) * 0.92 * LEVEL.get(name, 0.7)
        look(name, x)
        if "--look" not in args:
            encode(np.stack([x, x]), os.path.join(OUT_DIR, f"{name}.ogg"))


if __name__ == "__main__":
    main()
