"""Lunapark!'s HUD sheet as code (the 3D rework of 2026-11-22): what the screen draws over the fair in one HudBatch draw.
The house style of tools/arcade/art.py (tools/dress/draw.py: smooth shapes 4x supersampled, pillow shading, plum
outlines) and the brand's palette:

    plate        an arcade score plate (nine pieces): navy with a gold rim; the game puts chasing bulbs round it
    card         the cream card of the how-to and the results (nine pieces), a thin plum line inside its edge
    pill         a soft pill (white, tinted: the menu's chips, the hints)
    sunburst     the countdown's rays (white, tinted)
    ribbon       the "new best" ribbon
    icon_<booth> whack fruit wall catch bird hoops (the hall's chips, the party's results)
    howto_<booth> a little figure doing the booth's move (the how-to card)
    hands_up, arrow, ticket, star, star_white, glow, dot, spark, ring, burst, bulb_on, bulb_off, white, panel
    plush0..7    the prizes (the results card, the prize counter's labels)

    motion-service-py/.venv/Scripts/python tools/arcade/hud_art.py [--preview]

Outputs unity/MoveItGames/Assets/Games/Arcade/Art/arcade_ui.png + .json (rectangles in pixels, y down); --preview writes
tools/arcade/out/ui.png (every picture on the night sky with its name).
"""
import argparse
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "dress"))
import art  # noqa: E402
from art import (ART, CORAL, CREAM, GOLD, GOLD_DARK, GRAPE, LEAF, NIGHT, OUT, REPO, SKY, SUN, cell, glossy, pack, soft_glow,  # noqa: E402
                 shine)
from draw import INK, WHITE, catmull, ellipse_pts, hexc, star_pts  # noqa: E402

NAVY = hexc("#1E2A5C")
ORANGE = hexc("#FF8A3D")
SKIN = hexc("#FFD9C2")


