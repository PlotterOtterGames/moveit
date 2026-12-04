"""Shpata!'s swords and shields as code (Blender 5.1, headless; build.py runs it), the overhaul of 2026-11-24 (the user:
"a complete polish of the sword game: graphics, animation, music, effects, models ... not an AI game"):

    Sword_Hero     the hero's knightly sword: a broad straight blade with a fuller, a crossguard with curled ends, a gem
    Sword_Wood     a wooden practice sword (the cadet's)
    Sword_Great    a two-handed great sword (the lake's champion: the Smash)
    Sword_Cutlass  a curved pirate cutlass with a knuckle guard
    Sword_Rapier   a fencer's rapier with a swept hilt and a cup
    Sword_Dragon   the Dragon Knight's jagged blade, wings for a guard, a glowing edge
    Staff_Wizard   the wizard's staff, a crystal orb at its head (glows)
    Shield_Sun     the hero's heater shield with a sun
    Shield_Crown   a heater shield with a crown (the castle's knights, the queen)
    Shield_Round   a round wooden shield with a star on its boss
    Shield_Skull   a pirate's buckler with a friendly skull
    Shield_Dragon  the Dragon Knight's spiked shield with a dragon's eye

Like the chibis and Superboks!'s gloves there are no textures: every face says which REGION it is in the second UV map
(u = region, v = baked ambient occlusion) and the game colours the regions per fighter (Tundu/Athlete's table), so one
sword is everyone's in their colours. A sword's grip is at the origin, its blade up (+Z, Unity +Y), its edges along X, its
flats facing -Y (Unity +Z); a shield's handle at the origin, its face toward -Y (the enemy), up +Z. Chibi-sized (a chibi is
1.52 m tall: a sword is about 0.9 m).
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "tools"))
sys.path.insert(0, os.path.join(HERE, "..", "chibi"))
import kit  # noqa: E402   (the chibis' mesh helpers)
import tundu_art as ta  # noqa: E402

UNITY_ART = os.path.join(ta.REPO, "unity", "MoveItGames", "Assets", "Games", "Sword", "Art")

# Region numbers: the colour table (Tundu/Athlete _Regions[], 24 at most); keep in step with SwordLooks.cs.
REGIONS = ["blade", "edge", "fuller", "guard", "grip", "pommel", "gem", "face", "rim", "emblem", "boss", "back", "strap",
           "glow", "dark", "light", "spare16", "spare17", "spare18", "spare19", "spare20", "spare21", "spare22", "spare23"]
R = {name: i for i, name in enumerate(REGIONS)}

PREVIEW = {"blade": "#D6DEEA", "edge": "#F4F7FF", "fuller": "#9FAAC0", "guard": "#FFC93C", "grip": "#7A4526",
           "pommel": "#FFC93C", "gem": "#E8403A", "face": "#2E6FE8", "rim": "#C9D3E2", "emblem": "#FFC93C",
           "boss": "#FFC93C", "back": "#9A6234", "strap": "#5A3420", "glow": "#7DF2FF", "dark": "#2A2238",
           "light": "#FFF6C8"}
for _n in REGIONS:
    PREVIEW.setdefault(_n, "#FF00FF")

UP, FWD, RIGHT = Vector((0, 0, 1)), Vector((0, -1, 0)), Vector((1, 0, 0))


class Shape(kit.Part):
    """kit.Part without bones: faces carry the sword kit's regions."""

    def __init__(self, name):
        super().__init__(name, weights={})

    def face(self, idx, region):
        self.faces.append(tuple(idx))
        self.freg.append(R[region] if isinstance(region, str) else region)

    def slab(self, outline, origin, sx, up, n, depth, region, side_region=None, weights=None, centre=(0.0, 0.0), back_region=None):
        """kit.Part.slab; back_region: its back's own region (the cap on the surface: a heater shield's wooden back,
        seen from behind the see-through hero; it took the rim's silver and read as a blank white card)."""
        idx = super().slab(outline, origin, sx, up, n, depth, R[region] if isinstance(region, str) else region,
                           R[side_region] if isinstance(side_region, str) else side_region, weights, centre)
        if back_region is not None:
            # the grid's caps come last, the back's fan before the front's
            k = len(outline)
            for f in range(len(self.freg) - 2 * k, len(self.freg) - k):
                self.freg[f] = R[back_region]
        return idx

    def lathe(self, profile, origin, axis, region, segs=24, caps=(False, False)):
        """A surface of revolution: profile = [(radius, along)] round axis through origin."""
        segs = kit.lod(segs, 8)
        axis = Vector(axis).normalized()
        o = Vector(origin)
        side = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
        u = axis.cross(side).normalized()
        w = axis.cross(u).normalized()
        rows = [[o + axis * a + (u * math.cos(2 * math.pi * k / segs) + w * math.sin(2 * math.pi * k / segs)) * r
                 for k in range(segs)] for r, a in profile]
        self.grid(rows, region if callable(region) else (lambda i, j, p: region), caps=caps)
        return self


