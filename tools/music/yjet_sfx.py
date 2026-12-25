"""Yjet!'s sounds, synthesised from scratch (2026-12-24): a small jetpack that purrs, the wind, star dust that rings up a scale, his boots, a splash, a planet
that wakes. All of it in the song's key's common notes, nothing harsh: a child hears these for half an hour.

    motion-service-py/.venv/Scripts/python tools/music/yjet_sfx.py             # writes unity/MoveItGames/Assets/Resources/Sfx/yjet_*.ogg
    motion-service-py/.venv/Scripts/python tools/music/yjet_sfx.py star ring   # only those
    motion-service-py/.venv/Scripts/python tools/music/yjet_sfx.py --look      # writes nothing: each one's length and brightness
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import synth as S  # noqa: E402
from render import encode  # noqa: E402
from ring_sfx import hiss, look, secs, swoosh, thump  # noqa: E402
from sfx import OUT_DIR, env, mix, note, seamless  # noqa: E402
from synth import SR  # noqa: E402


def at(x, seconds):
    return np.concatenate([np.zeros(secs(seconds)), x])


def add(*parts):
    n = max(len(p) for p in parts)
    return sum(np.pad(p, (0, n - len(p))) for p in parts)


def purr():
    """A little engine, two seconds that go on without a seam: a hum with a flutter, more toy than machine."""
    n = secs(2.0)
    t = np.arange(n) / SR
    f = 66.0        # (a whole number of beats in two seconds)
    x = np.zeros(n)
    for h, a in ((1, 0.55), (2, 1.0), (3, 0.62), (4, 0.50), (5, 0.22), (6, 0.30), (8, 0.14), (10, 0.07)):
        x += a * np.sin(2 * np.pi * f * h * t + h * 1.3)
    beat = 0.62 + 0.38 * np.sin(2 * np.pi * 22 * t) ** 2 * (0.9 + 0.1 * np.sin(2 * np.pi * 5.5 * t))
    k = np.fft.rfft(np.random.default_rng(3).standard_normal(n))
    fr = np.fft.rfftfreq(n, 1 / SR)
    k *= np.exp(-((np.log2(np.maximum(fr, 1) / 420)) / 0.8) ** 2)
    air = np.fft.irfft(k, n)
    air /= np.abs(air).max()
    return x / np.abs(x).max() * beat + 0.30 * air * (0.5 + 0.5 * beat)


def wind():
    """Three seconds of air, no seam (made in the frequencies: it closes on itself)."""
    n = secs(3.0)
    fr = np.fft.rfftfreq(n, 1 / SR)
    rng = np.random.default_rng(11)
    out = np.zeros(n)
    t = np.arange(n) / SR
    for f0, w, a, m in ((320, 0.9, 1.0, 1), (760, 0.6, 0.45, 2), (1500, 0.5, 0.16, 3)):
        k = np.fft.rfft(rng.standard_normal(n)) * np.exp(-((np.log2(np.maximum(fr, 1) / f0)) / w) ** 2)
        x = np.fft.irfft(k, n)
        out += a * x / np.abs(x).max() * (0.72 + 0.28 * np.sin(2 * np.pi * m / 3.0 * t + m))
    return out


def voice(points, seconds, throat, breath=0.1, wobble=0.0, seed=1, buzz=1.1):
    """Somebody's voice without words. points: (when 0..1, how high Hz, how loud, how open the mouth 0..1); throat: how big it is (1 = a child, 3 = a giant)."""
    n = secs(seconds)
    t = np.linspace(0, 1, n)
    w, f, a, o = (np.array(c, float) for c in zip(*points))
    smooth = lambda y: np.interp(t, w, y)
    f0 = np.exp(smooth(np.log(f))) * (1 + wobble * np.sin(2 * np.pi * 5.2 * t * seconds))
    loud, mouth = smooth(a), smooth(o)
    phase = 2 * np.pi * np.cumsum(f0) / SR
    f1, f2 = (320 + 560 * mouth) / throat, (900 + 700 * mouth) / throat
    x = np.zeros(n)
    for h in range(1, 28):
        fh = f0 * h
        ring = np.exp(-((fh - f1) / (190 / throat)) ** 2) + 0.55 * np.exp(-((fh - f2) / (260 / throat)) ** 2) + 0.10
        x += np.sin(phase * h + h * 0.7) * ring / h ** (buzz - 1) * (fh < 7000)
    x /= np.abs(x).max() + 1e-9
    air = hiss(seconds, 500 / throat, 2600 / throat, 9.0, seed)[:n]
    air = np.pad(air, (0, n - len(air))) / (np.abs(air).max() + 1e-9)
    return (x + breath * air) * loud


