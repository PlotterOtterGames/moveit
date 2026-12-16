"""Shpata!'s HUD pieces for the console polish (2026-11-25): a storybook knight's look instead of dark rounded panels.

Chosen from the acclaimed sword games' screens (Wii Sports Resort's Swordplay: almost nothing over the duel but the two
names and the rounds won, as flags; Switch Sports' Chambara: clean badges, the stage's edge readable at a glance; Zelda:
Skyward Sword's parchment-and-gold menus) and Tundu's house style (tools/dress/draw.py: smooth shapes 4x supersampled,
soft pillow shading, deep violet outlines), the brand's palette:

    crest, crest_back     a fighter's face in a ring of polished gold with rivets, on a disc in the fighter's colour
    ribbon_l/_m/_r        a banner ribbon for a name (three pieces: the middle stretches; white: the HUD tints it)
    flag_cloth, flag_pole, flag_empty   a round won: a swallowtail pennant on a little pole (the cloth tinted)
    board                 dark walnut with an iron frame and rivets (nine pieces): the bridge bar's backing
    plank, water          the bridge bar: one plank of the platform (24 drawn), the water under it
    medallion             the clock: a gold ring with twelve notches round a dark enamel face
    gauge_hilt, gauge_blade, gauge_fill, twinkle   the super's power: a sword whose blade fills with golden light
    crossed_swords        two swords crossed behind the round's call
    parchment, parch_frame  a sheet of old paper with an inked border (nine pieces): the map's and the results' cards
    seal                  a red wax seal with crossed swords (the results)
    duel_shield           a little heraldic shield (white: tinted): the climb's duels
    logo                  "SHPATA!" in the gold lettering, a sword through it
    heart                 Showdown's lives: a glossy coral heart (2026-12-08)

Units in a cell: half its smaller side (-1..1), y down. Used by tools/sword/art.py (it writes the sheet).
"""
import importlib.util
import math
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "dress"))
sys.path.insert(0, HERE)
from draw import Piece, blur, catmull, dilate, ellipse_pts, erode, hexc, pillow, rotate, star_pts  # noqa: E402
import style as st  # noqa: E402
import lettering as lt  # noqa: E402

WHITE = (1.0, 1.0, 1.0)
INK = lt.INK
GOLD = (1.0, 0.8, 0.3)
GOLD_DEEP = hexc("#8A5A12")
STEEL, STEEL_DARK, STEEL_LIGHT = hexc("#C9D3E2"), hexc("#7D879C"), hexc("#F2F6FF")
WALNUT, WALNUT_DARK, WALNUT_LIGHT = hexc("#7A4A2A"), hexc("#4E2C18"), hexc("#A26A40")
PLANK, PLANK_DARK = hexc("#D09458"), hexc("#9A6232")
IRON, IRON_DARK = hexc("#5A6072"), hexc("#2E3242")
PAPER, PAPER_DARK, PAPER_EDGE = hexc("#F6E7C4"), hexc("#E2C994"), hexc("#B98A50")
INKLINE = hexc("#6A4428")
WAX, WAX_DARK = hexc("#C8322E"), hexc("#7E1A1C")
LEATHER = hexc("#6A3A20")
NAVY = hexc("#1C2352")


def cell(name, w, h=None):
    h = h or w
    return Piece(name, w, h, (w / 2, h / 2), min(w, h) / 2)


def arc(cx, cy, r, a0, a1, n=24, ry=None):
    ry = ry if ry is not None else r
    return [(cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * ry) for a in np.linspace(a0, a1, n)]


def rounded(hw, hh, r, n=8, cx=0.0, cy=0.0):
    pts = []
    for (x, y), a0 in (((hw - r, -hh + r), -90), ((hw - r, hh - r), 0), ((-hw + r, hh - r), 90), ((-hw + r, -hh + r), 180)):
        pts += arc(cx + x, cy + y, r, a0, a0 + 90, n)
    return pts


def gold(p, m, radius=0.06, line=0.012, spec=0.75, shininess=22):
    """Polished gold over a mask (a dome's light, a bright highlight, a deep line)."""
    return st.solid(p, m, GOLD, form=st.dome(p, m, radius), spec=spec, shininess=shininess, line=line, line_color=GOLD_DEEP)