def star(r_out, r_in, n=5, rot=90.0):
    pts = []
    for k in range(2 * n):
        a = math.radians(rot) + math.pi * k / n
        r = r_out if k % 2 == 0 else r_in
        pts.append((math.cos(a) * r, math.sin(a) * r))
    return pts


def disc(r, n=32, ry=None):
    ry = r if ry is None else ry
    return [(math.cos(2 * math.pi * k / n) * r, math.sin(2 * math.pi * k / n) * ry) for k in range(n)]


# ------------------------------------------------------------------------------------------------- swords

def blade(s, z0, z1, w, t, tip=0.16, curve=0.0, wave=0.0, fuller=True, regions=("blade", "edge", "fuller"), steps=14):
    """A blade from z0 to z1 (its middle line along +Z, bent by `curve` metres sideways at its tip, a cutlass's), w half
    wide, t half thick: a lens with bevelled edges (edge), a groove down the middle (fuller), its last `tip` share
    narrowing to a rounded point. `wave`: a jagged edge (the dragon's)."""
    steps = kit.lod(steps, 6)
    body_, edge, groove = regions
    # the cross-section: 10 points round (x along the width, y along the thickness)
    sec = [(-1.0, 0.0), (-0.62, 1.0), (-0.16, 0.72), (0.16, 0.72), (0.62, 1.0), (1.0, 0.0), (0.62, -1.0), (0.16, -0.72),
           (-0.16, -0.72), (-0.62, -1.0)]
    region_of = {0: edge, 4: edge, 5: edge, 9: edge, 2: groove if fuller else body_, 7: groove if fuller else body_}
    rows = []
    for k in range(steps):
        u = k / (steps - 1)
        z = z0 + (z1 - z0) * u
        narrow = 1.0 if u < 1 - tip else max(0.04, max(0.0, math.cos((u - (1 - tip)) / tip * math.pi / 2)) ** 0.8)
        ww = w * narrow * (1.0 + (wave * (1.0 if k % 2 else -0.6) if 0.1 < u < 1 - tip else 0.0))
        cx = curve * u * u
        rows.append([Vector((cx + x * ww, y * t * (0.6 + 0.4 * narrow), z)) for x, y in sec])
    tip_pt = Vector((curve, 0, z1 + w * 0.15))
    s.grid(rows, lambda i, j, p: region_of.get(j, body_), caps=(Vector((0, 0, z0)), tip_pt))
    return s


