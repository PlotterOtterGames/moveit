"""Dueli!'s sounds, synthesised from scratch (2026-12-22), shaped after what Wii Sports Resort's Swordplay does (measured in Dolphin,
nothing copied; docs/wii-sword.md "How it sounds"): a swish with every swing, a hit a deep knock with wood in it, 20 dB down after half a
second, a heavy one 5 dB louder; a block bright and ringing for a quarter of a second; no tune in a duel but two drum loops of the same
length (calm, hot), one fading into the other: a soft low drum, a wooden click, a shaker; bongos and claps when it gets close.

    python tools/music/blade_sfx.py             # writes unity/MoveItGames/Assets/Resources/Sfx/blade_*.ogg
    python tools/music/blade_sfx.py hit block   # only those
    python tools/music/blade_sfx.py --look      # writes nothing: each one's length, brightness and decay
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import synth as S  # noqa: E402
from render import encode  # noqa: E402
from ring_sfx import hiss, look, secs, swoosh, thump  # noqa: E402
from sfx import OUT_DIR, env, mix, seamless  # noqa: E402
from synth import SR  # noqa: E402


def ring(freqs, seconds, detune=0.0, seed=0, attack=0.0006):
    """Metal: partials (frequency, how much, how long)."""
    n = secs(seconds)
    t = np.arange(n) / SR
    rng = np.random.default_rng(seed)
    x = np.zeros(n)
    for f, a, d in freqs:
        x += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.3)) * np.exp(-t / d)
        if detune:
            x += 0.6 * a * np.sin(2 * np.pi * f * (1 + detune) * t + rng.uniform(0, 6.3)) * np.exp(-t / (d * 0.8))
    return x * np.clip(t / attack, 0, 1)


def wood(f, seconds=0.2, decay=0.03):
    n = secs(seconds)
    t = np.arange(n) / SR
    return sum(a * np.sin(2 * np.pi * f * r * t) * np.exp(-t / (decay / r ** 0.5)) for r, a in ((1, 1.0), (2.43, 0.5), (4.1, 0.25))) * np.clip(t / 0.0005, 0, 1)


def chime(notes, step=0.07, decay=0.5, seconds=None, kind="glass"):
    seconds = seconds or decay * 3 + step * len(notes)
    parts = []
    for i, f in enumerate(notes):
        p = ((f, 1.0, decay), (2 * f, 0.35, decay * 0.6), (3.01 * f, 0.18, decay * 0.35), (5.4 * f, 0.08, decay * 0.12)) if kind == "glass" else \
            ((f, 1.0, decay), (3.93 * f, 0.4, decay * 0.2), (9.2 * f, 0.12, decay * 0.06))
        parts.append((i * step, ring(p, min(seconds, decay * 4)), 0.9 if i < len(notes) - 1 else 1.0))
    return mix(seconds, *parts)


def drum(hard=1.0, seed=0):
    """Low, round, a skin's slap on top."""
    return mix(0.9, (0, thump(205, 96, 0.17 + 0.05 * hard, 0.85, ((1, 0.8), (2, 0.8), (3, 0.5), (4, 0.28), (6, 0.12)), 0.030), 0.8),
               (0, hiss(0.14, 300, 2200, 0.030, 90 + seed), 0.75 * hard), (0, hiss(0.03, 1500, 6000, 0.006, 91 + seed), 0.22 * hard))


def click(hard=1.0, seed=0):
    """Two sticks of wood."""
    return mix(0.14, (0, wood(1250, 0.12, 0.016), 0.8 * hard), (0, hiss(0.03, 1500, 6000, 0.006, 70 + seed), 0.25 * hard))


def clap(hard=1.0, seed=0):
    return mix(0.22, *[(d, hiss(0.12, 900, 4200, 0.022, 60 + seed + i), g * hard) for i, (d, g) in enumerate(((0, 0.5), (0.011, 0.5), (0.024, 1.0)))])


