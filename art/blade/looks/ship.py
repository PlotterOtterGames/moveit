"""Look 2: the deck of a sailing ship on a bright afternoon, looking aft: the cabin's doors, the wheel above them, the sea on both sides."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import pk
from pk import Piece, TAU, Vector, lerp, mat

W, AFT, FORE = 2.75, 6.6, -6.5


def half(y):
    """Half the deck's width: a little narrower toward the ends."""
    return W - 0.018 * max(0.0, y - 1.0) ** 1.7 - 0.012 * max(0.0, -y - 1.0) ** 2


def rope(b, a, c, sag, r, m, n=14):
    a, c = Vector(a), Vector(c)
    b.tube([a.lerp(c, i / n) - Vector((0, 0, sag * 4 * (i / n) * (1 - i / n))) for i in range(n + 1)], r, m, 6, caps=False)


def barrel(b, at, r, h, wood, iron, turn=None):
    prof = [(r * 0.80, 0.0), (r * 0.84, 0.01), (r * 0.95, h * 0.25), (r, h * 0.5), (r * 0.95, h * 0.75), (r * 0.84, h - 0.01), (r * 0.80, h), (r * 0.76, h), (r * 0.75, h - 0.03), (0.001, h - 0.03)]
    b.turned(prof, wood, at, 28, turn)
    for z, k in ((0.10, 0.895), (0.32, 0.982), (0.68, 0.982), (0.90, 0.895)):
        b.turned([(r * k, h * z - 0.022), (r * k + 0.012, h * z - 0.018), (r * k + 0.012, h * z + 0.018), (r * k, h * z + 0.022)], iron, at, 28, turn)


