"""Volejboll!'s beach (2026-12-25): a small summer beach round one court. In front the sea with a headland across the bay, behind it a dune with palms and
a few houses, along the court people on their towels who watch the ball. Everything is a cage with paint on it (art/vrapo/vk.py), its light worked out
once (art/vrapo/bake.py): the game has no lamp. What lies on the sand (shade, how trodden it is) is one picture, volley_ground.png.

    art/volley/run.sh --beach --preview       a look from the game's own cameras (previews/beach_*.png)
    art/volley/run.sh --beach --export        Beach.fbx and volley_ground.png into the game

Unity's axes, metres as drawn. The team one plays with stands at -z and looks along +z, at the sea."""
import math
import os
import random

import bpy
import numpy as np
from mathutils import Matrix, Vector

import kit
import vk
import bake
import plants
import valley
import look
from bake import Mesh, Piece
from vk import Cage, mix, ramp, rgb, spot
from kit import COURT_X, COURT_Z, NET, smooth as S

UP = Vector((0, 1, 0))
way = plants.way
SEA = -0.34                     # the water's height
GROUND = (-22.0, 22.0, -22.0, 22.0)      # the picture of the ground: x0, x1, z0, z1
MAP = 768
vk.COLOURS.update({"Wood": "#C99463", "Cream": "#FFF6E3", "Coral": "#F4685A", "Sun": "#FFC93C", "Teal": "#35BDB2", "Sky": "#58B4EE", "Navy": "#2F4B86", "Straw": "#E6BE74", "Roof": "#E0805A", "Wall": "#FFF4E2",
                   "Ink": "#2A2430", "Tape": "#2D7BE0", "Leaf": "#6CB552", "Steel": "#DDE4EA"})
vk.RAMPS.update({"palmbark": [(0.0, "#94693F"), (0.5, "#BF9360"), (1.0, "#DDB988")], "straw": [(0.0, "#A9743F"), (0.5, "#D9A65B"), (1.0, "#F4D58C")], "dune": [(0.0, "#5E8A4A"), (0.45, "#93B457"), (1.0, "#DCDD86")],
                 "stone": [(0.0, "#8B7B76"), (0.5, "#BFAE9D"), (1.0, "#F1E6D2")], "wood": [(0.0, "#7E5136"), (0.5, "#B37B4C"), (1.0, "#DBA873")]})
HOUR = dict(sky="#B3C3E6", sun="#FFDDA6", haze="#E9F1F2", far="#C9E4F2", top="#4FA9EC")
SAND, TROD = "#F6D39A", "#EBBF82"


def shore(x):
    """Where the water begins (z), along the beach."""
    return 18.0 + 0.055 * x + 1.1 * math.sin(x * 0.115 + 0.6) + 0.35 * math.sin(x * 0.31)


def height(x, z):
    """The sand: level where they play, rising to a dune behind, going down into the water ahead."""
    r = max(abs(x) / 5.6, abs(z) / 8.6)
    y = 0.0
    if z > 9:
        d = shore(x) - z
        y -= S(9.0, 0.0, d) * 0.30 + max(0.0, -d) * 0.10
    out = S(1.0, 2.1, r)
    y += out * 0.10 * spot((x, 0, z), 0.22, 4) * (S(1.0, 7.0, shore(x) - z))
    y += S(-13.0, -27.0, z) * (2.3 + 0.7 * spot((x, 0, z), 0.09, 7)) + S(-14, -20, z) * 0.18 * spot((x, 0, z), 0.4, 2)
    y += S(15.0, 34.0, abs(x)) * (1.3 + 0.8 * spot((x, 0, z), 0.08, 9)) * S(1.0, 10.0, shore(x) - z)
    return y


# ---- things of the beach

def box(p, at, size, mat, turn=0.0, lean=0.0, bevel=0.02):
    """A board: its edges a little rounded."""
    m = Matrix.Rotation(math.radians(turn), 3, "Y") @ Matrix.Rotation(math.radians(lean), 3, "X")
    x, y, z = (v / 2 for v in size)
    b = min(bevel, x * 0.6, y * 0.6, z * 0.6)
    rows = []
    for yy, k in ((-y, b), (-y + b, 0), (y - b, 0), (y, b)):
        ring = [(-x + k + b, -z + k), (x - k - b, -z + k), (x - k, -z + k + b), (x - k, z - k - b), (x - k - b, z - k), (-x + k + b, z - k), (-x + k, z - k - b), (-x + k, -z + k + b)]
        rows.append([tuple(Vector(at) + m @ Vector((a, yy, c))) for a, c in ring])
    return p.rows(rows, mat, paint=(lambda q, n, i, j: mix(rgb(vk.COLOURS[mat]), "#FFFFFF" if n.y > 0.5 else "#7A5A58", 0.10 if n.y > 0.5 else 0.10)) if mat == "Painted" else None)


