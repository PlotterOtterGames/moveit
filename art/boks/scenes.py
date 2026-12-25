"""The three places (places.py's things put together) and pictures of a bout in them: art/boks/run.sh scenes sea|club|night [--samples 64] [--part 0.5] [--view solo|versus|back|win]"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy
from mathutils import Matrix, Vector
import kit
import boxers as bx
import places as pl
from kit import Piece, TAU, U, WHITE, give, lamp, sky, smooth as S, stuff
from places import GROUND, HALF, POST, box, bulbs, bunting, cloud, crowd, cypress, disc, egg, lathe, palm, ring, round_tree, sheet, tube


def tiles(name, one, two, grout, wide, high, offset=0.0, mortar=0.012, turn=0.0, rough=0.85):
    """A floor (or a wall) laid in pieces."""
    m = stuff(name, one, rough=rough, spec=0.2)
    nt, n = m.node_tree, kit.node_of(m)
    if any(q.type == "TEX_BRICK" for q in nt.nodes):
        return m
    geo, mp, br = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeMapping"), nt.nodes.new("ShaderNodeTexBrick")
    mp.inputs["Rotation"].default_value = (0, 0, math.radians(turn))
    nt.links.new(geo.outputs["Position"], mp.inputs[0])
    nt.links.new(mp.outputs[0], br.inputs["Vector"])
    for key, c in (("Color1", one), ("Color2", two), ("Mortar", grout)):
        br.inputs[key].default_value = (*kit.linear(c), 1)
    br.offset = offset
    for key, v in (("Scale", 1.0), ("Mortar Size", mortar), ("Brick Width", wide), ("Row Height", high), ("Mortar Smooth", 0.3)):
        br.inputs[key].default_value = v
    nt.links.new(br.outputs["Color"], n.inputs["Base Color"])
    return m


def slope(m, axis, a, b, stops):
    """Its colour along a line of the world: axis 0 x, 1 y (up), 2 z (Unity's)."""
    nt, n = m.node_tree, kit.node_of(m)
    geo, sep, mr, ramp = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeMapRange"), nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    sign = (-1, 1, -1)[axis]
    nt.links.new(sep.outputs[(0, 2, 1)[axis]], mr.inputs[0])
    mr.inputs[1].default_value, mr.inputs[2].default_value = a * sign, b * sign
    nt.links.new(mr.outputs[0], ramp.inputs[0])
    e = ramp.color_ramp.elements
    e[0].position, e[0].color = stops[0][0], (*kit.linear(stops[0][1]), 1)
    e[1].position, e[1].color = stops[-1][0], (*kit.linear(stops[-1][1]), 1)
    for t, c in stops[1:-1]:
        q = e.new(t)
        q.color = (*kit.linear(c), 1)
    nt.links.new(ramp.outputs[0], n.inputs["Base Color"])
    if n.inputs["Emission Strength"].default_value > 0:
        nt.links.new(ramp.outputs[0], n.inputs["Emission Color"])
    return m


def speck(name, at, r, mat):
    """A dot of light far away: a six-cornered disc that faces the ring."""
    d = Vector((-at[0], 1.0 - at[1], -at[2])).normalized()
    x = Vector((0, 1, 0)).cross(d).normalized()
    y = d.cross(x)
    p = Piece(name)
    p.bm.faces.new([p.bm.verts.new(U(Vector(at) + (x * math.cos(TAU * i / 6) + y * math.sin(TAU * i / 6)) * r)) for i in range(6)])
    return give(p.finish(), mat)


def hill(at, w, h, d, mat, seed=0):
    r = random.Random(seed)
    p = Piece("hill")
    n, m = (40, 14) if pl.FINE else (26, 7)
    rows = []
    for i in range(m + 1):
        t = i / m
        row = []
        for j in range(n):
            a = TAU * j / n
            g = 1 + 0.10 * math.sin(3 * a + seed) + 0.06 * math.sin(7 * a + 2 * seed)
            row.append((at[0] + math.cos(a) * w * t * g, at[1] + h * (1 - t * t) ** 1.25 * (1 + 0.05 * math.sin(5 * a + seed) * t), at[2] + math.sin(a) * d * t * g))
        rows.append(row)
    p.grid(rows, WHITE, around=True, out=lambda q: Vector((0, 0, 1)))
    return give(p.finish(), mat)


def house(at, size, wall, turn=0, roof="#E77F5B", rows=2, cols=3, awning=None, shutters="#4E9FBF", door=True):
    """A plain little town house: walls, a tiled roof, shutters, perhaps an awning."""
    w, h, d = size
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    q = lambda x, y, z: (at[0] + x * c + z * s, at[1] + y, at[2] - x * s + z * c)
    box("house", q(0, h / 2, 0), (w, h, d), stuff("Wall " + wall, wall, rough=0.92, spec=0.1), turn, 0.03)
    rf = stuff("Roof " + roof, roof, rough=0.85, spec=0.15)
    p = Piece("roof")
    o, hh = 0.22, h * 0.17 + 0.25
    X, Z = w / 2 + o, d / 2 + o
    rx = max(0.2, X - Z * 0.9)
    A, B, C_, D = q(-X, h, -Z), q(X, h, -Z), q(X, h, Z), q(-X, h, Z)
    E, F = q(-rx, h + hh, 0), q(rx, h + hh, 0)
    for f in ([A, B, F, E], [C_, D, E, F]):
        p.grid([[f[0], f[1]], [f[3], f[2]]], WHITE, out=q(0, h - 1, 0))
    for f in ([D, A, E], [B, C_, F]):
        p.grid([[f[0], f[1]], [f[2], f[2]]], WHITE, out=q(0, h - 1, 0))
    give(p.finish(), rf)
    box("eaves", q(0, h + 0.01, 0), (w + 2 * o, 0.09, d + 2 * o), stuff("Eaves", "#FFF6E6", rough=0.8), turn, 0.02)
    glass, frame, sh = stuff("House glass", "#5E86A8", rough=0.25, spec=0.6), stuff("Frame", "#FFF9EE", rough=0.7), stuff("Shutter " + shutters, shutters, rough=0.7)
    fh = h / rows
    for r in range(rows):
        for i in range(cols):
            x = (i - (cols - 1) / 2) * w / cols
            if r == 0 and awning:
                continue
            y = fh * r + fh * 0.56
            if r == 0 and door and i == cols // 2:
                box("door", q(x, 0.72, -d / 2), (0.62, 1.44, 0.08), sh, turn, 0.02)
                continue
            box("frame", q(x, y, -d / 2 - 0.01), (0.60, 0.86, 0.06), frame, turn, 0.01)
            box("glass", q(x, y, -d / 2 - 0.035), (0.48, 0.74, 0.03), glass, turn, 0.005)
            for sd in (-1, 1):
                box("shutter", q(x + sd * 0.44, y, -d / 2 - 0.035), (0.26, 0.88, 0.05), sh, turn, 0.012)
            box("sill", q(x, y - 0.47, -d / 2 - 0.06), (0.74, 0.06, 0.16), frame, turn, 0.012)
    if awning:
        n = 10
        for i in range(n):
            x0, x1 = -w * 0.44 + w * 0.88 * i / n, -w * 0.44 + w * 0.88 * (i + 1) / n
            p = Piece("awning")
            p.grid([[q(x0, 2.05, -d / 2), q(x1, 2.05, -d / 2)], [q(x0, 1.72, -d / 2 - 0.85), q(x1, 1.72, -d / 2 - 0.85)], [q(x0, 1.52, -d / 2 - 0.87), q((x0 + x1) / 2, 1.46, -d / 2 - 0.87)]] if False else
                   [[q(x0, 2.05, -d / 2), q(x1, 2.05, -d / 2)], [q(x0, 1.72, -d / 2 - 0.85), q(x1, 1.72, -d / 2 - 0.85)], [q(x0, 1.52, -d / 2 - 0.87), q(x1, 1.52, -d / 2 - 0.87)]], WHITE, out=q(0, 0, 0))
            pl.thick(give(p.finish(), stuff("Awning a" + awning, awning, rough=0.85) if i % 2 == 0 else stuff("Awning b", "#FFF6E6", rough=0.85)), 0.02)
        box("shop", q(0, 0.85, -d / 2 - 0.01), (w * 0.80, 1.5, 0.05), stuff("Shop glass", "#7C93A6", rough=0.2, spec=0.6), turn, 0.01)


def parasol(at, colour, r=1.25, h=2.3):
    tube("pole", [(at[0], at[1], at[2]), (at[0], at[1] + h, at[2])], 0.03, stuff("Pole", "#F7F1E6", rough=0.6), 8)
    n, sub = 8, 5
    for i in range(n):
        p = Piece("parasol")
        rows = []
        for f, y in ((0.02, 0.0), (0.4, -0.10), (0.75, -0.26), (1.0, -0.44), (1.0, -0.56)):
            rows.append([(at[0] + r * f * math.cos(TAU * (i + j / sub) / n) * (1 - 0.05 * math.sin(math.pi * j / sub) * f), at[1] + h + y - (0.05 * math.sin(math.pi * j / sub) if y == -0.56 else 0), at[2] + r * f * math.sin(TAU * (i + j / sub) / n) * (1 - 0.05 * math.sin(math.pi * j / sub) * f)) for j in range(sub + 1)])
        p.grid(rows, WHITE, out=(at[0], at[1] + h - 1.5, at[2]))
        pl.thick(give(p.finish(sharp=60), stuff("Parasol " + colour, colour, rough=0.85) if i % 2 == 0 else stuff("Parasol white", "#FFF8EA", rough=0.85)), 0.012)


def sail(at, size, colour, turn=0):
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    q = lambda x, y, z=0.0: (at[0] + (x * c + z * s) * size, at[1] + y * size, at[2] + (-x * s + z * c) * size)
    for pts, col in (([q(0.05, 0.35), q(0.95, 0.42), q(0.05, 2.5)], "#FFFDF6"), ([q(-0.05, 0.40), q(-0.75, 0.42), q(-0.05, 2.1)], colour)):
        p = Piece("sail")
        p.grid([[pts[0], pts[1]], [pts[2], pts[2]]], WHITE)
        pl.thick(give(p.finish(), stuff("Sail " + col, col, rough=0.9)), 0.02)
    p = Piece("hull")
    rows = [[q(x, y + 0.10 * abs(x) ** 2, z * w) for x, w in ((-1.0, 0.0), (-0.7, 0.7), (0, 1.0), (0.7, 0.8), (1.1, 0.0))] for y, z in ((0.30, -0.28), (0.02, -0.16), (0.02, 0.16), (0.30, 0.28), (0.30, -0.28))]
    p.grid(rows, WHITE, out=q(0, 0.2))
    give(p.finish(), stuff("Hull", "#F4685A", rough=0.5))


# ---- 1: the square by the sea, late in the afternoon

def sea():
    ring("#FBEFD6", "#F4685A", "#35A9B5", "#2C8FA3", ["#F4685A", "#FFF8EC", "#35A9B5"], ["#F4685A", "#FFF3DE", "#3B8DE8", "#FFF3DE"])
    pave = tiles("Pavement", "#EFD9B8", "#E9CFAB", "#D9BC97", 1.25, 1.25, 0.5, 0.012)
    sheet("ground", (-13, GROUND, -12.1), (13, GROUND, -12.1), (13, GROUND, 9.7), (-13, GROUND, 9.7), pave)
    for s_ in (-1, 1):
        sheet("ground side", (s_ * 13, GROUND, -30), (s_ * 40, GROUND, -30), (s_ * 40, GROUND, 9.7), (s_ * 13, GROUND, 9.7), stuff("Pavement side", "#ECD4B2", rough=0.9), 8, 10)
    # the sea front: a low wall with round-headed piers
    cream = stuff("Stone", "#FFF3E0", rough=0.85)
    box("wall", (0, GROUND + 0.30, 9.8), (80, 0.60, 0.34), cream, 0, 0.05)
    box("wall", (0, GROUND + 0.64, 9.8), (80, 0.11, 0.50), stuff("Coping", "#F7DDBB", rough=0.8), 0, 0.04)
    for i in range(-6, 7):
        x = i * 4.6 + 2.3
        box("pier", (x, GROUND + 0.46, 9.8), (0.52, 0.92, 0.52), cream, 0, 0.05)
        egg("ball", (x, GROUND + 1.10, 9.8), (0.22, 0.22, 0.22), cream)
    water = slope(stuff("Sea", "#2FA7C9", rough=0.22, spec=0.5), 2, 9, 300, [(0.0, "#39BFC4"), (0.10, "#2BA3CB"), (0.45, "#3A93CF"), (1.0, "#8FC3DE")])
    nt, n = water.node_tree, kit.node_of(water)
    geo, mp, w, bp = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeMapping"), nt.nodes.new("ShaderNodeTexNoise"), nt.nodes.new("ShaderNodeBump")
    mp.inputs["Scale"].default_value = (0.22, 0.75, 1)
    w.inputs["Scale"].default_value, w.inputs["Detail"].default_value = 1.6, 1.5
    bp.inputs["Strength"].default_value, bp.inputs["Distance"].default_value = 0.30, 0.6
    nt.links.new(geo.outputs["Position"], mp.inputs[0]); nt.links.new(mp.outputs[0], w.inputs["Vector"]); nt.links.new(w.outputs[0], bp.inputs["Height"]); nt.links.new(bp.outputs[0], n.inputs["Normal"])
    sheet("sea", (-700, -2.4, 10), (700, -2.4, 10), (700, -2.4, 700), (-700, -2.4, 700), water)
    # across the bay
    near, far, farther = (stuff("Hill a", "#86B96A", rough=1), stuff("Hill b", "#9DBFA2", rough=1), stuff("Hill c", "#A9BFD8", rough=1))
    hill((-52, -3, 118), 46, 17, 20, near, 1)
    hill((-104, -3, 150), 70, 30, 26, far, 2)
    hill((60, -3, 260), 150, 38, 30, farther, 3)
    hill((-20, -3, 300), 170, 52, 30, farther, 5)
    r = random.Random(4)
    for i in range(20):
        x = -88 + 5.0 * i + r.uniform(-1, 1)
        t = (x + 52) / 46
        if abs(t) > 0.80:
            continue
        y = -3 + 17 * max(0, 1 - t * t - 0.52) * r.uniform(0.2, 1.0)
        s = r.uniform(3.0, 4.6)
        zz = 118 - 20 * math.sqrt(max(0, 1 - min(1, t * t + 0.1))) * 0.86
        box("far house", (x, y + s * 0.45, zz), (s * 1.15, s * 1.0, s), stuff("Wall far", "#FFF4E2", rough=0.9), r.uniform(-20, 20), 0.05)
        lathe("far roof", [(0.0, s * 0.86), (s * 0.36, 0.0005)], stuff("Roof far", "#EE8E68", rough=0.9), (x, y + s * 0.95, zz), 4, sharp=20)
    for x, z, s, c, t in ((10.5, 62, 1.9, "#F4685A", 20), (25, 90, 2.0, "#FFC93C", -15), (-13, 78, 1.8, "#35A9B5", 10)):
        sail((x, -2.4, z), s, c, t)
    white = stuff("Cloud", "#FFFFFF", rough=1, spec=0, glow=0.35)
    for x, y, z, s, q in ((-48, 30, 230, 15, 1), (36, 34, 240, 19, 2), (92, 24, 250, 13, 3), (-120, 26, 240, 16, 4), (4, 25, 260, 9, 5)):
        cloud((x, y, z), s, q, white)
    # the square: palms, a kiosk, lamps on strings
    palm((-8.0, GROUND, 8.3), 4.6, (0.8, -0.2), 1)
    palm((9.2, GROUND, 8.5), 4.0, (-0.7, 0.1), 2)
    palm((13.5, GROUND, 6.0), 4.8, (0.7, 0.1), 3)
    parasol((-11.0, GROUND, 6.8), "#F4685A")
    parasol((5.9, GROUND, 8.6), "#FFC93C", 1.3, 2.35)
    parasol((-5.0, GROUND, 8.9), "#3B8DE8", 1.2, 2.25)
    warm = ["#FFD98A"]
    for a, b in (((-POST, 1.62, POST), (-9.6, 3.3, 9.6)), ((POST, 1.62, POST), (9.6, 3.3, 9.6)), ((-POST, 1.62, -POST), (-9.6, 3.3, -9.6)), ((POST, 1.62, -POST), (9.6, 3.3, -9.6))):
        pass
    for x in (-9.6, 9.6):
        for z in (-9.0, 9.2):
            tube("mast", [(x, GROUND, z), (x, 3.45, z)], 0.055, stuff("Mast", "#FFF3E0", rough=0.6), 10)
            egg("mast ball", (x, 3.52, z), (0.11,) * 3, stuff("Ball", "#FFC93C"), 14, 10)
    flags = ["#F4685A", "#FFC93C", "#35A9B5", "#FFF8EC", "#3B8DE8"]
    bunting((-9.6, 3.35, 9.2), (0, 3.25, 9.6), 0.75, 13, flags)
    bunting((0, 3.25, 9.6), (9.6, 3.35, 9.2), 0.75, 13, flags)
    tube("mast", [(0, GROUND, 9.6), (0, 3.3, 9.6)], 0.05, stuff("Mast", "#FFF3E0", rough=0.6), 10)
    bunting((-9.6, 3.35, -9.0), (9.6, 3.35, -9.0), 1.1, 22, flags)
    crowd([(-6.6, 5.3, 6.6, 5.3, GROUND, 13, 180), (-7.6, 6.5, 7.6, 6.5, GROUND, 14, 180), (-6.0, -4.0, -6.0, 5.0, GROUND, 9, 90), (6.0, -4.0, 6.0, 5.0, GROUND, 9, -90), (-7.1, -4.5, -7.1, 5.5, GROUND, 9, 90), (7.1, -4.5, 7.1, 5.5, GROUND, 9, -90),
           (-6.6, -5.4, 6.6, -5.4, GROUND, 13, 0), (-7.6, -6.6, 7.6, -6.6, GROUND, 13, 0)], 3, 0.6)
    # the town behind the one who stands there
    for x, w, h, c, a, sh, rows, cols in ((-13.2, 5.2, 5.2, "#FFF1DC", "#F4685A", "#4E9FBF", 2, 3), (-7.6, 5.6, 6.4, "#FBD9A8", None, "#5B9A6E", 3, 3), (-1.6, 5.8, 5.4, "#FFF6EA", "#35A9B5", "#D9795B", 2, 3), (4.5, 5.6, 6.8, "#F6C6A8", None, "#4E7FA8", 3, 3), (10.4, 5.6, 5.3, "#FFEFD2", "#FFC93C", "#5B9A6E", 2, 3), (16.5, 6, 6.2, "#FBDDC0", None, "#4E9FBF", 3, 3)):
        house((x, GROUND, -14.0), (w, h, 4.0), c, 180, awning=a, shutters=sh, rows=rows, cols=cols)
    box("tower", (1.5, GROUND + 4.6, -18.5), (2.6, 9.2, 2.6), stuff("Wall tower", "#FFF1DC", rough=0.9), 0, 0.05)
    lathe("tower roof", [(0, 2.1), (1.7, 0.0005)], stuff("Roof #E77F5B", "#E77F5B"), (1.5, GROUND + 9.2, -18.5), 4, sharp=20)
    for x, z, q in ((-10.6, -9.6, 1), (8.6, -9.9, 2)):
        round_tree((x, GROUND, z), 3.3, 1.35, q)
    sky([(-1, "#C9A27A"), (-0.02, "#F3DDBE"), (0.0, "#FFE9C9"), (0.05, "#FBE3C6"), (0.12, "#CFE3EC"), (0.28, "#8CC8EE"), (1, "#4C9FE2")], 0.85, 1.0)
    lamp("SUN", (-7, 6.5, -1.6), (0, 0, 0), 3.15, "#FFE0AE", angle=2.5)
    lamp("SUN", (2.5, 5, 9), (0, 0, 0), 0.8, "#FFE9CC", angle=70)     # (what the sea and the sky throw back onto the houses, and onto whom the second person boxes)
    lamp("AREA", (0, 7, -8), (0, 0, 3), 260, "#CFE6FF", 7)


# ---- 2: the club, sun through its tall windows

def club():
    ring("#A9CDD9", "#E9604B", "#4A78B8", "#3C64A0", ["#E9604B", "#FFF8EC", "#4A78B8"], ["#E9604B", "#F5E9D2", "#4A78B8", "#F5E9D2"])
    R = 9.2
    floor = tiles("Boards", "#D6A273", "#C99264", "#A97549", 3.2, 0.36, 0.5, 0.008, 0, 0.45)
    sheet("floor", (-R, GROUND, -R), (R, GROUND, -R), (R, GROUND, R), (-R, GROUND, R), floor)
    top = 4.3
    wall, dado, rail = stuff("Plaster", "#F7E7CC", rough=0.95, spec=0.1), stuff("Dado", "#5FA79B", rough=0.75, spec=0.2), stuff("Rail", "#FFF8EC", rough=0.6)
    H = GROUND + 1.55
    for a, b in (((-R, R), (R, R)), ((R, -R), (-R, -R)), ((R, R), (R, -R))):
        sheet("wall", (a[0], H, a[1]), (b[0], H, b[1]), (b[0], top, b[1]), (a[0], top, a[1]), wall)
        sheet("dado", (a[0], GROUND, a[1]), (b[0], GROUND, b[1]), (b[0], H, b[1]), (a[0], H, a[1]), dado)
    for z in (-R + 0.05, R - 0.05):
        box("rail", (0, H, z), (2 * R, 0.10, 0.14), rail, 0, 0.03)
        box("skirting", (0, GROUND + 0.11, z), (2 * R, 0.22, 0.10), rail, 0, 0.03)
    box("rail", (R - 0.05, H, 0), (0.14, 0.10, 2 * R), rail, 0, 0.03)
    # the window wall on the left
    glow = stuff("Outside", "#DFF1FF", rough=1, glow=2.2)
    sheet("outside", (-R - 1.2, GROUND, -R), (-R - 1.2, GROUND, R), (-R - 1.2, 6, R), (-R - 1.2, 6, -R), glow)
    sheet("sillwall", (-R, GROUND, -R), (-R, GROUND, R), (-R, GROUND + 1.25, R), (-R, GROUND + 1.25, -R), dado)
    for i in range(5):
        z = -R + 2 * R * (i + 0.5) / 5
        for dz in (-1.84, 1.84):
            box("pillar", (-R, 2.0, z + dz * 1.0), (0.34, 5.2, 0.62), wall, 0, 0.04)
        for y in (GROUND + 1.3, 1.95, top - 0.2):
            box("bar", (-R + 0.02, y, z), (0.10, 0.10, 3.2), rail, 0, 0.02)
        for dz in (-0.76, 0.0, 0.76):
            box("bar", (-R + 0.02, 1.9, z + dz), (0.08, 4.2, 0.07), rail, 0, 0.015)
    # the far wall: a clock, posters, a shelf of cups, bags that hang
    def poster(x, y, w, h, c, z=R - 0.03, turn=0):
        box("poster frame", (x, y, z), (w + 0.12, h + 0.12, 0.05), stuff("Frame wood", "#B9814F", rough=0.6), turn, 0.015)
        box("poster", (x, y, z - 0.03 * (1 if turn == 0 else -1)), (w, h, 0.02), stuff("Poster " + c, c, rough=0.9), turn, 0.004)
    for x, c, who in ((-5.9, "#E9604B", "Goni"), (-3.9, "#FFC93C", "Elira"), (3.7, "#4A78B8", "Kampioni"), (5.7, "#35BDB2", "Sara")):
        poster(x, 1.75, 1.15, 1.55, c)
        box("poster foot", (x, 1.16, R - 0.075), (1.15, 0.36, 0.02), stuff("Poster ink", "#FFF8EC", rough=0.9), 0, 0.004)
        face((x, 1.88, R - 0.082), 1.12, who, c)
    lathe_c = Piece("clock")
    lathe_c.lathe([(0, 0.0005), (0.0, 0.56), (0.05, 0.62), (0.10, 0.60), (0.09, 0.54), (0.06, 0.0005)], WHITE, around=40, axis="z")
    ob = give(lathe_c.finish(sharp=40), stuff("Clock", "#FFFDF6", rough=0.5), stuff("Clock rim", "#E9604B", rough=0.4, coat=0.3), rule=lambda c, n: 1 if math.hypot(c.x, c.y) > 0.545 else 0)
    ob.location, ob.rotation_euler = U((0, 2.35, R - 0.02)), (0, 0, math.pi)
    for a, L, w in ((60, 0.27, 0.05), (-50, 0.40, 0.036)):
        box("hand", (0 + 0.5 * L * math.sin(math.radians(a)), 2.35 + 0.5 * L * math.cos(math.radians(a)), R - 0.13), (w, L, 0.02), stuff("Ink", "#3A3444", rough=0.6), 0, 0.004).rotation_euler = (0, math.radians(a), 0)
    wood = stuff("Shelf", "#C48A58", rough=0.55)
    box("shelf", (0, 1.05, R - 0.22), (3.4, 0.07, 0.40), wood, 0, 0.02)
    gold, silver, bronze = stuff("Cup gold", "#FFC83A", rough=0.25, metal=0.85), stuff("Cup silver", "#E3E8F0", rough=0.25, metal=0.85), stuff("Cup bronze", "#D78E55", rough=0.3, metal=0.8)
    for x, m, s in ((-1.25, bronze, 0.8), (-0.62, silver, 0.95), (0.05, gold, 1.25), (0.74, silver, 0.85), (1.3, bronze, 0.95)):
        lathe("cup", [(0, 0.10 * s), (0.05 * s, 0.10 * s), (0.07 * s, 0.03 * s), (0.17 * s, 0.028 * s), (0.22 * s, 0.09 * s), (0.34 * s, 0.135 * s), (0.42 * s, 0.14 * s), (0.42 * s, 0.12 * s), (0.25 * s, 0.05 * s), (0.24 * s, 0.0005)], m, (x, 1.085, R - 0.22), 24)
        for sd in (-1, 1):
            tube("ear", [(x + sd * 0.13 * s, 1.085 + 0.38 * s, R - 0.22), (x + sd * 0.21 * s, 1.085 + 0.36 * s, R - 0.22), (x + sd * 0.20 * s, 1.085 + 0.26 * s, R - 0.22), (x + sd * 0.10 * s, 1.085 + 0.23 * s, R - 0.22)], 0.014 * s, m, 8)
    def bag(x, z, c, h=1.35, r=0.27, y0=0.0):
        chain = stuff("Chain", "#8D93A0", rough=0.4, metal=0.7)
        tube("chain", [(x, top, z), (x, y0 + h + 0.35, z)], 0.02, chain, 8)
        for a in range(4):
            tube("chain", [(x, y0 + h + 0.35, z), (x + r * 0.8 * math.cos(TAU * a / 4), y0 + h, z + r * 0.8 * math.sin(TAU * a / 4))], 0.012, chain, 6)
        lathe("bag", [(0, 0.0005), (0.0, r * 0.7), (0.05, r * 0.95), (0.12, r), (h - 0.12, r), (h - 0.03, r * 0.93), (h, r * 0.6), (h, 0.0005)], stuff("Bag " + c, c, rough=0.45, spec=0.4, coat=0.1), (x, y0, z), 32)
        for y in (0.30, h - 0.30):
            lathe("bag band", [(y - 0.05, r + 0.001), (y - 0.045, r + 0.012), (y + 0.045, r + 0.012), (y + 0.05, r + 0.001)], stuff("Bag strap", "#FFF3DE", rough=0.7), (x, y0, z), 32)
    for x, z, c in ((-7.2, 7.4, "#E9604B"), (7.1, 7.5, "#4A78B8"), (-7.4, -7.0, "#4A78B8"), (7.2, -7.2, "#E9604B"), (7.7, 3.2, "#F2B23C")):
        bag(x, z, c, y0=-0.10)
    # a bench along each wall, friends on it
    for z, s in ((R - 1.25, 1), (-R + 1.25, -1)):
        box("bench", (0, GROUND + 0.42, z), (9.5, 0.09, 0.42), wood, 0, 0.03)
        for x in (-4.2, 0, 4.2):
            box("bench leg", (x, GROUND + 0.20, z), (0.10, 0.40, 0.34), rail, 0, 0.02)
    crowd([(-4.4, R - 2.3, 4.4, R - 2.3, GROUND, 9, 180), (-4.4, -R + 2.3, 4.4, -R + 2.3, GROUND, 9, 0), (6.3, -3.2, 6.3, 2.8, GROUND, 6, -90), (-6.3, -3.2, -6.3, 3.0, GROUND, 6, 90)], 7, 0.5)
    # the wall behind: more of the same, a mirror, gloves on hooks
    box("mirror frame", (-3.2, 1.35, -R + 0.03), (4.2, 1.9, 0.08), wood, 0, 0.02)
    box("mirror", (-3.2, 1.35, -R + 0.08), (3.95, 1.65, 0.02), stuff("Mirror", "#CFE3EA", rough=0.06, metal=0.95), 0, 0.004)
    for x, c, who in ((1.8, "#35BDB2", "Mira"), (3.8, "#FFC93C", "Dritan"), (5.8, "#E9604B", "Toni")):
        poster(x, 1.75, 1.15, 1.55, c, -R + 0.03, 180)
        box("poster foot", (x, 1.16, -R + 0.075), (1.15, 0.36, 0.02), stuff("Poster ink", "#FFF8EC", rough=0.9), 0, 0.004)
        face((x, 1.88, -R + 0.082), 1.12, who, c, turn=180)
    for i in range(5):
        x = -R + 1.2 + i * 4.1
        box("beam", (x, top - 0.05, 0), (0.26, 0.34, 2 * R), stuff("Beam", "#B47C4E", rough=0.7), 0, 0.03)
    for x, z in ((-1.5, 0), (1.5, 0)):
        pass
    sky([(-1, "#D9C3A6"), (0, "#FFF6E6"), (1, "#DCEBFA")], 0.55, 1.0)
    lamp("SUN", (-9, 7.2, 1.6), (0, 0, 0), 4.0, "#FFE3B4", angle=1.6)
    lamp("AREA", (0, 4.0, 0), (0, 0, 0), 70, "#FFF1DC", 6)
    lamp("AREA", (0, 3.4, -6.5), (0, 0.8, 2), 110, "#FFF6EA", 4)


def face(at, size, who, back, turn=0.0, glow=0.0):
    """A boxer's portrait on its colour, flat on a wall (turn 0 = seen from -z)."""
    name = f"Portrait {who} {glow}"
    m = bpy.data.materials.get(name)
    if not m:
        m = stuff(name, "#FFFFFF", rough=0.9, spec=0.1)
        nt, n = m.node_tree, kit.node_of(m)
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(HERE, "portraits", who.lower() + ".png"))
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.inputs[6].default_value = (*kit.linear(back), 1)
        nt.links.new(t.outputs[1], mix.inputs[0])
        nt.links.new(t.outputs[0], mix.inputs[7])
        nt.links.new(mix.outputs[2], n.inputs["Base Color"])
        if glow:
            nt.links.new(mix.outputs[2], n.inputs["Emission Color"])
            n.inputs["Emission Strength"].default_value = glow
    x, y, z = at
    h = size / 2
    me = bpy.data.meshes.new("face")
    k = -h if turn == 0 else h
    me.from_pydata([U(q) for q in ((x + k, y - h, z), (x - k, y - h, z), (x - k, y + h, z), (x + k, y + h, z))], [], [(0, 1, 2, 3)])
    for q, c in zip(me.uv_layers.new(name="UVMap").data, ((0, 0), (1, 0), (1, 1), (0, 1))):
        q.uv = c
    me.materials.append(m)
    ob = bpy.data.objects.new("face", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


# ---- 3: the big night

def night():
    ring("#FBE7D0", "#FF5A4E", "#6A4BC4", "#4B2F9C", ["#FF5A4E", "#FFE9D2", "#5CC8F2"], ["#FF5A4E", "#FFC93C", "#4AA8FF", "#FFC93C"], trim="#FFD98A")
    ground = stuff("Night ground", "#3A2C6E", rough=0.7)
    sheet("ground", (-60, GROUND, -60), (60, GROUND, -60), (60, GROUND, 60), (-60, GROUND, 60), ground)
    step = stuff("Stand", "#4A378A", rough=0.75)
    edge = stuff("Stand edge", "#8F6BE0", rough=0.6, glow=0.25)
    rows = []
    for s, turn in ((1, 180), (-1, 0)):
        for i in range(4):
            z, y = 6.2 + 1.25 * i, GROUND + 0.42 * i
            box("stand", (0, y - 0.25, s * (z + 0.1)), (22, 0.5, 1.25), step, 0, 0.03)
            box("stand edge", (0, y - 0.02, s * (z - 0.52)), (22, 0.06, 0.06), edge, 0, 0.01)
            rows.append((-9.5 - i * 0.3, s * z, 9.5 + i * 0.3, s * z, y, 17 + i, turn))
    for s, turn in ((-1, 90), (1, -90)):
        for i in range(3):
            x, y = 6.2 + 1.25 * i, GROUND + 0.42 * i
            box("stand", (s * (x + 0.1), y - 0.25, 0), (1.25, 0.5, 11), step, 0, 0.03)
            rows.append((s * x, -5.0, s * x, 5.0, y, 9, turn))
    crowd(rows, 11, 0.8)
    # the light towers and the arch between them
    steel = stuff("Truss", "#7C63C8", rough=0.5)
    def truss(a, b, w=0.34):
        A, B = Vector(a), Vector(b)
        L = (B - A).length
        n = max(2, int(L / 0.6))
        d = (B - A).normalized()
        u = d.orthogonal().normalized() * w / 2
        v = d.cross(u).normalized() * w / 2
        cs = [u + v, u - v, -u - v, -u + v]
        for c in cs:
            tube("truss", [tuple(A + c), tuple(B + c)], 0.030, steel, 8)
        for i in range(n):
            p, q = A.lerp(B, i / n), A.lerp(B, (i + 1) / n)
            for k in range(4):
                tube("truss", [tuple(p + cs[k]), tuple(q + cs[(k + 1) % 4])], 0.014, steel, 6)
    for s in (1, -1):
        z = s * 11.8
        for x in (-7.6, 7.6):
            truss((x, GROUND, z), (x, 4.1, z), 0.5)
        truss((-7.9, 4.1, z), (7.9, 4.1, z), 0.5)
        for i in range(7):
            x = -6.6 + 2.2 * i
            c = ["#FFE3A8", "#FF9FB0", "#9FD8FF"][i % 3]
            lathe("lamp", [(0.0, 0.0005), (0.0, 0.19), (0.20, 0.22), (0.34, 0.13), (0.36, 0.0005)], stuff("Lamp body", "#2E2358", rough=0.4), (x, 3.52, z - s * 0.32), 20)
            egg("lamp glow", (x, 3.52, z - s * 0.36), (0.175, 0.045, 0.175), stuff("Lamp " + c, c, glow=14), 18, 10)
        # the big pictures at its sides
        for x, c, who in ((-4.4 * s, "#FF5A4E", "You"), (4.4 * s, "#4AA8FF", "Mbreti")):
            box("screen frame", (x, 2.35, z), (4.0, 2.3, 0.20), stuff("Screen frame", "#2E2358", rough=0.5), 0, 0.05)
            box("screen", (x, 2.35, z - s * 0.10), (3.75, 2.05, 0.04), stuff("Screen " + c, c, rough=0.6, glow=0.9), 0, 0.01)
            face((x, 2.32, z - s * 0.13), 1.95, who, c, turn=0 if s > 0 else 180, glow=0.75)
    for s in (1, -1):
        bulbs((-9.5, 3.9, s * 9.8), (0, 3.5, s * 10.6), 0.8, 13, ["#FFD27A", "#FF8FA0", "#8FD6FF"], 7, 0.075)
        bulbs((0, 3.5, s * 10.6), (9.5, 3.9, s * 9.8), 0.8, 13, ["#FFD27A", "#FF8FA0", "#8FD6FF"], 7, 0.075)
    h1, h2 = stuff("Night hill a", "#33266B", rough=1), stuff("Night hill b", "#41318A", rough=1)
    hill((-40, -3, 95), 60, 16, 18, h1, 2)
    hill((55, -3, 110), 75, 20, 18, h1, 4)
    hill((5, -3, 190), 170, 40, 20, h2, 6)
    r = random.Random(8)
    for i in range(70):
        x = r.uniform(-85, 100)
        z = 80 if x < 15 else 92
        speck("window", (x, -2.5 + abs(r.gauss(0, 3.4)), z - 5), 0.26, stuff("Window", "#FFD27A", glow=5))
    for i in range(130):
        a, e = r.uniform(-0.9, 0.9), r.uniform(0.02, 0.5)
        R = 420
        q = r.uniform(0.35, 1.0)
        speck("star", (R * math.sin(a), R * math.sin(e), R * math.cos(a)), q, stuff("Star", "#FFF3D8", glow=3))
    egg("moon", (62, 41, 330), (12, 12, 12), stuff("Moon", "#FFF1C9", glow=1.6), 32, 20)
    sky([(-1, "#2A1D5C"), (-0.02, "#4B2F86"), (0.0, "#7A4AA8"), (0.05, "#8A55B4"), (0.16, "#5A3FA6"), (0.45, "#2E2670"), (1, "#1A1A4E")], 0.75, 1.0)
    lamp("SPOT", (0, 11, -3), (0, 0, 0), 2600, "#FFE6BE", 1.2, 62)
    lamp("AREA", (-6, 5, -7), (0, 0.8, 0), 260, "#FFC9A6", 3)
    lamp("AREA", (8, 5, 6), (0, 0.8, 0), 420, "#8C7BFF", 3)
    lamp("AREA", (-8, 5, 7), (0, 0.8, 0), 380, "#FF7F9C", 3)
    lamp("AREA", (0, 6.5, 6.5), (0, -0.5, 10.5), 300, "#B49BFF", 5)


# ---- the two in it

def put(name, at, turn, gloves, head=(0, 0, 0), lean=0.0, look=0, ghost=0.0, hide_bod=False):
    """One of the boxers standing in the ring: gloves = ((x, y, z, down, yaw) left, right) before them."""
    who = next(p for p in bx.PEOPLE if p[0] == name)
    parts = bx.person(who)
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    root = Matrix.Translation(U(at)) @ Matrix.Rotation(-math.radians(turn), 4, "Z")
    for ob in parts:
        word = ob.name[len(name) + 1:].split(" ")[0]
        p = kit.back(ob.location)
        m = Matrix.Identity(4)
        if word.startswith("Glove"):
            x, y, z, down, yaw = gloves[0 if word.endswith(".L") else 1]
            p = Vector((x, y, z))
            m = (Matrix.Rotation(-math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(down), 4, "X"))
        elif word == "Head":
            p = p + Vector((lean, -abs(lean) * 0.12, 0)) + Vector((0, 0, 0.04))
            m = (Matrix.Rotation(-math.radians(head[1]), 4, "Z") @ Matrix.Rotation(math.radians(head[0]), 4, "X") @ Matrix.Rotation(math.radians(head[2]), 4, "Y"))
        elif word == "Body":
            m = Matrix.Rotation(math.atan2(lean, 0.6), 4, "Y")
        elif word in ("Thigh.L", "Shin.L", "Shoe.L"):
            p = p + Vector((-0.03, 0, 0.10 if word != "Thigh.L" else 0.04))
        elif word in ("Thigh.R", "Shin.R", "Shoe.R"):
            p = p + Vector((0.03, 0, -0.09 if word != "Thigh.R" else -0.03))
        ob.matrix_world = root @ Matrix.Translation(U(p)) @ m
        if word == "Head" and look and ob.name.endswith("Head"):
            for q in ob.data.uv_layers["UVMap"].data:
                if q.uv[0] > 0.001:
                    q.uv[0] += look / 8
        if ghost and not word.startswith("Glove"):
            for sl in ob.material_slots:
                sl.link = "OBJECT"
                sl.material = see_through(ob.data.materials[sl.slot_index], ghost)
    return parts


def see_through(m, a):
    n = m.name + " ghost"
    if n in bpy.data.materials:
        return bpy.data.materials[n]
    g = m.copy()
    g.name = n
    nt = g.node_tree
    out = kit.node_of(g, "OUTPUT_MATERIAL")
    p = kit.node_of(g)
    tr, mix, lw = nt.nodes.new("ShaderNodeBsdfTransparent"), nt.nodes.new("ShaderNodeMixShader"), nt.nodes.new("ShaderNodeLayerWeight")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    lw.inputs[0].default_value = 0.25
    f = nt.nodes.new("ShaderNodeMath")
    f.operation = "MULTIPLY_ADD"
    f.inputs[1].default_value, f.inputs[2].default_value = 0.55, a
    nt.links.new(lw.outputs[1], f.inputs[0])
    b = nt.nodes.new("ShaderNodeMath")  # (its back faces not at all)
    b.operation = "MULTIPLY"
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(geo.outputs["Backfacing"], inv.inputs[1])
    nt.links.new(f.outputs[0], b.inputs[0])
    nt.links.new(inv.outputs[0], b.inputs[1])
    lp, one, c = nt.nodes.new("ShaderNodeLightPath"), nt.nodes.new("ShaderNodeMath"), nt.nodes.new("ShaderNodeMath")  # (its nearest surface alone, as the game's depth pass has it)
    one.operation, c.operation = "LESS_THAN", "MULTIPLY"
    one.inputs[1].default_value = 0.5
    nt.links.new(lp.outputs["Transparent Depth"], one.inputs[0])
    nt.links.new(b.outputs[0], c.inputs[0])
    nt.links.new(one.outputs[0], c.inputs[1])
    nt.links.new(c.outputs[0], mix.inputs[0])
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(p.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    return g


GUARD = ((-0.235, 0.985, 0.32, -62, 8), (0.235, 1.01, 0.32, -62, -8))


def hide(*words):
    for ob in bpy.data.objects:
        if any(ob.name.startswith(w) for w in words):
            ob.hide_render = True


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    of = lambda key, d: a[a.index(key) + 1] if key in a else d
    where, samples, part, view = a[0], int(of("--samples", 64)), float(of("--part", 1)), of("--view", "solo")
    kit.clear()
    {"sea": sea, "club": club, "night": night}[where]()
    kit.cycles(samples, exposure={"sea": 0.0, "club": 0.05, "night": 0.12}[where])
    size = (int(1920 * part), int(1080 * part))
    out = os.path.join(kit.PREVIEWS, f"{where}_{view}.png")
    them = of("--them", {"sea": "Genti", "club": "Lori", "night": "Mbreti"}[where])
    if view == "solo":  # (the ring's middle is 1.6 ahead of the fight's: Wii's, kept)
        f = -1.6
        put("You", (0, 0, f - 0.99), 0, ((-0.33, 1.00, 0.40, -55, 12), (0.36, 1.03, 0.42, -55, -12)), ghost=0.15)
        put(them, (0, 0, f + 0.99), 180, GUARD, look=0)
        hide("post near", "rope near")
        kit.film(out, (0.04, 1.30, f - 3.34), 8.9, fov=30, size=size)
    elif view in ("versus", "back"):
        s = 1 if view == "versus" else -1
        p1, p2 = (0, 0, -0.99), (0, 0, 0.99)
        g = ((-0.33, 1.00, 0.40, -55, 12), (0.36, 1.03, 0.42, -55, -12))
        put("You", p1, 0, g if s > 0 else GUARD, ghost=0.15 if s > 0 else 0)
        put("You2", p2, 180, GUARD if s > 0 else g, ghost=0 if s > 0 else 0.20)
        for ob in bpy.data.objects:
            if ob.name.startswith(("rope near", "rope far", "post near", "post far")) and (kit.back(ob.matrix_world @ ob.data.vertices[0].co).z < 0) == (s > 0) and ob.name.startswith(("rope near", "rope far", "post")):
                ob.hide_render = True
        kit.film(out, (0.04 * s, 1.30, -3.34 * s), 8.9, yaw=0 if s > 0 else 180, fov=30, size=(int(958 * part), int(1080 * part)))
    print("wrote", out)


if __name__ == "__main__":
    main()