def metal(p, m, colour, radius=0.05, line=0.01, spec=0.8, shininess=28):
    return st.solid(p, m, colour, form=st.dome(p, m, radius), spec=spec, shininess=shininess, line=line, line_color=st.deeper(colour, 0.5))


def grain(p, mask, colour, amount=0.08, scale=9.0, seed=1, angle=0.0):
    """Wood grain over a mask: soft darker streaks along the board."""
    xs, ys = p.grid()
    c, s = math.cos(angle), math.sin(angle)
    u, v = xs * c + ys * s, -xs * s + ys * c
    rng = np.random.default_rng(seed)
    ph = rng.uniform(0, 6.28, 3)
    wave = np.sin(v * scale * 3.1 + 1.6 * np.sin(u * 2.3 + ph[0]) + ph[1]) * 0.5 + 0.5
    wave = wave ** 6 + 0.35 * (np.sin(v * scale * 9.7 + 0.8 * np.sin(u * 5.1 + ph[2])) * 0.5 + 0.5) ** 8
    shade = np.clip(1 - amount * wave, 0, 1)[..., None] * np.asarray(colour, np.float32)
    p.paint(mask * 0.85, color=shade)


def noise2(p, scale, seed):
    """Smooth value noise 0..1 over the piece (a few octaves), for paper and wax."""
    rng = np.random.default_rng(seed)
    out = np.zeros((p.H, p.W), np.float32)
    amp, total = 1.0, 0.0
    for o in range(4):
        n = max(2, int(scale * (2 ** o)))
        g = rng.random((n + 1, n + 1)).astype(np.float32)
        img = Image.fromarray((g * 255).astype(np.uint8), "L").resize((p.W, p.H), Image.BICUBIC)
        out += amp * np.asarray(img, np.float32) / 255
        total += amp
        amp *= 0.5
    return out / total


def shadow_under(p, m, dy=0.05, dx=0.02, soft=0.05, alpha=0.4):
    s = blur(np.roll(np.roll(m, int(p.units(dy)), 0), int(p.units(dx)), 1), p.units(soft))
    p.paint(s, color=(0.06, 0.03, 0.08), alpha=alpha, under=True)


def twinkle_star(p, cx, cy, r, colour=WHITE, alpha=1.0):
    st.sparkle_star(p, cx, cy, r, color=colour, alpha=alpha)


# ---------------------------------------------------------------------------------------------------- the plates

def crest():
    """A fighter's face's frame: a ring of polished gold, eight rivets, a fine inner rim (the face sits in the hole)."""
    p = cell("crest", 256)
    outer = p.mask(ellipse_pts(0, 0, 0.97, 0.97, 96))
    hole = p.mask(ellipse_pts(0, 0, 0.77, 0.77, 96))
    ring = np.clip(outer - hole, 0, 1)
    p.paint(dilate(ring, p.units(0.035)), color=INK)
    gold(p, ring, radius=0.1, line=0.0)
    # an engraved line round the middle of the band
    groove = np.clip(p.mask(ellipse_pts(0, 0, 0.885, 0.885, 96)) - p.mask(ellipse_pts(0, 0, 0.865, 0.865, 96)), 0, 1)
    p.paint(groove, color=GOLD_DEEP, alpha=0.55)
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        x, y = math.cos(a) * 0.875, math.sin(a) * 0.875
        rv = p.mask(ellipse_pts(x, y, 0.055, 0.055, 20))
        p.paint(dilate(rv, p.units(0.012)), color=GOLD_DEEP, alpha=0.8)
        gold(p, rv, radius=0.04, line=0.0, spec=0.9)
    # the hole's rim: a thin dark line (the face sits behind the ring)
    rim = np.clip(dilate(hole, p.units(0.02)) - hole, 0, 1)
    p.paint(rim, color=INK, alpha=0.9)
    # the top's highlight
    p.paint(blur(p.mask(arc(0, 0, 0.93, 200, 290, 24) + arc(0, 0, 0.82, 290, 200, 24)), p.units(0.02)), color=WHITE, alpha=0.35)
    return p


