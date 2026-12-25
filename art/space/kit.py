"""What Yjet!'s models share (2026-12-24): Vrapo!'s kit (art/vrapo/vk.py: cages, paint in the corners, Unity's axes), this game's colours, and the shapes a small clean model is made of."""
import math
import os
import sys

from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.append(os.path.join(REPO, "art", "vrapo"))
import vk  # noqa: E402
import plants  # noqa: E402,F401

GAME = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Space")
ART = os.path.join(GAME, "Art")
PREVIEWS = os.path.join(HERE, "previews")
TAU = 2 * math.pi

# "Main": the part of a model that takes another colour on another planet (COATS below). It is painted: the gradient is in the corners (the attribute "Paint").
vk.COLOURS.update({
    "Main": "#FFFFFF", "Bark": "#FFFFFF", "Stalk": "#FFFFFF", "Spots": "#FFF6E4", "Stick": "#FFF8EC", "Sugar White": "#FFFDF6", "Bloom": "#FF8DB8", "Nut": "#8A5237",
    "Star Skin": "#FFFFFF", "Star Eye": "#2A1D33", "Star Glint": "#FFFFFF", "Star Blush": "#FF9A5C",
})
vk.RAMPS.update({
    "leaf": [(0.0, "#1F7560"), (0.30, "#2F9A5C"), (0.65, "#63C04E"), (1.0, "#B9E45F")],
    "pine": [(0.0, "#1B5E5C"), (0.45, "#2B8C62"), (0.85, "#5DB65E"), (1.0, "#9AD766")],
    "palm": [(0.0, "#1F7553"), (0.45, "#46A84C"), (1.0, "#B6E25C")],
    "bark": [(0.0, "#6A4334"), (0.5, "#925F41"), (1.0, "#B98253")],
    "cactus": [(0.0, "#237058"), (0.5, "#43A364"), (1.0, "#A2DA6C")],
    "stone": [(0.0, "#77757F"), (0.5, "#A9A6AC"), (1.0, "#E6E1DC")],
    "violet": [(0.0, "#6C4FC0"), (0.4, "#9C7BF0"), (0.75, "#93CDFF"), (1.0, "#F2FCFF")],
    "cap": [(0.0, "#5B3AA0"), (0.45, "#8A5BDB"), (1.0, "#C9A4FF")],
    "stalk": [(0.0, "#B79BB4"), (0.5, "#EADCE2"), (1.0, "#FFF6EC")],
    "sweet": [(0.0, "#E0508F"), (0.5, "#FF7FB0"), (1.0, "#FFA9CB")],
    "star": [(0.0, "#F59A1F"), (0.45, "#FFC02E"), (0.8, "#FFDC5A"), (1.0, "#FFF1A6")],
    # the other planets' coats
    "snow": [(0.0, "#3E8BA6"), (0.45, "#7FBFD4"), (0.80, "#DDF1F8"), (1.0, "#FFFFFF")],
    "sandstone": [(0.0, "#A6583C"), (0.4, "#D07C4B"), (1.0, "#FFCF93")],
    "basalt": [(0.0, "#3A2B3E"), (0.5, "#5F4759"), (1.0, "#9A7980")],
    "moon": [(0.0, "#7A7084"), (0.5, "#ACA2AC"), (1.0, "#EAE2DE")],
    "rose": [(0.0, "#A83F9A"), (0.45, "#F07AC0"), (1.0, "#FFE6F6")],
    "ice": [(0.0, "#3F86C2"), (0.5, "#8FD0EE"), (1.0, "#F0FCFF")],
    "ember": [(0.0, "#C23A22"), (0.45, "#FF7A33"), (0.8, "#FFB84A"), (1.0, "#FFF0B0")],
    "teal": [(0.0, "#1F7F86"), (0.5, "#3FC0AE"), (1.0, "#B6F2CF")],
    "mint": [(0.0, "#2FA58C"), (0.5, "#6FDCBC"), (1.0, "#A6F0D8")],
})
vk.GLOSS.update({"Star": 0.30, "Eye": 0.9})
vk.GLOW.update({"Glint": 1.0})

