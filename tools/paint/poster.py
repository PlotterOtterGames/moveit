"""Puts the name on Pikturo!'s marketing pictures (art/paint/pictures.py made them): brand/pikturo/pikturo-poster.png and -square.png -> *-named.png,
pikturo-logo.png (the name alone, on nothing) and pikturo-poses.png (all the poses on one sheet).    motion-service-py/.venv/Scripts/python tools/paint/poster.py"""
import glob
import os

import numpy as np
from PIL import Image

import hud_art

REPO = hud_art.REPO
OUT = os.path.join(REPO, "brand", "pikturo")
MARK = os.path.join(REPO, "brand", "logo", "tundu-logo-on-light.png")


def put(im, what, x, y, width):
    q = what.resize((width, round(width * what.height / what.width)), Image.LANCZOS)
    im.alpha_composite(q, (round(x), round(y)))


def main():
    name = Image.fromarray(hud_art.logo("logo", 2048, 672).image()[0], "RGBA")
    name = name.crop(name.getbbox())
    name.save(os.path.join(OUT, "pikturo-logo.png"), optimize=True)
    tundu = Image.open(MARK).convert("RGBA")
    tundu = tundu.crop(tundu.getbbox())
    for f, x, y, w, tx, ty, tw in (("poster", 0.055, 0.075, 0.40, 0.06, 0.875, 0.10), ("square", 0.07, 0.06, 0.62, 0.07, 0.885, 0.17)):
        p = os.path.join(OUT, f"pikturo-{f}.png")
        if not os.path.exists(p):
            continue
        im = Image.open(p).convert("RGBA")
        put(im, name, x * im.width, y * im.height, round(w * im.width))
        put(im, tundu, tx * im.width, ty * im.height, round(tw * im.width))
        im.convert("RGB").save(os.path.join(OUT, f"pikturo-{f}-named.png"), optimize=True)
    poses = sorted(glob.glob(os.path.join(OUT, "pikturo-pose-*.png")))
    if poses:
        s = 800
        im = Image.new("RGBA", (3 * s, 2 * s))
        for i, f in enumerate(poses[:6]):
            im.alpha_composite(Image.open(f).convert("RGBA").resize((s, s), Image.LANCZOS), ((i % 3) * s, (i // 3) * s))
        im.save(os.path.join(OUT, "pikturo-poses.png"), optimize=True)
    print("ok")


if __name__ == "__main__":
    main()