def drums(rows, bpm, bars, seed):
    """A loop of 16ths: rows {voice: pattern of 'X' loud, 'x', 'o' soft, '.'} as many bars as given."""
    step = 60 / bpm / 4
    n = secs(bars * 16 * step)
    out = np.zeros(n + SR * 2)
    rng = np.random.default_rng(seed)
    for voice, pattern in rows.items():
        pattern = pattern.replace(" ", "").replace("|", "")
        for i in range(bars * 16):
            c = pattern[i % len(pattern)]
            if c == ".":
                continue
            g = {"X": 1.0, "x": 0.72, "o": 0.4}[c] * rng.uniform(0.92, 1.06)
            s = voice(g, int(rng.integers(6)))
            k = int((i * step + rng.normal(0, 0.0035) + 0.004) * SR)
            out[k:k + len(s)] += s * g
    # what rings on over the end starts the loop again
    out[:SR * 2] += out[n:n + SR * 2]
    return out[:n]


def shaker(hard=1.0, seed=0):
    return hiss(0.09, 4200, 11000, 0.018, 50 + seed, attack=0.012) * 0.8 * hard


def tom(f):
    def play(hard=1.0, seed=0):
        return mix(0.5, (0, thump(f * 1.6, f, 0.11, 0.45, ((1, 1.0), (2, 0.4), (3, 0.15)), 0.02), 0.8), (0, hiss(0.05, 600, 3500, 0.012, 30 + seed), 0.3 * hard))
    return play