def crest_back():
    """The disc behind a face (white: the HUD gives it the fighter's colour): lighter in the middle, a shade under the
    ring's top edge."""
    p = cell("crest_back", 256)
    m = p.mask(ellipse_pts(0, 0, 0.8, 0.8, 96))
    X, Y = p.grid()
    r = np.sqrt(X ** 2 + (Y + 0.15) ** 2)
    g = np.clip(1.0 - 0.28 * np.clip(r / 0.8, 0, 1) ** 1.6, 0, 1)
    top = np.clip(1.0 - np.clip((Y + 0.8) / 0.25, 0, 1), 0, 1) * 0.18
    p.paint(m, grey=np.clip(g - top, 0, 1))
    return p


def ribbon_pieces():
    """A banner ribbon: its left end (the band folding back into a swallowtail behind), its middle (stretched), its right
    end. White and greys: the HUD tints it."""
    h = 104
    out = []
    band_top, band_bot = -0.6, 0.6

    def band_shade(p, m):
        X, Y = p.grid()
        g = 0.97 - 0.12 * np.clip((Y - band_top) / (band_bot - band_top), 0, 1)
        p.paint(m, grey=g)
        # a hem along both edges
        for y in (band_top + 0.14, band_bot - 0.14):
            p.paint(m * (np.abs(Y - y) < 0.022).astype(np.float32), grey=0.78)

    mid = Piece("ribbon_m", 64, h, (32, h / 2), h / 2)
    m = mid.mask([(-0.8, band_top), (0.8, band_top), (0.8, band_bot), (-0.8, band_bot)])
    X, Y = mid.grid()
    edge = ((np.abs(Y - band_top) < 0.05) | (np.abs(Y - band_bot) < 0.05)).astype(np.float32)
    mid.paint(m, grey=0.9)
    band_shade(mid, m)
    mid.paint(m * edge, color=INK)
    out.append(mid)
    for side in ("l", "r"):
        s = -1 if side == "l" else 1
        p = Piece(f"ribbon_{side}", 160, h, (80 if side == "l" else 80, h / 2), h / 2)
        # the tail behind: lower, darker, its end cut in a V
        tail = [(s * 0.15, -0.38), (s * 1.48, -0.38), (s * 1.12, 0.24), (s * 1.48, 0.86), (s * 0.15, 0.86)]
        tm = p.mask(tail)
        p.paint(dilate(tm, p.units(0.05)), color=INK)
        p.paint(tm, grey=0.62)
        X, Y = p.grid()
        p.paint(tm * np.clip((Y - 0.2) / 0.7, 0, 1), grey=0.5, alpha=0.6)
        # the fold where the band turns under (a dark little triangle)
        fold = [(s * 0.62, band_bot), (s * 0.15, band_bot), (s * 0.15, 0.86)]
        fm = p.mask(fold)
        p.paint(dilate(fm, p.units(0.04)), color=INK)
        p.paint(fm, grey=0.36)
        # the band's end (from the middle piece's edge to here)
        bm = p.mask([(-s * 1.62, band_top), (s * 0.62, band_top), (s * 0.62, band_bot), (-s * 1.62, band_bot)])
        outline = np.clip(dilate(bm, p.units(0.05)) - bm, 0, 1)
        # no outline where it continues into the middle piece
        outline *= (X * s > -1.5).astype(np.float32)
        p.paint(outline, color=INK)
        band_shade(p, bm)
        p.paint(bm * np.clip(1 - np.abs(X - s * 0.62) / 0.12, 0, 1), grey=0.7, alpha=0.5)
        out.append(p)
    return out


def flag_cloth(name="flag_cloth", empty=False):
    """A round won: a swallowtail pennant flying right from a pole at its left (the cloth only; white: tinted)."""
    p = Piece(name, 160, 144, (24, 52), 52)
    pts = catmull([(0.0, -0.78), (0.9, -0.62), (1.9, -0.6), (2.5, -0.5), (1.95, -0.05), (2.42, 0.42), (1.6, 0.36),
                   (0.8, 0.46), (0.0, 0.62)], False, 10)
    pts = [(0.0, -0.78)] + pts + [(0.0, 0.62)]
    m = p.mask(pts)
    if empty:
        ring = np.clip(dilate(m, p.units(0.07)) - erode(m, p.units(0.03)), 0, 1)
        p.paint(ring, grey=1.0)
        return p
    p.paint(dilate(m, p.units(0.07)), color=INK)
    X, Y = p.grid()
    # folds: the cloth waving (bands of light and shade along it)
    wave = 0.5 + 0.5 * np.sin(X * 3.2 - 0.6)
    g = 0.78 + 0.2 * wave - 0.06 * np.clip((Y + 0.2), 0, 1)
    p.paint(m, grey=np.clip(g, 0, 1))
    # a star on it, a little lighter (embroidered)
    sm = p.mask(star_pts(0.82, -0.08, 0.3, inner=0.45))
    p.paint(dilate(sm, p.units(0.02)) * m, grey=0.62)
    p.paint(sm * m, grey=1.0)
    return p


