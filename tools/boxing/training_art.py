"""Superboks!'s trainings' pictures (2026-12-07) for the HUD sheet, in tools/boxing/art.py's house style (smooth shapes
4x supersampled, pillow shading, plum outlines; the brand's palette). art.py adds them to boxing_ui.png:

    drill_dodge, drill_mitts, drill_bag   the three drills' round badges (a tennis ball whizzing, a focus mitt, the sandbag)
    medal_1 .. medal_4                   bronze, silver, gold, platinum medals on a ribbon
    ball                                 a tennis ball (dodging's hits left)
    hook, upper                          little figures throwing a hook and an uppercut (the mitts' prompts, the map's moves)

    motion-service-py/.venv/Scripts/python tools/boxing/training_art.py   (a preview of just these: tools/boxing/out/training.png)
"""
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))


def _badge(a, name, colour):
    p = a.cell(name, 192)
    p.shape(a.ellipse_pts(0, 0, 0.92, 0.92, 64), color=a.hexc(colour), outline=0.06, shade=0.3, shade_radius=0.4)
    return p


def _tennis(a, p, cx, cy, r):
    p.shape(a.ellipse_pts(cx, cy, r, r, 48), color=a.hexc("#D7F24A"), outline=0.05, shade=0.35, shade_radius=r * 0.5)
    inside = p.mask(a.ellipse_pts(cx, cy, r * 0.97, r * 0.97, 48))
    seams = np.maximum(p.line_mask(a.arc(cx - r * 1.32, cy, r * 0.92, -48, 48, 20), r * 0.13),
                       p.line_mask(a.arc(cx + r * 1.32, cy, r * 0.92, 132, 228, 20), r * 0.13))
    p.paint(seams * inside, color=a.WHITE)
    p.paint(p.mask(a.ellipse_pts(cx - r * 0.35, cy - r * 0.45, r * 0.28, r * 0.16, 20)), color=a.WHITE, alpha=0.7)


def drill_dodge(a):
    p = _badge(a, "drill_dodge", "#31C6F4")
    for y, l in ((-0.32, 0.55), (0.0, 0.75), (0.3, 0.5)):
        p.stroke([(-0.75, y), (-0.75 + l, y)], 0.07, color=a.WHITE, alpha=0.85)
    _tennis(a, p, 0.22, -0.02, 0.38)
    return p


def drill_mitts(a):
    p = _badge(a, "drill_mitts", "#FF5A4E")
    p.shape(a.rounded(0.4, 0.5, 0.36), color=a.hexc("#E8403A"), outline=0.06, shade=0.35, shade_radius=0.3)
    p.shape(a.ellipse_pts(0, -0.02, 0.32, 0.32, 48), color=a.WHITE, outline=0.03)
    p.shape(a.ellipse_pts(0, -0.02, 0.2, 0.2, 40), color=a.hexc("#E8403A"), outline=0.0)
    p.shape(a.ellipse_pts(0, -0.02, 0.08, 0.08, 24), color=a.WHITE, outline=0.0)
    p.paint(p.mask(a.ellipse_pts(-0.2, -0.36, 0.14, 0.06, 20)), color=a.WHITE, alpha=0.6)
    return p


def drill_bag(a):
    p = _badge(a, "drill_bag", "#2A1E5C")
    p.stroke([(0.0, -0.92), (0.0, -0.6)], 0.05, color=a.hexc("#B9BDCC"))
    for x in (-0.2, 0.2):
        p.stroke([(0.0, -0.62), (x, -0.5)], 0.035, color=a.hexc("#B9BDCC"))
    p.shape(a.rounded(0.3, 0.52, 0.18), color=a.hexc("#E8403A"), outline=0.06, shade=0.35, shade_radius=0.25)
    bag = p.mask(a.rounded(0.28, 0.5, 0.17))
    for y0, y1 in ((-0.52, -0.38), (-0.04, 0.05), (0.38, 0.54)):
        p.paint(bag * p.mask([(-0.4, y0), (0.4, y0), (0.4, y1), (-0.4, y1)]), color=a.hexc("#22202E"))
    p.shape(a.star_pts(-0.42, 0.1, 0.2, inner=0.45, points=6), color=a.hexc("#FFE15A"), outline=0.04)
    p.paint(p.mask(a.ellipse_pts(-0.1, -0.2, 0.06, 0.18, 16)), color=a.WHITE, alpha=0.45)
    return p


