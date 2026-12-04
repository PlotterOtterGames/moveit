"""Shpata!'s duel HUD laid out over a screenshot with the game's own numbers (2026-11-25), for a look before Unity.

    motion-service-py/.venv/Scripts/python tools/sword/hud_mock.py <sheet dir> <screenshot 1920x1080> <out.png> [--screen duel|map]

<sheet dir> holds sword_ui.png and sword_ui.json (tools/sword/art.py --out <dir>). The layout mirrors SwordGameHud.cs:
keep the two in step when tuning.
"""
import argparse
import json
import math
import os

import numpy as np
from PIL import Image


class Sheet:
    def __init__(self, folder):
        self.img = Image.open(os.path.join(folder, "sword_ui.png")).convert("RGBA")
        d = json.load(open(os.path.join(folder, "sword_ui.json"), encoding="utf-8"))
        self.rects = {s["name"]: s["rect"] for s in d["sprites"]}
        self.ppe, self.track, self.space = d["ppe"], d["track"], d["space"]
        self.glyphs = {(g["ch"], g["set"]): g for g in d["glyphs"]}

    def crop(self, name):
        x, y, w, h = self.rects[name]
        return self.img.crop((x, y, x + w, y + h))


def tinted(im, tint):
    if tint is None:
        return im
    a = np.asarray(im).astype(np.float32)
    t = np.asarray(tint, np.float32)
    if t.max() > 1.0:
        t = t / 255.0
    a[..., :3] *= t[:3]
    if len(t) > 3:
        a[..., 3] *= t[3]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")


def put(canvas, im, x, y, w, h, tint=None, rot=0.0):
    w, h = int(round(w)), int(round(h))
    if w <= 0 or h <= 0:
        return
    im = tinted(im.resize((w, h), Image.LANCZOS), tint)
    if rot:
        im = im.rotate(-rot, resample=Image.BICUBIC, expand=True)
        x -= (im.width - w) / 2
        y -= (im.height - h) / 2
    canvas.alpha_composite(im, (int(round(x)), int(round(y))))


def pic(canvas, sheet, name, x, y, w, h, tint=None, rot=0.0):
    put(canvas, sheet.crop(name), x, y, w, h, tint, rot)


def pic_part(canvas, sheet, name, x, y, w, h, k, tint=None):
    """The left k of a picture (the gauge's light)."""
    if k <= 0:
        return
    rx, ry, rw, rh = sheet.rects[name]
    im = sheet.img.crop((rx, ry, rx + max(1, int(rw * k)), ry + rh))
    put(canvas, im, x, y, w * k, h, tint)


def nine(canvas, sheet, name, x, y, w, h, border, src_border, tint=None):
    rx, ry, rw, rh = sheet.rects[name]
    b, s = border, src_border
    xs = [(0, s, 0, b), (s, rw - s, b, w - b), (rw - s, rw, w - b, w)]
    ys = [(0, s, 0, b), (s, rh - s, b, h - b), (rh - s, rh, h - b, h)]
    for sx0, sx1, dx0, dx1 in xs:
        for sy0, sy1, dy0, dy1 in ys:
            if dx1 <= dx0 or dy1 <= dy0:
                continue
            part = sheet.img.crop((rx + sx0, ry + sy0, rx + sx1, ry + sy1))
            put(canvas, part, x + dx0, y + dy0, dx1 - dx0, dy1 - dy0, tint)


def text_width(sheet, s, cap, track=None):
    k = cap / sheet.ppe
    track = sheet.track if track is None else track
    w = 0.0
    for ch in s.upper():
        if ch == " ":
            w += sheet.space * sheet.ppe * k
            continue
        g = sheet.glyphs.get((ch, "white"))
        if g:
            w += (g["adv"] + track) * sheet.ppe * k
    return max(0.0, w - track * sheet.ppe * k)


def text(canvas, sheet, s, x, y, cap, tint=None, style="white", anchor="left", bounce=0.0, track=None):
    """Words with their em box's top at y (cap = the capitals' height on the screen)."""
    k = cap / sheet.ppe
    track = sheet.track if track is None else track
    width = text_width(sheet, s, cap, track)
    if anchor == "center":
        x -= width / 2
    elif anchor == "right":
        x -= width
    for i, ch in enumerate(s.upper()):
        if ch == " ":
            x += sheet.space * sheet.ppe * k
            continue
        g = sheet.glyphs.get((ch, style))
        if not g:
            continue
        rx, ry, rw, rh = sheet.rects[g["name"]]
        dy = bounce * (1 if i % 2 else -1) * cap
        put(canvas, sheet.crop(g["name"]), x - g["ox"] * k, y - g["oy"] * k + dy, rw * k, rh * k, tint if style == "white" else None)
        x += (g["adv"] + track) * sheet.ppe * k


# ------------------------------------------------------------------------------------------------ the duel

SKY = (0.19 * 255, 0.78 * 255, 0.96 * 255)
CORAL = (255, 90, 79)
SUN = (255, 225, 90)