def flag_pole():
    """The flag's little pole: turned wood, a gold ball on top (fixed colours; same frame as flag_cloth)."""
    p = Piece("flag_pole", 160, 144, (24, 52), 52)
    pole = p.line_mask([(-0.06, -0.9), (-0.06, 1.7)], 0.14)
    p.paint(dilate(pole, p.units(0.04)), color=INK)
    st.solid(p, pole, hexc("#8A5A34"), form=st.dome(p, pole, 0.06), line=0.0)
    ball = p.mask(ellipse_pts(-0.06, -0.96, 0.17, 0.17, 32))
    p.paint(dilate(ball, p.units(0.04)), color=INK)
    gold(p, ball, radius=0.12, line=0.0, spec=0.95)
    return p


def board():
    """Dark walnut with a bevel, an iron frame inside its edge, a rivet in each corner (nine pieces, 48 px corners)."""
    p = cell("board", 256)
    outer = p.mask(rounded(0.98, 0.98, 0.3))
    shadow_under(p, outer, dy=0.04, soft=0.04, alpha=0.5)
    p.paint(dilate(outer, p.units(0.025)), color=INK)
    st.solid(p, outer, WALNUT, form=st.dome(p, outer, 0.08), line=0.0)
    grain(p, outer, WALNUT, 0.12, scale=4, seed=3)
    inner = p.mask(rounded(0.8, 0.8, 0.16))
    p.paint(dilate(inner, p.units(0.03)), color=WALNUT_DARK, alpha=0.8)
    st.solid(p, inner, hexc("#5E3820"), form=st.dome(p, inner, 0.05), line=0.0)
    grain(p, inner, hexc("#5E3820"), 0.1, scale=5, seed=4)
    # iron corner brackets with rivets
    for sx in (-1, 1):
        for sy in (-1, 1):
            br = p.mask([(sx * 0.98, sy * 0.62), (sx * 0.98, sy * 0.98), (sx * 0.62, sy * 0.98), (sx * 0.62, sy * 0.86),
                         (sx * 0.86, sy * 0.86), (sx * 0.86, sy * 0.62)]) * outer
            metal(p, br, IRON, radius=0.03, line=0.008)
            rv = p.mask(ellipse_pts(sx * 0.8, sy * 0.8, 0.06, 0.06, 20))
            metal(p, rv, hexc("#B9C0D0"), radius=0.05, line=0.008, spec=0.9)
    return p


def plank():
    """One plank of the bridge bar, seen from above (across the bar): planed wood, its ends a little darker, two nails."""
    p = Piece("plank", 40, 96, (20, 48), 20)
    m = p.mask(rounded(0.86, 2.2, 0.25))
    p.paint(dilate(m, p.units(0.12)), color=INK)
    st.solid(p, m, PLANK, form=st.dome(p, m, 0.25), line=0.0)
    grain(p, m, PLANK, 0.12, scale=2.2, seed=7, angle=math.pi / 2)
    X, Y = p.grid()
    p.paint(m * np.clip((np.abs(Y) - 1.6) / 0.6, 0, 1), color=PLANK_DARK, alpha=0.5)
    for y in (-1.6, 1.6):
        nail = p.mask(ellipse_pts(0, y, 0.2, 0.2, 12))
        p.paint(nail, color=hexc("#3A3040"))
    return p