def rounded(w, h, r, n=8):
    """A rounded rectangle's outline (units: the cell's)."""
    pts = []
    for (cx, cy, a0) in ((w - r, h - r, 0), (-w + r, h - r, 90), (-w + r, -h + r, 180), (w - r, -h + r, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts


def plate():
    p = cell("plate", 192, ppt=96)
    outer = p.mask(rounded(0.97, 0.97, 0.42))
    p.paint(outer, color=GOLD_DARK)
    p.paint(p.mask(rounded(0.9, 0.9, 0.36)), color=GOLD)
    inner = p.mask(rounded(0.76, 0.76, 0.26))
    p.paint(inner, color=NAVY)
    X, Y = p.grid()
    p.paint(inner * np.clip((-Y - 0.1) / 0.7, 0, 1) * 0.18, color=WHITE)
    return p


def card():
    p = cell("card", 192, ppt=96)
    p.paint(p.mask(rounded(0.97, 0.97, 0.42)), color=hexc("#E9D9BA"))
    body = p.mask(rounded(0.93, 0.93, 0.38))
    p.paint(body, color=CREAM)
    line = np.clip(p.mask(rounded(0.8, 0.8, 0.28)) - p.mask(rounded(0.77, 0.77, 0.26)), 0, 1)
    p.paint(line * 0.35, color=INK)
    return p


def pill():
    p = cell("pill", 192, 96, ppt=48)
    p.paint(p.mask(rounded(1.95, 0.95, 0.94)), color=WHITE)
    return p


def sunburst():
    p = cell("sunburst", 320)
    X, Y = p.grid()
    a = np.arctan2(Y, X)
    r = np.sqrt(X * X + Y * Y)
    rays = (np.sin(a * 12) > 0).astype(np.float32)
    fade = np.clip(1.0 - r, 0, 1) ** 0.7
    p.paint(rays * fade * (r < 1).astype(np.float32), color=WHITE)
    return p


def ribbon():
    p = cell("ribbon", 512, 128, ppt=64)
    body = p.mask([(-3.2, -0.62), (3.2, -0.62), (3.2, 0.62), (-3.2, 0.62)])
    for s in (-1, 1):
        tail = p.mask([(s * 3.0, -0.4), (s * 3.95, -0.4), (s * 3.6, 0.1), (s * 3.95, 0.82), (s * 3.0, 0.82)])
        p.fill(tail, color=art.darker(CORAL, 0.25), outline=0.04)
    p.fill(body, color=CORAL, outline=0.04, shade=0.25, shade_radius=0.2)
    return p


def arrow():
    p = cell("arrow", 128)
    glossy(p, [(-0.7, -0.35), (0.1, -0.35), (0.1, -0.75), (0.85, 0.0), (0.1, 0.75), (0.1, 0.35), (-0.7, 0.35)], WHITE, outline=0.06)
    return p


# ------------------------------------------------------------------------------------------------- the figures

def limb(p, pts, width, color):
    return p.fill(p.line_mask(pts, width), color=color, outline=0.035)


def figure(p, cx, cy, s, arms, legs=((-0.14, 0.0), (0.14, 0.0)), squat=0.0, shirt=CORAL, prop=None):
    """A chibi-ish figure (a big round head, a small body) at (cx, cy) = its hips, scale s (units: the cell's). arms:
    ((elbow, hand) for its left, then its right), offsets from the shoulders; legs: the feet's offsets from the hips."""
    hips = (cx, cy + squat * s)
    sh = (cx, cy - 0.38 * s + squat * s)
    for (fx, fy) in legs:
        limb(p, [(hips[0] + fx * 0.4 * s, hips[1]), (hips[0] + fx * s, hips[1] + (0.42 - squat) * s + fy * s)], 0.13 * s, NAVY)
    body = ellipse_pts(cx, (hips[1] + sh[1]) / 2, 0.2 * s, 0.26 * s, 32)
    glossy(p, body, shirt, outline=0.035, shade=0.25, radius=0.08)
    for side, (elbow, hand) in zip((-1, 1), arms):
        shoulder = (sh[0] + side * 0.16 * s, sh[1] + 0.04 * s)
        e = (shoulder[0] + elbow[0] * s, shoulder[1] + elbow[1] * s)
        h = (shoulder[0] + hand[0] * s, shoulder[1] + hand[1] * s)
        limb(p, [shoulder, e, h], 0.11 * s, shirt)
        p.fill(p.circle_mask(h[0], h[1], 0.075 * s), color=SKIN, outline=0.03)
    head = (cx, sh[1] - 0.32 * s)
    glossy(p, ellipse_pts(head[0], head[1], 0.34 * s, 0.31 * s, 48), SKIN, outline=0.035, shade=0.2, radius=0.1)
    glossy(p, [(x, y) for x, y in ellipse_pts(head[0], head[1] - 0.05 * s, 0.35 * s, 0.3 * s, 48) if y <= head[1] - 0.08 * s] +
           [(head[0] + 0.35 * s, head[1] - 0.08 * s), (head[0] - 0.35 * s, head[1] - 0.08 * s)], shirt, outline=0.035)
    for side in (-1, 1):
        p.fill(p.circle_mask(head[0] + side * 0.11 * s, head[1] + 0.04 * s, 0.04 * s), color=INK, outline=0)
    return head


def motion_lines(p, pts, width=0.025, color=WHITE):
    p.stroke(pts, width, color=color, alpha=0.85)


def howto(name):
    p = cell("howto_" + name, 400, 320, ppt=160)
    soft_glow(p, 0, 0, 1.1, WHITE, 0.18)
    if name == "whack":
        # a row of holes, a mole up in one, the figure striking down on it with a mallet
        glossy(p, [(-1.15, 0.5), (1.15, 0.5), (1.15, 0.95), (-1.15, 0.95)], CORAL, outline=0.04)
        for k in range(5):
            x = -0.88 + 0.44 * k
            p.fill(p.mask(ellipse_pts(x, 0.5, 0.16, 0.06, 24)), color=hexc("#2A1E30"), outline=0.02)
        glossy(p, [(0.33, 0.5), (0.33, 0.18), (0.45, 0.08), (0.57, 0.18), (0.57, 0.5)], art.BROWN, outline=0.035)
        figure(p, -0.55, 0.15, 0.75, (((0.25, 0.12), (0.62, -0.05)), ((0.2, 0.25), (0.35, 0.4))))
        glossy(p, ellipse_pts(0.45, -0.08, 0.2, 0.12, 32), CORAL, outline=0.04)
        p.stroke([(0.05, -0.12), (0.4, -0.08)], 0.05, color=SUN)
        motion_lines(p, [(0.75, -0.45), (0.75, -0.2)])
        motion_lines(p, [(0.9, -0.35), (0.9, -0.12)])
    elif name == "fruit":
        figure(p, -0.2, 0.45, 0.8, (((-0.3, -0.2), (-0.55, -0.5)), ((0.3, -0.1), (0.55, -0.35))))
        for x, y, c in ((0.75, -0.35, CORAL), (0.95, 0.05, SUN), (-0.85, -0.5, LEAF)):
            glossy(p, ellipse_pts(x, y, 0.16, 0.15, 32), c, outline=0.035, shade=0.3, radius=0.07)
        p.stroke([(0.45, -0.75), (1.05, -0.15)], 0.06, color=SKY)
        p.stroke([(0.5, -0.72), (1.02, -0.18)], 0.025, color=WHITE)
    elif name == "wall":
        board = p.mask([(-0.95, -0.95), (0.95, -0.95), (0.95, 0.95), (-0.95, 0.95)])
        X, Y = p.grid()
        stripes = (np.sin((X + Y) * 8) > 0).astype(np.float32)
        p.paint(art.dilate(board, p.units(0.03)), color=INK)
        p.paint(board, color=GRAPE)
        p.paint(board * stripes * 0.35, color=WHITE)
        head = figure(p, 0.0, 0.3, 0.85, (((-0.32, -0.3), (-0.55, -0.62)), ((0.32, -0.3), (0.55, -0.62))),
                      legs=((-0.4, 0.0), (0.4, 0.0)), shirt=SUN)
    elif name == "catch":
        figure(p, 0.0, 0.25, 0.8, (((-0.05, 0.28), (0.12, 0.42)), ((0.05, 0.28), (-0.12, 0.42))), shirt=SKY)
        glossy(p, catmull([(-0.42, 0.3), (-0.36, 0.6), (0.36, 0.6), (0.42, 0.3)], False, 8) + [(0.42, 0.3), (-0.42, 0.3)],
               hexc("#E3A35E"), outline=0.04)
        for x, y, c in ((-0.15, -0.85, CORAL), (0.4, -0.6, GRAPE)):
            glossy(p, ellipse_pts(x, y, 0.12, 0.09, 24), c, outline=0.03)
        for s in (-1, 1):
            glossy(p, [(s * 0.75, 0.2), (s * 1.05, 0.38), (s * 0.75, 0.56)], WHITE, outline=0.04)
    elif name == "bird":
        figure(p, 0.0, 0.45, 0.8, (((-0.4, -0.12), (-0.75, -0.3)), ((0.4, -0.12), (0.75, -0.3))), shirt=SUN)
        for s in (-1, 1):
            motion_lines(p, catmull([(s * 0.95, -0.7), (s * 1.12, -0.35), (s * 0.95, 0.0)], False, 8))
            motion_lines(p, catmull([(s * 1.1, -0.55), (s * 1.2, -0.3), (s * 1.1, -0.05)], False, 8))
    elif name == "hoops":
        figure(p, -0.35, 0.52, 0.78, (((-0.24, -0.4), (-0.1, -0.92)), ((0.24, -0.4), (0.1, -0.92))), shirt=ORANGE)
        glossy(p, ellipse_pts(0.62, -0.62, 0.15, 0.15, 32), ORANGE, outline=0.035)
        p.stroke([(0.49, -0.62), (0.75, -0.62)], 0.018, color=INK)
        p.stroke(catmull([(-0.3, -0.62), (0.1, -0.98), (0.5, -0.78)], False, 10), 0.03, color=WHITE, alpha=0.8)
        glossy(p, [(0.85, -0.95), (1.2, -0.95), (1.2, -0.45), (0.85, -0.45)], WHITE, outline=0.03)
        p.stroke([(0.75, -0.42), (1.05, -0.42)], 0.04, color=ORANGE)
    return p


def hands_up():
    p = cell("hands_up", 200, 220, ppt=90)
    figure(p, 0.0, 0.55, 0.95, (((-0.18, -0.36), (-0.24, -0.72)), ((0.18, -0.36), (0.24, -0.72))), shirt=LEAF)
    return p


def icon_hoops():
    p = cell("icon_hoops", 220)
    soft_glow(p, 0, 0, 0.6, WHITE, 0.3)
    glossy(p, [(-0.75, -0.95), (0.75, -0.95), (0.75, -0.15), (-0.75, -0.15)], WHITE, outline=0.045)
    p.stroke([(-0.3, -0.55), (0.3, -0.55), (0.3, -0.25), (-0.3, -0.25), (-0.3, -0.55)], 0.04, color=ORANGE)
    p.fill(p.line_mask([(-0.42, -0.15), (0.42, -0.15)], 0.08), color=ORANGE, outline=0.03)
    for k in range(5):
        x = -0.36 + k * 0.18
        p.stroke([(x, -0.15), (x * 0.6, 0.25)], 0.025, color=WHITE)
    glossy(p, ellipse_pts(0.0, 0.5, 0.36, 0.36, 48), ORANGE, outline=0.045, shade=0.3, radius=0.1)
    for pts in ([(-0.36, 0.5), (0.36, 0.5)], [(0.0, 0.14), (0.0, 0.86)]):
        p.stroke(pts, 0.025, color=INK)
    p.stroke(catmull([(-0.26, 0.24), (-0.12, 0.5), (-0.26, 0.76)], False, 8), 0.025, color=INK)
    p.stroke(catmull([(0.26, 0.24), (0.12, 0.5), (0.26, 0.76)], False, 8), 0.025, color=INK)
    return p


# ------------------------------------------------------------------------------------------------- the sheet

def cells():
    out = [art.white_cell(), art.panel_cell(), plate(), card(), pill(), sunburst(), ribbon(), arrow(), hands_up(), icon_hoops()]
    keep = {"glow", "dot", "spark", "star", "star_white", "ring", "burst", "ticket", "bulb_on", "bulb_off", "confetti"}
    out += [c for c in art.fx_cells() if c.name in keep]
    out += [art.icon(n) for n in ("whack", "fruit", "wall", "catch", "bird")]
    out += [howto(n) for n in ("whack", "fruit", "wall", "catch", "bird", "hoops")]
    out += [art.plush(i) for i in range(8)]
    return out


def main():
    ap = argparse.ArgumentParser(description="Lunapark!'s HUD sheet as code")
    ap.add_argument("--preview", action="store_true")
    args = ap.parse_args()
    images = {}
    for c in cells():
        img, _ = c.image()
        images[c.name] = img
    rects, height = pack(images, width=2048)
    sheet = np.zeros((height, 2048, 4), np.uint8)
    for name, (x, y, w, h) in rects.items():
        sheet[y:y + h, x:x + w] = images[name]
    Image.fromarray(sheet, "RGBA").save(os.path.join(ART, "arcade_ui.png"), optimize=True)
    with open(os.path.join(ART, "arcade_ui.json"), "w", encoding="utf-8") as f:
        json.dump({"size": [2048, height], "sprites": [{"name": n, "rect": list(r)} for n, r in sorted(rects.items())]}, f, indent=1)
    print(f"  {len(rects)} pictures -> {os.path.relpath(os.path.join(ART, 'arcade_ui.png'), REPO)} (2048 x {height})")
    if args.preview:
        os.makedirs(OUT, exist_ok=True)
        bg = np.zeros((height, 2048, 3), np.uint8)
        bg[...] = (np.array(NIGHT) * 255).astype(np.uint8)
        a = sheet[..., 3:4].astype(np.float32) / 255
        comp = (sheet[..., :3] * a + bg * (1 - a)).astype(np.uint8)
        img = Image.fromarray(comp)
        d = ImageDraw.Draw(img)
        for name, (x, y, w, h) in rects.items():
            d.rectangle((x, y, x + w, y + h), outline=(60, 70, 120))
            d.text((x + 3, y + 2), name, fill=(255, 255, 255))
        img.save(os.path.join(OUT, "ui.png"))
        print(f"  preview -> {os.path.relpath(os.path.join(OUT, 'ui.png'), REPO)}")


if __name__ == "__main__":
    main()
