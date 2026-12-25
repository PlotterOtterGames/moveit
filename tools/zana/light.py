"""python tools/zana/light.py [--preview out.png]     the light of the garden's three hours as three small pictures of a ball side by side (zana_light.png):
RGB how a surface facing that way is lit (/ RANGE), A what shines on it. From art/zana/run.sh --garden --layer ball (a white and a black ball rendered where the
kids stand); eased here so that nobody's own colours drown in an hour: less of its tint, less dark, and the hollow's warm lamp behind and below them at night."""
import argparse
import os
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
IN = os.path.join(HERE, "..", "..", "art", "zana", "out")
OUT = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Fairy", "Art", "zana_light.png")
N, RANGE, ALBEDO = 96, 1.6, 0.3515
lin = lambda v: np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)
srgb = lambda v: np.where(v <= 0.0031308, v * 12.92, 1.055 * np.clip(v, 0, None) ** (1 / 2.4) - 0.055)
# hour: how much of its tint stays, how bright its lit side, how dark its shade, a warm lamp (from where, colour, how much)
HOURS = {"dusk": (0.55, 1.28, 0.72, None), "night": (0.42, 1.08, 0.66, ((0.0, -0.55, 0.25), (1.0, 0.66, 0.30), 0.34)), "dawn": (0.35, 1.30, 0.80, None)}


def picture(path):
    return np.asarray(Image.open(path).convert("RGBA").resize((N, N), Image.LANCZOS), np.float32) / 255


def ball(hour):
    tint, bright, dark, lamp = HOURS[hour]
    white, black = picture(os.path.join(IN, f"garden_{hour}_ball_white.png")), picture(os.path.join(IN, f"garden_{hour}_ball_black.png"))
    y, x = np.mgrid[0:N, 0:N]
    x, y = (x + 0.5) / N * 2 - 1, 1 - (y + 0.5) / N * 2
    # everything outside of the ball: its edge
    r = np.maximum(np.hypot(x, y), 1e-6)
    k = np.minimum(1, 0.955 / r)
    sx, sy = np.clip(((x * k + 1) / 2 * N).astype(int), 0, N - 1), np.clip(((1 - y * k) / 2 * N).astype(int), 0, N - 1)
    L = lin(white[sy, sx, :3]) / ALBEDO
    lum = L @ np.array([0.2126, 0.7152, 0.0722])
    lo, hi = np.percentile(lum, 3), np.percentile(lum, 97)
    hue = L / np.maximum(lum, 1e-4)[..., None]
    hue = 1 + (hue - 1) * tint
    lit = np.clip((lum - lo) / (hi - lo), 0, 1.15)
    out = hue * (dark + (bright - dark) * lit)[..., None]
    if lamp:
        d, c, much = lamp
        z = np.sqrt(np.clip(1 - (x * k) ** 2 - (y * k) ** 2, 0, 1))
        d = np.array(d) / np.linalg.norm(d)
        out += np.clip(0.25 + 0.75 * (x * k * d[0] + y * k * d[1] + z * d[2]), 0, 1)[..., None] * np.array(c) * much
    g = lin(black[sy, sx, :3]) @ np.array([0.2126, 0.7152, 0.0722])
    g = np.clip(g * 1.3, 0, 1)
    pic = np.concatenate([srgb(np.clip(out / RANGE, 0, 1)), np.sqrt(g)[..., None]], -1)
    im = Image.fromarray((np.clip(pic, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    print(hour, "lit side", np.round(out[lit > 0.9].mean(0), 2), "shade", np.round(out[lit < 0.1].mean(0), 2))
    return im


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview")
    a = ap.parse_args()
    o = Image.new("RGBA", (N * 3, N))
    for i, h in enumerate(HOURS):
        o.paste(ball(h), (N * i, 0))
    o.save(OUT)
    if a.preview:
        w = o.convert("RGB").resize((900, 300)); g = o.getchannel("A").resize((900, 300)).convert("RGB")
        p = Image.new("RGB", (900, 600)); p.paste(w, (0, 0)); p.paste(g, (0, 300)); p.save(a.preview)