def water():
    """The water under the bridge bar (stretches along: soft bands, a light top edge)."""
    p = Piece("water", 64, 64, (32, 32), 32)
    m = p.mask(rounded(0.98, 0.92, 0.3))
    X, Y = p.grid()
    deep, top = np.asarray(hexc("#1E6AB8"), np.float32), np.asarray(hexc("#4FC4F4"), np.float32)
    t = np.clip((Y + 0.9) / 1.8, 0, 1)[..., None]
    p.paint(m, color=top * (1 - t) + deep * t)
    p.paint(m * (np.abs(Y + 0.62) < 0.08), color=hexc("#CFF4FF"), alpha=0.8)
    p.paint(m * (np.abs(Y - 0.15) < 0.05), color=hexc("#9FE4FF"), alpha=0.45)
    return p


def medallion():
    """The clock's medallion: a gold ring with twelve notches round a dark enamel face, a shine across its top."""
    p = cell("medallion", 224)
    outer = p.mask(ellipse_pts(0, 0, 0.97, 0.97, 96))
    shadow_under(p, outer, dy=0.05, soft=0.05, alpha=0.5)
    p.paint(dilate(outer, p.units(0.03)), color=INK)
    face = p.mask(ellipse_pts(0, 0, 0.74, 0.74, 96))
    ring = np.clip(outer - face, 0, 1)
    gold(p, ring, radius=0.12, line=0.0)
    for k in range(12):
        a = math.radians(30 * k - 90)
        notch = p.line_mask([(math.cos(a) * 0.8, math.sin(a) * 0.8), (math.cos(a) * 0.92, math.sin(a) * 0.92)], 0.05 if k % 3 else 0.08)
        p.paint(notch * ring, color=GOLD_DEEP, alpha=0.75)
    p.paint(dilate(face, p.units(0.02)) - face, color=INK)
    st.solid(p, face, NAVY, form=st.dome(p, face, 0.2), spec=0.4, shininess=12, line=0.0)
    p.paint(blur(p.mask(ellipse_pts(-0.1, -0.42, 0.5, 0.2, 40)), p.units(0.04)) * face, color=WHITE, alpha=0.18)
    return p


def gauge_pieces():
    """The super's power: a sword lying along the bottom (its hilt at the left), its blade empty steel, filling with
    golden light. Three pictures in one frame of reference: the hilt, the blade, the blade's light."""
    out = []
    W, H = 128, 112                        # the hilt's cell
    hilt = Piece("gauge_hilt", W, H, (W / 2, H / 2), H / 2)
    # the pommel, the leather grip, the crossguard (curling ends), a gem
    grip = hilt.mask(rounded(0.62, 0.17, 0.12, cx=-0.2))
    hilt.paint(dilate(grip, hilt.units(0.05)), color=INK)
    st.solid(hilt, grip, LEATHER, form=st.dome(hilt, grip, 0.12), line=0.0)
    X, Y = hilt.grid()
    wraps = (np.sin((X - Y * 0.6) * 22.0) > 0.55).astype(np.float32) * grip
    hilt.paint(wraps, color=st.deeper(LEATHER, 0.6), alpha=0.7)
    pommel = hilt.mask(ellipse_pts(-0.92, 0.0, 0.26, 0.26, 32))
    hilt.paint(dilate(pommel, hilt.units(0.05)), color=INK)
    gold(hilt, pommel, radius=0.18)
    st.gem(hilt, -0.92, 0.0, 0.11, hexc("#E8403A"))
    guard = catmull([(0.42, -0.86), (0.66, -0.95), (0.62, -0.6), (0.62, 0.6), (0.66, 0.95), (0.42, 0.86), (0.48, 0.5), (0.48, -0.5)], True, 8)
    gm = hilt.mask(guard)
    hilt.paint(dilate(gm, hilt.units(0.05)), color=INK)
    gold(hilt, gm, radius=0.1)
    st.gem(hilt, 0.56, 0.0, 0.1, hexc("#31C6F4"))
    out.append(hilt)
    BW, BH = 640, 112                      # the blade's cell: x 0 = the guard's edge
    for name in ("gauge_blade", "gauge_fill"):
        p = Piece(name, BW, BH, (8, BH / 2), BH / 2)
        length = (BW - 20) / (BH / 2)
        pts = [(0.0, -0.36), (length - 1.2, -0.3), (length, 0.0), (length - 1.2, 0.3), (0.0, 0.36)]
        m = p.mask(pts)
        X, Y = p.grid()
        if name == "gauge_blade":
            p.paint(dilate(m, p.units(0.07)), color=INK)
            st.solid(p, m, hexc("#3C4560"), form=st.dome(p, m, 0.1), spec=0.5, shininess=18, line=0.0)
            fuller = p.line_mask([(0.25, 0.0), (length - 1.8, 0.0)], 0.09)
            p.paint(fuller, color=hexc("#283048"), alpha=0.9)
            p.paint(m * (Y < -0.18).astype(np.float32), color=hexc("#5C6888"), alpha=0.7)
        else:
            glow = blur(dilate(m, p.units(0.1)), p.units(0.08))
            p.paint(glow, color=hexc("#FFD24A"), alpha=0.55)
            core = np.clip(1 - np.abs(Y) / 0.36, 0, 1)
            col = np.asarray(hexc("#FFB52E"), np.float32) * (1 - core[..., None]) + np.asarray(hexc("#FFFBE0"), np.float32) * core[..., None]
            p.paint(m, color=col)
            fuller = p.line_mask([(0.25, 0.0), (length - 1.8, 0.0)], 0.07)
            p.paint(fuller, color=WHITE, alpha=0.9)
        out.append(p)
    tw = cell("twinkle", 96)
    twinkle_star(tw, 0, 0, 0.9)
    out.append(tw)
    return out


