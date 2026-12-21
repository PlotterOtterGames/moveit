"""Boks!'s sounds, synthesised from scratch (2026-12-16), shaped after what Wii Sports Boxing's do (measured, nothing copied;
docs/wii-boxing.md "The punch's feel"): a swish the moment a punch leaves, a small hit a bright slap, a big one a deep boom under a
crack with a short echo, 10 dB louder; a block a dry thud; a body blow dull; no music, a crowd that reacts.

    python tools/music/ring_sfx.py             # writes unity/MoveItGames/Assets/Resources/Sfx/ring_*.ogg
    python tools/music/ring_sfx.py hit block   # only those
    python tools/music/ring_sfx.py --look      # writes nothing: each one's length, brightness and decay

TVs hardly play under 120 Hz: every thump has its octaves above it too.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import synth as S  # noqa: E402
from render import encode  # noqa: E402
from sfx import OUT_DIR, env, mix, seamless  # noqa: E402
from synth import SR  # noqa: E402


def secs(n):
    return int(SR * n)


def hiss(seconds, lo, hi, decay, seed, attack=0.0006):
    """A burst of noise that dies away."""
    n = secs(seconds)
    t = np.arange(n) / SR
    return S.noise(n, lo, hi, seed) * np.exp(-t / decay) * np.clip(t / attack, 0, 1)


def thump(f0, f1, decay, seconds, octaves=((1, 1.0), (2, 0.45), (3, 0.2)), fall=0.022):
    """A drum's skin: the tone drops from f0 to f1, its octaves with it (for a TV's small speakers)."""
    n = secs(seconds)
    t = np.arange(n) / SR
    ph = 2 * np.pi * np.cumsum(f1 + (f0 - f1) * np.exp(-t / fall)) / SR
    x = sum(a * np.sin(h * ph) * np.exp(-t / (decay / h ** 0.6)) for h, a in octaves)
    return x * np.clip(t / 0.0008, 0, 1)


def swoosh(seconds, f0, peak, f1, at, seed, width=1.5):
    """Air: a band of noise whose middle goes f0 -> peak -> f1, loudest `at` (0..1) of the way."""
    n = secs(seconds)
    u = np.arange(n) / n
    mid = np.where(u < at, f0 * (peak / f0) ** (u / at), peak * (f1 / peak) ** ((u - at) / (1 - at)))
    out = np.zeros(n)
    bands = np.geomspace(180, 9000, 14)
    for k, f in enumerate(bands):
        w = np.exp(-(np.log2(mid / f) / (width * 0.5)) ** 2)
        out += S.noise(n, f / 1.25, f * 1.25, seed * 31 + k) * w
    loud = np.where(u < at, (u / at) ** 1.6, ((1 - u) / (1 - at)) ** 1.4)
    return out * loud


def voices(seconds, pitch, formants, count, seed, breath=0.15, spread=0.16):
    """A crowd holding a vowel: many sung-ish voices with their own pitch, start and wobble. pitch(u) = semitones over the
    sound (u 0..1) about each voice's own."""
    n = secs(seconds)
    t = np.arange(n) / SR
    rng = np.random.default_rng(seed)
    out = np.zeros(n)
    for _ in range(count):
        own = rng.choice([118, 135, 160, 210, 245, 290]) * 2 ** rng.normal(0, spread)
        late = rng.uniform(0, 0.12)
        u = np.clip((t - late) / (seconds - late), 0, 1)
        f = own * 2 ** (pitch(u) / 12) * (1 + 0.012 * np.sin(2 * np.pi * rng.uniform(4, 6.5) * t + rng.uniform(0, 6.3)))
        ph = 2 * np.pi * np.cumsum(f) / SR + rng.uniform(0, 6.3)
        x = np.zeros(n)
        for h in range(1, 22):
            fh = own * h
            if fh > 4200:
                break
            amp = sum(g * np.exp(-((fh - c) / w) ** 2) for c, w, g in formants) + 0.02 / h
            x += amp * np.sin(h * ph)
        out += x * np.clip((t - late) / 0.07, 0, 1) * rng.uniform(0.5, 1)
    out /= np.max(np.abs(out)) + 1e-9
    return out + breath * S.noise(n, 400, 3200, seed + 1)


