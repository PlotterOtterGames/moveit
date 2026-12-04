"""Shpata!'s HUD and effect pictures as code (2026-11-24, the overhaul), in the house style of Superboks!'s sheet
(tools/boxing/art.py, whose pieces it uses: tools/dress/draw.py's smooth shapes, soft pillow shading, plum outlines; our
own chunky stroke lettering, no font) and the brand's palette.

    motion-service-py/.venv/Scripts/python tools/sword/art.py [--preview]

Writes unity/MoveItGames/Assets/Games/Sword/Art/sword_ui.png + sword_ui.json (named rectangles in pixels, y down):
    klang, zing, bam, splash   comic bursts: a cut into a shield or two blades meeting, a cut landing, a big one, a fall
                               into the water
    vs                         the intro's "VS"
    burst                      a white sunburst (tinted: the calls' backing)
    panel, capsule, disc, ring, seg, star   white shapes the HUD tints (Superboks!'s)
    sword, shield              a sword and a round shield (white: the HUD tints them): the power gauge, the guard's sign
    swing, chop, shield_up, shield_front, lean, jump, two_hands, arms_up   little figures doing the moves
    stage_lake, stage_ship, stage_castle, stage_clouds   the climb's four places
    pennant                    a champion's pennant (a place's champion beaten)
    drop, streak               a water drop (the splash), a speed line (a dodge)
The console polish (2026-11-25) added the storybook knight's pieces (tools/sword/hud_art.py: crest, ribbons, flags, the
bridge bar's board, planks and water, the clock's medallion, the sword gauge, crossed swords, parchment, a plaque, a wax
seal, the climb's little shields, the "SHPATA!" logo) and our own lettering (tools/sword/lettering.py: every glyph twice,
white_<code> tinted by the HUD and gold_<code>, named by the character's code point in hex). The JSON also carries the
lettering's metrics: "ppe" (pixels per em), "track", "space", and "glyphs" [{ch, set, name, adv, ox, oy}].
"""
import argparse
import importlib.util
import json
import math
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "dress"))
sys.path.insert(0, HERE)
from draw import INK, Piece, dilate, ellipse_pts, hexc, star_pts  # noqa: E402
import hud_art as ha  # noqa: E402
import lettering as lt  # noqa: E402

_spec = importlib.util.spec_from_file_location("boxing_art", os.path.join(REPO, "tools", "boxing", "art.py"))
box = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(box)
cell, pack, arc, rounded = box.cell, box.pack, box.arc, box.rounded

ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Sword", "Art")
OUT = os.path.join(HERE, "out")
WHITE = (1.0, 1.0, 1.0)
SUN, ORANGE, CORAL, RED, SKY, GRAPE, LEAF = "#FFE15A", "#FF8A3D", "#FF5A4E", "#E8403A", "#31C6F4", "#7B4FB5", "#3E9A4E"

# the letters Shpata!'s words need beyond Superboks!'s (em: x right, y down, 0 the capitals' top, 1 the baseline)
box.LETTERS.update({
    "L": ([[(0.08, 0.02), (0.08, 0.96), (0.62, 0.96)]], [], 0.66),
    "N": ([[(0.07, 0.98), (0.07, 0.03), (0.67, 0.97), (0.67, 0.02)]], [], 0.76),
    "G": ([arc(0.42, 0.51, 0.36, -45, -315, 36, ry=0.47) + [(0.76, 0.64), (0.5, 0.64)]], [], 0.82),
    "Z": ([[(0.06, 0.04), (0.7, 0.04), (0.06, 0.96), (0.72, 0.96)]], [], 0.78),
    "I": ([[(0.12, 0.03), (0.12, 0.97)]], [], 0.34),
})