def grip_and_pommel(s, length=0.14, r=0.022, pommel=0.034, gem=True):
    """A wrapped grip down from the guard (z 0 .. -length), ridges of its wrap, a round pommel with a gem."""
    s.lathe([(r * 0.95, 0.0), (r, -0.01), (r, -length + 0.01), (r * 0.95, -length)], (0, 0, 0), (0, 0, 1), "grip", segs=14)
    n = 5
    for k in range(n):
        z = -length * (k + 0.5) / n
        ring = [Vector((math.cos(a) * (r + 0.002), math.sin(a) * (r + 0.002), z)) for a in [2 * math.pi * i / 14 for i in range(14)]]
        s.ring(ring, (0.004, 0.005), R["strap"], segs=5, front=UP)
    pz = -length - pommel * 0.8
    s.ellipsoid(Vector((0, 0, pz)), (pommel, pommel * 0.9, pommel), region=R["pommel"], segs=14, rings=9)
    if gem:
        for side in (1, -1):
            s.ellipsoid(Vector((0, side * pommel * 0.85, pz)), (pommel * 0.5, pommel * 0.22, pommel * 0.5), region=R["gem"],
                        segs=10, rings=6)


def crossguard(s, half=0.13, r=0.022, curl=0.05, region="guard", gem=True):
    """A crossguard along X at the blade's foot, thick in the middle, its ends curling toward the blade, a gem."""
    for side in (1, -1):
        path = kit.bezier([Vector((0, 0, 0.0)), Vector((side * half * 0.6, 0, 0.0)), Vector((side * half, 0, 0.02)),
                           Vector((side * (half + curl * 0.3), 0, curl))], 9)
        rads = [(r * (1.0 - 0.45 * k / 8), r * 0.8 * (1.0 - 0.4 * k / 8)) for k in range(9)]
        s.tube(path, rads, R[region], segs=10, front=FWD, caps=(False, True))
    s.ellipsoid(Vector((0, 0, 0)), (r * 1.6, r * 1.2, r * 1.5), region=R[region], segs=14, rings=9)
    if gem:
        for side in (1, -1):
            s.ellipsoid(Vector((0, side * r * 1.15, 0.002)), (r * 0.8, r * 0.25, r * 0.8), region=R["gem"], segs=10, rings=6)


def sword_hero():
    s = Shape("Sword_Hero")
    blade(s, 0.0, 0.66, 0.046, 0.012, tip=0.14)
    crossguard(s, half=0.135, r=0.022, curl=0.05)
    grip_and_pommel(s, length=0.14, r=0.021, pommel=0.032)
    return s


def sword_wood():
    s = Shape("Sword_Wood")
    blade(s, 0.0, 0.58, 0.042, 0.016, tip=0.1, fuller=False, regions=("blade", "blade", "blade"))
    # a plain cross bar and a wrapped grip
    s.tube([Vector((-0.11, 0, 0)), Vector((0.11, 0, 0))], (0.018, 0.024), R["guard"], segs=8, front=UP)
    grip_and_pommel(s, length=0.13, r=0.02, pommel=0.026, gem=False)
    return s


def sword_great():
    s = Shape("Sword_Great")
    blade(s, 0.0, 0.84, 0.064, 0.015, tip=0.12)
    crossguard(s, half=0.18, r=0.028, curl=0.08)
    grip_and_pommel(s, length=0.22, r=0.024, pommel=0.04)
    return s


def sword_cutlass():
    s = Shape("Sword_Cutlass")
    blade(s, 0.0, 0.6, 0.044, 0.011, tip=0.2, curve=0.09, fuller=False)
    # a short guard and a knuckle bow from the guard round the front of the hand to the pommel
    s.tube([Vector((-0.07, 0, 0)), Vector((0.07, 0, 0))], (0.016, 0.022), R["guard"], segs=8, front=UP)
    bow = kit.bezier([Vector((-0.06, 0, -0.005)), Vector((-0.12, 0, -0.07)), Vector((-0.06, 0, -0.16))], 10)
    s.tube(bow, (0.011, 0.011), R["guard"], segs=8, front=FWD)
    s.ellipsoid(Vector((0, 0, 0)), (0.05, 0.03, 0.022), region=R["guard"], segs=14, rings=8)
    grip_and_pommel(s, length=0.14, r=0.02, pommel=0.026, gem=False)
    return s