def parasol(name, a, b="#FFF6E3", tilt=10, r=1.35, h=2.25):
    """A striped shade on a pole, a little tilted, its edge hanging in scallops."""
    p = Cage(name)
    t = Matrix.Rotation(math.radians(tilt), 3, "Z")
    pt = lambda x, y, z: tuple(t @ Vector((x, y, z)))
    p.tube([pt(0, -0.35, 0), pt(0, h * 0.5, 0), pt(0, h + 0.10, 0)], 0.030, "Cream", around=7)
    n, seg = 8, 3
    rows = [[pt(0, h + 0.02, 0)]]
    for k, (f, y) in enumerate(((0.28, -0.035), (0.62, -0.17), (1.0, -0.42), (1.005, -0.56))):
        row = []
        for j in range(n * seg):
            u = 2 * math.pi * j / (n * seg)
            sag = (1 - 0.045 * math.sin(math.pi * (j % seg) / seg) * f)
            hang = -0.055 * math.sin(math.pi * ((j % seg) / seg)) if k == 3 else 0
            row.append(pt(math.cos(u) * r * f * sag, h + y + hang, math.sin(u) * r * f * sag))
        rows.append(row)
    colour = lambda j: rgb(a) if (j // seg) % 2 == 0 else rgb(b)
    # one side after the other, each stripe with corners of its own (a hard edge between the colours)
    for g in range(n):
        for s_ in (1, -1):
            part = [[rows[0][0]]] + [[r_[(g * seg + j) % (n * seg)] for j in range(seg + 1)] for r_ in rows[1:]]
            if s_ < 0:
                part = [[tuple(Vector(q) - Vector(t @ UP) * 0.012) for q in r_] for r_ in part]
            c = colour(g * seg)
            p.rows(part, around=False, cap0=False, cap1=False, out=(lambda m, s_=s_: vk.U(t @ UP) * s_), paint=lambda q, nn, i, j, c=c, s_=s_: mix(c, "#FFFFFF", 0.10) if s_ > 0 else mix(c, "#B0707A", 0.30), sway=lambda q, nn, i, j: 0.25 if i == 4 else 0.0)
    p.egg(pt(0, h + 0.09, 0), (0.05, 0.06, 0.05), "Cream", around=8, along=5)
    return p.finish(0)


def towel(name, a, b, w=0.85, l=1.75):
    p = Cage(name)
    n = 7
    for k in range(n):
        z0, z1 = -l / 2 + l * k / n, -l / 2 + l * (k + 1) / n
        c = rgb(a) if k % 2 == 0 else rgb(b)
        y = lambda x, z: 0.028 + 0.010 * spot((x * 2, 0, z * 2), 1.0, len(name))
        rows = [[(-w / 2, -0.03, z), (-w / 2, y(-1, z), z), (0, y(0, z) + 0.004, z), (w / 2, y(1, z), z), (w / 2, -0.03, z)] for z in (z0, z1)]
        p.rows(rows, around=False, cap0=False, cap1=False, out=lambda m: vk.U(UP), paint=lambda q, nn, i, j, c=c: c)
    return p.finish(0)


def chair():
    """The umpire's: a ladder with a seat, its rail where the hands go."""
    p = Cage("Chair")
    w = lambda q, n, i, j: ramp("wood", 0.35 + 0.30 * q.y / 1.9 + 0.12 * spot(q, 3, 5))
    for sx in (-1, 1):
        p.tube([(sx * 0.46, -0.3, -0.55), (sx * 0.30, 1.42, -0.20)], 0.040, around=7, paint=w)
        p.tube([(sx * 0.46, -0.3, 0.55), (sx * 0.30, 1.42, 0.24), (sx * 0.28, 2.10, 0.30)], 0.040, around=7, paint=w)
        p.tube([(sx * 0.33, 1.66, -0.22), (sx * 0.32, 1.68, 0.27)], 0.032, around=7, paint=w)
        p.tube([(sx * 0.31, 1.35, -0.21), (sx * 0.33, 1.67, -0.21)], 0.028, around=6, paint=w)
    for k in range(4):
        t = (k + 0.6) / 4.6
        x, z = 0.46 - 0.16 * (0.3 + 1.42 * t) / 1.72, -0.55 + 0.35 * (0.3 + 1.42 * t) / 1.72
        p.tube([(-x, 1.42 * t, z), (x, 1.42 * t, z)], 0.028, around=6, paint=w)
    for k in range(4):
        z = -0.22 + 0.145 * k
        p.tube([(-0.33, 1.40, z), (0.33, 1.40, z)], 0.045, around=7, squash=[0.55, 0.55], paint=w)
    for y in (1.80, 1.98):
        p.tube([(-0.30, y, 0.29), (0.30, y, 0.29)], 0.050, around=7, squash=[1, 1], paint=lambda q, n, i, j: rgb("#F4685A"))
    return p.finish(0)


def post():
    """A net post in its soft padding."""
    p = Cage("Post")
    p.tube([(0, -0.3, 0), (0, 0.10, 0)], 0.040, "Steel", around=8)
    c = lambda q, n, i, j: mix("#F4685A", "#FF9A86", max(0.0, n.y) * 0.4 + 0.10 * (q.y / 1.5))
    p.tube([(0, 0.04, 0), (0, 0.06, 0), (0, 0.10, 0), (0, 1.32, 0), (0, 1.37, 0), (0, 1.39, 0)], [0.060, 0.088, 0.098, 0.098, 0.088, 0.060], around=14, paint=c)
    p.tube([(0, 1.36, 0), (0, 1.60, 0)], 0.034, "Steel", around=8)
    p.egg((0, 1.61, 0), (0.042, 0.030, 0.042), "Steel", around=8, along=5)
    for y in (0.42, 0.92):
        p.tube([(0, y - 0.022, 0), (0, y + 0.022, 0)], 0.101, "Cream", around=14, caps=False)
    return p.finish(0)


def kiosk():
    """A little beach bar: boards, a counter, a straw roof."""
    p = Cage("Kiosk")
    W, D, H = 3.0, 2.2, 2.15
    boards = 10
    plank = lambda k: (lambda q, n, i, j: mix(ramp("wood", 0.62 + 0.10 * (k % 3)), "#FFE9C4", 0.25))
    for k in range(boards):
        x = -W / 2 + W * (k + 0.5) / boards
        for z, y1 in ((-D / 2, 1.0), (D / 2, H)):
            a = W / boards / 2 * 0.95
            p.rows([[(x - a, y, z - 0.04), (x + a, y, z - 0.04), (x + a, y, z + 0.04), (x - a, y, z + 0.04)] for y in (-0.3, y1)], paint=plank(k))
    for k in range(7):
        z = -D / 2 + D * (k + 0.5) / 7
        for x in (-W / 2, W / 2):
            a = D / 7 / 2 * 0.95
            p.rows([[(x - 0.04, y, z - a), (x + 0.04, y, z - a), (x + 0.04, y, z + a), (x - 0.04, y, z + a)] for y in (-0.3, H if x > 0 or k > 3 else 1.0)], paint=plank(k + 1))
    for x in (-W / 2, W / 2):
        p.tube([(x, -0.3, -D / 2), (x, H + 0.05, -D / 2)], 0.06, around=7, paint=lambda q, n, i, j: ramp("wood", 0.4))
    box(p, (0, 1.05, -D / 2 - 0.10), (W + 0.30, 0.07, 0.55), "Cream")
    box(p, (0, 1.10, 0.75), (W - 0.2, 1.9, 0.06), "Teal")
    for k in range(5):
        p.egg((-1.0 + 0.5 * k, 1.20, -D / 2 - 0.05), (0.085, 0.12, 0.085), ("Coral", "Sun", "Sky", "Sun", "Coral")[k], around=8, along=5)
    # the roof: two rows of straw
    for k, (y, r0, r1) in enumerate(((H - 0.20, 2.45, 1.45), (H + 0.42, 1.75, 0.10))):
        n = 26
        rows = []
        for i, t in enumerate((0.0, 0.03, 0.5, 1.0)):
            r = (r0 + (r1 - r0) * max(0, t - 0.03)) * (0.96 if i == 0 else 1)
            yy = y - (0.10 if i == 0 else 0.0) + 0.85 * max(0, t - 0.03)
            rows.append([(math.cos(2 * math.pi * j / n) * r * 1.02 * (1.25 if True else 1), yy - (0.09 * (j % 2) if i < 2 else 0), math.sin(2 * math.pi * j / n) * r) for j in range(n)])
        rows.append([(0, y + 0.86 + 0.02, 0)])
        p.rows(rows, paint=lambda q, nn, i, j: ramp("straw", 0.18 + 0.22 * i + (0.13 if j % 2 else -0.06)))
    return p.finish(0)


def surfboard(name, a, b, h=2.1, lean=6):
    p = Cage(name)
    t = Matrix.Rotation(math.radians(lean), 3, "Z") @ Matrix.Rotation(math.radians(-8), 3, "X")
    rows = []
    for i in range(9):
        v = i / 8
        w = 0.27 * math.sin(math.pi * min(1, 0.10 + 0.90 * v) ** 0.85) ** 0.62 if i < 8 else 0.01
        y = -0.25 + h * v
        rows.append([tuple(t @ Vector((math.cos(2 * math.pi * j / 10) * w, y, math.sin(2 * math.pi * j / 10) * 0.032))) for j in range(10)])
    p.rows(rows, paint=lambda q, n, i, j: rgb(b) if j in (2, 3, 7, 8) and 0 < i < 8 or i == 6 else rgb(a))
    return p.finish(0)


def castle():
    """A sand castle somebody left, its bucket beside it."""
    p = Cage("Castle")
    c = lambda q, n, i, j: mix("#D9A56C", "#FBDDA6", 0.35 + 0.65 * max(0, n.y) + 0.2 * q.y)
    p.tube([(0, -0.1, 0), (0, 0.10, 0), (0, 0.16, 0)], [0.52, 0.44, 0.36], around=14, paint=c)
    for a, r, h, k in ((45, 0.30, 0.46, 0.105), (135, 0.30, 0.42, 0.10), (225, 0.30, 0.45, 0.10), (315, 0.30, 0.40, 0.105), (0, 0.0, 0.66, 0.14)):
        o = way(a) * r
        p.tube([(o.x, 0.05, o.z), (o.x, h, o.z), (o.x, h + 0.05, o.z)], [k * 1.12, k, k * 0.96], around=9, paint=c)
        for j in range(4):
            q = way(90 * j + 20) * k * 0.72
            p.egg((o.x + q.x, h + 0.075, o.z + q.z), (0.032, 0.040, 0.032), around=5, along=4, paint=c)
    p.tube([(0, 0.70, 0), (0, 0.98, 0)], 0.012, "Cream", around=5)
    p.rows([[(0, 0.985, -0.006), (0, 0.985, 0.006), (0, 0.85, 0.006), (0, 0.85, -0.006)], [(0.19, 0.92, 0.0)]], "Coral")
    p.tube([(0.72, 0.0, 0.18), (0.72, 0.24, 0.18), (0.72, 0.25, 0.18), (0.72, 0.10, 0.18)], [0.095, 0.130, 0.115, 0.08], "Coral", around=12, caps=False)
    return p.finish(0)


def basket():
    """Spare balls."""
    p = Cage("Basket")
    p.tube([(0, -0.05, 0), (0, 0.34, 0), (0, 0.36, 0), (0, 0.33, 0)], [0.28, 0.36, 0.35, 0.32], around=16, caps=False, paint=lambda q, n, i, j: ramp("straw", 0.45 + 0.18 * (j % 2) + 0.25 * i / 3))
    for (x, y, z), a in (((-0.12, 0.36, 0.05), 0), ((0.13, 0.35, 0.10), 1), ((0.02, 0.37, -0.14), 2), ((0.02, 0.53, 0.02), 1)):
        p.egg((x, y, z), (0.135,) * 3, around=12, along=8, paint=lambda q, n, i, j, a=a: rgb(("#FFF6E3", "#FFC93C", "#58B4EE")[(j // 2 + a) % 3]))
    return p.finish(0)


def dune_grass(name="DuneGrass", seed=3, n=13, tall=(0.45, 0.95), spread=0.30):
    p = Cage(name)
    keep = vk.RAMPS["grass"]
    vk.RAMPS["grass"] = vk.RAMPS["dune"]
    try:
        plants.grass(p, (0, 0, 0), n, tall, spread, seed, 1.0)
    finally:
        vk.RAMPS["grass"] = keep
    return p.finish(0)


def rocks(name="Rocks", seed=4):
    p = Cage(name)
    plants.stone(p, (0, 0.30, 0), (1.15, 0.72, 0.85), seed, 1.4, 14, 9, stops="stone")
    plants.stone(p, (1.15, 0.12, -0.25), (0.55, 0.38, 0.50), seed + 3, 1.4, 11, 7, stops="stone")
    plants.stone(p, (-0.95, 0.10, 0.30), (0.45, 0.30, 0.42), seed + 5, 1.4, 10, 6, stops="stone")
    return p.finish(0)


def house(name, w=5.0, d=4.0, h=3.0, seed=1, roof="#E28A62"):
    """A white house with a tiled roof, small windows with blue shutters."""
    p = Cage(name)
    wall = lambda q, n, i, j: mix("#F1DCC2", "#FFFBF0", 0.4 + 0.6 * q.y / h)
    p.rows([[(-w / 2, y, -d / 2), (w / 2, y, -d / 2), (w / 2, y, d / 2), (-w / 2, y, d / 2)] for y in (-1.0, h)], paint=wall)
    r = 0.35
    top = h + 0.24 * d
    tiles = lambda q, n, i, j: mix("#B9603F", roof, 0.35 + 0.65 * (q.y - h) / (top - h) + 0.12 * spot(q, 1.4, seed))
    p.rows([[(-w / 2 - r, h - 0.08, -d / 2 - r), (w / 2 + r, h - 0.08, -d / 2 - r), (w / 2 + r, h - 0.08, d / 2 + r), (-w / 2 - r, h - 0.08, d / 2 + r)],
            [(-w / 2 - r, h + 0.08, -d / 2 - r), (w / 2 + r, h + 0.08, -d / 2 - r), (w / 2 + r, h + 0.08, d / 2 + r), (-w / 2 - r, h + 0.08, d / 2 + r)],
            [(-w / 2 + d * 0.30, top, -0.05), (w / 2 - d * 0.30, top, -0.05), (w / 2 - d * 0.30, top, 0.05), (-w / 2 + d * 0.30, top, 0.05)]], paint=tiles)
    for z, s in ((-d / 2, -1), (d / 2, 1)):
        for k in range(max(2, int(w / 1.7))):
            m = max(2, int(w / 1.7))
            x = -w / 2 + w * (k + 0.5) / m
            for row in range(int(h / 2.4) or 1):
                y = 1.65 + 2.3 * row
                box(p, (x, y, z + s * 0.02), (0.60, 0.90, 0.08), "Navy")
                for q in (-1, 1):
                    box(p, (x + q * 0.46, y, z + s * 0.05), (0.27, 0.98, 0.07), "Sky")
    return p.finish(0)


def boat(name, sail="#FFF6E3", hull="Coral", s=1.0):
    p = Cage(name)
    rows = []
    for i, (x, w, y0) in enumerate(((-2.0, 0.55, 0.0), (-1.0, 0.75, -0.25), (0.4, 0.75, -0.28), (1.6, 0.42, -0.12), (2.4, 0.03, 0.25))):
        rows.append([(x * s, 0.55 * s, w * s), (x * s, (y0 + 0.05) * s, w * 0.6 * s), (x * s, y0 * s, 0), (x * s, (y0 + 0.05) * s, -w * 0.6 * s), (x * s, 0.55 * s, -w * s)])
    p.rows(rows, hull)
    p.tube([(0.2 * s, 0.4 * s, 0), (0.2 * s, 5.0 * s, 0)], 0.05 * s, "Cream", around=5)
    c = lambda q, n, i, j: mix("#E9D9C8", sail, 0.4 + 0.6 * q.y / (5 * s))
    p.rows([[(0.1 * s, 4.9 * s, 0.0)], [(0.1 * s, 0.9 * s, 0.03), (-1.0 * s, 0.9 * s, 0.40 * s), (-2.1 * s, 0.95 * s, 0.02), (-1.0 * s, 0.9 * s, 0.30 * s)]], paint=c)
    p.rows([[(0.32 * s, 4.4 * s, 0.0)], [(2.2 * s, 0.7 * s, 0.02), (1.2 * s, 0.75 * s, 0.30 * s), (0.36 * s, 0.8 * s, 0.02), (1.2 * s, 0.75 * s, 0.20 * s)]], paint=c)
    return p.finish(0)


# ---- the people along the court: one low cage each, sitting; for every corner also where it goes when they cheer

SKINS = ["#F9D0B0", "#F0BC94", "#DDA276", "#A56C49", "#7E4F36"]
HAIRS = ["#2B2527", "#5E3C2A", "#A9713E", "#EBBE6B", "#BE5A2E", "#2B2527"]
SHIRTS = ["#FFFFFF", "#F4685A", "#FFC93C", "#35BDB2", "#58B4EE", "#FF9FB4", "#8E7DEB", "#FFF0D0"]


def watcher(seed, stands=False):
    """-> (the cage's object, where every corner goes in a cheer (its own order), which corners are the head's)."""
    rnd = random.Random(seed)
    skin, hair, shirt = rnd.choice(SKINS), rnd.choice(HAIRS), SHIRTS[seed % len(SHIRTS)]
    short = rnd.choice(["#3C5C9C", "#FFFFFF", "#E0805A", "#35BDB2"])
    k = rnd.uniform(0.86, 1.04)
    seat = 0.66 * k if stands else 0.16
    p = Cage("Watcher")
    p.bm.verts.layers.float_vector.new("raise")
    p.bm.verts.layers.float.new("head")
    p.layer, p.col = p.bm.verts.layers.int["part"], p.bm.verts.layers.float_color["Paint"]      # (a new layer moves the others)
    raised, heads = {}, set()

    def limb(a, b_, c, a2, b2, c2, r, col, col2=None, head=False):
        """A bent tube at rest and in a cheer."""
        n0 = len(p.bm.verts)
        p.tube([a, b_, c], r, around=6, paint=lambda q, n, i, j: rgb(col if i < 1 or col2 is None else col2))
        p.bm.verts.ensure_lookup_table()
        n1 = len(p.bm.verts)
        ghost = Cage("Ghost")
        ghost.tube([a2, b2, c2], r, around=6)
        ghost.bm.verts.ensure_lookup_table()
        for q in range(n1 - n0):
            raised[n0 + q] = vk.back(ghost.bm.verts[q].co)
        ghost.bm.free()
    girl = seed % 2 == 0
    body = seat + 0.30 * k
    p.rows([[(math.cos(2 * math.pi * j / 9) * w, y, math.sin(2 * math.pi * j / 9) * d + lean) for j in range(9)] for y, w, d, lean in
            ((seat - 0.11, 0.10, 0.09, 0), (seat - 0.05, 0.165 * k, 0.13 * k, 0), (seat + 0.035 * k, 0.165 * k, 0.13 * k, 0), (seat + 0.045 * k, 0.163 * k, 0.128 * k, 0), (seat + 0.20 * k, 0.150 * k, 0.115 * k, 0.0), (seat + 0.38 * k, 0.150 * k, 0.105 * k, 0.01), (seat + 0.46 * k, 0.085 * k, 0.07 * k, 0.01), (seat + 0.475 * k, 0.05 * k, 0.05 * k, 0.01), (seat + 0.54 * k, 0.05 * k, 0.05 * k, 0.01))], paint=lambda q, n, i, j: rgb(short if i < 3 else shirt if i < 7 else skin))
    sh = seat + 0.41 * k
    for s in (-1, 1):
        if stands:
            limb((s * 0.09, seat, 0), (s * 0.10, seat * 0.5, 0.02), (s * 0.10, -0.03, 0), (s * 0.09, seat, 0), (s * 0.10, seat * 0.5, 0.02), (s * 0.10, -0.03, 0), [0.085, 0.06, 0.05], short, skin)
        else:
            limb((s * 0.09, seat, 0.05), (s * 0.13, seat + 0.24 * k, 0.40 * k), (s * 0.13, 0.04, 0.60 * k), (s * 0.09, seat, 0.05), (s * 0.13, seat + 0.24 * k, 0.40 * k), (s * 0.13, 0.04, 0.60 * k), [0.085, 0.062, 0.046], short, skin)
        p.egg((s * 0.10, 0.02, 0.05) if stands else (s * 0.13, 0.05, 0.62 * k + 0.04), (0.045, 0.038, 0.085) if stands else (0.045, 0.075, 0.045), around=6, along=4, paint=lambda q, n, i, j: rgb(skin))
        rest = ((s * 0.12 * k, sh + 0.005, 0.02), (s * 0.23 * k, sh - 0.20 * k, 0.10), (s * 0.13 * k, sh - (0.25 if stands else 0.17) * k, 0.30 * k))
        up = ((s * 0.12 * k, sh + 0.005, 0.02), (s * 0.27 * k, sh + 0.20 * k, 0.02), (s * (0.20 + 0.10 * rnd.random()) * k, sh + 0.50 * k, 0.04))
        limb(*rest, *up, [0.052, 0.042, 0.045], shirt if seed % 3 else skin, skin)
    y = sh + 0.25 * k
    p.bm.verts.ensure_lookup_table()
    n0 = len(p.bm.verts)
    p.egg((0, y, 0.02), (0.165 * k, 0.165 * k, 0.155 * k), around=10, along=7, paint=lambda q, n, i, j: rgb(skin))
    h = 0.012
    p.rows([[(math.cos(2 * math.pi * j / 10) * w * k, y + (yy + (0.075 - yy) * S(0.15, 0.75, math.sin(2 * math.pi * j / 10)) if i < 2 else yy) * k, 0.005 + math.sin(2 * math.pi * j / 10) * w * k * 0.96) for j in range(10)] for i, (yy, w) in enumerate(((-0.05 - 0.10 * girl, 0.170 + 0.012 * girl), (0.03, 0.180), (0.13, 0.135)))] + [[(0, y + 0.185 * k, 0.0)]],
           paint=lambda q, n, i, j: rgb(hair) if i < 3 else mix(hair, "#FFFFFF", 0.08))
    if seed % 5 == 1:       # a straw hat
        p.rows([[(math.cos(2 * math.pi * j / 12) * w * k, y + yy * k, math.sin(2 * math.pi * j / 12) * w * k) for j in range(12)] for yy, w in ((0.060, 0.30), (0.085, 0.19), (0.20, 0.15), (0.225, 0.06))], paint=lambda q, n, i, j: rgb("#F2D58E") if i != 1 else rgb(shirt))
    for s in (-1, 1):
        p.egg((s * 0.058 * k, y + 0.005, 0.02 + 0.146 * k), (0.017, 0.026, 0.012), "Ink", around=5, along=3)
    p.bm.verts.ensure_lookup_table()
    for q in range(n0, len(p.bm.verts)):
        heads.add(q)
    co = [vk.back(v.co) for v in p.bm.verts]
    delta = [(raised[i] - co[i]) if i in raised else Vector() for i in range(len(co))]
    a, b = p.bm.verts.layers.float_vector["raise"], p.bm.verts.layers.float["head"]
    for i, v in enumerate(p.bm.verts):
        v[a] = delta[i]
        v[b] = 1.0 if i in heads else 0.0
    return p.finish(0)


# towels: (x, z, which way its people look (degrees about the upright from +z), how many)
SEATS = []
for i_, z_ in enumerate((-4.6, -2.5, 1.9, 4.1, 6.3, 8.6)):
    SEATS.append((-5.75 - 0.35 * (i_ % 2), z_, 90, 2 if i_ % 3 else 1))
for i_, z_ in enumerate((-5.2, -3.0, 2.3, 4.6, 7.0, 9.2)):
    SEATS.append((5.85 + 0.35 * (i_ % 2), z_, -90, 1 if i_ % 3 == 1 else 2))
for i_, x_ in enumerate((-4.4, -1.6, 1.3, 4.2)):
    SEATS.append((x_, 13.1 + 0.5 * (i_ % 2), 180, 2 if i_ % 2 else 1))
TOWELS = [("#F4685A", "#FFF6E3"), ("#35BDB2", "#FFF6E3"), ("#FFC93C", "#FFF6E3"), ("#58B4EE", "#FFF6E3"), ("#8E7DEB", "#FFF6E3")]
PARASOLS = [("#F4685A", (-7.35, 3.1), 9, 20), ("#FFC93C", (-7.9, 7.6), -7, 0), ("#35BDB2", (7.6, 3.6), -9, 0), ("#F4685A", (8.2, 8.3), 8, 30), ("#58B4EE", (-7.7, -3.6), 8, 60), ("#FFC93C", (7.9, -4.2), -8, 10), ("#58B4EE", (0.2, 14.9), 7, 0), ("#35BDB2", (-10.8, 12.6), 6, 0), ("#F4685A", (13.2, 9.4), -6, 0)]
PALMS = [((-10.6, 3.4), 6.3, 1.2, 7, 20), ((-12.6, 9.2), 7.2, -1.2, 12, 200), ((11.6, 2.2), 6.0, -1.1, 9, 10), ((16.2, 11.8), 6.8, 1.3, 15, 170), ((-13.0, -6.5), 6.8, 1.2, 17, 40), ((12.0, -8.4), 7.0, -1.2, 21, -30), ((-7.8, -16.0), 6.6, 1.0, 23, 0), ((3.6, -18.2), 7.4, -1.0, 25, 60), ((-17.5, 1.5), 7.6, 1.2, 28, 0), ((19.5, -1.0), 7.4, -1.2, 31, 0)]


def put(things, piece, x, z, turn=0.0, scale=1.0, tone=1.0, sink=0.0):
    things.append(piece.put((x, height(x, z) - sink, z), turn, scale, tone))


def bounce(m, much=0.20):
    m.L[:, 1] += much * (0.5 - 0.5 * m.N[:, 1]) * np.clip(m.L[:, 0] * 1.4, 0, 1)
    return m


def scene():
    """-> dict of the finished meshes by name, and the picture of the ground."""
    pc = lambda ob, **k: Piece(ob, **k)
    rnd = random.Random(5)
    things, far, lowest = [], [], []
    # what stands there
    for c in sorted({q[0] for q in PARASOLS}):
        q = pc(parasol("Parasol", c), reach=1.6)
        for a, (x, z), tilt, turn in PARASOLS:
            if a == c:
                put(things, q, x, z, turn + (180 if tilt < 0 else 0))
    towels = [pc(towel(f"Towel{i}", *t)) for i, t in enumerate(TOWELS)]
    for i, (x, z, face, n) in enumerate(SEATS):
        put(things, towels[(i * 3 + 1) % 5], x - 0.28 * math.sin(math.radians(face)) * 0, z, face + rnd.uniform(-7, 7), 1.0 if n == 1 else 1.12)
    for (x, z), h, lean, seed, turn in PALMS:
        put(things, pc(plants.palm("Palm", h, lean, seed), reach=2.5), x, z, turn)
    put(things, pc(chair()), 4.55, 0.0, 90)
    for s in (-1, 1):
        put(things, pc(post()), s * (COURT_X + 0.42), 0)
    put(things, pc(kiosk(), reach=2.2), 13.8, 14.2, 28)
    for i, (n, a, b, x, z) in enumerate((("BoardA", "#FFC93C", "#FFF6E3", -10.2, 6.2), ("BoardB", "#58B4EE", "#FFF6E3", -10.75, 6.7), ("BoardC", "#F4685A", "#FFF6E3", -11.2, 7.3))):
        put(things, pc(surfboard(n, a, b, 2.1 - 0.12 * i, 5 - 6 * i)), x, z, -25 + 9 * i)
    put(things, pc(castle()), -3.3, 15.3, 20, 1.15)
    put(things, pc(basket()), 4.75, -6.9)
    r = pc(rocks(), reach=2.0)
    for x, z, t, s in ((-16.5, 16.2, 30, 1.7), (-19.5, 13.5, 120, 1.2), (20.5, 16.8, 200, 1.4), (-14.0, -14.5, 60, 1.1), (15.5, -14.5, 10, 1.3)):
        put(things, r, x, z, t, s, sink=0.15)
    tufts = [pc(dune_grass(f"DuneGrass{i}", 3 + i, 12 + 2 * i, (0.40 + 0.06 * i, 0.85 + 0.12 * i), 0.26 + 0.05 * i)) for i in range(3)]
    flowers = pc(plants.flower_patch("BeachFlowers", ("pink", "white", "yellow"), 6))
    spots = [(-9.6, 1.0), (-11.2, 1.6), (-10.9, 10.9), (-13.7, 7.4), (10.6, 0.4), (12.6, 3.0), (10.9, 11.6), (16.4, 8.0), (-9.4, -6.0), (9.8, -7.0), (12.4, -5.0), (-12.4, -4.0), (17.8, 12.2), (-15.0, 12.2)]
    for i, (x, z) in enumerate(spots):
        for k in range(2):
            put(things, tufts[(i + k) % 3], x + rnd.uniform(-0.6, 0.6) * k, z + rnd.uniform(-0.6, 0.6) * k, rnd.uniform(0, 360), rnd.uniform(0.85, 1.25))
        if i % 3 == 0:
            put(things, flowers, x + 0.7, z - 0.3, i * 50, 0.9)
    for i in range(46):       # the dune behind
        x, z = rnd.uniform(-21, 21), rnd.uniform(-21.5, -13.2)
        if abs(x - 1) < 2.2 and z > -17:
            continue
        put(things, tufts[i % 3], x, z, rnd.uniform(0, 360), rnd.uniform(0.9, 1.5))
        if i % 9 == 0:
            put(things, flowers, x + 0.8, z + 0.4, i * 40)
    bush = pc(plants.bush("DuneBush", 1.0, 10), reach=2.0)
    for x, z, s in ((-9.5, -18.5, 1.1), (8.5, -18.8, 1.3), (-17.8, -12.0, 1.2), (17.5, -10.6, 1.1), (-19.5, 6.0, 1.2), (20.3, 5.0, 1.1), (13.2, -19.5, 1.4), (-4.2, -20.2, 1.2)):
        put(things, bush, x, z, x * 31, s, sink=0.1)
    # houses on the land behind, trees between them
    plants.LOW = True
    tree = pc(plants.tree_round("Pine", 1.0, 7), reach=3.0)
    plants.LOW = False
    hs = [pc(house("HouseA", 6.4, 4.6, 3.0, 1)), pc(house("HouseB", 5.0, 4.4, 5.3, 2, "#E89A6C"))]
    for x, z, t, k in ((-15, -33, 8, 0), (-3.5, -36, -4, 1), (9, -34, 10, 0), (23, -35, -12, 1), (-29, -30, 20, 1)):
        put(far, hs[k], x, z, t, 1.15)
    for i in range(20):
        x = -40 + 4.2 * i + rnd.uniform(-1.2, 1.2)
        put(far, tree, x, -41 + rnd.uniform(-3, 2) + 9 * S(24, 40, abs(x)), rnd.uniform(0, 360), rnd.uniform(1.0, 1.5))
    for x, z in ((-21, -30), (3, -31), (15.5, -31), (-9.5, -31), (31, -29)):
        put(far, tree, x, z, x * 20, rnd.uniform(0.75, 1.0))
    for x, z in ((-31, 4), (-34, 12), (-29, -8), (-33, -16), (31, 6), (35, -2), (30, -10), (34, -18), (-27, 14), (30, 13)):
        put(far, tree, x, z, x * 20, rnd.uniform(0.9, 1.3))
    # the light over it all
    near = Mesh.join(things)
    ground = Mesh.join([near] + [m for m in far])
    tree_all = ground.tree()
    out = {}
    lit = bounce(bake.sunshine(near, tree_all))
    parts = np.arctan2(lit.P[lit.F].mean(1)[:, 0], lit.P[lit.F].mean(1)[:, 2])
    which = np.floor((parts + math.pi) / (2 * math.pi) * 8).astype(int).clip(0, 7)
    for i in range(8):
        out[f"Things{i}"] = lit.only(which == i).weld()
    lit = bounce(bake.sunshine(Mesh.join(far), tree_all), 0.62)
    out["Inland"] = lit.weld()
    out["Crowd"], sitting = crowd()
    tree_people = Mesh.join([ground, sitting]).tree()
    out["Sand"] = sand()
    out["Lines"] = lines()
    out["Sea"] = sea()
    out["Bay"] = bay()
    boats = []
    for ob, x, z, t, s in ((boat("BoatA"), -16, 62, 20, 1.5), (boat("BoatB", "#FFD27A", "Sky"), 34, 96, -160, 1.7), (boat("BoatC", "#F9A08E", "Cream"), 78, 128, 30, 1.8)):
        m = Piece(ob, ground=False).put((x, SEA + 0.05, z), t, s)
        boats.append(bake.sunshine(m, m.tree()))
    out["Boats"] = Mesh.join(boats).weld()
    buoys = Cage("Buoys")
    for i in range(9):
        x = -26 + 6.5 * i
        buoys.egg((x, SEA + 0.03, shore(x) + 9.5 + 0.8 * math.sin(i)), (0.16, 0.16, 0.16), "Coral" if i % 2 else "Cream", around=8, along=6)
    out["Buoys"] = Piece(buoys.finish(0), ground=False).alone().weld()
    out["Clouds"] = clouds()
    return out, tree_people


def crowd():
    """Everybody who watches as one mesh: beside colour and light each corner knows its person's seat, the way it goes in a cheer, whether it is a
    head's (extra: n x 6)."""
    rnd = random.Random(11)
    made, extra = [], []
    seed = 0
    places = []
    for x, z, face, n in SEATS:
        side = Vector((math.cos(math.radians(face)), 0, -math.sin(math.radians(face))))
        for k in range(n):
            o = side * (0.0 if n == 1 else (-0.30 if k == 0 else 0.32))
            places.append((x + o.x, z + o.z, face + rnd.uniform(-10, 10), False))
    for x, z, face in ((-9.1, -1.0, 80), (9.3, 1.2, -95), (9.9, 1.7, -100), (-8.9, 5.4, 105), (9.6, 5.9, -110)):
        places.append((x, z, face, True))
    for x, z, face, stands in places:
        ob = watcher(seed, stands)
        seed += 1
        me = ob.data
        raise_ = np.array([v.vector for v in me.attributes["raise"].data], np.float32)
        head = np.array([v.value for v in me.attributes["head"].data], np.float32)
        q = Piece(ob, reach=0.7)
        # which vertex each of the piece's corners was
        co = np.array([tuple(vk.back(v.co)) for v in me.vertices], np.float32)
        key = {}
        for i, c in enumerate(co):
            key.setdefault(tuple(np.round(c, 4)), i)
        idx = np.array([key[tuple(np.round(c, 4))] for c in q.P])
        m = q.put((x, height(x, z) + 0.02, z), face)
        m.W[:] = (face % 360) / 360.0
        a = math.radians(face)
        R = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]], np.float32)
        d = raise_[idx] @ R.T
        made.append(m)
        extra.append(np.concatenate([np.tile((x, z), (len(idx), 1)), d, head[idx][:, None]], 1))
        bpy.data.objects.remove(ob, do_unlink=True)
    whole = Mesh.join(made)
    lit = bounce(bake.sunshine(whole, whole.tree()))
    lit.extra = np.concatenate(extra).astype(np.float32)
    print("  watching:", len(places))
    return lit, lit


def grid_mesh(xs, zs, at, colour, light=lambda p: (1.0, 1.0), sway=lambda p: 0.0):
    P, C, W, L, F = [], [], [], [], []
    for z in zs:
        for x in xs:
            p = at(x, z)
            P.append(p); C.append([vk.lin(v) for v in colour(p)]); W.append(sway(p)); L.append(light(p))
    n = len(xs)
    for i in range(len(zs) - 1):
        for j in range(n - 1):
            a, b, c, d = i * n + j, i * n + j + 1, (i + 1) * n + j, (i + 1) * n + j + 1
            F += [(a, c, b), (b, c, d)] if (i + j) % 2 else [(a, d, b), (a, c, d)]
    P = np.array(P, np.float32)
    N = np.zeros_like(P)
    f = np.array(F)
    k = np.cross(P[f[:, 1]] - P[f[:, 0]], P[f[:, 2]] - P[f[:, 0]])
    for i in range(3):
        np.add.at(N, f[:, i], k)
    N /= np.maximum(1e-9, np.linalg.norm(N, axis=1, keepdims=True))
    if N[:, 1].mean() < 0:
        F = [(a, c, b) for a, b, c in F]
        N = -N
    return Mesh(P, N, C, W, L, F)


def spaced(*stops):
    """(from, step) ... last: numbers with their own steps."""
    out = []
    for (a, s), (b, _) in zip(stops, stops[1:]):
        n = max(1, int(round((b - a) / s)))
        out += [a + (b - a) * i / n for i in range(n)]
    return out + [stops[-1][0]]


def sand():
    """The beach's floor. Colour: how green it gets behind the dune; the light of the open sand; what lies on it is the picture's."""
    xs = spaced((-60, 6), (-24, 2.0), (-8, 1.6), (8, 2.0), (24, 6), (60, 0))
    zs = spaced((-60, 6), (-30, 2.0), (-10, 1.8), (9, 1.6), (17, 0.8), (22, 2), (26, 0))

    def colour(p):
        x, y, z = p
        dry = mix(SAND, "#D8A56E", S(1.7, 0.1, shore(x) - z))
        return mix(dry, ramp("dune", 0.55 + 0.25 * spot((x, 0, z), 0.12, 3)), 0.85 * S(-23.0, -30.0, z) + 0.7 * S(26, 34, abs(x)) * S(4, 10, shore(x) - z))
    m = grid_mesh(xs, zs, lambda x, z: (x, height(x, z), z), colour)
    side = -(m.N @ np.array(bake.SUN, np.float32))
    m.L[:, 0], m.L[:, 1] = 0.76 + 0.24 * m.N[:, 1], np.clip((side + 0.10) / 0.72, 0, 1)
    # (as light as the level sand: the picture has the rest)
    m.L[:, 1] /= min(1.0, (-bake.SUN.y + 0.10) / 0.72)
    return m


def lines():
    """The court's blue tapes, a little sunk in here and there."""
    P, C, F = [], [], []

    def strip(a, b, w=0.075):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        s = Vector((d.z, 0, -d.x)) * w / 2
        n = max(2, int((b - a).length / 0.5))
        o = len(P)
        for i in range(n + 1):
            q = a.lerp(b, i / n)
            wob = 0.010 * spot(tuple(q), 0.9, 3)
            for k in (-1, 1):
                v = q + s * k + s.normalized() * wob
                P.append((v.x, 0.012, v.z)); C.append(rgb("#2D7BE0"))
        for i in range(n):
            q = o + 2 * i
            F.extend([(q, q + 2, q + 1), (q + 1, q + 2, q + 3)])
    x, z, e = COURT_X, COURT_Z, 0.0375
    for s in (-1, 1):
        strip((s * x, 0, -z - e), (s * x, 0, z + e))
        strip((-x, 0, s * z), (x, 0, s * z))
    n = len(P)
    m = Mesh(P, [(0, 1, 0)] * n, [[vk.lin(v) for v in c] for c in C], np.zeros(n), np.ones((n, 2)), F)
    a, b, c = (m.P[m.F[:, i]] for i in range(3))
    turned = np.cross(b - a, c - a)[:, 1] < 0
    m.F[turned] = m.F[turned][:, ::-1]
    return m


def sea():
    """The water: x along the shore, its rows ever further out (W: how far, 0 .. 1 over the first 14 m, the shader's foam runs on it)."""
    xs = spaced((-420, 60), (-120, 16), (-40, 3.2), (40, 16), (120, 60), (420, 0))
    outs = [-1.6, 0.0, 1.0, 2.0, 3.2, 4.8, 7.0, 10, 14, 20, 30, 46, 75, 130, 240, 460]
    P, C, W = [], [], []
    for d in outs:
        for x in xs:
            z = (shore(max(-60, min(60, x))) + d)
            t = [(0.0, "#A8EBDD"), (0.10, "#6FE0D6"), (0.30, "#36C8D0"), (0.6, "#1FA3D2"), (1.0, "#2E8FD6")]
            k = min(1.0, math.log1p(max(0, d)) / math.log1p(200))
            P.append((x, SEA, z)); C.append(ramp(t, k + 0.03 * spot((x * 0.05, 0, z * 0.05), 1, 2))); W.append(max(0.0, min(1.0, (d + 1.6) / 16)))
    n = len(xs)
    F = []
    for i in range(len(outs) - 1):
        for j in range(n - 1):
            a, b, c, d = i * n + j, i * n + j + 1, (i + 1) * n + j, (i + 1) * n + j + 1
            F += [(a, c, b), (b, c, d)]
    m = Mesh(P, [(0, 1, 0)] * len(P), [[vk.lin(v) for v in c] for c in C], W, np.ones((len(P), 2)), F)
    a, b, c = (m.P[m.F[:, i]] for i in range(3))
    turned = np.cross(b - a, c - a)[:, 1] < 0
    m.F[turned] = m.F[turned][:, ::-1]
    # (where it comes from along the shore: the shader's x)
    return m


def bay():
    """Across the water: the headland on the left with its trees and white houses, low hills on the right, mountains behind (W: the haze on them)."""
    near = valley.ridge(118, -190, -14, -3, [(-150, 34, 36), (-96, 24, 26), (-62, 14, 20), (-36, 6, 12)], 54, [(0.0, "#D9C39A"), (0.10, "#79AE5A"), (0.45, "#5FA457"), (1.0, "#A9CF6B")], 5, 4)
    far = valley.ridge(235, -60, 330, -4, [(60, 10, 34), (130, 22, 40), (200, 16, 36), (285, 34, 60)], 54, [(0.0, "#7DB4B0"), (0.5, "#6FA8A6"), (1.0, "#A5CDB8")], 3.5, 8)
    peaks = valley.ridge(330, -430, 430, -4, [(-330, 70, 80), (-205, 88, 60), (-110, 54, 44), (-20, 40, 40), (60, 62, 46), (160, 48, 50), (300, 76, 80)], 90, [(0.0, "#6F9FD2"), (0.55, "#86B0DE"), (1.0, "#C4DCF2")], 6, 11)
    white = []
    rnd = random.Random(3)
    q = Piece(house("BayHouse", 6.0, 5.0, 3.6, 3), ground=False)
    hits = near.tree()
    for x, z in ((-58, 104), (-66, 108), (-74, 103), (-84, 107), (-93, 102), (-72, 112), (-49, 105), (-104, 106)):
        h = hits.ray_cast(Vector((x, 90, z)), Vector((0, -1, 0)))
        if h[0] is not None and h[0].y > 0.4:
            white.append(q.put((x, h[0].y + 0.2, z), rnd.uniform(-25, 25), 1.0))
    plants.LOW = True
    t = Piece(plants.tree_round("BayTree", 1.0, 7), ground=False)
    plants.LOW = False
    for i in range(26):
        x, z = rnd.uniform(-130, -30), rnd.uniform(98, 114)
        h = hits.ray_cast(Vector((x, 90, z)), Vector((0, -1, 0)))
        if h[0] is not None and h[0].y > 1.0:
            white.append(t.put((x, h[0].y - 0.6, z), x * 9, rnd.uniform(0.8, 1.35)))
    parts = [(near, 0.20), (far, 0.45), (peaks, 0.62)] + [(bake.sunshine(m, m.tree()), 0.16) for m in white]
    for m, w in parts:
        m.W = np.full(len(m.P), w, np.float32)
    m = Mesh.join([a for a, _ in parts])
    back_ = m.N[m.F].mean(1)[:, 2] > 0.55     # (what looks away from the beach nobody sees)
    return m.only(~back_).weld()


def clouds():
    parts = []
    plants.LOW = True
    three = [Piece(valley.cloud(i), ground=False, reach=3.0) for i in range(3)]
    plants.LOW = False
    for i, (x, y, z, s) in enumerate(((-128, 62, 300, 2.5), (44, 84, 330, 2.9), (176, 70, 300, 2.5), (-40, 108, 320, 2.2), (-240, 74, -40, 2.4), (240, 78, 20, 2.4), (-110, 70, -280, 2.5), (70, 84, -300, 2.6))):
        m = three[i % 3].put((0, 0, 0), (0 if z > 100 else 90 if abs(x) > 200 else 180), s).moved((x, y, z))
        m.C = m.C * 0.35 + 0.65
        parts.append(bounce(bake.sunshine(m, m.tree()), 0.75))
    m = Mesh.join(parts)
    m.W = np.full(len(m.P), 0.12, np.float32)
    return m.weld()


# ---- the picture of the ground: R the sun, G the sky, B how trodden

def ground_map(tree):
    x0, x1, z0, z1 = GROUND
    n = MAP // 2
    sun, sky, trod = (np.ones((n, n), np.float32) for _ in range(3))
    dirs = bake.hemisphere(12)
    cast = tree.ray_cast
    rnd = random.Random(2)
    for i in range(n):
        z = z0 + (z1 - z0) * (i + 0.5) / n
        for j in range(n):
            x = x0 + (x1 - x0) * (j + 0.5) / n
            y = height(x, z)
            if y < SEA - 0.05:
                continue
            o = Vector((x, y + 0.05, z))
            sun[i, j] = 1 - sum(1 for w in bake.SUNS[:5] if cast(o, w, 16.0)[0] is not None) / 5
            shut = 0.0
            for d in dirs:
                h = cast(o, Vector((d.x, d.z, d.y)), 1.5)
                if h[0] is not None:
                    shut += 1 - 0.5 * h[3] / 1.5
            sky[i, j] = 1 - shut / len(dirs)
            r = max(abs(x) / (COURT_X + 1.6), abs(z) / (COURT_Z + 1.9))
            t = S(1.25, 0.80, r + 0.10 * spot((x, 0, z), 0.5, 3))
            t = max(t, 0.75 * S(1.6, 0.6, abs(abs(x) - 6.0)) * S(10.5, 9, abs(z)), 0.8 * S(1.7, 0.4, abs(x - 1 - 0.6 * math.sin(z * 0.5))) * S(-8, -10, z))
            trod[i, j] = t
    a = np.stack([sun, sky, trod], 2)
    return a


def soften(a, k=1):
    for _ in range(k):
        for ax in (0, 1):
            p = np.concatenate([np.take(a, [0], ax), a, np.take(a, [-1], ax)], ax)
            s = [slice(None)] * 3
            lo, mi, hi = list(s), list(s), list(s)
            lo[ax], mi[ax], hi[ax] = slice(0, -2), slice(1, -1), slice(2, None)
            a = 0.25 * p[tuple(lo)] + 0.5 * p[tuple(mi)] + 0.25 * p[tuple(hi)]
    return a


def write_map(a):
    """Twice as fine as it was worked out, no steps in it."""
    n = a.shape[0]
    a = soften(a, 1)
    big = np.repeat(np.repeat(a, 2, 0), 2, 1)
    big = soften(big, 2)
    im = bpy.data.images.new("volley_ground", n * 2, n * 2, alpha=False, float_buffer=False, is_data=True)
    im.pixels.foreach_set(np.concatenate([np.clip(big, 0, 1), np.ones((n * 2, n * 2, 1), np.float32)], 2).astype(np.float32).ravel())
    im.filepath_raw = os.path.join(kit.ART, "volley_ground.png")
    im.file_format = "PNG"
    im.save()
    return big


# ---- into the game

def to_object(name, m):
    me = bpy.data.meshes.new(name)
    me.from_pydata(np.stack([-m.P[:, 0], -m.P[:, 2], m.P[:, 1]], 1).tolist(), [], m.F[:, ::-1].tolist())
    idx = m.F[:, ::-1].reshape(-1)
    c = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    c.data.foreach_set("color", np.concatenate([np.sqrt(np.clip(m.C[idx], 0, 1)), m.W[idx][:, None]], 1).astype(np.float32).ravel())
    u = me.uv_layers.new(name="Light")
    u.data.foreach_set("uv", m.L[idx].ravel())
    if hasattr(m, "extra"):
        for i in range(3):
            u = me.uv_layers.new(name=f"More{i}")
            u.data.foreach_set("uv", m.extra[idx][:, 2 * i:2 * i + 2].ravel())
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def fbx(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             bake_anim=False, mesh_smooth_type="OFF", use_mesh_modifiers=False, path_mode="STRIP", colors_type="LINEAR", use_custom_props=False)


# ---- a look at it, as the game will draw it

def preview(made, ground, only=None):
    x0, x1, z0, z1 = GROUND
    A, Sn, Hz, Far = (look.linear(HOUR[k]) for k in ("sky", "sun", "haze", "far"))
    look.hide_all()
    k = kit.k
    k.scene_ready = True
    for n, m in made.items():
        if n in ("Sand",):
            # a fine floor for the picture: every place's own light
            xs, zs = np.linspace(x0, x1, 420), np.linspace(z0, z1, 420)
            g = grid_mesh(list(xs), list(zs), lambda x, z: (x, height(x, z), z), lambda p: rgb(SAND))
            q = ground.shape[0]
            i = np.clip(((g.P[:, 2] - z0) / (z1 - z0) * q).astype(int), 0, q - 1)
            j = np.clip(((g.P[:, 0] - x0) / (x1 - x0) * q).astype(int), 0, q - 1)
            v = ground[i, j]
            wet = np.array([S(1.7, 0.1, shore(x) - z) for x, _, z in g.P])[:, None]
            base = look.linear(SAND) * (1 - v[:, 2:3]) + look.linear(TROD) * v[:, 2:3]
            base = base * (1 - wet) + look.linear("#D8A56E") * wet
            look.show("Sand near", g.P, base * (A * v[:, 1:2] + Sn * v[:, 0:1]), g.F)
            m = Mesh(m.P - np.array([0, 0.06, 0], np.float32), m.N, m.C, m.W, m.L, m.F)
        c = m.C * (A * m.L[:, :1] + Sn * m.L[:, 1:2])
        if n in ("Bay", "Clouds"):
            h = m.W[:, None]
            c = c * (1 - h) + look.linear(HOUR["far"]) * h
        if n == "Sea":
            h = np.clip(m.P[:, 2:3] / 420, 0, 1) ** 1.2 * 0.75
            c = m.C * (1 - h) + Far * h
        look.show(n, m.P, c, m.F)
    # the sky
    dome = grid_mesh(np.linspace(-1, 1, 25).tolist(), np.linspace(0, 1, 9).tolist(), lambda a, t: (math.sin(a * math.pi) * 560 * math.cos(t * 1.2), 560 * math.sin(t * 1.2) - 12, math.cos(a * math.pi) * 560 * math.cos(t * 1.2)), lambda p: mix(HOUR["far"], HOUR["top"], S(-12, 330, p[1])))
    look.show("Dome", dome.P, dome.C, np.concatenate([dome.F, dome.F[:, ::-1]]))
    for n, eye, at, fov, size in (("beach_play", (0.6, 3.0, -11.2), (0.1, 1.25, 0.6), 38, (1600, 900)), ("beach_other", (0.4, 3.0, 11.2), (0.0, 1.25, -0.6), 38, (1600, 900)), ("beach_side", (-13.5, 4.6, -9.5), (1.0, 0.8, 2.5), 40, (1600, 900)), ("beach_top", (0, 46, -2), (0, 0, 0), 52, (1100, 1000)), ("beach_seats", (-1.2, 1.7, 1.0), (-6.0, 0.6, 3.2), 34, (1200, 760))):
        if only and n not in only:
            continue
        look.shot("../../volley/previews/" + n, eye, at, fov, size, HOUR["far"])
        print("  ", n)


def main(flags):
    kit.k.clear()
    made, tree = scene()
    a = ground_map(tree)
    big = write_map(a)
    print("corners:", {n: len(m.P) for n, m in made.items()}, "all", sum(len(m.P) for m in made.values()))
    if "--export" in flags:
        obs = [to_object("b_" + n, m) for n, m in made.items()]
        for o, n in zip(obs, made):
            o.name = "Beach " + n
        fbx(os.path.join(kit.ART, "Beach.fbx"), obs)
        for o in obs:
            bpy.data.objects.remove(o, do_unlink=True)
    if "--preview" in flags:
        preview(made, big)