# One model, several planets: its "Main" in another gradient, from dark to light, and how much it glows by itself. (the name the game knows: the model, the gradient, the glow)
COATS = {
    "PineSnow": ("Pine", "snow", 0.0),
    "RockSand": ("Rock", "sandstone", 0.0), "RockLava": ("Rock", "basalt", 0.0), "RockMoon": ("Rock", "moon", 0.0),
    "CrystalRose": ("Crystal", "rose", 0.15), "CrystalIce": ("Crystal", "ice", 0.15), "CrystalEmber": ("Crystal", "ember", 0.6),
    "MushroomTeal": ("Mushroom", "teal", 0.0), "LollipopMint": ("Lollipop", "mint", 0.0),
}
SHUT = ("Spots", "Star Eye", "Star Glint", "Star Blush")       # (what lies on another surface throws no shade on it)


def turned(profile, around, wave=0.0, waves=0, twist=0.0):
    """Rows of a turned thing: (height, radius) from below."""
    return [[(math.cos(TAU * j / around + twist * i) * r * (1 + wave * math.cos(waves * TAU * j / around)), h, math.sin(TAU * j / around + twist * i) * r * (1 + wave * math.cos(waves * TAU * j / around)))
             for j in range(1 if r <= 1e-4 else around)] for i, (h, r) in enumerate(profile)]


def round_(points, steps):
    """A profile through a few (height, radius) points, bent softly (Catmull-Rom)."""
    P = [Vector((a, b, 0)) for a, b in points]
    P = [P[0]] + P + [P[-1]]
    out = []
    for i in range(1, len(P) - 2):
        for k in range(steps):
            t = k / steps
            a, b, c, d = P[i - 1], P[i], P[i + 1], P[i + 2]
            q = 0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - 3 * c + d - a) * t ** 3)
            out.append((q.x, max(0.0, q.y)))
    out.append((points[-1][0], points[-1][1]))
    return out


def lump(p, centre, reach, n, mat="Main", paint=None, sway=0.0):
    """One closed surface round a middle, without poles or seams: a cube's grid of n x n a side blown up; reach(direction) = how far it goes."""
    import bmesh  # noqa: F401
    p.tags.append(None)
    t = len(p.tags)
    seen, faces = {}, []
    if isinstance(paint, tuple):
        paint = vk.upward(*paint)

    def corner(axis, sign, a, b):
        q = [0, 0, 0]
        q[axis], q[(axis + 1) % 3], q[(axis + 2) % 3] = sign * n, 2 * a - n, 2 * b - n
        key = tuple(q)
        if key not in seen:
            # (the tangent keeps the squares alike)
            d = Vector([math.tan(math.pi / 4 * v / n) for v in q]).normalized()
            v = p.bm.verts.new(vk.U(Vector(centre) + d * reach(d)))
            v[p.layer] = t
            p.paint.append((v, paint, sway, 0, 0))
            seen[key] = v
        return seen[key]
    for axis in range(3):
        for sign in (-1, 1):
            for a in range(n):
                for b in range(n):
                    f = p.bm.faces.new([corner(axis, sign, a, b), corner(axis, sign, a + 1, b), corner(axis, sign, a + 1, b + 1), corner(axis, sign, a, b + 1)])
                    f.material_index = p.slot(mat)
                    f.smooth = True
                    faces.append(f)
    if paint is not None:
        p.painted.add(mat)
    for f in faces:
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - vk.U(centre)) < 0:
            f.normal_flip()
    return faces


def melted(centre, balls, soft):
    """How far a heap of balls ((x, y, z), r) reaches from a middle inside it, where they meet melted into each other."""
    centre = Vector(centre)
    B = [(Vector(c) - centre, r) for c, r in balls]

    def reach(d):
        def far(s):
            e = [(d * s - c).length - r for c, r in B]
            m = min(e)
            return m - soft * math.log(sum(math.exp(-(x - m) / soft) for x in e))
        lo, hi = 0.0, 6.0
        s = hi
        while s > 0 and far(s) > 0:
            s -= 0.05
        lo, hi = max(0.0, s), s + 0.05
        for _ in range(16):
            m = (lo + hi) / 2
            lo, hi = (m, hi) if far(m) < 0 else (lo, m)
        return hi
    return reach