def sword_icon():
    """A sword pointing up-right (white: the HUD tints it): the blade with its shine, the guard, the grip, the pommel."""
    p = cell("sword", 192)
    a = math.radians(-45)
    c, s = math.cos(a), math.sin(a)

    def rot(pts):
        return [(x * c - y * s, x * s + y * c) for x, y in pts]
    blade = rot([(-0.12, 0.25), (-0.12, -0.72), (0.0, -0.95), (0.12, -0.72), (0.12, 0.25)])
    p.shape(blade, color=(0.95, 0.97, 1.0), outline=0.07, shade=0.25, shade_radius=0.2)
    p.stroke(rot([(0.0, 0.18), (0.0, -0.75)]), 0.04, color=(0.78, 0.84, 0.94))
    p.shape(rot([(x, y + 0.31) for x, y in rounded(0.36, 0.07, 0.06)]), color=hexc("#FFC93C"), outline=0.06, shade=0.3, shade_radius=0.15)
    p.shape(rot([(x, y + 0.53) for x, y in rounded(0.075, 0.16, 0.06)]), color=hexc("#7A4526"), outline=0.06)
    p.shape(rot(ellipse_pts(0.0, 0.76, 0.11, 0.11, 24)), color=hexc("#FFC93C"), outline=0.05)
    return p


def shield_icon():
    """A round shield from the front (white: the HUD tints it): its rim, a boss, a star."""
    p = cell("shield", 192)
    p.shape(ellipse_pts(0, 0, 0.9, 0.9, 64), color=(0.85, 0.87, 0.94), outline=0.07, shade=0.35, shade_radius=0.35)
    p.shape(ellipse_pts(0, 0, 0.72, 0.72, 64), color=WHITE, outline=0.03, shade=0.3, shade_radius=0.4)
    p.shape(star_pts(0, 0.03, 0.46, inner=0.42), color=(0.88, 0.9, 0.96), outline=0.03)
    p.shape(ellipse_pts(0, 0, 0.16, 0.16, 24), color=(0.8, 0.82, 0.9), outline=0.04)
    p.paint(p.mask(ellipse_pts(-0.32, -0.36, 0.22, 0.1, 24)), color=WHITE, alpha=0.8)
    return p