def bell(seconds, f=1180.0, seed=5):
    """A ringside bell: a hard hammer on a small brass dome."""
    n = secs(seconds)
    t = np.arange(n) / SR
    x = np.zeros(n)
    for r, a, d in ((0.5, 0.35, 0.9), (1.0, 1.0, 0.75), (1.006, 0.7, 0.7), (1.51, 0.45, 0.45), (2.02, 0.55, 0.38), (2.74, 0.4, 0.22),
                    (3.76, 0.25, 0.12), (4.9, 0.15, 0.07)):
        x += a * np.sin(2 * np.pi * f * r * t) * np.exp(-t / d)
    return x * np.clip(t / 0.0006, 0, 1) + 0.5 * np.pad(hiss(0.02, 2500, 11000, 0.006, seed), (0, n))[:n]


AH = ((750, 260, 1.0), (1250, 320, 0.6), (2600, 500, 0.18))
OO = ((380, 170, 1.0), (820, 220, 0.45), (2300, 400, 0.06))


def make():
    out = {}
    # ---- a punch leaving: air, short and light; a hook's longer and lower, an uppercut's rising
    out["swish"] = swoosh(0.17, 500, 2600, 1100, 0.45, 1)
    out["swish_hook"] = swoosh(0.3, 260, 1900, 650, 0.62, 2)
    out["swish_up"] = swoosh(0.28, 260, 3000, 2400, 0.7, 3)
    # one going past your ear: low, quick, falling away
    out["by"] = mix(0.5, (0, swoosh(0.34, 700, 1500, 220, 0.35, 4), 1.0), (0.03, swoosh(0.4, 220, 420, 130, 0.35, 5), 0.6))

    # ---- hits
    slap = hiss(0.3, 2300, 6500, 0.03, 11)
    leather = hiss(0.35, 900, 4200, 0.06, 12)
    out["hit_small"] = mix(0.32, (0, slap, 1.0), (0, leather, 0.5), (0, thump(260, 150, 0.035, 0.2), 0.12))
    out["hit_mid"] = mix(0.5, (0, slap, 1.0), (0, hiss(0.4, 700, 4500, 0.075, 13), 0.65), (0, thump(210, 96, 0.07, 0.4), 0.34))
    boom = thump(170, 58, 0.17, 0.9, ((1, 1.0), (2, 0.6), (3, 0.32), (4, 0.12)), 0.03)
    crack = hiss(0.2, 1500, 6500, 0.034, 14)
    body = hiss(0.6, 220, 1600, 0.12, 15)
    out["hit_big"] = mix(1.1, (0, boom, 0.5), (0, crack, 1.9), (0, body, 0.55),
                         *[(d, hiss(0.2, 500, 3600, 0.035, 16 + i), g) for i, (d, g) in enumerate(((0.055, 0.6), (0.1, 0.45), (0.16, 0.3), (0.235, 0.18)))],
                         *[(d, boom, g) for d, g in ((0.1, 0.14), (0.2, 0.07))])
    # the counter: the big one, deeper and longer, with a hard bright edge that hangs while time stands still
    n = secs(1.5)
    t = np.arange(n) / SR
    hang = sum(a * np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f, a, d in ((1567, 1, 0.5), (2093, 0.7, 0.4), (3136, 0.5, 0.28), (4186, 0.25, 0.2)))
    sink = np.sin(2 * np.pi * np.cumsum(38 + 62 * np.exp(-t / 0.28)) / SR) * np.exp(-t / 0.45)
    sink2 = np.sin(4 * np.pi * np.cumsum(38 + 62 * np.exp(-t / 0.28)) / SR) * np.exp(-t / 0.4)
    out["hit_counter"] = mix(1.7, (0, out["hit_big"], 1.0), (0.01, sink, 0.4), (0.01, sink2, 0.25), (0.004, hang, 0.07))
    out["body"] = mix(0.45, (0, thump(165, 84, 0.075, 0.4, ((1, 0.8), (2, 0.6), (3, 0.3))), 0.4), (0, hiss(0.3, 260, 900, 0.055, 21), 1.3),
                      (0, hiss(0.06, 900, 3000, 0.012, 22), 0.22))
    # leather on leather: dry, over at once
    out["block"] = mix(0.26, (0, thump(150, 88, 0.034, 0.2, ((1, 0.8), (2, 0.7), (3, 0.35))), 0.42), (0, hiss(0.1, 1500, 6000, 0.018, 23), 1.8),
                       (0, hiss(0.14, 300, 1500, 0.026, 24), 0.4))

    # ---- a slow moment: everything sinks
    n = secs(0.95)
    t = np.arange(n) / SR
    f = 46 + 170 * np.exp(-t / 0.16)
    ph = 2 * np.pi * np.cumsum(f) / SR
    out["slow"] = env((np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.25 * np.sin(3 * ph)) * np.exp(-t / 0.5), 0.02, 0.35) \
        + 0.35 * np.pad(swoosh(0.8, 1400, 500, 150, 0.2, 31), (0, n))[:n]

    # ---- the ring
    out["mat"] = mix(0.9, (0, thump(105, 47, 0.14, 0.8, ((1, 1.0), (2, 0.7), (3, 0.35)), 0.03), 1.2), (0, hiss(0.5, 90, 700, 0.09, 41), 0.8),
                     (0, hiss(0.1, 600, 3500, 0.015, 42), 0.3), (0.13, thump(95, 50, 0.07, 0.4), 0.4), (0.13, hiss(0.3, 100, 800, 0.05, 43), 0.3))
    out["bell"] = env(bell(1.9), 0.0005, 0.4)
    b = bell(2.2)
    out["bell_ko"] = env(mix(2.8, (0, b, 0.9), (0.21, b, 0.9), (0.42, b, 1.0)), 0.0005, 0.6)

    # ---- the crowd: a murmur all along, an "ooh" for a big one, a roar for someone going down
    n = secs(8)
    t = np.arange(n) / SR
    rng = np.random.default_rng(51)
    murmur = np.zeros(n)
    for k in range(26):  # people talking: bursts of voice-coloured noise
        lo = rng.uniform(180, 700)
        talk = np.clip(np.sin(2 * np.pi * rng.uniform(1.6, 4.5) * t + rng.uniform(0, 6.3)) + rng.uniform(-0.6, 0.4), 0, 1)
        slow = 0.5 + 0.5 * np.sin(2 * np.pi * rng.uniform(0.08, 0.3) * t + rng.uniform(0, 6.3))
        murmur += S.noise(n, lo, lo * rng.uniform(1.7, 2.6), 60 + k) * talk * slow * rng.uniform(0.4, 1)
    murmur = murmur / np.max(np.abs(murmur)) + 0.12 * S.noise(n, 250, 2200, 99)
    out["crowd"] = seamless(murmur, 1.0)
    out["ooh"] = env(voices(1.25, lambda u: 3.5 * np.sin(np.pi * np.minimum(u * 1.5, 1)) - 4 * u, OO, 26, 71), 0.08, 0.6)
    roar = voices(2.6, lambda u: 2.5 * np.sin(np.pi * np.minimum(u * 1.3, 1)), AH, 34, 72, breath=0.5, spread=0.2)
    n = len(roar)
    rng = np.random.default_rng(73)
    claps = np.zeros(n)
    for _ in range(150):
        k = int(rng.uniform(0.15, 2.4) * SR)
        c = hiss(0.03, 900, 5500, 0.006, int(rng.integers(1e6))) * rng.uniform(0.2, 0.7)
        claps[k:k + len(c)] += c[:n - k]
    out["cheer"] = env(roar + 0.55 * claps, 0.12, 1.1)
    return {f"ring_{k}": v for k, v in out.items()}