def sword_shape(p, base, tip, width, guard_w, colour_blade=STEEL, gem=None):
    """A sword from its pommel `base` to its `tip` (cell units), drawn into p: the blade with a shine, the guard, the
    grip, the pommel."""
    bx, by = base
    tx, ty = tip
    L = math.hypot(tx - bx, ty - by)
    ux, uy = (tx - bx) / L, (ty - by) / L
    nx, ny = -uy, ux

    def at(t, s):
        return (bx + ux * t + nx * s, by + uy * t + ny * s)
    g0 = L * 0.22
    blade = [at(g0, -width), at(L - width * 2.2, -width * 0.9), at(L, 0.0), at(L - width * 2.2, width * 0.9), at(g0, width)]
    m = p.mask(blade)
    p.paint(dilate(m, p.units(0.03)), color=INK)
    metal(p, m, colour_blade, radius=0.05, line=0.0, spec=0.95)
    half = p.mask([at(g0, 0.0), at(L - width * 2.2, 0.0), at(L, 0.0), at(L - width * 2.2, -width * 0.9), at(g0, -width)])
    p.paint(half * m, color=WHITE, alpha=0.35)
    p.paint(p.line_mask([at(g0 + 0.02, 0.0), at(L - width * 3.0, 0.0)], width * 0.28) * m, color=STEEL_DARK, alpha=0.6)
    guard = p.line_mask([at(g0, -guard_w), at(g0, guard_w)], width * 0.75)
    p.paint(dilate(guard, p.units(0.03)), color=INK)
    gold(p, guard, radius=0.04, line=0.0)
    grip = p.line_mask([at(L * 0.06, 0.0), at(g0 - 0.02, 0.0)], width * 0.85)
    p.paint(dilate(grip, p.units(0.03)), color=INK)
    st.solid(p, grip, LEATHER, form=st.dome(p, grip, 0.03), line=0.0)
    pm = p.mask(ellipse_pts(*at(L * 0.04, 0.0), width * 0.95, width * 0.95, 24))
    p.paint(dilate(pm, p.units(0.03)), color=INK)
    gold(p, pm, radius=0.05, line=0.0)
    if gem:
        st.gem(p, *at(g0, 0.0), width * 0.45, hexc(gem))
    return m


def crossed_swords():
    p = cell("crossed_swords", 512)
    shadow = np.zeros((p.H, p.W), np.float32)
    a = sword_shape(p, (-0.82, 0.82), (0.86, -0.86), 0.075, 0.24, gem="#E8403A")
    b = sword_shape(p, (0.82, 0.82), (-0.86, -0.86), 0.075, 0.24, gem="#31C6F4")
    shadow = np.maximum(a, b)
    shadow_under(p, dilate(shadow, p.units(0.03)), dy=0.04, soft=0.03, alpha=0.45)
    return p