def plate(canvas, sheet, right, name, title, wins, colour, w=1920):
    cx = w - 112 if right else 112
    cy = 112
    r = 92
    pic(canvas, sheet, "crest_back", cx - r, cy - r, 2 * r, 2 * r, colour)
    pic(canvas, sheet, "crest", cx - r, cy - r, 2 * r, 2 * r)
    # the name on a ribbon beside the crest
    cap = 38
    tw = text_width(sheet, name, cap)
    rh = 74
    rw = max(160, tw + 96)
    ry = cy - 60
    if right:
        rx = cx - r + 6 - rw
    else:
        rx = cx + r - 6
    end_w = rh * 160 / 104
    left_end_x = rx - end_w * 0.42
    pic(canvas, sheet, "ribbon_l", left_end_x, ry, end_w, rh, colour)
    pic(canvas, sheet, "ribbon_r", rx + rw - end_w * 0.58, ry, end_w, rh, colour)
    mid_x0 = left_end_x + end_w * (80 + 1.62 * 52) / 160
    mid_x1 = rx + rw - end_w * 0.58 + end_w * (80 - 1.62 * 52) / 160
    pic(canvas, sheet, "ribbon_m", mid_x0 - 2, ry, mid_x1 - mid_x0 + 4, rh, colour)
    text(canvas, sheet, name, rx + rw / 2, ry + rh / 2 - cap * 0.62, cap, (255, 255, 255), anchor="center")
    # the rounds won: little flags under the ribbon
    for i in range(2):
        fw, fh = 104, 94
        fx = (rx + 26 + i * 96) if not right else (rx + rw - 26 - fw - i * 96)
        fy = ry + rh + 2
        pic(canvas, sheet, "flag_pole", fx, fy, fw, fh)
        if i < wins:
            pic(canvas, sheet, "flag_cloth", fx, fy, fw, fh, colour)
        else:
            pic(canvas, sheet, "flag_empty", fx, fy, fw, fh, (255, 255, 255, 110))
    if title:
        text(canvas, sheet, title, (rx + rw / 2), ry + rh + 104, 22, SUN, anchor="center")


def bridge(canvas, sheet, w, hero_z, foe_z, edges=(-3.0, 3.0), clock="0:39", round_name="RAUNDI 1", sudden=False):
    bw, bh = 700, 96
    bx, by = w / 2 - bw / 2, 14
    nine(canvas, sheet, "board", bx, by, bw, bh, 36, 48)
    # the water across, the planks over it
    wx0, wx1 = bx + 34, bx + bw - 34
    wy, wh = by + 28, 40
    nine(canvas, sheet, "water", wx0, wy, wx1 - wx0, wh, 14, 20)
    half = 3.0
    px0, px1 = wx0 + 22, wx1 - 22
    pw = (px1 - px0) / 24
    for i in range(24):
        z = -half + (i + 0.5) * 2 * half / 24
        if z < edges[0] or z > edges[1]:
            continue
        pic(canvas, sheet, "plank", px0 + i * pw - 1, wy - 6, pw + 2, wh + 12)

    def X(z):
        return px0 + (z + half) / (2 * half) * (px1 - px0)
    for z, col in ((hero_z, SKY), (foe_z, (46, 111, 232))):
        tr = 30
        x = X(z)
        pic(canvas, sheet, "crest_back", x - tr, wy + wh / 2 - tr - 12, 2 * tr, 2 * tr, col)
        pic(canvas, sheet, "crest", x - tr, wy + wh / 2 - tr - 12, 2 * tr, 2 * tr)
    # the clock in its medallion, hanging under the board's middle; the round under it
    mr = 66
    mx, my = w / 2, by + bh + 34
    pic(canvas, sheet, "medallion", mx - mr, my - mr, 2 * mr, 2 * mr)
    text(canvas, sheet, clock, mx, my - 24, 40, (255, 255, 255), anchor="center")
    text(canvas, sheet, round_name, mx, my + mr + 4, 26, SUN, anchor="center")


def gauge(canvas, sheet, k, x=40, y=976):
    hilt_w, hilt_h = 128 * 0.85, 112 * 0.85
    blade_w, blade_h = 640 * 0.75, 112 * 0.75
    pic(canvas, sheet, "gauge_hilt", x, y, hilt_w, hilt_h)
    bx = x + hilt_w - 22
    by = y + (hilt_h - blade_h) / 2
    pic(canvas, sheet, "gauge_blade", bx, by, blade_w, blade_h)
    pic_part(canvas, sheet, "gauge_fill", bx, by, blade_w, blade_h, k)
    text(canvas, sheet, "SUPER", x + 30, y - 30, 26, (255, 255, 255))


def call(canvas, sheet, s, w, y, cap=120, swords=True, style="white", tint=(255, 255, 255)):
    if swords:
        sw = 420
        pic(canvas, sheet, "crossed_swords", w / 2 - sw / 2, y + cap * 0.5 - sw / 2, sw, sw)
    text(canvas, sheet, s, w / 2, y, cap, tint, style=style, anchor="center", bounce=0.02)


def duel(sheet, bg):
    canvas = bg.convert("RGBA").resize((1920, 1080))
    w = 1920
    plate(canvas, sheet, False, "TI", None, 1, SKY)
    plate(canvas, sheet, True, "GJERGJI", "KAPITENI", 0, (255, 201, 60))
    bridge(canvas, sheet, w, -0.6, 0.9)
    gauge(canvas, sheet, 0.55)
    call(canvas, sheet, "RAUNDI 2", w, 680, 110)
    text(canvas, sheet, "SHMANGIE!", 640, 380, 52, (120, 230, 120), anchor="center")
    return canvas


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("sheet")
    ap.add_argument("background")
    ap.add_argument("out")
    args = ap.parse_args()
    sheet = Sheet(args.sheet)
    bg = Image.open(args.background)
    duel(sheet, bg).convert("RGB").save(args.out)
    print("  mock ->", args.out)


if __name__ == "__main__":
    main()