# How loud each file is next to the others (its peak): the game plays them all at one level, so the balance is here.
LEVEL = {"ring_crowd": 0.5, "ring_swish": 0.7, "ring_by": 0.8}


def look(name, x):
    n = SR // 200
    e = np.sqrt((x[:len(x) // n * n].reshape(-1, n) ** 2).mean(1))
    pk = int(e.argmax())
    db = 20 * np.log10(e / e.max() + 1e-6)
    off = next((i for i in range(pk, len(e)) if db[i] < -20), len(e))
    seg = x[pk * n: (pk + 24) * n]
    P = np.abs(np.fft.rfft(seg * np.hanning(len(seg)))) ** 2
    f = np.fft.rfftfreq(len(seg), 1 / SR)
    edges = [0, 120, 300, 800, 2500, 6000, 16000]
    share = [round(100 * P[(f >= a) & (f < b)].sum() / P.sum()) for a, b in zip(edges, edges[1:])]
    print(f"{name:18s} {len(x) / SR:4.2f} s  peak at {pk * 5:4d} ms  20 dB down after {5 * (off - pk):4d} ms  "
          f"% <120,300,800,2500,6000,+ {share}  centre {(f * P).sum() / P.sum():5.0f} Hz")


def main():
    args = sys.argv[1:]
    only = [a for a in args if not a.startswith("--")]
    for name, x in make().items():
        if only and not any(name[5:].startswith(o) for o in only):
            continue
        x = x / (np.max(np.abs(x)) + 1e-9) * 0.92 * LEVEL.get(name, 1.0)
        look(name, x)
        if "--look" not in args:
            encode(np.stack([x, x]), os.path.join(OUT_DIR, f"{name}.ogg"))


if __name__ == "__main__":
    main()