def parchment():
    """Old paper (nine pieces, 64 px corners): cream, mottled, its edge browned and a little uneven, an inked double
    border with a curl in each corner."""
    p = cell("parchment", 256)
    rng = np.random.default_rng(5)
    pts = []
    for (x, y), a0 in (((0.82, -0.82), -90), ((0.82, 0.82), 0), ((-0.82, 0.82), 90), ((-0.82, -0.82), 180)):
        pts += arc(x, y, 0.15, a0, a0 + 90, 8)
    pts = [(x + rng.uniform(-0.006, 0.006), y + rng.uniform(-0.006, 0.006)) for x, y in pts]
    m = p.mask(pts)
    shadow_under(p, m, dy=0.035, soft=0.04, alpha=0.45)
    n = noise2(p, 3, 7)
    X, Y = p.grid()
    edge_d = np.minimum(0.97 - np.abs(X), 0.97 - np.abs(Y))
    burnt = np.clip(1 - edge_d / 0.16, 0, 1) ** 1.6
    base = np.asarray(PAPER, np.float32)
    dark = np.asarray(PAPER_DARK, np.float32)
    edge = np.asarray(PAPER_EDGE, np.float32)
    c = base * (1 - 0.35 * n[..., None]) + dark * (0.35 * n[..., None])
    c = c * (1 - burnt[..., None]) + edge * burnt[..., None]
    p.paint(m, color=np.clip(c, 0, 1))
    p.paint(np.clip(dilate(m, p.units(0.018)) - m, 0, 1), color=hexc("#7A5230"))
    # the inked border: a thick line and a thin one inside, a curl at each corner
    for inset, w in ((0.8, 0.022), (0.74, 0.01)):
        sq = rounded(inset, inset, 0.06)
        p.paint(p.line_mask(sq + sq[:1], w), color=INKLINE, alpha=0.75)
    for sx in (-1, 1):
        for sy in (-1, 1):
            curl = [(sx * (0.8 - 0.02 * k) + sx * 0.03 * math.cos(k * 0.6), sy * (0.8 - 0.02 * k) + sy * 0.03 * math.sin(k * 0.6)) for k in range(1)]
            cx, cy = sx * 0.69, sy * 0.69
            spiral = [(cx + sx * 0.08 * math.cos(t) * (1 - t / 9), cy + sy * 0.08 * math.sin(t) * (1 - t / 9)) for t in np.linspace(0, 6.5, 30)]
            p.paint(p.line_mask(spiral, 0.012), color=INKLINE, alpha=0.7)
            p.paint(p.circle_mask(cx + sx * 0.08, cy, 0.018), color=INKLINE, alpha=0.7)
    return p


def wood_tile():
    """A smaller wooden plaque (nine pieces, 40 px corners): the map's move cards and the rows' highlight."""
    p = cell("plaque", 192)
    m = p.mask(rounded(0.96, 0.96, 0.32))
    shadow_under(p, m, dy=0.04, soft=0.04, alpha=0.5)
    p.paint(dilate(m, p.units(0.03)), color=INK)
    st.solid(p, m, WALNUT_LIGHT, form=st.dome(p, m, 0.12), line=0.0)
    grain(p, m, WALNUT_LIGHT, 0.12, scale=5, seed=11)
    inner = p.mask(rounded(0.82, 0.82, 0.22))
    p.paint(np.clip(dilate(inner, p.units(0.02)) - inner, 0, 1), color=WALNUT_DARK, alpha=0.6)
    return p


def seal():
    p = cell("seal", 192)
    rng = np.random.default_rng(9)
    pts = [(math.cos(a) * r, math.sin(a) * r) for a, r in zip(np.linspace(0, 6.283, 22, endpoint=False), 0.9 + rng.uniform(-0.06, 0.05, 22))]
    m = p.mask(catmull(pts, True, 6))
    shadow_under(p, m, dy=0.06, soft=0.05, alpha=0.5)
    p.paint(dilate(m, p.units(0.03)), color=WAX_DARK)
    st.solid(p, m, WAX, form=st.dome(p, m, 0.25), spec=0.6, shininess=16, line=0.0)
    inner = p.mask(ellipse_pts(0, 0, 0.6, 0.6, 64))
    p.paint(np.clip(dilate(inner, p.units(0.035)) - inner, 0, 1), color=WAX_DARK, alpha=0.8)
    # two little swords pressed into the wax
    for s in (-1, 1):
        line = p.line_mask([(s * -0.32, 0.34), (s * 0.3, -0.34)], 0.07)
        guard = p.line_mask([(s * -0.24, 0.12), (s * -0.06, 0.28)], 0.06)
        p.paint(np.clip(line + guard, 0, 1), color=WAX_DARK, alpha=0.85)
        p.paint(np.roll(np.clip(line + guard, 0, 1), -int(p.units(0.02)), 0), color=hexc("#E8605A"), alpha=0.5)
    return p