def sword_rapier():
    s = Shape("Sword_Rapier")
    blade(s, 0.0, 0.74, 0.016, 0.009, tip=0.06, fuller=False)
    # a cup over the guard, swept bars round the hand
    s.lathe([(0.012, 0.012), (0.04, 0.0), (0.06, -0.02), (0.062, -0.03)], (0, 0, 0.0), (0, 0, 1), "guard", segs=18)
    for side in (1, -1):
        bar = kit.bezier([Vector((side * 0.02, 0, -0.01)), Vector((side * 0.09, 0, -0.05)), Vector((side * 0.06, 0, -0.14)),
                          Vector((0, 0, -0.16))], 10)
        s.tube(bar, (0.008, 0.008), R["guard"], segs=6, front=FWD)
    s.tube([Vector((-0.1, 0, -0.005)), Vector((0.1, 0, -0.005))], (0.01, 0.01), R["guard"], segs=6, front=UP)
    grip_and_pommel(s, length=0.15, r=0.018, pommel=0.028)
    return s


def sword_dragon():
    s = Shape("Sword_Dragon")
    blade(s, 0.0, 0.72, 0.056, 0.013, tip=0.18, wave=0.22, regions=("blade", "glow", "fuller"))
    # the guard: two bat wings spreading from the blade's foot, an eye in the middle
    for side in (1, -1):
        wing = [(0.0, 0.0), (side * 0.06, 0.03), (side * 0.15, 0.06), (side * 0.18, 0.0), (side * 0.13, -0.01), (side * 0.11, -0.04),
                (side * 0.07, -0.02), (side * 0.04, -0.035)]
        if side < 0:
            wing = list(reversed(wing))
        s.slab(wing, Vector((0, 0.012, 0)), RIGHT, UP, FWD, 0.024, "guard", side_region="dark")
    s.ellipsoid(Vector((0, 0, 0.005)), (0.034, 0.026, 0.03), region=R["dark"], segs=14, rings=8)
    for side in (1, -1):
        s.ellipsoid(Vector((0, side * 0.024, 0.006)), (0.016, 0.006, 0.02), region=R["glow"], segs=10, rings=6)
    grip_and_pommel(s, length=0.15, r=0.021, pommel=0.03)
    return s


def staff_wizard():
    s = Shape("Staff_Wizard")
    # a long knotted staff (grip region: wood) from below the hand up to a forked head holding an orb
    path = kit.bezier([Vector((0, 0, -0.42)), Vector((0.01, 0, 0.1)), Vector((-0.01, 0, 0.55)), Vector((0, 0, 0.72))], 14)
    s.tube(path, [(0.022 + 0.004 * math.sin(k * 1.7), 0.022 + 0.004 * math.sin(k * 1.7)) for k in range(14)], R["grip"], segs=10,
           front=FWD)
    for side in (1, -1):
        prong = kit.bezier([Vector((0, 0, 0.7)), Vector((side * 0.07, 0, 0.78)), Vector((side * 0.05, 0, 0.9)), Vector((side * 0.01, 0, 0.94))], 9)
        s.tube(prong, [(0.016 * (1 - k / 10), 0.016 * (1 - k / 10)) for k in range(9)], R["grip"], segs=8, front=FWD, caps=(False, True))
    s.ellipsoid(Vector((0, 0, 0.83)), (0.07, 0.07, 0.07), region=R["glow"], segs=18, rings=12)
    s.ellipsoid(Vector((0, 0, 0.74)), (0.028, 0.028, 0.02), region=R["gem"], segs=12, rings=6)
    for z in (-0.02, 0.06):
        ring = [Vector((math.cos(a) * 0.026, math.sin(a) * 0.026, z)) for a in [2 * math.pi * i / 14 for i in range(14)]]
        s.ring(ring, (0.006, 0.008), R["guard"], segs=5, front=UP)
    return s


# ------------------------------------------------------------------------------------------------- shields