def figure(name, pose):
    """A little white figure doing a move (the HUD tints it), as Superboks!'s: a round head, a body, thick limbs, a sword
    in its right hand (gold hilt), a round shield on its left arm. Units: the cell's half size; y down."""
    p = cell(name, 192)
    lean = 0.22 if pose == "lean" else 0.0
    hop = -0.18 if pose == "jump" else 0.0
    head = (lean * 1.6, -0.56 + hop)
    neck = (lean * 1.1, -0.34 + hop)
    hip = (0.0, 0.2 + hop)
    # (shoulder, elbow, hand) for the shield arm (its left, the picture's right) and the sword arm (the picture's left)
    arms = {
        "swing": (((0.14, -0.3), (0.3, -0.06), (0.38, -0.1)), ((-0.14, -0.3), (0.02, -0.18), (0.3, -0.14))),
        "chop": (((0.14, -0.3), (0.3, -0.06), (0.38, -0.1)), ((-0.14, -0.3), (-0.12, -0.62), (-0.04, -0.9))),
        "shield_up": (((0.14, -0.3), (0.28, -0.58), (0.1, -0.88)), ((-0.14, -0.3), (-0.3, -0.1), (-0.36, -0.36))),
        "shield_front": (((0.14, -0.3), (0.3, -0.04), (0.06, -0.1)), ((-0.14, -0.3), (-0.3, -0.1), (-0.36, -0.36))),
        "lean": (((0.28, -0.28), (0.44, -0.06), (0.34, -0.36)), ((0.0, -0.28), (-0.16, -0.06), (-0.2, -0.32))),
        "jump": (((0.14, -0.3 + hop), (0.3, -0.06 + hop), (0.38, -0.12 + hop)), ((-0.14, -0.3 + hop), (-0.3, -0.1 + hop), (-0.36, -0.36 + hop))),
        "two_hands": (((0.14, -0.3), (0.12, -0.62), (0.02, -0.9)), ((-0.14, -0.3), (-0.12, -0.62), (-0.02, -0.9))),
        "arms_up": (((0.14, -0.3), (0.26, -0.62), (0.2, -0.92)), ((-0.14, -0.3), (-0.26, -0.62), (-0.2, -0.92))),
    }[pose]
    shield_arm, sword_arm = arms
    legs = [((-0.1, hip[1]), (-0.2, 0.52 + hop * 0.6), (-0.22, 0.86 + hop)), ((0.1, hip[1]), (0.2, 0.52 + hop * 0.6), (0.22, 0.86 + hop))]
    if pose == "jump":
        legs = [((-0.1, hip[1]), (-0.28, 0.42 + hop), (-0.16, 0.62 + hop)), ((0.1, hip[1]), (0.28, 0.42 + hop), (0.16, 0.62 + hop))]
    body = np.zeros((p.H, p.W), np.float32)
    for pts, w in [(shield_arm, 0.13), (sword_arm, 0.13)] + [(leg, 0.15) for leg in legs]:
        body = np.maximum(body, p.line_mask(list(pts), w))
    body = np.maximum(body, p.line_mask([neck, (neck[0] * 0.5, hip[1] - 0.2), hip], 0.3))
    body = np.maximum(body, p.circle_mask(head[0], head[1], 0.2))
    # the sword: along the forearm on from the hand (two hands: straight up over the head)
    hx, hy = sword_arm[2]
    ex, ey = sword_arm[1]
    d = (hx - ex, hy - ey)
    n = math.hypot(*d) or 1.0
    d = (d[0] / n, d[1] / n)
    if pose in ("two_hands", "chop"):
        d = (0.12, -1.0) if pose == "two_hands" else (0.25, -0.97)
    if pose == "swing":
        d = (0.98, -0.2)
    blade = p.line_mask([(hx + d[0] * 0.06, hy + d[1] * 0.06), (hx + d[0] * 0.66, hy + d[1] * 0.66)], 0.075)
    hilt = p.line_mask([(hx - d[1] * 0.12, hy + d[0] * 0.12), (hx + d[1] * 0.12, hy - d[0] * 0.12)], 0.06)
    # the shield on the shield arm (beside the body: never over the face; up: seen from below, an ellipse; two hands on
    # the sword or both arms up: on its back, not drawn)
    at = {"swing": (0.38, -0.1, 0.19), "chop": (0.38, -0.1, 0.19), "shield_up": (0.1, -0.88, 0.24), "shield_front": (0.04, -0.1, 0.25),
          "lean": (0.52, -0.16, 0.19), "jump": (0.38, -0.12 + hop, 0.19)}.get(pose)
    sx, sy, sr = at if at else (0.0, 0.0, 0.0)
    shield = p.mask(ellipse_pts(sx, sy, sr, sr * (0.42 if pose == "shield_up" else 1.0), 40)) if at else np.zeros_like(body)
    p.paint(dilate(np.maximum(np.maximum(body, blade), np.maximum(hilt, shield)), p.units(0.07)), color=INK)
    p.paint(body, color=WHITE)
    p.paint(blade, color=(0.86, 0.92, 1.0))
    p.paint(hilt, color=hexc("#FFC93C"))
    p.paint(shield, color=hexc(RED))
    if at:
        p.paint(shield * p.mask(ellipse_pts(sx, sy, sr * 0.42, sr * (0.18 if pose == "shield_up" else 0.42), 24)), color=hexc("#FFC93C"))
    if pose == "swing":
        for y in (-0.22, -0.08, 0.06):
            p.stroke([(0.62, y), (0.86, y + 0.04)], 0.05, color=hexc(SUN))
    if pose == "chop":
        p.stroke(arc(0.0, -0.3, 0.62, -60, 40, 16), 0.05, color=hexc(SUN))
    if pose == "lean":
        p.stroke([(-0.62, -0.5), (-0.36, -0.5)], 0.07, color=hexc(SUN))
        p.stroke([(-0.62, -0.3), (-0.42, -0.3)], 0.07, color=hexc(SUN))
    if pose == "jump":
        p.stroke([(-0.3, 0.9), (0.3, 0.9)], 0.06, color=hexc(SUN))
    return p