def make():
    out = {}
    # ---- a swing: air; a heavy one longer, lower
    out["swish"] = swoosh(0.22, 420, 2300, 800, 0.5, 1)
    out["swish_big"] = mix(0.42, (0, swoosh(0.34, 230, 2100, 480, 0.55, 2), 1.0), (0.02, swoosh(0.3, 120, 420, 140, 0.5, 3), 0.5))

    # ---- hits: a deep knock, wood in it, a slap over it
    knock = thump(235, 118, 0.12, 0.75, ((1, 0.8), (2, 0.75), (3, 0.5), (4, 0.3), (6, 0.12)), 0.028)
    slap = hiss(0.7, 800, 2600, 0.12, 11) * 0.75 + np.pad(hiss(0.3, 850, 3000, 0.045, 111), (0, secs(0.4)))
    edge = hiss(0.3, 2500, 6000, 0.055, 12)
    out["hit_light"] = mix(0.45, (0, thump(260, 130, 0.07, 0.4), 0.5), (0, wood(560, 0.2, 0.03), 0.35), (0, slap, 0.75), (0, edge, 0.4))
    out["hit"] = mix(0.8, (0, knock, 0.42), (0, wood(430, 0.25, 0.045), 0.5), (0, slap, 1.6), (0, edge, 0.95), (0.05, slap, 0.18))
    deep = thump(195, 84, 0.22, 1.2, ((1, 0.8), (2, 0.85), (3, 0.55), (4, 0.32), (6, 0.14)), 0.036)
    out["hit_heavy"] = mix(1.35, (0, deep, 0.5), (0, wood(340, 0.3, 0.06), 0.6), (0, slap, 2.0), (0, edge, 1.5), (0, hiss(0.7, 300, 1300, 0.16, 13), 0.9),
                           *[(d, slap, g) for d, g in ((0.06, 0.4), (0.12, 0.26), (0.2, 0.14))], (0.12, deep, 0.12))
    # taken yourself: a hard bright edge
    out["hurt"] = mix(0.5, (0, hiss(0.4, 2400, 6200, 0.07, 14), 1.0), (0, ring(((980, 1, 0.09), (1310, 0.7, 0.07), (1870, 0.5, 0.05)), 0.4, 0.01, 3), 0.35))

    # ---- blades: foam over steel, so they ring but don't clang
    steel = ((1480, 0.7, 0.14), (2210, 1.0, 0.18), (3170, 0.8, 0.13), (4420, 0.6, 0.09), (6050, 0.35, 0.05))
    out["block"] = mix(0.75, (0, ring(steel, 0.7, 0.003, 4), 0.42), (0, wood(720, 0.2, 0.03), 0.7), (0, hiss(0.1, 2000, 7000, 0.016, 15), 0.9), (0, thump(230, 120, 0.05, 0.3), 0.4))
    out["clash"] = mix(1.2, (0, ring(tuple((f * 0.84, a, d * 1.9) for f, a, d in steel), 1.1, 0.004, 5), 0.5), (0.012, ring(steel, 0.9, 0.003, 6), 0.3), (0, wood(520, 0.25, 0.04), 0.7),
                       (0, hiss(0.16, 1500, 7000, 0.028, 16), 1.0), (0, knock, 0.4))
    out["tell"] = mix(0.5, (0, swoosh(0.42, 500, 1700, 2300, 0.8, 7), 0.55), (0.12, ring(((3300, 1, 0.12), (4950, 0.6, 0.09), (7100, 0.3, 0.05)), 0.35, 0.002, 7), 0.10))

    # ---- feet in the grass, the tree at one's back, the sword out of the hand
    out["step"] = mix(0.26, (0, thump(170, 105, 0.03, 0.2, ((1, 0.8), (2, 0.4)), 0.014), 0.35), (0, hiss(0.14, 900, 4200, 0.030, 17, attack=0.012), 0.7), (0.05, hiss(0.12, 2200, 6500, 0.025, 27, attack=0.015), 0.35))
    out["edge"] = mix(0.55, (0, ring(((880, 1, 0.09), (1760, 0.4, 0.06), (2640, 0.2, 0.04)), 0.25), 0.8), (0.13, ring(((880, 1, 0.12), (1760, 0.4, 0.08), (2640, 0.2, 0.05)), 0.35), 1.0))
    # the back against the trunk: a hollow knock, then the whole crown rustles
    leaves = sum(np.pad(hiss(0.5, 2600 + 300 * i, 8200, 0.13, 50 + i, attack=0.05), (secs(0.09 * i), secs(0.45 - 0.09 * i))) * (0.9 - 0.13 * i) for i in range(5))
    out["trunk"] = mix(1.4, (0, thump(150, 78, 0.10, 0.6, ((1, 0.9), (2, 0.6), (3, 0.3)), 0.03), 0.8), (0, wood(230, 0.3, 0.06), 0.7), (0.02, leaves, 0.55))
    # it turns over and over: a whirr that comes and goes with every turn
    n = secs(0.95)
    t = np.arange(n) / SR
    turns = 0.5 + 0.5 * np.cos(2 * np.pi * 6.2 * t)
    out["fly"] = env(S.noise(n, 700, 3000, 28) * turns ** 2.5 + 0.35 * S.noise(n, 250, 900, 29) * turns, 0.02, 0.12)
    # point down into the ground: a dull stab, the blade quivers after it
    t = np.arange(secs(0.8)) / SR
    quiver = np.sin(2 * np.pi * 172 * t + 3.0 * np.sin(2 * np.pi * 23 * t)) * np.exp(-t / 0.20)
    out["stick"] = mix(1.0, (0, thump(185, 82, 0.09, 0.5, ((1, 0.9), (2, 0.6), (3, 0.3)), 0.022), 0.9), (0, wood(330, 0.2, 0.03), 0.5), (0, hiss(0.1, 500, 3200, 0.02, 30), 0.7), (0.01, quiver, 0.34), (0, ring(steel, 0.5, 0.003, 9), 0.10))

    # ---- the rounds
    n = secs(2.8)
    t = np.arange(n) / SR
    gong = sum(a * np.sin(2 * np.pi * f * (1 + 0.010 * np.exp(-t / 0.3)) * t + p) * np.exp(-t / d) * np.clip(t / a0, 0, 1)
               for f, a, d, p, a0 in ((98, 0.8, 1.2, 0, 0.004), (147, 1.0, 1.0, 1, 0.006), (233, 0.7, 0.8, 2, 0.02), (311, 0.6, 0.7, 3, 0.05), (467, 0.45, 0.55, 4, 0.09), (622, 0.3, 0.4, 5, 0.12), (1010, 0.18, 0.3, 1, 0.14)))
    out["gong"] = env(mix(2.8, (0, gong, 1.0), (0, hiss(0.2, 200, 1200, 0.03, 22), 0.6)), 0.001, 0.6)
    out["ready"] = mix(0.7, (0, drum(0.8, 1), 0.7), (0.16, drum(0.8, 2), 0.8), (0.16, click(1, 1), 0.3))
    out["go"] = mix(1.1, (0, drum(1.2, 3), 1.0), (0, out["gong"][:secs(1.0)] * np.linspace(1, 0, secs(1.0)), 0.35), (0, chime((784, 988, 1175), 0.0, 0.32, 1.0), 0.35))

    # ---- the end: a flourish of plucked and blown notes; a small sigh
    def pluck(notes, step, hold=0.5):
        return mix(step * len(notes) + 1.4, *[(i * step, S.harp(f, hold, 0.9), 0.8) for i, f in enumerate(notes)])
    nt = lambda *names: [440 * 2 ** ((p - 69) / 12) for p in names]
    out["win"] = mix(2.6, (0, pluck(nt(67, 71, 74, 79), 0.085), 1.0), (0.36, S.flute(nt(83)[0], 0.22, 0.9), 0.9), (0.60, S.flute(nt(86)[0], 0.95, 1.0), 1.0), (0.60, S.flute(nt(79)[0], 0.95, 0.8), 0.6),
                     (0.60, pluck(nt(55, 62, 67, 71), 0.02, 0.9), 0.8), (0.60, drum(1.1, 4), 0.9), (0.36, click(1, 2), 0.3), (0.45, click(1, 3), 0.4))
    out["lose"] = mix(2.0, (0, S.flute(nt(72)[0], 0.24, 0.7), 0.9), (0.28, S.flute(nt(71)[0], 0.24, 0.7), 0.9), (0.56, S.flute(nt(67)[0], 0.8, 0.6), 0.9), (0.56, pluck(nt(48, 55, 60, 63), 0.03, 0.8), 0.7))

    # ---- the cutting
    out["land"] = mix(0.35, (0, thump(240, 150, 0.05, 0.3), 0.5), (0, wood(420, 0.2, 0.035), 0.7), (0, hiss(0.08, 500, 3000, 0.018, 23), 0.9))
    out["arrow"] = mix(0.6, (0, ring(((1568, 1, 0.16), (3136, 0.45, 0.10), (4704, 0.2, 0.06)), 0.5), 0.8), (0, ring(((2349, 0.8, 0.14), (4698, 0.3, 0.07)), 0.5), 0.5), (0, wood(1200, 0.1, 0.012), 0.6))
    out["slice"] = mix(0.7, (0, swoosh(0.2, 1500, 6500, 3500, 0.35, 24), 1.0), (0.01, ring(((3700, 1, 0.16), (5530, 0.8, 0.13), (7900, 0.4, 0.08)), 0.5, 0.003, 8), 0.22), (0.03, hiss(0.25, 700, 3600, 0.05, 25), 0.9),
                       (0.03, thump(240, 120, 0.05, 0.3), 0.45))
    n = secs(0.5)
    t = np.arange(n) / SR
    buzz = sum(np.sin(2 * np.pi * 155 * h * t) / h for h in range(1, 14)) + sum(np.sin(2 * np.pi * 164 * h * t) / h for h in range(1, 14))
    out["wrong"] = env(buzz, 0.004, 0.09) * 0.4 + 0.35 * np.pad(out["block"], (0, n))[:n]
    out["point"] = chime(nt(79, 84, 88), 0.055, 0.34)
    out["tick"] = mix(0.12, (0, wood(980, 0.1, 0.014), 1.0), (0, hiss(0.02, 2500, 8000, 0.004, 26), 0.3))

    # ---- the menu
    out["pick"] = mix(0.16, (0, wood(760, 0.12, 0.018), 1.0), (0, ring(((1520, 1, 0.03),), 0.1), 0.3))
    out["choose"] = mix(0.9, (0, out["slice"], 0.8), (0.06, chime(nt(74, 79, 83), 0.05, 0.3), 0.6), (0.02, drum(1, 5), 0.6))

    # ---- what goes on underneath: the wind over the grass in long breaths, a bird now and then
    n = secs(16.0)
    t = np.arange(n) / SR
    breath = 0.5 + 0.5 * np.sin(2 * np.pi * t / 8.0)
    breath2 = 0.5 + 0.5 * np.sin(2 * np.pi * t / 5.333 + 1.9)
    air = 0.45 * S.noise(n, 180, 700, 36) * (0.5 + 0.5 * breath2) + 0.5 * S.noise(n, 900, 3200, 37) * breath ** 1.8 + 0.30 * S.noise(n, 3200, 8000, 38) * breath ** 3
    for at, base, notes in ((1.6, 3100, (0, 5, 3)), (2.35, 3100, (0, 5, 3)), (6.9, 2500, (7, 4, 4, 0)), (10.8, 3600, (0, 2, 0, 2, 0)), (13.1, 3100, (0, 5, 3))):
        for i, k in enumerate(notes):
            m = secs(0.085)
            u = np.arange(m) / m
            f = base * 2 ** (k / 12) * (1 + 0.10 * np.sin(np.pi * u))
            j = secs(at + 0.125 * i)
            air[j:j + m] += 0.30 * np.sin(2 * np.pi * np.cumsum(f) / SR) * np.sin(np.pi * u) ** 1.5
    out["wind"] = seamless(air, 1.0)

    # ---- the drums: 8 bars at 112, the same length both
    calm = {
        drum: "x.......x.......|x.......x.....o.|x.......x.......|x.......x...o...",
        click: "....x.......x...|....x.......x..o|....x.......x...|....x.......x.o.",
        shaker: "o.x.o.x.o.x.o.x.|o.x.o.x.o.x.o.xo",
    }
    hot = {
        drum: "X...x...X...x...|X...x...X...x.x.|X...x...X...x...|X...x...X.x.x.x.",
        clap: "....X.......X...|....X.......X...|....X.......X...|....X.......X.x.",
        shaker: "xoxoxoxoxoxoxoxo",
        tom(196): "..x..x....x..x..|..x..x....x.....|..x..x....x..x..|..x..x..x...x...",
        tom(262): "...x......x....x|...x........x.x.|...x......x....x|...x......x...xx",
    }
    out["drums"] = drums(calm, 112, 8, 41)
    out["drums_hot"] = drums(hot, 112, 8, 42)
    return {f"blade_{k}": v for k, v in out.items()}