def bend(s, start, k):
    """Curves a shield (its vertices from index `start`) back at its sides: y += k * x^2 (its face round a vertical axis)."""
    for i in range(start, len(s.co)):
        c = s.co[i]
        s.co[i] = Vector((c.x, c.y + k * c.x * c.x, c.z))


def handle(s):
    """The back's handle: a strap the fist holds (at the origin) and an arm strap above it."""
    s.tube(kit.bezier([Vector((-0.07, 0.03, -0.02)), Vector((0.0, 0.07, -0.02)), Vector((0.07, 0.03, -0.02))], 8), (0.016, 0.01),
           R["strap"], segs=8, front=UP)
    s.tube(kit.bezier([Vector((-0.08, 0.03, 0.12)), Vector((0.0, 0.065, 0.12)), Vector((0.08, 0.03, 0.12))], 8), (0.018, 0.008),
           R["strap"], segs=8, front=UP)


def heater_outline(w=0.22, top=0.24, bottom=-0.3, n=36):
    """A heater shield's outline: a straight top with rounded corners, its sides curving in to a point at the bottom."""
    pts = []
    for k in range(n):
        t = k / n
        a = 2 * math.pi * t
        # walk round: the top edge, the right side down to the point, the left side up
        if t < 0.25:
            x, y = -w + 2 * w * (t / 0.25), top - 0.02 * math.sin(math.pi * t / 0.25) * -1
        elif t < 0.62:
            u = (t - 0.25) / 0.37
            x = w * math.cos(u * math.pi / 2) ** 0.9
            y = top - (top - bottom) * (math.sin(u * math.pi / 2) ** 1.25)
        else:
            u = (t - 0.62) / 0.38
            x = -w * math.sin(u * math.pi / 2) ** 0.9
            y = bottom + (top - bottom) * (1 - math.cos(u * math.pi / 2) ** 1.25)
        pts.append((x, y))
    # counter-clockwise as seen from the front (-Y): reverse
    return list(reversed(pts))


def shield_heater(name, emblem):
    s = Shape(name)
    start = len(s.co)
    out = heater_outline()
    # the face: a thick slab; its front toward -Y
    s.slab(out, Vector((0, 0.03, 0.0)), RIGHT, UP, FWD, 0.036, "face", side_region="rim", back_region="back")
    # the rim round the front edge
    rim = [Vector((x * 1.0, -0.008, y)) for x, y in out]
    s.ring(rim, (0.014, 0.016), R["rim"], segs=6, front=FWD)
    # the emblem on the face
    if emblem == "sun":
        s.slab(star(0.1, 0.06, n=10), Vector((0, -0.008, 0.0)), RIGHT, UP, FWD, 0.012, "emblem")
        s.slab(disc(0.058, 24), Vector((0, -0.02, 0.0)), RIGHT, UP, FWD, 0.01, "boss")
    elif emblem == "crown":
        crown = [(-0.1, -0.06), (0.1, -0.06), (0.11, 0.06), (0.06, 0.01), (0.03, 0.08), (0.0, 0.02), (-0.03, 0.08), (-0.06, 0.01),
                 (-0.11, 0.06)]
        s.slab(list(reversed(crown)), Vector((0, -0.008, 0.02)), RIGHT, UP, FWD, 0.012, "emblem")
        for x in (-0.06, 0.0, 0.06):
            s.ellipsoid(Vector((x, -0.026, -0.03)), (0.012, 0.008, 0.012), region=R["gem"], segs=8, rings=5)
        # a stripe down the middle behind it
        s.slab([(-0.035, -0.28), (0.035, -0.28), (0.035, 0.22), (-0.035, 0.22)], Vector((0, -0.004, 0.0)), RIGHT, UP, FWD, 0.004,
               "boss")
    bend(s, start, 0.9)
    handle(s)
    return s