def stage_icons():
    out = []
    lk = cell("stage_lake", 192)
    lk.shape(ellipse_pts(0, 0, 0.92, 0.92, 64), color=hexc("#8CCBFF"), outline=0.06, shade=0.3, shade_radius=0.4)
    lk.shape([(-0.9, 0.12), (-0.5, -0.32), (-0.2, -0.05), (0.15, -0.42), (0.6, 0.0), (0.9, 0.12)], color=hexc("#9AA8C8"), outline=0.03)
    lk.shape([(x * 0.92, y) for x, y in [(-1, 0.1), (1, 0.1), (0.8, 0.62), (-0.8, 0.62)]], color=hexc("#3FB8D8"), outline=0.03)
    for k in range(5):
        lk.shape([(px - 0.42 + k * 0.17, py + 0.24) for px, py in rounded(0.075, 0.035, 0.015)], color=hexc("#C9925A"), outline=0.02)
    lk.shape([(-0.08, -0.3), (0.08, -0.3), (0.08, 0.0), (-0.08, 0.0)], color=hexc("#D9CBB0"), outline=0.02)
    lk.shape([(-0.13, -0.3), (0.0, -0.46), (0.13, -0.3)], color=hexc("#D9483E"), outline=0.02)
    out.append(lk)
    sh = cell("stage_ship", 192)
    sh.shape(ellipse_pts(0, 0, 0.92, 0.92, 64), color=hexc("#D86A9A"), outline=0.06, shade=0.3, shade_radius=0.4)
    sh.shape(ellipse_pts(0.1, 0.0, 0.34, 0.34, 40), color=hexc("#FFD070"), outline=0.0)
    sh.shape([(-0.9, 0.3), (0.9, 0.3), (0.8, 0.7), (-0.8, 0.7)], color=hexc("#2E6A9A"), outline=0.03)
    sh.shape([(-0.62, 0.12), (0.62, 0.12), (0.46, 0.38), (-0.46, 0.38)], color=hexc("#4A2C1C"), outline=0.03)
    sh.stroke([(0.0, 0.12), (0.0, -0.66)], 0.05, color=hexc("#6A4026"))
    sh.shape([(-0.34, -0.6), (0.34, -0.6), (0.3, -0.1), (-0.3, -0.1)], color=hexc("#F4E8D0"), outline=0.03)
    sh.shape([(0.02, -0.66), (0.3, -0.62), (0.02, -0.56)], color=hexc("#1E1A2C"), outline=0.0)
    out.append(sh)
    ca = cell("stage_castle", 192)
    ca.shape(ellipse_pts(0, 0, 0.92, 0.92, 64), color=hexc("#24285C"), outline=0.06, shade=0.3, shade_radius=0.4)
    ca.shape(ellipse_pts(-0.42, -0.46, 0.16, 0.16, 24), color=hexc("#FFF6DA"), outline=0.0)
    ca.shape([(-0.6, 0.6), (-0.6, -0.1), (0.6, -0.1), (0.6, 0.6)], color=hexc("#6E7890"), outline=0.04)
    for x in (-0.48, 0.48):
        ca.shape([(x - 0.17, 0.6), (x - 0.17, -0.32), (x + 0.17, -0.32), (x + 0.17, 0.6)], color=hexc("#7C88A0"), outline=0.04)
        ca.shape([(x - 0.22, -0.32), (x, -0.62), (x + 0.22, -0.32)], color=hexc("#5A3E8C"), outline=0.03)
    ca.shape([(x * 0.22, y) for x, y in box.arch_pts()] if hasattr(box, "arch_pts") else [(-0.2, 0.6), (-0.2, 0.2), (0.0, 0.05), (0.2, 0.2), (0.2, 0.6)],
             color=hexc("#FFB060"), outline=0.03)
    out.append(ca)
    cl = cell("stage_clouds", 192)
    cl.shape(ellipse_pts(0, 0, 0.92, 0.92, 64), color=hexc("#B07ADC"), outline=0.06, shade=0.3, shade_radius=0.4)
    for x, y, r in ((-0.45, 0.5, 0.32), (0.0, 0.46, 0.38), (0.48, 0.52, 0.3)):
        cl.shape(ellipse_pts(x, y, r, r * 0.6, 32), color=hexc("#F2B8D8"), outline=0.02)
    cl.shape([(-0.42, 0.22), (0.42, 0.22), (0.3, 0.32), (-0.3, 0.32)], color=hexc("#B8A8C8"), outline=0.03)
    cl.shape([(-0.1, 0.22), (0.0, -0.62), (0.12, 0.22)], color=hexc("#3A2E5C"), outline=0.03)
    cl.shape(ellipse_pts(0.02, -0.6, 0.08, 0.08, 16), color=hexc("#FF8A3A"), outline=0.0)
    out.append(cl)
    return out