def crate(b, x, y, z, s, m, dark, turn=0):
    b.box(x - s / 2, x + s / 2, y - s / 2, y + s / 2, z, z + s, m, 0.012, turn)
    M = pk.Matrix.Rotation(math.radians(turn), 3, "Z")
    c = Vector((x, y, z + s / 2))
    e = s / 2 + 0.004
    for ax in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        n, t = Vector((ax[0], ax[1], 0)), Vector((-ax[1], ax[0], 0))
        for u, v, a, h in ((0, 0.42, 1.0, 0.16), (0, -0.42, 1.0, 0.16), (0.42, 0, 0.16, 0.70), (-0.42, 0, 0.16, 0.70)):
            p = [c + M @ (n * (e + 0.012 * q) + t * (s * (u + a * i / 2)) + Vector((0, 0, s * (v + h * j / 2)))) for q in (0, 1) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            b.quads([p[:4], p[4:]], dark, around=True)
            b.cap(p[4:], dark)


def cloud(b, at, s, m, seed):
    rnd = random.Random(seed)
    for i in range(8):
        t = i / 7 * 2 - 1
        r = s * (0.42 * (1 - t * t) + 0.16) * rnd.uniform(0.85, 1.15)
        b.ball((at[0] + t * s * 1.25, at[1] + rnd.uniform(-0.2, 0.2) * s, at[2] + r * 0.62 + rnd.uniform(0, 0.12) * s), (r * 1.15, r, r * 0.9), m, 3, rough=0.10, seed=seed + i, flat=None)


def build():
    deck = pk.boards("Deck", "#E6B07A", "#D49C62", "#7E5030", long=2.6, wide=0.175, rough=0.55, spec=0.3, grain=0.09, gap_size=0.007)
    planks = pk.boards("Planks", "#B9794C", "#A96B41", "#6B4128", long=1.9, wide=0.20, rough=0.6, plane="xz", grain=0.10, gap_size=0.008)
    hullside = pk.boards("Hull", "#B9794C", "#A96B41", "#6B4128", long=1.9, wide=0.20, rough=0.6, plane="yz", grain=0.10, gap_size=0.008)
    trim = mat("Trim", "#8A5236", rough=0.5, wander=0.10, size=0.5, coat=0.15)
    pale = mat("Pale wood", "#E2B27E", rough=0.5, wander=0.10, size=0.5, coat=0.1)
    teal = mat("Teal paint", "#2F9C97", rough=0.5, wander=0.07, size=0.6, coat=0.1)
    gold = mat("Gold", "#F0B94A", rough=0.3, metal=0.85, wander=0.04)
    iron = mat("Iron", "#4B5560", rough=0.45, metal=0.5, wander=0.08)
    hemp = mat("Rope", "#D9BE8C", rough=0.95, wander=0.10, size=0.2)
    sail = mat("Sail", "#FBF1DC", rough=0.95, wander=0.04, size=1.0, through=0.2)
    stripe = mat("Sail stripe", "#DE5548", rough=0.95, wander=0.05, size=1.0, through=0.2)
    pane = mat("Window pane", "#FFD98A", glow=1.5, wander=0.08, size=0.3)

    b = Piece("Ship")
    ys = [FORE + (AFT - FORE) * i / 26 for i in range(27)]
    b.quads([[(-half(y) - 0.05, y, 0) for y in ys], [(0, y, 0) for y in ys], [(half(y) + 0.05, y, 0) for y in ys]], deck, flip=True)
    # the bulwarks: planks, a waterway, posts, a broad rail; ports cut in dark
    for s in (-1, 1):
        x = lambda y, o=0.0: s * (half(y) + o)
        b.quads([[(x(y), y, 0) for y in ys], [(x(y), y, 0.78) for y in ys]], hullside, flip=s < 0)
        b.quads([[(x(y, -0.10), y, 0.0) for y in ys], [(x(y, -0.09), y, 0.075) for y in ys], [(x(y), y, 0.09) for y in ys]], trim, flip=s < 0)
        for i in range(1, 26, 2):
            y = ys[i]
            b.box(x(y, -0.05) - 0.05, x(y, -0.05) + 0.05, y - 0.045, y + 0.045, 0.0, 0.80, trim, 0.012)
        b.tube([(x(y, 0.02), y, 0.82) for y in ys], 0.12, pale, 8, up=(0, 0, 1), squash=0.42)
        b.quads([[(x(y, -0.012), y, 0.50) for y in ys], [(x(y, -0.012), y, 0.62) for y in ys]], teal, flip=s < 0)
        # belaying pins with coils of rope
        for i, y in enumerate((2.55, 2.85, 3.15, 4.9, 5.2)):
            q = Vector((x(y, -0.10), y, 0.74))
            b.tube([q - Vector((0, 0, 0.16)), q + Vector((0, 0, 0.17))], 0.017, pale, 8)
            for k in range(3):
                b.tube([(q.x - s * 0.02 + 0.02 * math.cos(TAU * j / 14) * 1.2, q.y + 0.075 * math.sin(TAU * j / 14), q.z - 0.13 + 0.12 * math.cos(TAU * j / 14) - 0.02 * k) for j in range(14)], 0.013, hemp, 6, closed=True)
        # the shrouds: a ladder of rope up to the mast
        top = Vector((s * 0.35, 4.1, 7.2))
        foot = [Vector((x(y, 0.10), y, 0.90)) for y in (3.1, 3.55, 4.0, 4.45)]
        for f in foot:
            b.ball(f - Vector((0, 0, 0.03)), (0.055, 0.055, 0.065), iron, 2)
            b.tube([f, top], 0.017, hemp, 6, caps=False)
        for k in range(1, 17):
            t = k * 0.052
            rope(b, foot[0].lerp(top, t), foot[-1].lerp(top, t), 0.012, 0.011, hemp, 6)
    # aft: the cabin under the quarterdeck
    H = 1.72
    hw = half(AFT)
    b.quads([[(-hw, AFT, 0), (hw, AFT, 0)], [(-hw, AFT, H), (hw, AFT, H)]], planks)
    b.box(-hw - 0.05, hw + 0.05, AFT - 0.24, AFT + 3.4, H, H + 0.13, pale, 0.03)
    b.box(-hw - 0.02, hw + 0.02, AFT - 0.17, AFT - 0.01, H - 0.12, H, trim, 0.02)
    b.quads([[(-hw, AFT - 0.012, H - 0.30), (hw, AFT - 0.012, H - 0.30)], [(-hw, AFT - 0.012, H - 0.12), (hw, AFT - 0.012, H - 0.12)]], teal)
    # the doors: two leaves, arched, a small pane in each
    for s in (-1, 1):
        n = 10
        o = [(0, 0.06), (s * 0.50, 0.06), (s * 0.50, 1.02)] + [(s * 0.50 * math.cos(math.pi / 2 * i / n), 1.02 + 0.34 * math.sin(math.pi / 2 * i / n)) for i in range(1, n + 1)]
        b.slab([(s * 0.006 + p[0] * 0.985, p[1]) for p in o], AFT - 0.055, AFT, teal)
        b.box(min(s * 0.13, s * 0.38), max(s * 0.13, s * 0.38), AFT - 0.066, AFT - 0.05, 0.72, 1.06, pane, 0.0)
        for a, c, z0, z1 in ((0.10, 0.41, 0.68, 0.72), (0.10, 0.41, 1.06, 1.10), (0.10, 0.14, 0.68, 1.10), (0.37, 0.41, 0.68, 1.10), (0.24, 0.27, 0.70, 1.08)):
            b.box(min(s * a, s * c), max(s * a, s * c), AFT - 0.085, AFT - 0.05, z0, z1, gold if a != 0.24 else pale, 0.006)
        b.box(min(s * 0.10, s * 0.41), max(s * 0.10, s * 0.41), AFT - 0.075, AFT - 0.05, 0.20, 0.56, mat("Teal dark", "#25827E", rough=0.5, wander=0.05), 0.012)
        b.ball((s * 0.065, AFT - 0.09, 0.60), 0.030, gold, 2)
    fr = [(-0.53, 0.0), (-0.53, 1.02)] + [(-0.53 * math.cos(math.pi * i / 16), 1.02 + 0.37 * math.sin(math.pi * i / 16)) for i in range(1, 16)] + [(0.53, 1.02), (0.53, 0.0)]
    b.tube([(p[0], AFT - 0.03, p[1]) for p in fr], 0.055, pale, 8, up=(0, -1, 0))
    # round windows either side, lanterns between
    for s in (-1, 1):
        c = Vector((s * 1.32, AFT, 0.92))
        b.turned([(0.19, 0.0), (0.001, 0.001)], pane, c - Vector((0, 0.02, 0)), 28, pk.Matrix.Rotation(math.pi / 2, 3, "X"))
        b.tube([c + Vector((math.cos(TAU * i / 28) * 0.22, -0.03, math.sin(TAU * i / 28) * 0.22)) for i in range(28)], 0.040, gold, 8, closed=True, up=(0, -1, 0))
        for a in (0, math.pi / 2):
            d = Vector((math.cos(a), 0, math.sin(a))) * 0.2
            b.tube([c - d - Vector((0, 0.03, 0)), c + d - Vector((0, 0.03, 0))], 0.013, gold, 6)
    # stairs up both sides
    for s in (-1, 1):
        x0, x1 = s * (hw - 0.02), s * (hw - 0.62)
        for i in range(7):
            z = H * (i + 1) / 8
            y = AFT - 1.25 + 1.05 * i / 7
            b.box(min(x0, x1), max(x0, x1), y, y + 0.23, z - 0.045, z, pale, 0.012)
        for xx in (x0, x1):
            b.tube([(xx, AFT - 1.32, 0.02), (xx, AFT - 0.12, H + 0.02)], 0.10, trim, 4, up=(1, 0, 0), squash=0.35)
        b.tube([(x1, AFT - 1.30, 0.80), (x1, AFT - 0.10, H + 0.80)], 0.035, pale, 10)
        for t in (0.0, 0.33, 0.66, 1.0):
            p = Vector((x1, AFT - 1.30, 0.0)).lerp(Vector((x1, AFT - 0.10, H + 0.02)), t)
            b.tube([p, p + Vector((0, 0, 0.80))], 0.022, trim, 8)
    # the balustrade above, the wheel, the lanterns, the mizzen mast with its sail
    zr = H + 0.13
    inner = hw - 0.66
    b.tube([(-inner, AFT - 0.10, zr + 0.62), (inner, AFT - 0.10, zr + 0.62)], 0.05, pale, 8)
    n = 13
    for i in range(n):
        x = lerp(-inner + 0.05, inner - 0.05, i / (n - 1))
        b.turned([(0.030, 0), (0.030, 0.05), (0.018, 0.10), (0.036, 0.26), (0.018, 0.42), (0.028, 0.52), (0.028, 0.60)], pale, (x, AFT - 0.10, zr), 10)
    wy, wz = AFT + 1.05, zr + 0.98
    b.tube([(math.cos(TAU * i / 32) * 0.46, wy, wz + math.sin(TAU * i / 32) * 0.46) for i in range(32)], 0.042, trim, 8, closed=True, up=(0, -1, 0))
    b.turned([(0.10, -0.06), (0.11, 0.0), (0.10, 0.06)], gold, (0, wy, wz), 20, pk.Matrix.Rotation(math.pi / 2, 3, "X"))
    for i in range(8):
        a = TAU * i / 8 + TAU / 16
        d = Vector((math.cos(a), 0, math.sin(a)))
        b.tube([(0, wy, wz), Vector((0, wy, wz)) + d * 0.46, Vector((0, wy, wz)) + d * 0.54, Vector((0, wy, wz)) + d * 0.66], [0.020, 0.020, 0.032, 0.018], trim, 8)
    b.box(-0.10, 0.10, wy + 0.05, wy + 0.25, zr, wz + 0.05, trim, 0.02)
    for s in (-1, 1):
        q = Vector((s * (inner - 0.0), AFT - 0.10, zr + 0.66))
        b.tube([q, q + Vector((0, 0, 0.10))], 0.03, gold, 10)
        b.turned([(0.075, 0.10), (0.085, 0.13), (0.095, 0.15), (0.095, 0.16)], gold, q, 8)
        b.turned([(0.080, 0.16), (0.092, 0.34)], pane, q, 8)
        b.turned([(0.115, 0.34), (0.115, 0.36), (0.05, 0.44), (0.015, 0.47), (0.015, 0.52), (0.001, 0.53)], gold, q, 8)
    my = AFT + 2.0
    b.tube([(0, my, zr), (0, my + 0.25, 11.0)], [0.17, 0.10], pale, 16)
    gaff0, gaff1 = Vector((0, my, 3.05)), Vector((0, my, 7.6))
    # its sail: broad stripes, full of wind
    cols, rows_ = 24, 14
    P = []
    for j in range(rows_ + 1):
        v = j / rows_
        wd = lerp(2.35, 1.75, v)
        z = lerp(3.35, 7.4, v)
        P.append([(lerp(-wd, wd, i / cols), my + 0.25 - 0.62 * math.sin(math.pi * i / cols) * math.sin(math.pi * (0.16 + 0.78 * v)), z + 0.16 * math.sin(math.pi * i / cols) * (1 - v)) for i in range(cols + 1)])
    for k in range(6):
        c0, c1 = k * 4, k * 4 + 4
        b.quads([r[c0:c1 + 1] for r in P], stripe if k % 2 else sail)
        b.quads([[(p[0], p[1] + 0.012, p[2]) for p in r[c0:c1 + 1]] for r in P], stripe if k % 2 else sail, flip=True)
    b.tube([(-2.05, my + 0.2, 7.5), (2.05, my + 0.2, 7.5)], [0.05, 0.05], trim, 10)
    b.tube([(-2.6, my + 0.2, 3.22), (2.6, my + 0.2, 3.22)], [0.055, 0.055], trim, 10)
    for s in (-1, 1):
        rope(b, (s * 2.55, my + 0.2, 3.22), (s * (hw + 0.05), AFT + 0.6, zr + 0.1), 0.05, 0.014, hemp)
        rope(b, (s * 2.0, my + 0.2, 7.5), (0, my + 0.2, 9.8), 0.0, 0.014, hemp, 2)
    # a string of small flags from the mast over the deck
    A, C = Vector((0.0, my - 0.2, 8.6)), Vector((2.5, -2.0, 5.2))
    for A, C, sd in ((Vector((-0.2, my, 8.4)), Vector((-2.9, 1.2, 4.7)), 0), (Vector((0.2, my, 8.4)), Vector((2.9, 1.2, 4.7)), 3)):
        rope(b, A, C, 0.35, 0.012, hemp, 20)
        cs = [stripe, sail, teal, mat("Flag yellow", "#F3BE45", rough=0.95, wander=0.05, through=0.2)]
        for i in range(1, 15):
            t = i / 15
            p = A.lerp(C, t) - Vector((0, 0, 0.35 * 4 * t * (1 - t)))
            d = (C - A).normalized()
            m = cs[(i + sd) % 4]
            tri = [p - d * 0.13, p + d * 0.13, p + Vector((0.03, 0.02, -0.34))]
            b.cap(tri, m)
            b.cap(tri, m, flip=True)
    # things on the deck: barrels, crates, a coil, a chest of practice swords
    oak = pk.boards("Staves", "#B87C4E", "#A66E43", "#6B4128", long=5, wide=0.085, rough=0.6, plane="yz", turn=0, grain=0.08)
    oak = mat("Barrel oak", "#B27749", rough=0.6, wander=0.14, size=0.25)
    barrel(b, (-2.12, 4.55, 0), 0.31, 0.74, oak, iron)
    barrel(b, (-2.20, 3.86, 0), 0.29, 0.68, oak, iron)
    barrel(b, (2.18, 5.0, 0), 0.31, 0.74, oak, iron)
    crate(b, 2.10, 3.95, 0, 0.62, pale, trim, 8)
    crate(b, 2.16, 3.98, 0.62, 0.42, pale, trim, -14)
    for k in range(5):
        r = 0.27 - 0.012 * k
        b.tube([(-2.02 + math.cos(TAU * i / 24) * r, 2.35 + math.sin(TAU * i / 24) * r, 0.03 + 0.045 * k) for i in range(24)], 0.026, hemp, 8, closed=True)
    # a rack against the bulwark with practice swords in it
    for i, c in enumerate(("#E9B23C", "#4E9A62", "#D9533F")):
        q = Vector((2.45, 1.55 + i * 0.17, 0))
        m = mat("Blade " + c, c, rough=0.4, spec=0.4, wander=0.04, coat=0.25)
        d = Vector((0.12, 0.0, 1.0)).normalized()
        b.tube([q + d * 0.32, q + d * 1.02, q + d * 1.10], [0.030, 0.027, 0.005], m, 10, squash=0.5, up=(1, 0, 0))
        b.box(q.x + 0.02, q.x + 0.06, q.y - 0.07, q.y + 0.07, 0.29, 0.325, gold, 0.012)
        b.tube([q + d * 0.10, q + d * 0.30], 0.018, mat("Grip", "#5B3F2E", rough=0.8), 10)
    b.box(2.33, 2.62, 1.35, 2.1, 0.0, 0.26, trim, 0.02)
    b.finish(sharp=40)

    # the sea, far islands, clouds
    o = Piece("Sea")
    sea = mat("Sea", "#2FA9C4", rough=0.18, spec=0.5, wander=0.0)
    nt = sea.node_tree
    p = nt.nodes["Principled BSDF"]
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    n1 = nt.nodes.new("ShaderNodeTexNoise")
    n1.inputs["Scale"].default_value, n1.inputs["Detail"].default_value = 0.35, 4
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (0.5, 1.4, 1)
    nt.links.new(geo.outputs["Position"], mp.inputs[0])
    nt.links.new(mp.outputs[0], n1.inputs["Vector"])
    r = nt.nodes.new("ShaderNodeValToRGB")
    for e, (q, c) in zip((r.color_ramp.elements[0], r.color_ramp.elements[1]), ((0.35, "#0E86B8"), (0.66, "#33BFD0"))):
        e.position, e.color = q, (*pk.srgb(c), 1)
    f = r.color_ramp.elements.new(0.74)
    f.color = (*pk.srgb("#C9F0EE"), 1)
    nt.links.new(n1.outputs[0], r.inputs[0])
    nt.links.new(r.outputs[0], p.inputs["Base Color"])
    o.quads([[(-900, -100, -2.6), (900, -100, -2.6)], [(-900, 1500, -2.6), (900, 1500, -2.6)]], sea)
    green, sand = mat("Island", "#5DB450", rough=0.95, wander=0.14, size=14), mat("Sand", "#F6E3B4", rough=0.95, wander=0.04, size=8)
    for x, y, rr, h in ((-105, 210, 48, 21), (-60, 240, 34, 14), (128, 260, 58, 26), (185, 230, 36, 15), (-230, 190, 60, 17)):
        o.ball((x, y, -4), (rr * 1.18, rr * 0.5, 5.0), sand, 4)
        o.ball((x, y + 3, -3), (rr, rr * 0.45, h), green, 4, rough=0.10, seed=int(x))
    o.finish(sharp=0)
    c = Piece("Clouds")
    cm = mat("Cloud", "#FFFDF8", rough=1.0, spec=0.0, wander=0.0, glow=0.35)
    for i, (x, y, z, s) in enumerate(((-190, 420, 48, 46), (-60, 470, 70, 38), (150, 450, 58, 52), (290, 400, 40, 40), (-330, 380, 80, 44), (40, 520, 108, 40), (-250, 520, 128, 50), (240, 520, 120, 44))):
        cloud(c, (x, y, z), s, cm, i * 5 + 1)
    c.finish(sharp=0)


def light():
    pk.world("#BFE9FB", "#0F6FD8", 1.1)
    pk.sun((-0.62, -0.45, 0.66), 4.6, "#FFE9C4", 1.6)


def fight(people=True):
    import hall
    hall.fight(people)


EYE, LOOK, FOV = (0.86, -1.95, 1.66), (0.20, 1.2, 0.98), 48

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    pk.clear()
    build()
    light()
    fight("--empty" not in args)
    pk.camera(EYE, LOOK, FOV)
    if "--wide" in args:
        pk.camera((7.5, -7.5, 5.2), (0, 2.6, 1.4), 50)
    part = float(args[args.index("--part") + 1]) if "--part" in args else 1.0
    n = int(args[args.index("--samples") + 1]) if "--samples" in args else 128
    pk.shoot(args[0], n, part, bounces=8, view="AgX", look="AgX - Punchy", exposure=0.75)
