"""The home screen's sounds, synthesised from scratch (2026-12-25): cards that turn, a world that opens, into a game; the ball of the first film on its letters. In C, as the menu's tune.

    python tools/music/home_sfx.py [names] [--look]      # writes unity/MoveItGames/Assets/Resources/Sfx/{home_*,boot_*}.ogg
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import synth as S  # noqa: E402
from blade_sfx import wood  # noqa: E402
from render import encode  # noqa: E402
from ring_sfx import hiss, look, swoosh, thump  # noqa: E402
from sfx import OUT_DIR, env, mix, note, sweep  # noqa: E402
from synth import SR  # noqa: E402

C4, G4, C5, E5, G5, A5, B5, C6, D6, E6, G6, C7 = 60, 67, 72, 76, 79, 81, 83, 84, 86, 88, 91, 96


def make():
    o = {}
    # a card goes by: a breath of air and a wooden tick
    o["home_turn"] = mix(0.22, (0, swoosh(0.19, 700, 3000, 1200, 0.45, 7), 0.30), (0.055, wood(1050, 0.09, 0.016), 0.55), (0.055, env(note(S.marimba, G5, 0.12, 0.45), 0.001, 0.06), 0.35))
    # into a game: up a chord while it comes at us
    o["home_play"] = mix(1.2, (0, swoosh(0.60, 350, 3800, 1500, 0.72, 9), 0.34), *[(0.07 * i, note(S.marimba, p, 0.3, 0.85), 0.42) for i, p in enumerate((C5, E5, G5, C6))],
                         *[(0.30, note(S.vibraphone, p, 0.8, 0.7), 0.20) for p in (E5, G5, C6)], (0.30, note(S.glockenspiel, C7, 0.6, 0.45), 0.15))
    # the dark opens on the first world
    o["home_open"] = mix(1.1, (0, swoosh(1.0, 260, 2600, 900, 0.42, 13, 2.0), 0.6), *[(0.05 * i, note(S.harp, p, 0.7, 0.6), 0.20) for i, p in enumerate((C5, E5, G5, B5, D6, G6))])
    # the ball on a letter: a soft drum's skin and a wooden note (played higher from letter to letter)
    o["boot_note"] = mix(0.62, (0, thump(210, 120, 0.09, 0.32), 0.55), (0, note(S.marimba, C5, 0.4, 0.95), 0.75), (0, note(S.vibraphone, C5, 0.5, 0.6), 0.20), (0, sweep(330, 560, 0.10, 0.7) * np.linspace(1, 0, int(SR * 0.10)) ** 1.4, 0.10))
    # the u has it: the whole chord, and joy
    o["boot_catch"] = mix(2.3, (0, thump(170, 82, 0.16, 0.5), 0.55), *[(0, note(S.marimba, p, 0.5, 0.9), 0.36) for p in (C5, G5, C6)], *[(0.02, note(S.vibraphone, p, 1.7, 0.8), 0.24) for p in (C5, E5, G5, B5)],
                          (0.0, note(S.upright_bass, C4 - 12, 0.9, 0.8), 0.35), *[(0.15 + 0.085 * i, note(S.glockenspiel, p, 0.8, 0.6), 0.20) for i, p in enumerate((E6, G6, C7))], (0.02, hiss(0.35, 3000, 9000, 0.09, 21), 0.05))
    return o


LOUD = {"home_turn": 0.42, "home_play": 0.8, "home_open": 0.55, "boot_note": 0.8, "boot_catch": 0.92}


def main():
    names = [a for a in sys.argv[1:] if not a.startswith("--")]
    for name, x in make().items():
        if names and name not in names:
            continue
        x = env(x, 0.0003, 0.03)
        x = x / (np.max(np.abs(x)) + 1e-9) * LOUD[name]
        look(name, x)
        if "--look" not in sys.argv:
            out = encode(np.stack([x, x]), os.path.join(OUT_DIR, f"{name}.ogg"))
            print(f"  {name:10s} {len(x) / SR:4.2f} s  {os.path.getsize(out) // 1024} KB")


if __name__ == "__main__":
    main()