def shield_round():
    s = Shape("Shield_Round")
    start = len(s.co)
    r = 0.25
    # a shallow dome toward -Y, planks painted in (face), a metal rim, a boss with a star
    s.lathe([(0.001, -0.05), (0.06, -0.048), (0.14, -0.04), (0.21, -0.022), (r, 0.0), (r, 0.03), (0.2, 0.034), (0.001, 0.034)],
            (0, 0, 0), (0, -1, 0), lambda i, j, p: "face" if i < 4 else "back", segs=40)
    rim = [Vector((math.cos(a) * r, 0.004, math.sin(a) * r)) for a in [2 * math.pi * k / 40 for k in range(40)]]
    s.ring(rim, (0.018, 0.016), R["rim"], segs=6, front=FWD)
    s.lathe([(0.001, -0.1), (0.04, -0.095), (0.065, -0.07), (0.075, -0.05), (0.001, -0.05)], (0, 0, 0), (0, -1, 0), "boss", segs=24)
    s.slab(star(0.045, 0.02), Vector((0, -0.1, 0.0)), RIGHT, UP, FWD, 0.006, "emblem")
    # rivets round the rim
    for k in range(10):
        a = 2 * math.pi * k / 10
        s.ellipsoid(Vector((math.cos(a) * (r - 0.03), -0.028, math.sin(a) * (r - 0.03))), (0.012, 0.006, 0.012), region=R["rim"],
                    segs=8, rings=5)
    handle(s)
    return s


def shield_skull():
    s = Shape("Shield_Skull")
    r = 0.17
    s.lathe([(0.001, -0.06), (0.06, -0.058), (0.12, -0.044), (r, -0.018), (r, 0.01), (0.12, 0.016), (0.001, 0.016)], (0, 0, 0),
            (0, -1, 0), lambda i, j, p: "face" if i < 3 else "back", segs=32)
    rim = [Vector((math.cos(a) * r, -0.012, math.sin(a) * r)) for a in [2 * math.pi * k / 32 for k in range(32)]]
    s.ring(rim, (0.014, 0.012), R["rim"], segs=6, front=FWD)
    # the friendly skull: a round head, a jaw, two dark eyes, crossed bones behind
    for side in (1, -1):
        bone = [Vector((-0.1 * side, -0.05, -0.1)), Vector((0.1 * side, -0.05, 0.1))]
        s.tube(bone, (0.012, 0.012), R["emblem"], segs=8, front=FWD)
        for end in bone:
            s.ellipsoid(end + Vector((0, -0.004, 0)), (0.02, 0.01, 0.02), region=R["emblem"], segs=8, rings=5)
    s.ellipsoid(Vector((0, -0.07, 0.015)), (0.062, 0.026, 0.058), region=R["emblem"], segs=16, rings=9)
    s.ellipsoid(Vector((0, -0.066, -0.04)), (0.036, 0.02, 0.022), region=R["emblem"], segs=12, rings=6)
    for side in (1, -1):
        s.ellipsoid(Vector((side * 0.024, -0.094, 0.022)), (0.016, 0.006, 0.018), region=R["dark"], segs=10, rings=6)
    handle(s)
    return s


def shield_dragon():
    s = Shape("Shield_Dragon")
    start = len(s.co)
    out = heater_outline(w=0.24, top=0.26, bottom=-0.32)
    s.slab(out, Vector((0, 0.03, 0.0)), RIGHT, UP, FWD, 0.04, "face", side_region="dark")
    rim = [Vector((x, -0.01, y)) for x, y in out]
    s.ring(rim, (0.015, 0.017), R["dark"], segs=6, front=FWD)
    # spikes along the top and the sides
    for k, (x, y) in enumerate(out):
        if k % 4:
            continue
        d = Vector((x, 0, y - 0.0)).normalized()
        base = Vector((x, -0.01, y))
        s.tube([base, base + d * 0.06], [(0.016, 0.016), (0.002, 0.002)], R["dark"], segs=6, front=FWD, caps=(False, True))
    # the dragon's eye: a glowing slit in an almond
    eye = [(math.cos(2 * math.pi * k / 24) * 0.11, math.sin(2 * math.pi * k / 24) * 0.05) for k in range(24)]
    s.slab(eye, Vector((0, -0.01, 0.02)), RIGHT, UP, FWD, 0.01, "emblem")
    s.slab([(math.cos(2 * math.pi * k / 16) * 0.016, math.sin(2 * math.pi * k / 16) * 0.046) for k in range(16)],
           Vector((0, -0.02, 0.02)), RIGHT, UP, FWD, 0.006, "glow")
    bend(s, start, 0.8)
    handle(s)
    return s