def make():
    o = {}
    # his boots on the grass, a spring into the air
    o["step"] = add(0.7 * thump(420, 230, 0.022, 0.10), 0.75 * hiss(0.08, 700, 3600, 0.020, 97))
    o["hop"] = env(add(0.5 * swoosh(0.30, 420, 1500, 900, 0.3, 98, 1.6), env(voice([(0, 260, 0, 0.3), (0.2, 300, 1, 0.5), (1, 560, 0, 0.6)], 0.24, 1.0, 0.05, 0, 99), 0.01, 0.1) * 0.5), 0.004, 0.08)
    o["purr"] = purr()
    o["wind"] = wind()
    # one mote of dust: a small glass note, C6; the game takes it up the scale
    o["dust"] = env(add(note(S.celesta, 84, 0.25, 0.7), 0.35 * note(S.glockenspiel, 96, 0.18, 0.5)), 0.001, 0.12)[:secs(0.6)]
    # a star: a run up a pentatonic to a held shine
    run = [72, 76, 79, 84, 88]
    o["star"] = env(add(*[at(note(S.vibraphone, p, 0.35, 0.8) * 0.8, 0.055 * i) for i, p in enumerate(run)], at(note(S.glockenspiel, 91, 0.9, 0.8), 0.28), at(0.5 * note(S.celesta, 96, 0.9, 0.6), 0.32),
                        at(0.22 * hiss(0.9, 5000, 12000, 0.25, 8, 0.05), 0.24)), 0.002, 0.6)
    # a launch star shows itself
    o["ding"] = env(add(note(S.glockenspiel, 79, 0.8, 0.9), 0.5 * note(S.vibraphone, 67, 0.8, 0.7), at(0.25 * note(S.celesta, 91, 0.6, 0.5), 0.06)), 0.001, 0.6)
    # a planet wakes
    o["loose"] = env(add(*[at(note(S.celesta, p, 0.3, 0.75), 0.06 * i) for i, p in enumerate((79, 84, 86, 91))]), 0.002, 0.4)
    # the ground, the sea
    o["bump"] = add(thump(330, 150, 0.06, 0.30), 0.6 * hiss(0.09, 300, 2200, 0.025, 41), 0.35 * note(S.marimba, 55, 0.2, 0.7)[:secs(0.5)])
    o["splash"] = env(add(0.8 * swoosh(0.75, 700, 3600, 900, 0.12, 51, 2.4), 0.5 * thump(240, 90, 0.06, 0.3), at(0.4 * hiss(0.5, 2200, 9000, 0.16, 52, 0.02), 0.05)), 0.002, 0.45)
    # flung from star to star; off we go
    o["whoosh"] = env(add(swoosh(0.75, 320, 1900, 420, 0.45, 61, 1.8), 0.5 * at(swoosh(0.4, 500, 2300, 700, 0.5, 62, 1.4), 0.22)), 0.02, 0.3)
    t = np.arange(secs(1.1)) / SR
    f = 95 + 150 * np.clip(t / 0.9, 0, 1) ** 1.4
    rev = sum(a * np.sin(2 * np.pi * np.cumsum(f * h) / SR) for h, a in ((1, 0.8), (2, 1.0), (3, 0.5), (4, 0.35))) * np.sin(np.pi * np.clip(t / 1.1, 0, 1)) ** 0.8
    o["off"] = env(add(0.40 * rev, 0.8 * swoosh(1.1, 260, 1700, 600, 0.6, 63, 2.0)), 0.03, 0.35)
    # everything here is found: a wide warm chord that opens, a harp up to it, bells
    chord = [48, 55, 60, 64, 67, 72]
    whole = add(*[at(0.32 * S.warm_pad(S.mtof(p), 2.6, 0.8), 0.35) for p in chord], *[at(0.62 * note(S.harp, p, 0.9, 0.8), 0.045 * i) for i, p in enumerate((48, 52, 55, 60, 64, 67, 72, 76, 79, 84))],
                *[at(0.62 * note(S.glockenspiel, p, 1.4, 0.8), 0.52 + 0.17 * i) for i, p in enumerate((79, 84, 88, 91))], at(0.9 * note(S.flute, 79, 1.5, 0.7), 0.55), at(0.6 * note(S.flute, 76, 1.5, 0.6), 0.55))
    whole = np.pad(whole, (0, secs(0.6)))
    o["whole"] = env(whole, 0.01, 0.9)
    return {f"yjet_{k}": v for k, v in o.items()}


LEVEL = {"yjet_step": 0.55, "yjet_hop": 0.7, "yjet_dust": 0.75, "yjet_whoosh": 0.75, "yjet_off": 0.85, "yjet_wind": 0.8, "yjet_purr": 0.8}


def main():
    args = sys.argv[1:]
    only = [a for a in args if not a.startswith("--")]
    for name, x in make().items():
        if only and not any(name[5:].startswith(o) for o in only):
            continue
        x = x / (np.max(np.abs(x)) + 1e-9) * 0.92 * LEVEL.get(name, 1.0)
        look(name, x)
        if "--look" in args:
            continue
        folder = OUT_DIR if name != "yjet_whole" else os.path.join(os.path.dirname(OUT_DIR), "Music")
        encode(np.stack([x, x]), os.path.join(folder, f"{name}.ogg"))


if __name__ == "__main__":
    main()