def duel_shield():
    """A little heraldic shield (white: tinted): the climb's duels."""
    p = Piece("duel_shield", 96, 112, (48, 52), 48)
    pts = catmull([(-0.86, -0.92), (0.0, -0.8), (0.86, -0.92), (0.86, -0.1), (0.62, 0.62), (0.0, 1.12), (-0.62, 0.62),
                   (-0.86, -0.1)], True, 8, sharp=(0, 2))
    m = p.mask(pts)
    shadow_under(p, m, dy=0.05, soft=0.05, alpha=0.45)
    p.paint(dilate(m, p.units(0.09)), color=INK)
    rim = np.clip(m - erode(m, p.units(0.13)), 0, 1)
    p.paint(m, grey=0.94)
    p.paint(rim, grey=0.72)
    p.paint(m * np.clip(pillow(m, p.units(0.2)), 0, 1), grey=1.0, alpha=0.4)
    return p


def logo(glyph_images, metrics):
    """'SHPATA!' in the gold lettering, a sword across behind it, sparkles (as wide as the word needs)."""
    word = lt.word_image("SHPATA!", "gold", 210, glyph_images, metrics, bounce=0.03)
    W, H = word.width + 90, max(380, word.height + 120)
    p = Piece("logo", W, H, (W / 2, H / 2), H / 2)
    k = W / H
    # the sword behind (drawn into the piece first), from below the word's left end to above its right end
    sword_shape(p, (-k + 0.22, 0.6), (k - 0.12, -0.46), 0.1, 0.3, gem="#E8403A")
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas.alpha_composite(Image.fromarray(p.image()[0], "RGBA"))
    canvas.alpha_composite(word, ((W - word.width) // 2, (H - word.height) // 2 + 6))
    sp = Piece("logo_sparkles", W, H, (W / 2, H / 2), H / 2)
    for x, y, r in ((k - 0.14, -0.48, 0.2), (-k * 0.62, -0.78, 0.11), (k * 0.5, -0.84, 0.09), (0.15, 0.86, 0.08)):
        twinkle_star(sp, x, y, r)
    canvas.alpha_composite(Image.fromarray(sp.image()[0], "RGBA"))
    return canvas


def heart():
    """A heart (Showdown's lives, 2026-12-08): glossy coral red in an ink outline, a highlight (the HUD darkens a lost one)."""
    p = cell("heart", 128)
    pts = []
    for i in range(72):
        t = 2 * math.pi * i / 72
        x = 16 * math.sin(t) ** 3 / 17.5
        y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) / 17.5 + 0.06
        pts.append((x * 0.92, y * 0.92))
    m = p.mask(pts)
    shadow_under(p, m, dy=0.05, soft=0.05, alpha=0.45)
    p.paint(dilate(m, p.units(0.07)), color=INK)
    st.solid(p, m, hexc("#FF5A4E"), form=st.dome(p, m, 0.3), spec=0.7, shininess=18, line=0.0)
    p.paint(blur(p.mask(ellipse_pts(-0.4, -0.32, 0.17, 0.1, 24)), p.units(0.03)), color=WHITE, alpha=0.7)
    return p


def showdown_cells():
    """Showdown's pieces (2026-12-08): the hero's hearts."""
    return [heart()]


def cells():
    out = [crest(), crest_back(), flag_cloth(), flag_cloth("flag_empty", empty=True), flag_pole(), board(), plank(), water(),
           medallion(), crossed_swords(), parchment(), wood_tile(), seal(), duel_shield()]
    out += ribbon_pieces() + gauge_pieces()
    out += showdown_cells()
    return out