# ------------------------------------------------------------------------------------------------- building

PARTS = (sword_hero, sword_wood, sword_great, sword_cutlass, sword_rapier, sword_dragon, staff_wizard,
         lambda: shield_heater("Shield_Sun", "sun"), lambda: shield_heater("Shield_Crown", "crown"), shield_round, shield_skull,
         shield_dragon)


def to_object(shape, coll):
    me = bpy.data.meshes.new(shape.name)
    me.from_pydata([tuple(c) for c in shape.co], [], [list(f) for f in shape.faces])
    me.update()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    uv0 = me.uv_layers.new(name="UVMap")
    uv1 = me.uv_layers.new(name="Region")
    col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for poly in me.polygons:
        reg = shape.freg[poly.index]
        c = [ta.srgb_to_linear(x) for x in ta.hex_rgb(PREVIEW[REGIONS[reg]])]
        for li in poly.loop_indices:
            uv0.data[li].uv = (0.0, 0.0)
            uv1.data[li].uv = (reg + 0.0, 1.0)
            col.data[li].color = (*c, 1.0)
    me.shade_smooth()
    obj = bpy.data.objects.new(shape.name, me)
    coll.objects.link(obj)
    obj.data.materials.append(kit.preview_material())
    return obj


def build():
    ta.clear_scene()
    coll = ta.collection("SwordKit")
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    made = {}
    for fn in PARTS:
        shape = fn()
        made[shape.name] = to_object(shape, coll)
    return {n: sum(len(p.vertices) - 2 for p in o.data.polygons) for n, o in made.items()}


def objects():
    return [o for o in bpy.data.collections["SwordKit"].objects if o.type == "MESH"]


def recolour(obj, overrides):
    me = obj.data
    col = me.color_attributes.get("Col")
    uv1 = me.uv_layers.get("Region")
    if col is None or uv1 is None:
        return
    for poly in me.polygons:
        reg = int(round(uv1.data[poly.loop_indices[0]].uv[0]))
        name = REGIONS[reg]
        c = [ta.srgb_to_linear(x) for x in ta.hex_rgb(overrides.get(name, PREVIEW[name]))]
        for li in poly.loop_indices:
            col.data[li].color = (*c, 1.0)


def copy(src, coll, mw, name, colours=None):
    o = bpy.data.objects.new(name, src.data.copy())
    o.matrix_world = mw
    coll.objects.link(o)
    if colours:
        recolour(o, colours)
    return o


LOOKS = {
    "Sword_Wood": {"blade": "#C9925A", "guard": "#9A6234", "grip": "#5A3420", "pommel": "#9A6234"},
    "Sword_Great": {"guard": "#3A3E5C", "pommel": "#3A3E5C", "gem": "#31C6F4"},
    "Sword_Cutlass": {"guard": "#FFC93C", "grip": "#1E1A2C"},
    "Sword_Rapier": {"guard": "#C9D3E2", "grip": "#7B4FB5", "pommel": "#C9D3E2", "gem": "#FF5AD2"},
    "Sword_Dragon": {"blade": "#3A3048", "fuller": "#2A2238", "guard": "#5A1E2E", "dark": "#2A2238", "glow": "#FF8A2E",
                     "grip": "#2A2238", "pommel": "#5A1E2E", "gem": "#FF5A2E"},
    "Staff_Wizard": {"grip": "#7A4526", "glow": "#7DF2FF", "gem": "#FFE15A", "guard": "#FFE15A"},
    "Shield_Crown": {"face": "#7B4FB5", "emblem": "#FFC93C", "boss": "#F4F2F8", "gem": "#E8403A"},
    "Shield_Round": {"face": "#B9844F", "rim": "#8C98AE", "boss": "#C9D3E2", "emblem": "#FFC93C"},
    "Shield_Skull": {"face": "#1E1A2C", "rim": "#FFC93C", "emblem": "#F4F2F8"},
    "Shield_Dragon": {"face": "#5A1E2E", "dark": "#2A2238", "emblem": "#FFC93C", "glow": "#FF5A2E"},
}