def medal(a, n, metal, dark, ribbon):
    p = a.cell(f"medal_{n}", 192)
    for side in (-1, 1):
        p.shape([(side * 0.12, -0.95), (side * 0.52, -0.95), (side * 0.3, -0.1), (side * 0.0, -0.1)], color=a.hexc(ribbon), outline=0.05)
    p.shape(a.ellipse_pts(0, 0.28, 0.6, 0.6, 64), color=a.hexc(metal), outline=0.07, shade=0.45, shade_radius=0.35)
    p.shape(a.ellipse_pts(0, 0.28, 0.46, 0.46, 56), color=a.hexc(dark), outline=0.0)
    p.shape(a.ellipse_pts(0, 0.28, 0.42, 0.42, 56), color=a.hexc(metal), outline=0.0, shade=0.3, shade_radius=0.2)
    p.shape(a.star_pts(0, 0.3, 0.3, inner=0.45), color=a.hexc(dark), outline=0.0)
    p.shape(a.star_pts(0, 0.27, 0.27, inner=0.45), color=a.hexc(metal), outline=0.0)
    p.paint(p.mask(a.ellipse_pts(-0.25, 0.0, 0.16, 0.07, 20)), color=a.WHITE, alpha=0.75)
    return p


def ball(a):
    p = a.cell("ball", 128)
    _tennis(a, p, 0, 0, 0.8)
    return p


def figure(a, name, arms):
    """Like art.py's figure(): a little white figure with red gloves (the HUD tints it), here throwing a hook (the right
    glove swung across at head height) or an uppercut (the right glove driven up under the chin), speed marks gold."""
    p = a.cell(name, 192)
    head = (0.0, -0.56)
    neck = (0.0, -0.34)
    hip = (0.0, 0.2)
    legs = [((-0.1, 0.2), (-0.2, 0.52), (-0.22, 0.86)), ((0.1, 0.2), (0.2, 0.52), (0.22, 0.86))]
    limbs = [(s, 0.13) for s in arms] + [(s, 0.15) for s in legs]
    body = np.zeros((p.H, p.W), np.float32)
    for pts, w in limbs:
        body = np.maximum(body, p.line_mask(list(pts), w))
    body = np.maximum(body, p.line_mask([neck, (0.0, 0.0), hip], 0.3))
    body = np.maximum(body, p.circle_mask(head[0], head[1], 0.2))
    gl = np.zeros_like(body)
    for fx, fy in [arm[-1] for arm in arms]:
        gl = np.maximum(gl, p.circle_mask(fx, fy, 0.11))
    ink = a.dilate(np.maximum(body, gl), p.units(0.07))
    p.paint(ink, color=a.INK)
    p.paint(body, color=a.WHITE)
    p.paint(gl, color=a.hexc(a.RED))
    return p


def cells(a):
    """The pictures, drawn with art.py's helpers (<a> = the art module)."""
    hook = figure(a, "hook", [((-0.14, -0.3), (-0.32, -0.1), (-0.12, -0.5)), ((0.14, -0.3), (0.6, -0.3), (0.42, -0.52))])
    hook.stroke(a.arc(0.5, -0.4, 0.3, -150, -40, 16), 0.05, color=a.hexc(a.SUN))
    hook.stroke(a.arc(0.5, -0.4, 0.42, -140, -50, 16), 0.04, color=a.hexc(a.SUN))
    upper = figure(a, "upper", [((-0.14, -0.3), (-0.32, -0.1), (-0.12, -0.5)), ((0.14, -0.3), (0.42, -0.02), (0.46, -0.5))])
    for x in (0.68, 0.78):
        upper.stroke([(x, -0.1), (x, -0.55)], 0.05, color=a.hexc(a.SUN))
    return [drill_dodge(a), drill_mitts(a), drill_bag(a),
            medal(a, 1, "#D9925A", "#9C5A2C", "#FF5A4E"), medal(a, 2, "#DDE3EE", "#9AA3B8", "#31C6F4"),
            medal(a, 3, "#FFC93C", "#C9922A", "#E8403A"), medal(a, 4, "#BFF4FF", "#5FB8D8", "#7B4FB5"),
            ball(a), hook, upper]


if __name__ == "__main__":
    sys.path.insert(0, HERE)
    import art as a  # noqa: E402
    pieces = cells(a)
    images = {c.name: c.image()[0] for c in pieces}
    rects, height = a.pack(images, width=1024)
    sheet = np.zeros((height, 1024, 4), np.uint8)
    for name, (x, y, w, h) in rects.items():
        sheet[y:y + h, x:x + w] = images[name]
    al = sheet[..., 3:4].astype(np.float32) / 255
    bg = np.zeros((height, 1024, 3), np.float32) + np.array(a.hexc("#2A2F66"), np.float32) * 255
    os.makedirs(a.OUT, exist_ok=True)
    Image.fromarray((sheet[..., :3] * al + bg * (1 - al)).astype(np.uint8)).save(os.path.join(a.OUT, "training.png"))
    print("  preview -> tools/boxing/out/training.png:", ", ".join(sorted(rects)))