def pennant():
    p = cell("pennant", 192, 160)
    p.stroke([(-0.86, -0.7), (-0.86, 0.8)], 0.07, color=hexc("#7A4526"))
    p.shape([(-0.8, -0.66), (0.95, -0.25), (-0.8, 0.16)], color=hexc(SUN), outline=0.05, shade=0.3, shade_radius=0.2)
    p.shape(star_pts(-0.36, -0.25, 0.2, inner=0.42), color=WHITE, outline=0.02)
    p.shape(ellipse_pts(-0.86, -0.74, 0.07, 0.07, 16), color=hexc("#FFC93C"), outline=0.03)
    return p


def bits():
    out = []
    dr = cell("drop", 64)
    pts = [(0.0, -0.9)] + arc(0.0, 0.25, 0.55, -30, 210, 24)
    dr.shape(pts, color=hexc("#BFE9FF"), outline=0.12, shade=0.3, shade_radius=0.3)
    dr.paint(dr.mask(ellipse_pts(-0.18, 0.2, 0.12, 0.2, 16)), color=WHITE, alpha=0.9)
    out.append(dr)
    st = Piece("streak", 256, 32, (128, 16), 16)
    ys = np.linspace(-1, 1, st.H)[:, None]
    xs = np.linspace(-1, 1, st.W)[None, :]
    a = np.clip(1 - np.abs(ys) * 1.1, 0, 1) * np.clip((xs + 1) / 2, 0, 1) ** 1.5
    st.paint(a.astype(np.float32), color=WHITE)
    out.append(st)
    return out


def main():
    ap = argparse.ArgumentParser(description="Shpata!'s HUD pictures as code")
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--out", default=ART, help="where the sheet goes (default: the game's Art folder)")
    args = ap.parse_args()
    os.makedirs(args.out, exist_ok=True)
    cells = [
        box.comic("klang", "KLANG!", "#DFF4FF", SKY, face_bottom="#FFFFFF", edge="#2E6FE8", seed=5, w=560, h=300),
        box.comic("zing", "ZING!", SUN, ORANGE, seed=9, w=460),
        box.comic("bam", "BAM!", SUN, CORAL, seed=3),
        box.comic("splash", "SPLASH!", "#BFF0FF", "#2E9AE8", face_bottom="#FFFFFF", edge="#1E6AB8", seed=21, w=640, h=320, tilt=-5.0),
        box.vs(), box.burst(), sword_icon(), shield_icon(), pennant(),
        figure("swing", "swing"), figure("chop", "chop"), figure("shield_up", "shield_up"), figure("shield_front", "shield_front"),
        figure("lean", "lean"), figure("jump", "jump"), figure("two_hands", "two_hands"), figure("arms_up", "arms_up"),
    ] + box.shapes() + stage_icons() + bits() + ha.cells()
    images = {c.name: c.image()[0] for c in cells}
    glyph_pieces, glyph_metrics = lt.cells()
    glyph_images = {g.name: Image.fromarray(g.image()[0], "RGBA") for g in glyph_pieces}
    images.update({name: np.asarray(im) for name, im in glyph_images.items()})
    images["logo"] = np.asarray(ha.logo(glyph_images, glyph_metrics))
    rects, height = pack(images, width=2048, pad=6)
    sheet = np.zeros((height, 2048, 4), np.uint8)
    for name, (x, y, w, h) in rects.items():
        sheet[y:y + h, x:x + w] = images[name]
    Image.fromarray(sheet, "RGBA").save(os.path.join(args.out, "sword_ui.png"), optimize=True)
    with open(os.path.join(args.out, "sword_ui.json"), "w", encoding="utf-8") as f:
        json.dump({"size": [2048, height], "sprites": [{"name": n, "rect": list(r)} for n, r in sorted(rects.items())],
                   "ppe": lt.PPE, "track": lt.TRACK, "space": lt.SPACE, "glyphs": glyph_metrics}, f, indent=1, ensure_ascii=False)
    print(f"  {len(rects)} pictures -> sword_ui.png (2048 x {height})")
    if args.preview:
        os.makedirs(OUT, exist_ok=True)
        a = sheet[..., 3:4].astype(np.float32) / 255
        bg = np.zeros((height, 2048, 3), np.float32) + np.array(hexc("#2A2F66"), np.float32) * 255
        Image.fromarray((sheet[..., :3] * a + bg * (1 - a)).astype(np.uint8)).save(os.path.join(OUT, "sheet.png"))


if __name__ == "__main__":
    main()