# How loud each file is next to the others (its peak): the game plays them all at one level, so the balance is here.
LEVEL = {"blade_swish": 0.45, "blade_swish_big": 0.55, "blade_hit_light": 0.62, "blade_hit": 0.8, "blade_hurt": 0.7, "blade_block": 0.6, "blade_clash": 0.75, "blade_tell": 0.4, "blade_step": 0.5,
         "blade_edge": 0.5, "blade_trunk": 0.8, "blade_fly": 0.5, "blade_stick": 0.85, "blade_gong": 0.7, "blade_wind": 0.5, "blade_arrow": 0.7, "blade_wrong": 0.6, "blade_point": 0.6, "blade_tick": 0.5,
         "blade_pick": 0.5, "blade_land": 0.7, "blade_drums": 0.75, "blade_drums_hot": 0.85, "blade_lose": 0.7}


def main():
    args = sys.argv[1:]
    only = [a for a in args if not a.startswith("--")]
    for name, x in make().items():
        if only and not any(name[6:].startswith(o) for o in only):
            continue
        x = np.asarray(x, dtype=float)
        x = x / (np.max(np.abs(x)) + 1e-9) * 0.92 * LEVEL.get(name, 1.0)
        look(name, x)
        if "--look" not in args:
            encode(np.stack([x, x]), os.path.join(OUT_DIR, f"{name}.ogg"))


if __name__ == "__main__":
    main()