def preview():
    out_dir = os.path.join(HERE, "previews")
    os.makedirs(out_dir, exist_ok=True)
    coll = ta.collection("Preview")
    for o in list(coll.objects):
        if o.type == "MESH":
            bpy.data.objects.remove(o, do_unlink=True)
    for o in objects():
        o.hide_render = True
    paths = []
    swords = [o for o in objects() if not o.name.startswith("Shield")]
    shields = [o for o in objects() if o.name.startswith("Shield")]
    for k, o in enumerate(swords):
        copy(o, coll, Matrix.Translation((-1.2 + 0.4 * k, 0, 0.2)), "pv_" + o.name, LOOKS.get(o.name))
    for k, o in enumerate(shields):
        copy(o, coll, Matrix.Translation((-1.0 + 0.55 * k, 0.6, 0.45)), "pv_" + o.name, LOOKS.get(o.name))
    for name, yaw, pitch in (("front", 0, 6), ("three", -30, 14)):
        ta.preview_rig(target=(0.0, 0.3, 0.45), distance=4.0, yaw_deg=yaw, pitch_deg=pitch, lens=45)
        lights()
        paths.append(ta.render_preview(os.path.join(out_dir, f"kit_{name}.png"), res=(1800, 900)))
    for o in objects():
        o.hide_render = False
    return paths


def lights():
    import chibi
    chibi.lights()


def bake_ao(samples=48):
    """Ambient occlusion into the second UV map's v (0.35 + 0.65 * occlusion), each piece alone."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.render.bake.target = "VERTEX_COLORS"
    world = scene.world or bpy.data.worlds.new("World")
    scene.world = world
    world.light_settings.distance = 0.2
    coll = ta.collection("Bake")
    done = 0
    for src in objects():
        for o in list(coll.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        target = copy(src, coll, Matrix(), "bk_" + src.name)
        for o in objects():
            o.hide_render = True
            o.hide_set(True)
        me = target.data
        attr = me.color_attributes.get("AO") or me.color_attributes.new("AO", "FLOAT_COLOR", "POINT")
        me.color_attributes.active_color = attr
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        target.select_set(True)
        bpy.context.view_layer.objects.active = target
        bpy.ops.object.bake(type="AO")
        uv = src.data.uv_layers["Region"]
        for poly in src.data.polygons:
            for li in poly.loop_indices:
                c = attr.data[src.data.loops[li].vertex_index].color
                ao = (c[0] + c[1] + c[2]) / 3
                uv.data[li].uv = (uv.data[li].uv[0], 0.35 + 0.65 * ao)
        done += 1
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for o in objects():
        o.hide_render = False
        o.hide_set(False)
    return done


def export():
    os.makedirs(UNITY_ART, exist_ok=True)
    path = os.path.join(UNITY_ART, "SwordKit.fbx")
    for o in objects():
        for name in ("Col", "AO"):
            attr = o.data.color_attributes.get(name)
            if attr:
                o.data.color_attributes.remove(attr)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects():
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects()[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", use_mesh_modifiers=False,
        path_mode="STRIP", colors_type="LINEAR", use_custom_props=False, bake_anim=False)
    return path
