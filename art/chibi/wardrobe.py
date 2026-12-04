"""The chibi's wardrobe: every piece that fits the body (art/chibi/kit.py). Slots (one piece each per character):

    hair    Spiky, Fluffy, Shaggy, Buns, Short (for under hats), Long, Pony
    hat     Cap, CapBack (worn backwards), CapStar, Bucket, Crown, FrogHat, CatHood, Tiara, Headgear, Headband, RobotHead,
            KnightHelm, PirateHat, Bandana, WizardHat
    ears    CatEars, BunnyEars, BearEars, DevilHorns, UnicornHorn, Antennae, Beard
    top     Hoodie, HoodieStar, BearHoodie, ZipHoodie, Jacket, TrackJacket, Checkered, Tee, TeeStar, SpaceSuit, FairyTop,
            HeroSuit, Armor, Robe
    bottom  Shorts, Pants, Skirt, SpacePants, PetalSkirt, Trunks
    shoes   Sneakers, HighTops, SpaceBoots, FairyBoots
    acc     Glasses, RoundGlasses, HeartGlasses, Headphones, StarClip, Mask, HeroMask, EyePatch
    back    AngelWings, DevilWings, CatTail, DevilTail, RaccoonTail, BunnyTail, Jetpack

The astronaut (Yjet!, 2026-11-14): SpaceSuit (padded, a belt, a chest panel, gloves, a thick collar ring the game's glass
helmet sits on), SpacePants (padded, knee pads), SpaceBoots (tall), Jetpack (two tanks, nozzles the game
lights).

The fairies (Zana!, 2026-11-15): Hair_Long (long locks down the back, bending with the spine, a flower clip),
Hair_Pony (a high ponytail), FairyTop (a sleeveless bodice, petal sleeves, a heart gem), PetalSkirt (two layers of pointed
petals), FairyBoots (a cuff of petals, a pompom on the toe), Tiara (sits on any hairstyle, like the Crown: the hair under
it isn't pressed down). Long and Pony have no _Hat / _Hood copies.

The boxers (Superboks!, 2026-11-18): HeroSuit (a fitted suit with long sleeves, a round emblem with a star on the
chest, a belt with a buckle), Trunks (roomy boxing trunks with a broad waistband and side stripes), HeroMask (a superhero's
eye mask tied at the back), Headgear (sparring headgear, open face, ear pads), Headband (a sweatband that sits on the hair,
like the Crown), RobotHead (a robot's helmet with ear bolts and an antenna, worn without hair), Antennae (an alien's). The
boxing gloves and the hero's cape are the game's (art/boxing, code).

The sword fighters (Shpata!, 2026-11-24): KnightHelm (an open-faced steel helmet down to the jaw, a rim, a ridge, rivets,
a curling plume; worn without hair), PirateHat (a tricorn with a friendly skull badge), Bandana (dots, a knot and tails),
WizardHat (tall, its tip bending back, a floppy brim, stars), Armor (a tunic under a breastplate with a sun, pauldrons, a
belt), Robe (a wizard's long robe flaring to the shins, bell sleeves, stars), EyePatch (over the left eye), Beard (a big
fluffy beard and a moustache, in the ears slot so a captain can wear an eye patch too). The swords and shields are the game's (art/sword).

Colours come from the character (regions: hair / hair_accent, hat / hat_accent, ears / ears_inner, top / top_accent /
top_trim, bottom / bottom_accent, shoes / shoes_accent / soles, acc / acc_accent, back / back_accent).
"""

import math

from mathutils import Matrix, Vector

import body
import kit
from kit import (ANKLE, ARM_DIR, ARM_R, FOREARM, HEAD_C, HIP, LEG_R, SHOULDER, UPPER_ARM, WRIST, Part, bezier,
                 ease, head_normal, head_point, lerp, mirror, superellipse, surface_frame)

D = math.radians


# ---------------------------------------------------------------------------------------------------- shells and strands

def hairline(az, front, side, back):
    """The elevation (radians) of an edge round the head: front (az 0), sides (90 degrees), back (180), smooth."""
    c = math.cos(az)
    return lerp(side, front, ease(c)) if c >= 0 else lerp(side, back, ease(-c))


def shell(p, line, out, inner, region, rows=12, segs=48, lip=None, lip_region=None):
    """A thick cap over the head above an edge line(az): the outer surface `out` off the head, the inner `inner` off it,
    joined by a rounded lip at the edge."""
    rows, segs = kit.lod(rows, 4), kit.lod(segs, 12)

    def ring(el_of, o):
        return [head_point(2 * math.pi * i / segs, el_of(2 * math.pi * i / segs), o) for i in range(segs)]
    top = math.pi / 2 - 0.02
    outer = [ring(lambda az, j=j: lerp(line(az), top, (j / rows) ** 0.9), out) for j in range(rows)]
    inside = [ring(lambda az, j=j: lerp(line(az), top, (j / rows) ** 0.9), inner) for j in range(rows)]
    lip_row = ring(lambda az: line(az) - 0.035, (out + inner) / 2)
    all_rows = list(reversed(inside)) + [lip_row] + outer
    lr = lip_region or region
    n_inner = len(inside)

    def reg(i, j, c):
        return lr if n_inner - 1 <= i <= n_inner else region
    p.grid(all_rows, reg, caps=(head_point(0, math.pi / 2, inner), head_point(0, math.pi / 2, out)))
    return p


def strand(p, az0, el0, az1, el1, width, thick=None, out=0.03, lift=0.0, flick=0.0, n=9, region="hair",
           power=2.2, tip=0.004, bend=None):
    """A clump of hair lying on the head from (az0, el0) to (az1, el1) (radians), `out` off the head, bulging by `lift`
    in the middle and flicking out by `flick` at the tip; flat (width across, thick off the head), tapering to a point.
    bend(t) -> extra azimuth (a curl)."""
    thick = thick or width * 0.45
    n = kit.lod(n, 4)
    pts, fronts, rads = [], [], []
    for k in range(n):
        t = k / (n - 1)
        az = lerp(az0, az1, t) + (bend(t) if bend else 0.0)
        el = lerp(el0, el1, t)
        o = out + lift * math.sin(math.pi * t) + flick * t * t
        pts.append(head_point(az, el, o))
        fronts.append(head_normal(az, el))
        s = (1 - t) ** 0.75 * (0.85 + 0.15 * math.sin(math.pi * min(1.0, t * 2.2)))
        rads.append((max(tip, width * s), max(tip * 0.7, thick * s)))
    # 9 rings of 8 (was 12 of 10: a hairstyle 13.5k triangles; four chibis share the TV box's GPU)
    p.tube(pts, rads, region, segs=8, fronts=fronts, power=power, cap_scale=0.6)
    return p


def star_outline(r_out, r_in, n=5, rot=90.0, round_k=0.0):
    pts = []
    for k in range(n * 2):
        a = D(rot) + math.pi * k / n
        r = r_out if k % 2 == 0 else r_in
        pts.append((math.cos(a) * r, math.sin(a) * r))
    # a little rounding: more points along each edge pulled toward the circle
    if round_k > 0:
        out = []
        for i in range(len(pts)):
            a, b = Vector(pts[i]), Vector(pts[(i + 1) % len(pts)])
            for s in range(3):
                q = a.lerp(b, s / 3)
                out.append((q.x, q.y))
        pts = out
    return pts


def heart_outline(size, n=28):
    pts = []
    for k in range(n):
        t = 2 * math.pi * k / n
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((x * size / 17, (y + 2) * size / 17))
    return pts


def on_front(x, z, y=None):
    """A point and frame on the body's front at (x, z): the torso's surface (a top's chest)."""
    cy, hw, hd, pw = kit.torso_section(z)
    u = max(-0.999, min(0.999, x / hw))
    yy = cy - hd * (1 - abs(u) ** pw) ** (1 / pw)
    pt = Vector((x, yy if y is None else y, z))
    n = Vector((x / hw * 0.4, -1.0, 0)).normalized()
    sx, up, nn = surface_frame(n)
    return pt, sx, up, nn


# ---------------------------------------------------------------------------------------------------- hair

def hair_spiky(name="Spiky", fluffy=False, long_sides=False):
    p = Part(f"Hair_{name}")
    thick_k = 0.8 if fluffy else 0.62
    out = 0.045 if fluffy else 0.032
    line = lambda az: hairline(az, D(26), D(-2), D(-30))   # noqa: E731
    shell(p, line, out - 0.004, -0.004, "hair")
    w = 0.10 if fluffy else 0.092
    # crown: clumps falling from near the top all round
    for k in range(14):
        az = D(k * 360 / 14 + 8)
        front = math.cos(az)
        end = hairline(az, D(36), D(10) if not long_sides else D(-22), D(-34))
        strand(p, az, D(78), az + D(10) * math.sin(az * 3), end, w, w * thick_k, out=out, lift=0.03 if fluffy else 0.022,
               flick=0.05 if fluffy else 0.045, bend=lambda t, s=math.sin(az * 2): s * D(8) * t * t)
    # the fringe over the forehead, tips curling to the sides
    for k, az in enumerate([-48, -28, -10, 10, 28, 48]):
        a = D(az)
        drop = D(16) if k in (2, 3) else D(22)
        strand(p, a * 0.6, D(62), a + D(6) * (1 if az > 0 else -1), drop, w * 0.95, w * thick_k * 0.9, out=out + 0.004,
               lift=0.018, flick=0.02 if not fluffy else 0.035,
               bend=lambda t, sgn=(1 if az > 0 else -1): sgn * D(10) * t * t)
    # the sides over the ears and the back
    for side in (1, -1):
        for az in (80, 100, 118):
            a = D(az) * side
            strand(p, a, D(50), a + side * D(6), D(-28) if long_sides else D(-8), w * 0.95, w * thick_k, out=out,
                   lift=0.02, flick=0.05 if fluffy else 0.04)
    for az in (140, 160, 180, 200, 220):
        a = D(az)
        strand(p, a, D(55), a + D(8) * math.sin(a), D(-42) if long_sides else D(-30), w, w * thick_k, out=out,
               lift=0.02, flick=0.045)
    return p


def hair_short():
    """Close-cropped with a short fringe: for under caps and hats."""
    p = Part("Hair_Short")
    line = lambda az: hairline(az, D(30), D(0), D(-28))   # noqa: E731
    shell(p, line, 0.026, -0.004, "hair")
    for az in (-40, -20, 0, 20, 40):
        a = D(az)
        strand(p, a * 0.7, D(55), a, D(24), 0.07, 0.025, out=0.026, lift=0.01, flick=0.012)
    for side in (1, -1):
        strand(p, side * D(80), D(30), side * D(84), D(-8), 0.06, 0.02, out=0.024, flick=0.01)
    return p


def hair_buns():
    """Smooth with a fringe and two round buns on top, short tails hanging under them, hair ties."""
    p = Part("Hair_Buns")
    line = lambda az: hairline(az, D(28), D(-4), D(-26))   # noqa: E731
    shell(p, line, 0.034, -0.004, "hair")
    for az in (-44, -26, -9, 8, 25, 43):
        a = D(az)
        strand(p, a * 0.5, D(66), a + D(4) * (1 if az > 0 else -1), D(18), 0.085, 0.04, out=0.036, lift=0.02, flick=0.02,
               bend=lambda t, sgn=(1 if az > 0 else -1): sgn * D(8) * t * t)
    for side in (1, -1):
        c = head_point(side * D(50), D(62), 0.10)
        n = head_normal(side * D(50), D(62))
        p.ellipsoid(c, (0.10, 0.10, 0.095), axes=(n.cross(Vector((0, 0, 1))).normalized(), Vector((0, 0, 1)).cross(
            n.cross(Vector((0, 0, 1))).normalized()), n), region="hair", segs=20, rings=14)
        tie = head_point(side * D(50), D(62), 0.02)
        p.ring([tie + (n.cross(Vector((0, 0, 1))).normalized() * math.cos(a) + n.cross(n.cross(Vector((0, 0, 1)))).normalized()
                       * math.sin(a)) * 0.058 for a in [2 * math.pi * k / 16 for k in range(16)]], 0.016, "hair_accent")
        # two short tails from under the bun, falling down the side
        for d_az in (-8, 8):
            strand(p, side * D(62 + d_az), D(40), side * D(78 + d_az), D(-36), 0.07, 0.035, out=0.05, lift=0.02, flick=0.05)
    for az in (150, 180, 210):
        strand(p, D(az), D(50), D(az), D(-30), 0.09, 0.04, out=0.036, lift=0.02, flick=0.03)
    return p


def squashed(hair, suffix, line, limit, bvh):
    """A copy of a hairstyle pressed down under a hat: wherever the hat covers (above line(az)), no hair stands more
    than `limit` off the head, so it stays inside the hat (any hat or hood: they are `limit` + 4 mm or more thick)."""
    p = Part(hair.name + suffix)
    p.merge(hair)
    for i, co in enumerate(p.co):
        d = co - HEAD_C
        if d.length < 1e-6:
            continue
        d.normalize()
        el = math.asin(max(-1.0, min(1.0, d.z)))
        az = math.atan2(d.x, -d.y)
        cover = line(az)
        if el < cover - D(6):
            continue
        hit = bvh.ray_cast(HEAD_C, d)[0]
        if hit is None:
            continue
        r_head = (hit - HEAD_C).length
        k = kit.smooth(cover - D(6), cover + D(2), el)
        allowed = lerp(1.0, limit, k)
        off = (co - HEAD_C).length - r_head
        if off > allowed:
            p.co[i] = HEAD_C + d * (r_head + allowed)
    return p


HAT_LINE = lambda az: hairline(az, D(34), D(6), D(-12))    # noqa: E731   caps, bucket, frog hat
HOOD_LINE = lambda az: hairline(az, D(38), D(-52), D(-72))  # noqa: E731   the cat hood


def hairs():
    styles = [hair_spiky("Spiky"), hair_spiky("Fluffy", fluffy=True), hair_spiky("Shaggy", long_sides=True), hair_buns(),
              hair_short()]
    bvh = body.head_bvh()
    out = list(styles)
    for h in styles:
        out.append(squashed(h, "_Hat", HAT_LINE, 0.024, bvh))
        out.append(squashed(h, "_Hood", HOOD_LINE, 0.032, bvh))
    return out + [hair_long(), hair_pony()]


# ---------------------------------------------------------------------------------------------------- hats

def cap(name="Cap", backwards=False, star=False):
    p = Part(name)
    if backwards:
        # built facing back (its brim behind), then turned: its high edge ends up over the face
        line = lambda az: hairline(az, D(-6), D(12), D(38))   # noqa: E731
    else:
        line = lambda az: hairline(az, D(38), D(12), D(-6))   # noqa: E731
    shell(p, line, 0.062, 0.030, "hat", rows=10)
    # the button on top and six seams
    top = head_point(0, math.pi / 2, 0.062)
    p.ellipsoid(top + Vector((0, 0, 0.004)), (0.022, 0.022, 0.012), region="hat_accent", segs=12, rings=6)
    for k in range(6):
        az = D(k * 60 + 30)
        seam = [head_point(az, lerp(line(az), D(88), t / 7), 0.066) for t in range(8)]
        p.tube(seam, 0.004, "hat_accent" if k % 3 == 0 else "hat", segs=6, caps=(False, False))
    # the brim: a curved visor out the front
    rows = [[], [], [], []]
    for k in range(17):
        az = D(lerp(-62, 62, k / 16))
        base = head_point(az, line(az), 0.060)
        nrm = head_normal(az, line(az))
        flat = Vector((nrm.x, nrm.y, 0)).normalized()
        reach = 0.17 * math.cos(az * 1.25) ** 0.6 if abs(az) < D(70) else 0.0
        tip = base + flat * reach + Vector((0, 0, -0.03 * reach / 0.17))
        rows[0].append(base + Vector((0, 0, 0.006)))
        rows[1].append(tip + Vector((0, 0, 0.004)))
        rows[2].append(tip - Vector((0, 0, 0.006)))
        rows[3].append(base - Vector((0, 0, 0.008)))
    p.grid(rows, "hat", closed=False, loop=True)
    if star:
        pt = head_point(0, D(58), 0.064)
        sx, up, nn = surface_frame(head_normal(0, D(58)))
        p.slab(star_outline(0.052, 0.022), pt, sx, up, nn, 0.008, "hat_accent")
    if backwards:
        rot = Matrix.Translation(HEAD_C) @ Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Translation(-HEAD_C)
        p.co = [rot @ c for c in p.co]
    return p


def bucket():
    p = Part("Bucket")
    line = lambda az: hairline(az, D(26), D(18), D(10))   # noqa: E731
    shell(p, line, 0.064, 0.034, "hat", rows=10)
    rows = []
    for depth, out, dz in ((0.0, 0.06, 0.0), (0.06, 0.13, -0.035), (0.10, 0.17, -0.06)):
        rows.append([head_point(D(i * 7.5), line(D(i * 7.5)), out) + Vector((0, 0, dz)) for i in range(48)])
    under = [[q + Vector((0, 0, -0.012)) for q in row] for row in reversed(rows)]
    p.grid(rows + under, "hat", loop=True)
    band = [head_point(D(i * 7.5), line(D(i * 7.5)) + D(7), 0.068) for i in range(48)]
    p.ring(band, (0.022, 0.006), "hat_accent", segs=8)
    return p


def crown():
    p = Part("Crown")
    z0, r_out, r_in = 1.468, 0.205, 0.188
    segs = 60
    rows = []
    for r, top in ((r_in, False), (r_out, False), (r_out, True), (r_in, True)):
        row = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            spike = max(0.0, math.cos(5 * a)) ** 3
            z = z0 + (0.075 + 0.085 * spike if top else 0.0)
            row.append(Vector((math.sin(a) * r, -math.cos(a) * r * 0.95, z)))
        rows.append(row)
    p.grid(rows, "hat", loop=True)
    for k in range(5):
        a = 2 * math.pi * k / 5
        tip = Vector((math.sin(a) * (r_out - 0.008), -math.cos(a) * (r_out - 0.008) * 0.95, z0 + 0.17))
        p.ellipsoid(tip, (0.018, 0.018, 0.018), region="hat", segs=12, rings=8)
        gem = Vector((math.sin(a) * (r_out + 0.004), -math.cos(a) * (r_out + 0.004) * 0.95, z0 + 0.04))
        n = Vector((math.sin(a), -math.cos(a), 0))
        sx, up, nn = surface_frame(n)
        p.ellipsoid(gem, (0.017, 0.017, 0.007), axes=(sx, up, nn), region="hat_accent", segs=12, rings=8)
    return p


def frog_hat():
    p = Part("FrogHat")
    line = lambda az: hairline(az, D(34), D(-8), D(-24))   # noqa: E731
    shell(p, line, 0.068, 0.036, "hat", rows=11)
    for side in (1, -1):
        az, el = side * D(30), D(70)
        c = head_point(az, el, 0.12)
        n = head_normal(az, el)
        p.ellipsoid(c, (0.072, 0.07, 0.068), region="hat", segs=18, rings=12)
        white = c + Vector((0, -0.03, 0.006))
        p.ellipsoid(white, (0.052, 0.045, 0.05), region="hat_accent", segs=16, rings=10)
        p.ellipsoid(white + Vector((side * 0.004, -0.04, 0.0)), (0.024, 0.012, 0.03), region="eyes", segs=12, rings=8)
    mouth = [head_point(D(a), D(44) + 0.0006 * a * a / 40, 0.072) for a in range(-40, 41, 8)]
    p.tube(mouth, 0.007, "mouth", segs=8)
    return p


def cat_hood():
    p = Part("CatHood")
    line = lambda az: hairline(az, D(40), D(-48), D(-70))   # noqa: E731
    shell(p, line, 0.075, 0.040, "hat", rows=12, lip_region="hat")
    for side in (1, -1):
        az, el = side * D(44), D(58)
        base = head_point(az, el, 0.06)
        n = head_normal(az, el)
        up = Vector((side * 0.28, 0, 1)).normalized()
        path = [base - n * 0.01, base + up * 0.07 + n * 0.02, base + up * 0.15 + n * 0.02]
        p.tube(path, [(0.085, 0.04), (0.06, 0.03), (0.008, 0.006)], "hat", segs=12, fronts=[n, n, n], power=2.4,
               cap_scale=0.4)
        inner = [q - n * 0.0 + (Vector((0, -1, 0)) * 0.018) for q in path]
        p.tube(inner, [(0.055, 0.02), (0.036, 0.016), (0.006, 0.004)], "hat_accent", segs=10, fronts=[n, n, n],
               power=2.4, cap_scale=0.4)
    return p


def hats():
    return [cap(), cap("CapBack", backwards=True), cap("CapStar", star=True), bucket(), crown(), frog_hat(), cat_hood(),
            tiara(), headgear(), headband(), robot_head(), knight_helm(), pirate_hat(), bandana(), wizard_hat()]


# ---------------------------------------------------------------------------------------------------- animal ears and horns

def ears_parts():
    out = []
    p = Part("CatEars")
    for side in (1, -1):
        az, el = side * D(42), D(56)
        scalp = head_point(az, el, 0.0)
        n = head_normal(az, el)
        up = Vector((side * 0.3, -0.05, 1)).normalized()
        base = scalp + n * 0.055
        path = [scalp, base, base + up * 0.08, base + up * 0.17]
        p.tube(path, [(0.075, 0.036), (0.085, 0.038), (0.058, 0.029), (0.008, 0.006)], "ears", segs=12, fronts=[n] * 4,
               power=2.5, cap_scale=0.4)
        p.tube([q + Vector((0, -0.022, 0)) for q in path[1:]], [(0.054, 0.016), (0.034, 0.013), (0.005, 0.004)],
               "ears_inner", segs=10, fronts=[n] * 3, power=2.5, cap_scale=0.4)
    out.append(p)

    p = Part("BunnyEars")
    for side in (1, -1):
        az, el = side * D(22), D(72)
        base = head_point(az, el, 0.025)
        path = bezier([base, base + Vector((side * 0.03, 0.01, 0.16)), base + Vector((side * 0.09, 0.03, 0.36))], 10)
        rads = [(0.04 + 0.022 * math.sin(math.pi * k / 9), 0.022) for k in range(10)]
        p.tube(path, rads, "ears", segs=12, front=Vector((0, -1, 0)), cap_scale=0.9)
        p.tube([q + Vector((0, -0.016, 0)) for q in path[1:]], [(r[0] * 0.55, 0.008) for r in rads[1:]], "ears_inner",
               segs=10, front=Vector((0, -1, 0)), cap_scale=0.9)
    out.append(p)

    p = Part("BearEars")
    for side in (1, -1):
        az, el = side * D(48), D(55)
        c = head_point(az, el, 0.085)
        n = head_normal(az, el)
        p.tube([head_point(az, el, 0.0), c], 0.045, "ears", segs=12, caps=(False, False))
        sx = Vector((0, 0, 1)).cross(n).normalized()
        up = n.cross(sx).normalized()
        p.ellipsoid(c, (0.072, 0.068, 0.036), axes=(sx, up, Vector((0, -1, 0))), region="ears", segs=18, rings=10)
        p.ellipsoid(c + Vector((0, -0.024, 0)), (0.042, 0.04, 0.016), axes=(sx, up, Vector((0, -1, 0))),
                    region="ears_inner", segs=14, rings=8)
    out.append(p)

    p = Part("DevilHorns")
    for side in (1, -1):
        az, el = side * D(36), D(52)
        base = head_point(az, el, 0.02)
        n = head_normal(az, el)
        path = bezier([base - n * 0.02, base + n * 0.06 + Vector((side * 0.02, 0, 0.03)),
                       base + n * 0.1 + Vector((side * 0.06, 0.02, 0.1)), base + Vector((side * 0.07, 0.06, 0.2))], 12)
        rads = [0.045 * (1 - k / 11) ** 0.8 + 0.004 for k in range(12)]
        p.tube(path, rads, lambda i, j, c: "ears_inner" if (c - base).length > 0.13 else "ears", segs=12, cap_scale=0.5)
    out.append(p)

    p = Part("UnicornHorn")
    base = head_point(0, D(48), 0.0)
    n = head_normal(0, D(48))
    d = (n + Vector((0, 0, 0.9))).normalized()
    path = [base + d * (0.24 * k / 12) for k in range(13)]
    rads = [0.05 * (1 - k / 12) + 0.003 for k in range(13)]
    p.tube(path, rads, lambda i, j, c: "ears" if int((c - base).length / 0.03 + j / 3) % 2 == 0 else "ears_inner",
           segs=16, cap_scale=0.4)
    out.append(p)
    out.append(antennae())
    out.append(beard())
    return out


# ---------------------------------------------------------------------------------------------------- tops

def torso_rows(off, z0, z1, steps=14, segs=32, region_fn=None):
    steps = kit.lod(steps, 4)
    rows = []
    for k in range(steps):
        z = lerp(z0, z1, k / (steps - 1))
        cy, hw, hd, pw = kit.torso_section(z)
        flare = 0.012 * max(0.0, 1 - (z - z0) / 0.06) if z0 < 0.55 else 0.0
        rows.append(superellipse(Vector((0, cy, z)), Vector((1, 0, 0)), Vector((0, 1, 0)), hw + off + flare,
                                 hd + off + flare, max(2.0, pw - 0.2), segs))
    return rows


def loop_at(off, z, segs=32, lift=0.0):
    cy, hw, hd, pw = kit.torso_section(z)
    return superellipse(Vector((0, cy, z + lift)), Vector((1, 0, 0)), Vector((0, 1, 0)), hw + off, hd + off,
                        max(2.0, pw - 0.2), segs)


def sleeve(p, side, length, r0, r1, region="top", cuff="top_trim", stripes=None, checker=None):
    """A sleeve over the arm from inside the shoulder to `length` along it (UPPER_ARM + FOREARM = the wrist)."""
    d = mirror(ARM_DIR, side)
    sh = mirror(SHOULDER, side)
    path = [sh - d * 0.035 + Vector((0, 0, 0.012)), sh + d * 0.05, sh + d * (length * 0.6), sh + d * length]
    rads = [r0 + 0.006, r0, lerp(r0, r1, 0.6), r1]
    reg = region
    if checker:
        reg = lambda i, j, c: checker(c)   # noqa: E731
    p.tube(path, rads, reg, segs=20, caps=(True, False), weights=kit.arm_weights(side))
    end = sh + d * length
    fr = kit.frame(d)
    p.ring(superellipse(end, fr[0], fr[1], r1 - 0.004, r1 - 0.004, 2.0, 20), 0.014, cuff, segs=8,
           front=d, weights=kit.arm_weights(side))
    if stripes:
        for off in (-0.022, 0.022):
            # along the outside of the sleeve
            out = Vector((side, 0, 0.35)).normalized()
            out = (out - d * out.dot(d)).normalized()
            fwd = d.cross(out).normalized()
            line = [sh + d * (0.03 + (length - 0.04) * k / 9) + out * (lerp(r0, r1, k / 9) + 0.001) + fwd * off
                    for k in range(10)]
            p.tube(line, (0.006, 0.0035), stripes, segs=6, caps=(False, False), front=out, weights=kit.arm_weights(side))


def hood(p, region="top", inner="top_trim"):
    """A hood lying round the back of the neck, open at the front."""
    pts = []
    for k in range(15):
        a = D(lerp(-120, 120, k / 14))
        pts.append(Vector((math.sin(a) * 0.15, math.cos(a) * 0.13 + 0.035, 0.885 + 0.02 * math.cos(a))))
    rads = [(0.05 + 0.025 * math.cos(D(lerp(-120, 120, k / 14)) * 0.5), 0.045) for k in range(15)]
    p.tube(pts, rads, region, segs=14, front=Vector((0, 0, 1)), weights=kit.W(Spine=1.0))


def hoodie(name="Hoodie", star=False, bear=False, zip_=False):
    p = Part(name, kit.torso_weights)
    p.grid(torso_rows(0.024, 0.475, 0.872), "top", weights=kit.torso_weights)
    p.ring(loop_at(0.03, 0.478), (0.02, 0.012), "top_trim", segs=8)       # the hem band
    p.ring(loop_at(0.016, 0.868), (0.012, 0.012), "top_trim", segs=8)     # the neckline
    for side in (1, -1):
        sleeve(p, side, UPPER_ARM + FOREARM - 0.012, ARM_R + 0.026, ARM_R + 0.034)
    hood(p)
    if not zip_:
        # the pocket on the belly, its edge a shade darker
        pt, sx, up, nn = on_front(0.0, 0.565)
        outline = [(-0.115, -0.05), (0.115, -0.05), (0.09, 0.045), (-0.09, 0.045)]
        fine = []
        for i in range(4):
            a, b = Vector(outline[i]), Vector(outline[(i + 1) % 4])
            for s in range(6):
                q = a.lerp(b, s / 6)
                fine.append((q.x, q.y))
        p.slab(fine, pt + nn * 0.02, sx, up, nn, 0.01, "top", side_region="top_trim")
        # drawstrings
        for side in (1, -1):
            a, _, _, n0 = on_front(side * 0.045, 0.84)
            path = [a + n0 * 0.035, a + n0 * 0.04 + Vector((side * 0.004, 0, -0.07)), a + n0 * 0.04 + Vector((side * 0.006, 0, -0.12))]
            p.tube(path, 0.007, "top_trim", segs=8, weights=kit.W(Spine=1.0))
    else:
        for z in [0.49 + k * 0.025 for k in range(15)]:
            pt, sx, up, nn = on_front(0.0, z)
            p.ellipsoid(pt + nn * 0.025, (0.009, 0.007, 0.004), axes=(sx, up, nn), region="top_trim", segs=8, rings=4)
        pt, sx, up, nn = on_front(0.0, 0.84)
        p.slab([(-0.012, -0.03), (0.012, -0.03), (0.012, 0.0), (-0.012, 0.0)], pt + nn * 0.026, sx, up, nn, 0.006, "top_trim")
    if star:
        pt, sx, up, nn = on_front(0.0, 0.70)
        p.slab(star_outline(0.072, 0.03), pt + nn * 0.02, sx, up, nn, 0.01, "top_accent")
    if bear:
        pt, sx, up, nn = on_front(0.0, 0.70)
        base = pt + nn * 0.02
        circle = lambda r, n=24: [(math.cos(2 * math.pi * k / n) * r, math.sin(2 * math.pi * k / n) * r) for k in range(n)]  # noqa: E731
        p.slab(circle(0.068), base, sx, up, nn, 0.008, "top_accent")
        for side in (1, -1):
            p.slab(circle(0.026), base + sx * side * 0.052 + up * 0.05 - nn * 0.002, sx, up, nn, 0.008, "top_accent")
            p.ellipsoid(base + sx * side * 0.026 + up * 0.014 + nn * 0.009, (0.008, 0.009, 0.004), axes=(sx, up, nn),
                        region="eyes", segs=10, rings=6)
        p.slab([(math.cos(2 * math.pi * k / 20) * 0.03, math.sin(2 * math.pi * k / 20) * 0.022 - 0.022) for k in range(20)],
               base + nn * 0.008, sx, up, nn, 0.004, "top_trim")
        p.ellipsoid(base + up * -0.012 + nn * 0.014, (0.011, 0.008, 0.005), axes=(sx, up, nn), region="eyes", segs=10, rings=6)
    return p


def checker_region(cell=0.06):
    def f(c):
        u = math.atan2(c.x, -(c.y - 0.0)) * 0.19 / cell
        v = c.z / cell
        return "top" if (math.floor(u) + math.floor(v)) % 2 == 0 else "top_accent"
    return f


def jacket(name="Jacket", stripes=False, checker=False):
    p = Part(name, kit.torso_weights)
    reg = (lambda i, j, c: checker_region()(c)) if checker else "top"   # noqa: E731
    p.grid(torso_rows(0.026, 0.478, 0.86), reg, weights=kit.torso_weights)
    p.ring(loop_at(0.032, 0.48), (0.02, 0.012), "top_trim", segs=8)
    # an upright collar
    collar = [loop_at(0.018, 0.85 + 0.03 * k / 3) for k in range(4)]
    p.grid(collar, "top_trim")
    p.ring(loop_at(0.02, 0.882), 0.01, "top_trim", segs=8)
    for side in (1, -1):
        sleeve(p, side, UPPER_ARM + FOREARM - 0.012, ARM_R + 0.024, ARM_R + 0.028,
               region="top_accent" if not checker else "top", stripes="top_trim" if stripes else None,
               checker=checker_region() if checker else None)
    # the zip down the front
    line = []
    for k in range(12):
        z = lerp(0.49, 0.85, k / 11)
        pt, sx, up, nn = on_front(0.0, z)
        line.append(pt + nn * 0.03)
    p.tube(line, (0.006, 0.004), "top_trim", segs=6, caps=(False, False), front=Vector((0, -1, 0)))
    return p


def tee(name="Tee", star=False, collar=False):
    p = Part(name, kit.torso_weights)
    p.grid(torso_rows(0.02, 0.49, 0.874), "top", weights=kit.torso_weights)
    p.ring(loop_at(0.024, 0.492), (0.012, 0.008), "top", segs=8)
    p.ring(loop_at(0.014, 0.872), (0.012, 0.01), "top_trim", segs=8)
    for side in (1, -1):
        sleeve(p, side, UPPER_ARM * 0.95, ARM_R + 0.03, ARM_R + 0.034, cuff="top_trim")
    if star:
        pt, sx, up, nn = on_front(0.0, 0.68)
        p.slab(star_outline(0.075, 0.032), pt + nn * 0.018, sx, up, nn, 0.008, "top_accent")
    if collar:
        for side in (1, -1):
            pt, sx, up, nn = on_front(side * 0.05, 0.85)
            p.slab([(0, 0.02), (side * 0.07, 0.01), (side * 0.03, -0.05)] if side > 0 else
                   [(0, 0.02), (side * 0.03, -0.05), (side * 0.07, 0.01)], pt + nn * 0.02, sx, up, nn, 0.008, "top_trim",
                   centre=(side * 0.03, -0.005))
    return p


def ref_shirt():
    """Superboks!'s referee (2026-11-19): a short-sleeved shirt in upright stripes (top / top_accent, round the body and
    down the sleeves), a dark collar (top_trim) and a bow tie (top_trim) under the chin."""
    def stripe(c):
        a = math.atan2(c.x, -c.y)
        return "top" if math.floor(a / 0.3 + 0.5) % 2 == 0 else "top_accent"

    def sleeve_stripe(c):
        return "top" if math.floor(c.z / 0.034) % 2 == 0 else "top_accent"
    p = Part("RefShirt", kit.torso_weights)
    p.grid(torso_rows(0.02, 0.49, 0.874), lambda i, j, c: stripe(c), weights=kit.torso_weights)
    p.ring(loop_at(0.024, 0.492), (0.012, 0.008), "top_accent", segs=8)
    p.ring(loop_at(0.014, 0.872), (0.014, 0.012), "top_trim", segs=8)
    for side in (1, -1):
        sleeve(p, side, UPPER_ARM * 0.95, ARM_R + 0.03, ARM_R + 0.034, cuff="top_trim", checker=sleeve_stripe)
    # the bow tie: two wings and a knot at the collar's front
    pt, sx, up, nn = on_front(0.0, 0.85)
    base = pt + nn * 0.024
    for side in (1, -1):
        wing = [(0.0, 0.0), (side * 0.06, 0.026), (side * 0.065, -0.026)]
        if side < 0:
            wing = [wing[0], wing[2], wing[1]]
        p.slab(wing, base, sx, up, nn, 0.012, "top_trim")
    p.ellipsoid(base + nn * 0.008, (0.014, 0.012, 0.008), axes=(sx, up, nn), region="top_trim", segs=10, rings=6)
    return p


def tops():
    return [hoodie(), hoodie("HoodieStar", star=True), hoodie("BearHoodie", bear=True), hoodie("ZipHoodie", zip_=True),
            jacket(), jacket("TrackJacket", stripes=True), jacket("Checkered", checker=True), tee(),
            tee("TeeStar", star=True), tee("Polo", collar=True), space_suit(), fairy_top(), hero_suit(), ref_shirt(), armor(), robe()]


# ---------------------------------------------------------------------------------------------------- bottoms

def bottoms():
    out = []
    for name, knee_z, r_hem in (("Shorts", 0.33, LEG_R + 0.036), ("Pants", 0.15, LEG_R + 0.022)):
        p = Part(name, kit.lower_weights)
        rows = torso_rows(0.018, 0.448, 0.56, steps=7, segs=32)
        p.grid(rows, "bottom", caps=(Vector((0, 0.004, 0.43)), False), weights=kit.lower_weights)
        p.ring(loop_at(0.012, 0.552), (0.014, 0.008), "bottom_accent", segs=8, weights=kit.W(Hips=1.0))
        for side in (1, -1):
            hip = mirror(HIP, side)
            path = [hip + Vector((0, 0, 0.04)), hip, Vector((hip.x, 0.0, lerp(hip.z, knee_z, 0.5))), Vector((hip.x, 0.0, knee_z))]
            p.tube(path, [LEG_R + 0.03, LEG_R + 0.03, lerp(LEG_R + 0.03, r_hem, 0.5), r_hem], "bottom", segs=18,
                   caps=(True, False), weights=kit.leg_weights(side))
            end = Vector((hip.x, 0.0, knee_z))
            p.ring(superellipse(end, Vector((1, 0, 0)), Vector((0, 1, 0)), r_hem - 0.003, r_hem - 0.003, 2.0, 18),
                   (0.012, 0.009), "bottom_accent" if name == "Shorts" else "bottom", segs=8,
                   front=Vector((0, 0, -1)), weights=kit.leg_weights(side))
        out.append(p)
    p = Part("Skirt", kit.W(Hips=1.0))
    rows = []
    for k in range(6):
        t = k / 5
        z = lerp(0.56, 0.36, t)
        cy, hw, hd, pw = kit.torso_section(max(z, 0.47))
        grow = 0.02 + 0.12 * t
        rows.append([q + Vector((0, 0, 0.012 * math.cos(16 * math.atan2(q.x, q.y)) * t)) for q in
                     superellipse(Vector((0, cy, z)), Vector((1, 0, 0)), Vector((0, 1, 0)), hw + grow, hd + grow, 2.2, 48,
                                  keep=True)])   # 16 waves round the hem: fewer points alias them
    p.grid(rows, lambda i, j, c: "bottom_accent" if i == 4 else "bottom", weights=kit.W(Hips=1.0))
    p.grid(torso_rows(0.016, 0.448, 0.56, steps=5, segs=32), "bottom", caps=(Vector((0, 0.004, 0.43)), False))
    p.ring(loop_at(0.012, 0.552), (0.014, 0.008), "bottom_accent", segs=8)
    out.append(p)
    out.append(space_pants())
    out.append(petal_skirt())
    out.append(trunks())
    return out


# ---------------------------------------------------------------------------------------------------- shoes

SHOE = [   # y (forward is -), half width, top height
    (0.090, 0.050, 0.10), (0.075, 0.068, 0.15), (0.040, 0.080, 0.155), (0.000, 0.084, 0.150), (-0.050, 0.087, 0.118),
    (-0.100, 0.088, 0.098), (-0.150, 0.083, 0.088), (-0.190, 0.070, 0.078), (-0.215, 0.048, 0.066),
]


def boot_top(y, high=False, extra=0.08):
    """The height of the shoe's top at y (forward is -): its profile, raised round the ankle when high."""
    h = SHOE[-1][2]
    for k in range(len(SHOE) - 1):
        a, b = SHOE[k], SHOE[k + 1]
        if b[0] <= y <= a[0]:
            h = lerp(a[2], b[2], (a[0] - y) / (a[0] - b[0]))
            break
    else:
        if y > SHOE[0][0]:
            h = SHOE[0][2]
    if high and y > -0.03:
        h += extra * min(1.0, (y + 0.03) / 0.06)
    return h


def shoe(p, side, high=False, laces=True, extra=0.08, accents=True):
    x0 = mirror(ANKLE, side).x
    rows = []
    fine = []
    for k in range(len(SHOE) - 1):
        a, b = SHOE[k], SHOE[k + 1]
        sub = kit.lod(3, 1)
        for s_ in range(sub):
            t = s_ / sub
            fine.append(tuple(lerp(a[i], b[i], t) for i in range(3)))
    fine.append(SHOE[-1])
    for y, hw, h in fine:
        if high and y > -0.03:
            h += extra * min(1.0, (y + 0.03) / 0.06)
        c = Vector((x0, y, h / 2))
        rows.append([Vector((q.x, q.y, max(0.0, q.z))) for q in
                     superellipse(c, Vector((1, 0, 0)), Vector((0, 0, 1)), hw, h / 2 + 0.006, 3.0, 40)])

    def reg(i, j, c):
        if c.z < 0.032:
            return "soles"
        if not accents:
            return "shoes"
        if c.y < -0.145 and c.z < 0.07:
            return "shoes_accent"
        if c.z > 0.085 and -0.11 < c.y < 0.01 and abs(c.x - x0) < 0.045:
            return "shoes_accent"
        if high and c.z > 0.06 and c.y > -0.02 and abs(abs(c.x - x0) - 0.07) < 0.025 and abs(c.z - 0.12) < 0.03:
            return "shoes_accent"
        return "shoes"
    p.grid(rows, reg, caps=(Vector((x0, 0.098, 0.07)), Vector((x0, -0.224, 0.034))), weights=kit.foot_weights(side))
    if not laces:
        return
    # laces: three little bars across the tongue
    for k in range(3):
        y = -0.085 + k * 0.032
        top = [r for r in SHOE if abs(r[0] - y) < 0.06]
        h = lerp(0.10, 0.15, (y + 0.1) / 0.12) + 0.005
        p.tube([Vector((x0 - 0.032, y, h - 0.004)), Vector((x0, y - 0.004, h + 0.006)), Vector((x0 + 0.032, y, h - 0.004))],
               0.0075, "shoes", segs=6, weights=kit.foot_weights(side))


def shoes_parts():
    out = []
    for name, high in (("Sneakers", False), ("HighTops", True)):
        p = Part(name)
        for side in (1, -1):
            shoe(p, side, high)
        out.append(p)
    out.append(space_boots())
    out.append(fairy_boots())
    return out


# ---------------------------------------------------------------------------------------------------- accessories

def glasses(name, shape):
    bvh = body.head_bvh()
    p = Part(name)
    rims = []
    for side in (1, -1):
        cx = side * body.EYE_X
        pts = []
        n = 28
        for k in range(n):
            a = 2 * math.pi * k / n
            if shape == "square":
                x, z = kit.spow(math.cos(a), 0.45) * 0.068, kit.spow(math.sin(a), 0.45) * 0.054
            elif shape == "round":
                x, z = math.cos(a) * 0.064, math.sin(a) * 0.064
            else:
                hx, hz = heart_outline(0.07, n)[k]
                x, z = hx, hz - 0.006
            pts.append(body.on_face(bvh, cx + x, body.EYE_Z + z, 0.032)[0])
        p.ring(pts, 0.0095 if shape != "square" else (0.012, 0.009), "acc", segs=8, front=Vector((0, -1, 0)))
        rims.append(pts)
    # the bridge and the arms back to the ears
    a = body.on_face(bvh, -body.EYE_X + 0.066, body.EYE_Z + 0.02, 0.036)[0]
    b = body.on_face(bvh, body.EYE_X - 0.066, body.EYE_Z + 0.02, 0.036)[0]
    p.tube(bezier([a, (a + b) / 2 + Vector((0, -0.006, 0.008)), b], 7), 0.007, "acc", segs=6)
    for side in (1, -1):
        start = body.on_face(bvh, side * (body.EYE_X + 0.068), body.EYE_Z + 0.02, 0.03)[0]
        ear = head_point(side * D(86), D(-6), 0.03)
        p.tube(bezier([start, head_point(side * D(60), D(-2), 0.035), ear], 8), 0.007, "acc", segs=6)
    return p


def headphones():
    p = Part("Headphones")
    band = []
    for k in range(25):
        t = k / 24
        el = D(lerp(-2, 90, min(1.0, t * 2))) if t <= 0.5 else D(lerp(90, -2, (t - 0.5) * 2))
        az = D(90) if t <= 0.5 else D(-90)
        band.append(head_point(az, el, 0.088))
    p.tube(band, (0.024, 0.012), "acc", segs=10, front=Vector((0, 1, 0)), caps=(False, False))
    for side in (1, -1):
        c = head_point(side * D(90), D(-8), 0.06)
        n = Vector((side, 0, 0))
        p.tube([c - n * 0.02, c + n * 0.035], [(0.085, 0.085), (0.08, 0.08)], "acc", segs=24, front=Vector((0, -1, 0)))
        p.tube([c - n * 0.045, c - n * 0.02], [(0.07, 0.07), (0.072, 0.072)], "acc_accent", segs=24, front=Vector((0, -1, 0)))
        p.slab([(math.cos(2 * math.pi * k / 20) * 0.04, math.sin(2 * math.pi * k / 20) * 0.04) for k in range(20)],
               c + n * 0.06, Vector((0, side, 0)), Vector((0, 0, 1)), n, 0.006, "acc_accent")
    return p


def star_clip():
    p = Part("StarClip")
    az, el = D(-52), D(48)
    pt = head_point(az, el, 0.06)
    sx, up, nn = surface_frame(head_normal(az, el))
    p.slab(star_outline(0.07, 0.03, round_k=1), pt, sx, up, nn, 0.026, "acc")
    return p


def mask():
    bvh = body.head_bvh()
    p = Part("Mask")
    rows = []
    for k in range(7):
        z = lerp(0.955, 1.075, k / 6)
        w = 0.14 - 0.03 * (k / 6) ** 2
        rows.append([body.on_face(bvh, lerp(-w, w, i / 16), z, 0.012 + 0.006 * math.sin(math.pi * i / 16))[0]
                     for i in range(17)])
    back = [[q + (q - HEAD_C).normalized() * -0.004 for q in row] for row in rows]
    p.grid(rows, "acc", closed=False)
    p.grid(back, "acc", closed=False)
    for side in (1, -1):
        a = body.on_face(bvh, side * 0.14, 1.04, 0.012)[0]
        p.tube(bezier([a, head_point(side * D(60), D(-8), 0.008), head_point(side * D(84), D(-6), 0.01)], 8), 0.006, "acc", segs=6)
    return p


def accessories():
    return [glasses("Glasses", "square"), glasses("RoundGlasses", "round"), glasses("HeartGlasses", "heart"),
            headphones(), star_clip(), mask(), hero_mask(), eye_patch()]


# ---------------------------------------------------------------------------------------------------- wings and tails

BACK = Vector((0, 0.145, 0.70))


def wings_angel():
    p = Part("AngelWings", kit.W(Spine=1.0))
    for side in (1, -1):
        root = BACK + Vector((side * 0.06, 0.0, 0.05))
        for k, (ang, length, width) in enumerate(((30, 0.30, 0.075), (5, 0.27, 0.07), (-20, 0.22, 0.065), (-42, 0.16, 0.055))):
            a = D(ang)
            d = Vector((side * math.cos(a), 0.35, math.sin(a))).normalized()
            c = root + d * length * 0.55 + Vector((0, 0.02 * k, 0))
            up = Vector((0, 0, 1)).cross(d).normalized() if abs(d.z) < 0.95 else Vector((1, 0, 0))
            p.ellipsoid(c, (length * 0.55, width, 0.022), axes=(d, d.cross(Vector((0, 1, 0))).normalized(), Vector((0, 1, 0))),
                        region="back" if k < 3 else "back_accent", segs=18, rings=10)
        p.ellipsoid(root + Vector((side * 0.06, 0.015, 0.05)), (0.09, 0.06, 0.03), region="back", segs=16, rings=10)
    return p


def wings_devil():
    p = Part("DevilWings", kit.W(Spine=1.0))
    for side in (1, -1):
        root = BACK + Vector((side * 0.05, 0.01, 0.06))
        sx = Vector((side, 0.3, 0.0)).normalized()
        up = Vector((0, 0, 1))
        nn = sx.cross(up).normalized()
        # the membrane: a scalloped bat wing in the wing's plane
        outline = [(0.0, 0.05), (0.12, 0.13), (0.26, 0.17), (0.34, 0.10), (0.29, 0.04), (0.25, -0.05), (0.19, 0.0),
                   (0.13, -0.07), (0.08, -0.01), (0.03, -0.05)]
        p.slab(outline, root, sx, up, nn, 0.012, "back_accent", side_region="back", centre=(0.14, 0.05))
        for a, b in (((0.0, 0.05), (0.12, 0.13)), ((0.12, 0.13), (0.26, 0.17)), ((0.26, 0.17), (0.34, 0.10)),
                     ((0.12, 0.13), (0.25, -0.05)), ((0.12, 0.13), (0.13, -0.07))):
            pa = root + sx * a[0] + up * a[1] + nn * 0.006
            pb = root + sx * b[0] + up * b[1] + nn * 0.006
            p.tube([pa, pb], 0.011, "back", segs=8, cap_scale=0.8)
    return p


def tail(name, path, rads, region_fn, weights=kit.W(Hips=1.0)):
    p = Part(name, weights)
    n = kit.lod(18, 6)
    pts = bezier(path, n)
    p.tube(pts, [rads(k / (n - 1)) for k in range(n)], region_fn, segs=16, cap_scale=0.9)
    return p


def tails():
    root = Vector((0, 0.13, 0.52))
    cat = tail("CatTail", [root, root + Vector((0.04, 0.12, -0.03)), root + Vector((0.10, 0.22, 0.08)),
                           root + Vector((0.08, 0.25, 0.25)), root + Vector((0.02, 0.22, 0.34))],
               lambda t: 0.038 - 0.006 * t, "back")
    devil = tail("DevilTail", [root, root + Vector((-0.05, 0.14, -0.05)), root + Vector((-0.12, 0.26, 0.04)),
                               root + Vector((-0.12, 0.30, 0.18)), root + Vector((-0.06, 0.28, 0.26))],
                 lambda t: 0.018, "back")
    end = root + Vector((-0.06, 0.28, 0.26))
    d = (end - (root + Vector((-0.12, 0.30, 0.18)))).normalized()
    sx = d.cross(Vector((0, 1, 0))).normalized()
    devil.slab([(0.0, 0.0), (0.05, -0.012), (0.0, 0.07), (-0.05, -0.012)], end - d * 0.01, sx, d, sx.cross(d).normalized(),
               0.016, "back_accent", side_region="back", centre=(0.0, 0.015))
    raccoon = tail("RaccoonTail", [root, root + Vector((0.03, 0.15, -0.05)), root + Vector((0.08, 0.30, 0.0)),
                                   root + Vector((0.10, 0.38, 0.12))],
                   lambda t: 0.055 + 0.03 * math.sin(math.pi * min(1.0, t * 1.3)),
                   lambda i, j, c: "back_accent" if int(((c - root).length) / 0.06) % 2 == 1 else "back")
    bunny = Part("BunnyTail", kit.W(Hips=1.0))
    c = root + Vector((0, 0.06, -0.02))
    for k, off in enumerate([(0, 0, 0), (0.035, 0.01, 0.025), (-0.035, 0.01, 0.025), (0.0, 0.02, 0.05), (0.03, 0.025, -0.02),
                             (-0.03, 0.025, -0.02)]):
        bunny.ellipsoid(c + Vector(off), (0.05, 0.045, 0.048), region="back", segs=14, rings=10)
    return [cat, devil, raccoon, bunny]


def backs():
    return [wings_angel(), wings_devil()] + tails() + [jetpack()]

# ---------------------------------------------------------------------------------------------------- the astronaut

def rounded_rect(hw, hh, r=None, n=5):
    """A rounded rectangle's outline (half width, half height, corner radius), counter-clockwise."""
    r = min(hw, hh) * 0.45 if r is None else r
    pts = []
    for cx, cy, a0 in ((hw - r, -hh + r, -90), (hw - r, hh - r, 0), (-hw + r, hh - r, 90), (-hw + r, -hh + r, 180)):
        for k in range(n):
            a = math.radians(a0 + 90 * k / (n - 1))
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts


def space_suit():
    """A puffy space suit: a padded torso with two seams, a belt with a buckle, a chest panel with three buttons, padded
    sleeves with rings at the cuffs ending in gloves, and a thick collar ring for the glass helmet (the game draws the
    glass). top = the suit, top_accent = the collar, cuffs, buckle and buttons, top_trim = seams, belt, panel, gloves."""
    p = Part("SpaceSuit", kit.torso_weights)
    p.grid(torso_rows(0.036, 0.468, 0.876), "top", weights=kit.torso_weights)
    for z in (0.60, 0.735):
        p.ring(loop_at(0.039, z), (0.011, 0.011), "top_trim", segs=8)
    p.ring(loop_at(0.044, 0.50), (0.024, 0.015), "top_trim", segs=8)
    pt, sx, up, nn = on_front(0.0, 0.50)
    p.slab(rounded_rect(0.048, 0.034), pt + nn * 0.056, sx, up, nn, 0.012, "top_accent", side_region="top_trim")
    # the collar: a thick ring round the neck the helmet sits on
    p.ring(loop_at(0.036, 0.866), (0.036, 0.032), "top_accent", segs=10)
    p.ring(loop_at(0.016, 0.902), (0.02, 0.018), "top_trim", segs=10)
    pt, sx, up, nn = on_front(0.0, 0.69)
    p.slab(rounded_rect(0.088, 0.058), pt + nn * 0.036, sx, up, nn, 0.014, "top_trim")
    for x in (-0.044, 0.0, 0.044):
        c = pt + nn * 0.052 + sx * x + up * 0.006
        p.ellipsoid(c, (0.017, 0.017, 0.009), axes=(sx, up, nn), region="top_accent", segs=12, rings=6)
    for side in (1, -1):
        sleeve(p, side, UPPER_ARM + FOREARM - 0.012, ARM_R + 0.036, ARM_R + 0.03, cuff="top_accent")
        body.mitten(p, side, region="top_trim", scale=1.14)
    return p


def space_pants():
    """Padded suit trousers down to the boots, round knee pads (bottom_accent)."""
    p = Part("SpacePants", kit.lower_weights)
    p.grid(torso_rows(0.03, 0.448, 0.56, steps=7, segs=32), "bottom", caps=(Vector((0, 0.004, 0.43)), False),
           weights=kit.lower_weights)
    for side in (1, -1):
        hip = mirror(HIP, side)
        path = [hip + Vector((0, 0, 0.04)), hip, Vector((hip.x, 0.0, lerp(hip.z, 0.17, 0.5))), Vector((hip.x, 0.0, 0.17))]
        p.tube(path, [LEG_R + 0.04, LEG_R + 0.042, LEG_R + 0.038, LEG_R + 0.032], "bottom", segs=18, caps=(True, False),
               weights=kit.leg_weights(side))
        knee = mirror(kit.KNEE, side)
        p.ellipsoid(knee + Vector((0, -LEG_R - 0.034, 0.005)), (0.058, 0.026, 0.062), region="bottom_accent", segs=14,
                    rings=8, weights=kit.leg_weights(side))
        # a coloured hem over the boot's top
        end = Vector((hip.x, 0.0, 0.172))
        p.ring(superellipse(end, Vector((1, 0, 0)), Vector((0, 1, 0)), LEG_R + 0.03, LEG_R + 0.03, 2.0, 18), (0.016, 0.012),
               "bottom_accent", segs=8, front=Vector((0, 0, -1)), weights=kit.leg_weights(side))
    return p


def space_boots():
    """Tall chunky boots without laces (the suit trousers' hem covers their tops)."""
    p = Part("SpaceBoots")
    for side in (1, -1):
        shoe(p, side, high=True, laces=False, extra=0.11)
    return p


def jetpack():
    """A jetpack on the back: two rounded tanks (back) with bands, a plate between them and behind, flared nozzles
    under the tanks (back_accent; the game lights flames there) and a little lamp on top."""
    p = Part("Jetpack", kit.W(Spine=1.0))
    y = 0.255
    for side in (1, -1):
        x = side * 0.092
        p.tube([Vector((x, y, 0.565)), Vector((x, y, 0.83))], 0.072, "back", segs=20, caps=(True, True))
        for z in (0.62, 0.775):
            band = [Vector((x + math.cos(a) * 0.075, y + math.sin(a) * 0.075, z)) for a in
                    [2 * math.pi * k / 20 for k in range(20)]]
            p.ring(band, 0.009, "back_accent", segs=6, front=Vector((0, 0, 1)))
        p.tube([Vector((x, y, 0.548)), Vector((x, y, 0.505)), Vector((x, y, 0.47))], [0.042, 0.046, 0.058], "back_accent",
               segs=18, caps=(True, False))
    p.slab(rounded_rect(0.07, 0.13), Vector((0, 0.19, 0.70)), Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, 1, 0)),
           0.06, "back_accent")
    p.ellipsoid(Vector((0, y, 0.855)), (0.03, 0.03, 0.03), region="back_accent", segs=12, rings=8)
    return p



# ---------------------------------------------------------------------------------------------------- the fairies (Zana!)

def back_y(z):
    """How far back the body's back is at height z (the torso's surface behind the spine)."""
    cy, hw, hd, pw = kit.torso_section(z)
    return cy + hd


def lock(p, az, el0, el1, z_end, width, thick, out=0.036, lift=0.02, curl=0.035, gather=0.78, back=0.05, n_head=7,
         n_hang=8, region="hair"):
    """A long lock of hair: lying on the head from (az, el0) down to (az, el1) under the back of it, then falling down
    the back to z_end, `back` behind the body, gathering toward the middle (x times `gather`), its tip curling out by
    `curl`. Flat against the head and the back, full width until near its end, then tapering. It bends with the spine:
    the head's below the head, the spine's lower down."""
    pts, fronts = [], []
    for k in range(n_head):
        t = k / (n_head - 1)
        el = lerp(el0, el1, t)
        pts.append(head_point(az, el, out + lift * math.sin(math.pi * t)))
        fronts.append(head_normal(az, el))
    p0 = pts[-1]
    tangent = (pts[-1] - pts[-2]).normalized()
    end = Vector((p0.x * gather, back_y(z_end) + back + curl, z_end + curl * 0.6))
    c1 = p0 + tangent * 0.08
    c2 = Vector((end.x, back_y(z_end + 0.1) + back - 0.01, z_end - 0.02))
    for k in range(1, n_hang + 1):
        t = k / n_hang
        q = p0 * (1 - t) ** 3 + c1 * 3 * t * (1 - t) ** 2 + c2 * 3 * t * t * (1 - t) + end * t ** 3
        pts.append(q)
        out_dir = Vector((q.x * 2.2, 1.0, 0.0)).normalized()
        fronts.append(out_dir)
    n = len(pts)
    rads = []
    for k in range(n):
        u = k / (n - 1)
        s = 0.82 + 0.18 * min(1.0, u * 5)
        if u > 0.74:
            s *= 0.42 + 0.58 * ((1 - u) / 0.26) ** 0.9
        rads.append((max(0.006, width * s), max(0.004, thick * s)))

    def weights(co):
        k = kit.smooth(0.80, 0.97, co.z)
        return {"Head": k, "Spine": 1 - k}
    p.tube(pts, rads, region, segs=8, fronts=fronts, power=2.2, cap_scale=1.0, weights=weights)
    return p


def flower(p, centre, frame_, size, petal="hair_accent", heart="hat", weights=None, petals=5):
    """A little flower (a hair clip, a boot's pompom): petals round a round middle, flat on a surface (sx, up, n)."""
    sx, up, nn = frame_
    for k in range(petals):
        a = 2 * math.pi * k / petals + 0.3
        d = sx * math.cos(a) + up * math.sin(a)
        across = nn.cross(d).normalized()
        p.ellipsoid(centre + d * size * 0.95 + nn * size * 0.15, (size * 0.95, size * 0.62, size * 0.28),
                    axes=(d, across, nn), region=petal, segs=12, rings=6, weights=weights)
    p.ellipsoid(centre + nn * size * 0.4, (size * 0.5, size * 0.5, size * 0.42), axes=(sx, up, nn), region=heart,
                segs=12, rings=8, weights=weights)


def hair_long():
    """Long flowing hair: a soft fringe parted in the middle, locks over the ears down to the jaw, nine long locks down
    the back to the middle of it (the longest in the middle) with the tips curling out, and a flower clip (hair_accent,
    its middle the hat's gold) over the left ear."""
    p = Part("Hair_Long")
    line = lambda az: hairline(az, D(28), D(-6), D(-40))   # noqa: E731
    shell(p, line, 0.034, -0.004, "hair")
    for az in (-52, -34, -16, 16, 34, 52):
        a = D(az)
        sgn = 1 if az > 0 else -1
        strand(p, sgn * D(5) + a * 0.25, D(72), a + sgn * D(10), D(19) if abs(az) < 20 else D(13), 0.092, 0.04, out=0.036,
               lift=0.02, flick=0.022, bend=lambda t, sgn=sgn: sgn * D(9) * t * t)
    for side in (1, -1):
        for az in (74, 94, 114):
            a = D(az) * side
            strand(p, a, D(54), a + side * D(5), D(-44), 0.088, 0.038, out=0.036, lift=0.018, flick=0.05)
    for az in range(132, 229, 16):          # 132 .. 228: seven locks
        mid = 1 - abs(az - 180) / 48.0
        lock(p, D(az), D(64), D(-50), lerp(0.75, 0.65, mid), 0.1, 0.05, curl=lerp(0.035, 0.05, mid),
             back=0.05 + 0.012 * (1 - mid))
    n = head_normal(D(68), D(34))
    sx, up, nn = surface_frame(n)
    flower(p, head_point(D(68), D(34), 0.05), (sx, up, nn), 0.034)
    return p


def hair_pony():
    """A high ponytail: smooth hair pulled back, a fringe swept to one side, a lock before each ear, a hair tie
    (hair_accent) high on the back of the head and a thick tail of four clumps swinging out behind and down."""
    p = Part("Hair_Pony")
    line = lambda az: hairline(az, D(28), D(-4), D(-26))   # noqa: E731
    shell(p, line, 0.032, -0.004, "hair")
    for k, az in enumerate((-16, 0, 16, 32, 48)):
        a = D(az)
        strand(p, a * 0.4 + D(6), D(70), a - D(26) - D(4) * k, D(24) - D(2) * k, 0.094, 0.04, out=0.034, lift=0.022,
               flick=0.02, bend=lambda t: -D(10) * t * t)
    for side in (1, -1):
        strand(p, side * D(70), D(40), side * D(76), D(-24), 0.07, 0.03, out=0.034, lift=0.012, flick=0.035)
    tie_az, tie_el = D(180), D(36)
    tie = head_point(tie_az, tie_el, 0.04)
    n = head_normal(tie_az, tie_el)
    a1 = n.cross(Vector((1, 0, 0))).normalized()
    a2 = n.cross(a1).normalized()
    p.ring([tie + (a1 * math.cos(a) + a2 * math.sin(a)) * 0.05 for a in [2 * math.pi * k / 16 for k in range(16)]],
           0.018, "hair_accent")
    for k, (dx, dy, drop, w) in enumerate(((-0.03, 0.0, 0.0, 0.07), (0.03, 0.0, 0.03, 0.07), (0.0, 0.025, -0.02, 0.075),
                                           (0.0, -0.02, 0.05, 0.06))):
        p0 = head_point(tie_az, tie_el, 0.02) + Vector((dx * 0.5, 0, 0))
        c1 = tie + Vector((dx, 0.17 + dy, 0.07))
        c2 = Vector((dx * 1.6, 0.57 + dy, 1.16 + drop))
        e = Vector((dx * 1.8, 0.47 + dy, 0.90 + drop))
        pts = [p0 * (1 - t) ** 3 + c1 * 3 * t * (1 - t) ** 2 + c2 * 3 * t * t * (1 - t) + e * t ** 3
               for t in (i / 12 for i in range(13))]
        rads = [(max(0.006, w * s), max(0.005, w * 0.75 * s)) for s in
                ((0.7 + 0.3 * min(1, u * 4)) * (max(0.0, (1 - u) / 0.35) ** 0.7 if u > 0.65 else 1.0) for u in
                 (i / 12 for i in range(13)))]
        p.tube(pts, rads, "hair", segs=8, front=Vector((0, 1, 0.3)), power=2.2, cap_scale=0.6)
    return p


def fairy_top():
    """A fairy's bodice: sleeveless, a band round the neckline and a sash at the waist (top_trim), three petals over each
    shoulder and a heart gem on the chest (top_accent)."""
    p = Part("FairyTop", kit.torso_weights)
    p.grid(torso_rows(0.018, 0.49, 0.858), "top", weights=kit.torso_weights)
    p.ring(loop_at(0.012, 0.856), (0.013, 0.011), "top_trim", segs=8)
    p.ring(loop_at(0.026, 0.572), (0.022, 0.013), "top_trim", segs=8)
    pt, sx, up, nn = on_front(0.0, 0.705)
    p.slab(heart_outline(0.062), pt + nn * 0.014, sx, up, nn, 0.014, "top_accent")
    for side in (1, -1):
        sh = mirror(SHOULDER, side)
        d = mirror(ARM_DIR, side)
        out = Vector((side, 0, 0.9)).normalized()
        out = (out - d * out.dot(d)).normalized()
        for ang, ln, wd in ((-48, 0.07, 0.048), (0, 0.082, 0.054), (48, 0.07, 0.048)):
            r = Matrix.Rotation(D(ang), 3, d) @ out
            across = d.cross(r).normalized()
            c = sh + d * 0.045 + r * (ARM_R + 0.016)
            p.ellipsoid(c, (ln, wd, 0.013), axes=(d, across, r), region="top_accent", segs=14, rings=8,
                        weights=kit.arm_weights(side))
    return p


def petal_skirt():
    """A skirt of petals: eight pointed petals flaring out from the waist (bottom) over eight longer ones in the other
    colour (bottom_accent) peeking out between them, a band at the waist and bloomers under it (closed, so nothing shows
    through from below). Hung on the hips like the Skirt."""
    p = Part("PetalSkirt", kit.W(Hips=1.0))

    def layer(z_join, z_tip, grow0, grow1, phase, region, n=48, steps=7):
        rows = []
        for k in range(steps):
            t = k / (steps - 1)
            row = []
            for i in range(n):
                a = 2 * math.pi * i / n
                u = (i / n * 8 + phase) % 1.0
                tip = math.sin(math.pi * u) ** 0.9
                z = lerp(0.555, lerp(z_join, z_tip, tip), t)
                cy, hw, hd, pw = kit.torso_section(max(z, 0.47))
                f = min(1.0, (0.555 - z) / (0.555 - 0.33)) ** 0.85
                grow = grow0 + (grow1 - grow0) * f + 0.01 * tip * math.sin(math.pi * t)
                ca, sa = math.cos(a), math.sin(a)
                row.append(Vector((kit.spow(ca, 2 / 2.2) * (hw + grow), cy + kit.spow(sa, 2 / 2.2) * (hd + grow), z)))
            rows.append(row)
        p.grid(rows, region, closed=True)
    layer(0.405, 0.318, 0.012, 0.13, 0.5, "bottom_accent")
    layer(0.432, 0.352, 0.022, 0.142, 0.0, "bottom")
    p.grid(torso_rows(0.016, 0.448, 0.56, steps=5, segs=32), "bottom_accent", caps=(Vector((0, 0.004, 0.43)), False))
    p.ring(loop_at(0.022, 0.556), (0.016, 0.01), "bottom", segs=8)
    return p


def fairy_boots():
    """Little fairy boots: high, no laces, a cuff of petals round the top and a flower on the toe (shoes_accent, its
    middle the soles' colour)."""
    p = Part("FairyBoots")
    for side in (1, -1):
        shoe(p, side, high=True, laces=False, extra=0.085, accents=False)
        x0 = mirror(ANKLE, side).x
        w = kit.foot_weights(side)
        for k in range(9):
            a = 2 * math.pi * k / 9 + 0.35
            d = Vector((math.cos(a) * 0.084, math.sin(a) * 0.08, 0))
            y = 0.004 + d.y
            z = boot_top(max(-0.06, y), True, 0.085) + 0.004
            r = Vector((d.x, d.y, 0)).normalized()
            axis = (Vector((0, 0, 1)) * 0.8 + r * 0.6).normalized()
            across = axis.cross(r).normalized()
            nrm = across.cross(axis).normalized()
            p.ellipsoid(Vector((x0 + d.x, y, z)) + axis * 0.02, (0.036, 0.027, 0.008), axes=(axis, across, nrm),
                        region="shoes_accent", segs=12, rings=6, weights=w)
        toe = Vector((x0, -0.185, 0.098))
        n = Vector((0, -0.75, 0.66)).normalized()
        sx, upv, nn = surface_frame(n)
        flower(p, toe, (sx, upv, nn), 0.026, petal="shoes_accent", heart="soles", weights=w)
    return p


def tiara():
    """A little tiara: a thin band (hat) over the top of the head from ear to ear, rising at the front to a heart with a
    gem, two small points either side with gems (hat_accent), gems closing its ends. It sits on the hair, so the hair
    under it keeps its shape (ChibiLook treats it like the Crown)."""
    p = Part("Tiara")
    n = kit.lod(41, 15)

    def base(az):
        return D(62) - D(18) * (az / D(78)) ** 2

    def peak(az):
        h = 0.0
        for c, hgt, w in ((22, 7.0, 7.0), (-22, 7.0, 7.0), (44, 4.0, 6.0), (-44, 4.0, 6.0)):
            h += D(hgt) * max(0.0, 1 - abs(math.degrees(az) - c) / w) ** 1.6
        return h
    span = [D(-78) + D(156) * i / (n - 1) for i in range(n)]
    def off(az):
        return lerp(0.056, 0.046, (abs(az) / D(78)) ** 1.5)
    rows = []
    for o, top in ((0.0, False), (0.014, False), (0.014, True), (0.0, True)):
        rows.append([head_point(az, base(az) + (D(4.5) + peak(az) if top else 0.0), off(az) + o) for az in span])
    p.grid(rows, "hat", closed=False, loop=True)
    for az, el_up, size in ((D(-78), 0.0, 0.016), (D(78), 0.0, 0.016), (D(22), D(9), 0.014), (D(-22), D(9), 0.014),
                            (D(44), D(6.5), 0.011), (D(-44), D(6.5), 0.011)):
        el = base(az) + D(2.2) + el_up
        n_ = head_normal(az, el)
        sx, up, nn = surface_frame(n_)
        p.ellipsoid(head_point(az, el, off(az) + 0.014), (size, size, size * 0.7), axes=(sx, up, nn), region="hat_accent",
                    segs=12, rings=8)
    el = base(0.0) + D(4)
    n_ = head_normal(0.0, el)
    sx, up, nn = surface_frame(n_)
    o = head_point(0.0, el, 0.062) + up * 0.032
    p.slab(heart_outline(0.05), o, sx, up, nn, 0.014, "hat")
    p.ellipsoid(o + nn * 0.02 + up * 0.004, (0.022, 0.02, 0.012), axes=(sx, up, nn), region="hat_accent", segs=14, rings=8)
    return p


# ---------------------------------------------------------------------------------------------------- the boxers (Superboks!)

def taper(n, r0, r1):
    """n cross-section radii (w, h) going from r0 to r1."""
    return [(lerp(r0[0], r1[0], k / max(1, n - 1)), lerp(r0[1], r1[1], k / max(1, n - 1))) for k in range(n)]


def hero_suit():
    """A superhero's suit: fitted, long sleeves to the wrists (top), a round emblem on the chest (top_accent) with a star
    on it (top_trim), a collar and a belt (top_trim) with a buckle (top_accent). The boxing gloves are the game's."""
    p = Part("HeroSuit", kit.torso_weights)
    p.grid(torso_rows(0.022, 0.47, 0.874), "top", weights=kit.torso_weights)
    p.ring(loop_at(0.016, 0.872), (0.013, 0.011), "top_trim", segs=8)
    p.ring(loop_at(0.032, 0.505), (0.024, 0.014), "top_trim", segs=8)
    pt, sx, up, nn = on_front(0.0, 0.505)
    p.slab(rounded_rect(0.042, 0.03), pt + nn * 0.05, sx, up, nn, 0.012, "top_accent", side_region="top_trim")
    pt, sx, up, nn = on_front(0.0, 0.70)
    disc = [(math.cos(2 * math.pi * k / 28) * 0.088, math.sin(2 * math.pi * k / 28) * 0.088) for k in range(28)]
    p.slab(disc, pt + nn * 0.018, sx, up, nn, 0.01, "top_accent", side_region="top_trim")
    p.slab(star_outline(0.066, 0.028), pt + nn * 0.03, sx, up, nn, 0.008, "top_trim")
    for side in (1, -1):
        sleeve(p, side, UPPER_ARM + FOREARM - 0.035, ARM_R + 0.034, ARM_R + 0.03, cuff="top_trim")
    return p


def trunks():
    """Boxing trunks (a superhero's are the same): short roomy legs (bottom), a broad waistband (bottom_accent), a stripe down
    the outside of each leg and a hem (bottom_accent)."""
    p = Part("Trunks", kit.lower_weights)
    p.grid(torso_rows(0.026, 0.448, 0.58, steps=7, segs=32), "bottom", caps=(Vector((0, 0.004, 0.43)), False),
           weights=kit.lower_weights)
    p.ring(loop_at(0.034, 0.556), (0.032, 0.018), "bottom_accent", segs=8, weights=kit.W(Hips=1.0))
    knee_z, r_hem = 0.37, LEG_R + 0.052
    for side in (1, -1):
        hip = mirror(HIP, side)
        path = [hip + Vector((0, 0, 0.04)), hip, Vector((hip.x, 0.0, lerp(hip.z, knee_z, 0.5))), Vector((hip.x, 0.0, knee_z))]
        p.tube(path, [LEG_R + 0.038, LEG_R + 0.044, LEG_R + 0.05, r_hem], "bottom", segs=18, caps=(True, False),
               weights=kit.leg_weights(side))
        end = Vector((hip.x, 0.0, knee_z))
        p.ring(superellipse(end, Vector((1, 0, 0)), Vector((0, 1, 0)), r_hem - 0.003, r_hem - 0.003, 2.0, 18), (0.012, 0.009),
               "bottom_accent", segs=8, front=Vector((0, 0, -1)), weights=kit.leg_weights(side))
        # a stripe down the outside of the leg
        out = Vector((side, 0, 0))
        stripe = [Vector((hip.x + side * (LEG_R + 0.047 + 0.006 * t), 0.0, lerp(0.53, knee_z + 0.01, t))) for t in
                  (0.0, 0.33, 0.66, 1.0)]
        p.tube(stripe, (0.008, 0.016), "bottom_accent", segs=6, caps=(False, False), front=out,
               weights=kit.leg_weights(side))
    return p


def hero_mask():
    """A superhero's eye mask: a solid mask over the eyes (acc), its eye holes just round the eyes, wider outward with
    pointed outer corners, the two halves meeting over the nose; a band round the head to a knot at the back with two
    short tails (acc_accent)."""
    bvh = body.head_bvh()
    p = Part("HeroMask")
    n = kit.lod(36, 16)
    for side in (1, -1):
        cx = side * body.EYE_X
        rows = [[], [], [], []]
        for k in range(n):
            a = 2 * math.pi * k / n
            ca, sa = math.cos(a), math.sin(a)
            outward = ca * side
            ox = ca * (0.104 if outward > 0 else 0.128)
            oz = sa * (0.074 if outward > -0.5 else 0.05) + max(0.0, outward) * max(0.0, sa) * 0.03 - 0.004
            ix, iz = ca * 0.054, sa * 0.05 + 0.002
            lift = 0.022 + 0.0008 * side   # the halves overlap over the nose a hair apart
            rows[0].append(body.on_face(bvh, cx + ix, body.EYE_Z + iz, lift - 0.012)[0])
            rows[1].append(body.on_face(bvh, cx + ix, body.EYE_Z + iz, lift)[0])
            rows[2].append(body.on_face(bvh, cx + ox, body.EYE_Z + oz, lift)[0])
            rows[3].append(body.on_face(bvh, cx + ox, body.EYE_Z + oz, lift - 0.012)[0])
        p.grid(rows, "acc", loop=True)
    knot = head_point(D(180), D(-2), 0.034)
    for side in (1, -1):
        start = body.on_face(bvh, side * (body.EYE_X + 0.1), body.EYE_Z + 0.004, 0.014)[0]
        band = bezier([start, head_point(side * D(72), D(-4), 0.026), head_point(side * D(130), D(-3), 0.03), knot], 12)
        p.tube(band, (0.006, 0.024), "acc", segs=6, caps=(False, False))
        tail = bezier([knot, knot + Vector((side * 0.04, 0.05, -0.05)), knot + Vector((side * 0.07, 0.07, -0.13))], 7)
        p.tube(tail, taper(len(tail), (0.02, 0.005), (0.012, 0.004)), "acc_accent", segs=6, caps=(False, True))
    p.ellipsoid(knot + Vector((0, 0.01, 0)), (0.028, 0.02, 0.024), region="acc_accent", segs=12, rings=8)
    return p


def headgear():
    """Sparring headgear: a padded shell over the top, back and sides of the head (hat), open in front from the eyebrows
    down, a thick roll over the forehead and round pads over the ears (hat_accent)."""
    p = Part("Headgear")
    line = lambda az: hairline(az, D(40), D(-60), D(-50))   # noqa: E731
    shell(p, line, 0.074, 0.036, "hat", rows=12, lip_region="hat_accent")
    span = [D(a) for a in range(-56, 57, 4)]
    pad = [head_point(az, line(az) + D(6), 0.08) for az in span]
    p.tube(pad, [0.026 if abs(az) < D(40) else 0.026 - 0.01 * (abs(az) - D(40)) / D(16) for az in span], "hat_accent", segs=10)
    for side in (1, -1):
        az, el = side * D(90), D(-14)
        c = head_point(az, el, 0.1)
        sx, up, nn = surface_frame(head_normal(az, el))
        p.ellipsoid(c, (0.072, 0.082, 0.03), axes=(sx, up, nn), region="hat_accent", segs=16, rings=8)
    return p


def headband():
    """A sweatband round the head over the forehead (hat) with a stripe (hat_accent), its knot's tails hanging behind.
    It sits on the hair, so the hair under it keeps its shape (ChibiLook treats it like the Crown)."""
    p = Part("Headband")
    n = kit.lod(48, 16)
    line = lambda az: hairline(az, D(20), D(12), D(4))   # noqa: E731
    band = [head_point(2 * math.pi * i / n, line(2 * math.pi * i / n), 0.084) for i in range(n)]
    p.ring(band, (0.016, 0.036), "hat", segs=8)
    stripe = [head_point(2 * math.pi * i / n, line(2 * math.pi * i / n), 0.1) for i in range(n)]
    p.ring(stripe, (0.004, 0.01), "hat_accent", segs=6)
    knot = head_point(D(180), D(4), 0.1)
    p.ellipsoid(knot, (0.03, 0.022, 0.028), region="hat", segs=12, rings=8)
    for side in (1, -1):
        tail = bezier([knot, knot + Vector((side * 0.035, 0.05, -0.05)), knot + Vector((side * 0.05, 0.08, -0.15))], 7)
        p.tube(tail, taper(len(tail), (0.026, 0.006), (0.016, 0.005)), "hat", segs=6, caps=(False, True))
    return p


def robot_head():
    """A robot's helmet: a hard rounded shell over the head down to the jaw at the sides (hat), open over the face with a
    rim round it (hat_accent), round bolts over the ears (hat_accent) and an antenna with a ball on top. Worn without
    hair."""
    p = Part("RobotHead")
    line = lambda az: hairline(az, D(32), D(-56), D(-62))   # noqa: E731
    shell(p, line, 0.046, 0.018, "hat", rows=12, lip_region="hat_accent")
    rim = [head_point(D(a), line(D(a)) + D(2), 0.05) for a in range(-150, 151, 6)]
    p.tube(rim, 0.012, "hat_accent", segs=8, caps=(True, True))
    for side in (1, -1):
        az, el = side * D(90), D(-6)
        c = head_point(az, el, 0.046)
        nn = head_normal(az, el)
        p.tube([c - nn * 0.01, c + nn * 0.035], [0.05, 0.05], "hat_accent", segs=18, caps=(True, True), front=Vector((0, 0, 1)))
        p.tube([c + nn * 0.035, c + nn * 0.05], [0.026, 0.02], "hat", segs=12, caps=(False, True), front=Vector((0, 0, 1)))
    top = head_point(0, math.pi / 2, 0.046)
    p.tube([top, top + Vector((0, 0, 0.14))], [0.012, 0.009], "hat_accent", segs=8, caps=(False, False))
    p.ellipsoid(top + Vector((0, 0, 0.165)), (0.03, 0.03, 0.03), region="hat_accent", segs=12, rings=8)
    return p


def antennae():
    """An alien's antennae: two thin stalks (ears) curving up and out from the top of the head, a ball on each
    (ears_inner)."""
    p = Part("Antennae")
    for side in (1, -1):
        az, el = side * D(30), D(60)
        base = head_point(az, el, 0.0)
        tip = base + Vector((side * 0.11, 0.02, 0.2))
        path = bezier([base, base + Vector((side * 0.02, 0.0, 0.12)), tip], 9)
        p.tube(path, [lerp(0.016, 0.008, (k / (len(path) - 1)) ** 0.6) for k in range(len(path))], "ears", segs=8,
               caps=(False, False))
        p.ellipsoid(tip + Vector((side * 0.008, 0, 0.022)), (0.036, 0.036, 0.036), region="ears_inner", segs=14, rings=10)
    return p


# ---------------------------------------------------------------------------------------------------- the sword fighters (Shpata!)

def knight_helm():
    """A knight's open-faced helmet (Shpata!, 2026-11-24): a rounded steel cap down over the back and the sides of the head
    to the jaw (hat), open in front from the brow, a brow guard across the forehead (hat), a rim round its edge, a ridge
    from the brow over the top and round rivets beside the face (hat_accent: gold), and a tall curling plume from its
    crown, falling back (hair: knights wear no hair under it, so the hair's colour is the plume's)."""
    p = Part("KnightHelm")
    line = lambda az: hairline(az, D(36), D(-62), D(-66))   # noqa: E731
    shell(p, line, 0.056, 0.022, "hat", rows=12, lip_region="hat_accent")
    # the rim along its edge
    n = kit.lod(60, 20)
    rim = [head_point(D(lerp(-178, 178, k / (n - 1))), line(D(lerp(-178, 178, k / (n - 1)))) + D(2), 0.06) for k in range(n)]
    p.tube(rim, (0.016, 0.012), "hat_accent", segs=8, caps=(True, True))
    # the ridge from the brow over the top to the back: tall and thin (its depth across the head)
    ridge = []
    for k in range(17):
        t = k / 16
        if t <= 0.5:
            az, el = 0.0, lerp(line(0.0) + D(4), D(88), t * 2)
        else:
            az, el = math.pi, lerp(D(88), D(-40), (t - 0.5) * 2)
        ridge.append(head_point(az, el, 0.07))
    p.tube(ridge, (0.03, 0.011), "hat_accent", segs=8, caps=(True, True), front=Vector((1, 0, 0)))
    # the brow guard: a thick band across the forehead jutting out a little (a helmet, not a hood)
    n2 = kit.lod(22, 9)
    brow = [head_point(D(lerp(-70, 70, k / (n2 - 1))), line(D(lerp(-70, 70, k / (n2 - 1)))) + D(7), 0.064) for k in range(n2)]
    p.tube(brow, (0.03, 0.026), "hat_accent", segs=10, caps=(True, True), front=Vector((0, 0, 1)))
    # rivets beside the face
    for side in (1, -1):
        for el in (D(-10), D(-32)):
            az = side * D(62)
            c = head_point(az, el, 0.062)
            sx, up, nn = surface_frame(head_normal(az, el))
            p.ellipsoid(c, (0.018, 0.018, 0.01), axes=(sx, up, nn), region="hat_accent", segs=10, rings=6)
    # the plume: a tuft rising from the crown and curling back, three feathers wide
    base = head_point(0, D(84), 0.07)
    for dx in (-0.032, 0.0, 0.032):
        path = bezier([base + Vector((dx, -0.01, 0.0)), base + Vector((dx * 1.4, 0.02, 0.17)),
                       base + Vector((dx * 2.0, 0.16, 0.22)), base + Vector((dx * 2.4, 0.28, 0.12))], 10)
        p.tube(path, taper(len(path), (0.04, 0.022), (0.012, 0.008)), "hair", segs=8, caps=(True, True),
               front=Vector((0, -1, 0.3)))
    return p


def pirate_hat():
    """A pirate's tricorn: a round crown over the top of the head (hat), its wide brim turned up into three points (one
    over the face's front... turned to the back, two at the sides: hat), a band round the crown and a white emblem on the
    front of the brim (hat_accent)."""
    p = Part("PirateHat")
    line = lambda az: hairline(az, D(30), D(14), D(6))   # noqa: E731
    shell(p, line, 0.062, 0.03, "hat", rows=10)
    band = [head_point(2 * math.pi * k / 48, line(2 * math.pi * k / 48) + D(6), 0.066) for k in range(48)]
    p.ring(band, (0.022, 0.008), "hat_accent", segs=8)
    # the brim: out from the crown's edge, folded up: highest at three points (the back, the two sides forward)
    n = kit.lod(60, 24)
    rows = [[], [], [], []]
    for k in range(n):
        az = 2 * math.pi * k / n
        base = head_point(az, line(az), 0.06)
        nrm = head_normal(az, line(az))
        flat = Vector((nrm.x, nrm.y, 0)).normalized()
        # three points: at the back and forward of each side (60 and 300 degrees); lowest over the face
        up = (0.5 + 0.5 * math.cos(3.0 * (az - math.pi))) ** 1.6
        reach = 0.1 + 0.05 * up
        rise = 0.11 * up + 0.02
        tip = base + flat * reach + Vector((0, 0, rise))
        # the brim's thickness along its own normal (folded up, the normal leans in)
        nrm2 = (Vector((0, 0, 1)) * reach - flat * rise).normalized()
        rows[0].append(base + nrm2 * 0.005)
        rows[1].append(tip + nrm2 * 0.006)
        rows[2].append(tip - nrm2 * 0.006)
        rows[3].append(base - nrm2 * 0.006)
    p.grid(rows, "hat", closed=False, loop=True)
    # the emblem on the front of the crown: a round white badge with two dark dots (a friendly skull)
    pt = head_point(0, D(52), 0.07)
    sx, up_, nn = surface_frame(head_normal(0, D(52)))
    disc = [(math.cos(2 * math.pi * k / 20) * 0.04, math.sin(2 * math.pi * k / 20) * 0.036) for k in range(20)]
    p.slab(disc, pt, sx, up_, nn, 0.008, "hat_accent")
    for side in (1, -1):
        p.ellipsoid(pt + nn * 0.009 + sx * side * 0.014 + up_ * 0.005, (0.008, 0.009, 0.004), axes=(sx, up_, nn),
                    region="eyes", segs=8, rings=5)
    return p


def bandana():
    """A pirate's bandana: a cloth tied over the top and back of the head (hat), white dots on it (hat_accent), a knot at
    the back of the head with two tails hanging down."""
    p = Part("Bandana")
    line = lambda az: hairline(az, D(26), D(-4), D(-24))   # noqa: E731
    shell(p, line, 0.05, 0.022, "hat", rows=10)
    for k in range(14):
        az = D(k * 360 / 14 + 10)
        el = D(40 + 22 * ((k * 7) % 3) / 2)
        c = head_point(az, el, 0.053)
        sx, up, nn = surface_frame(head_normal(az, el))
        p.ellipsoid(c, (0.016, 0.016, 0.006), axes=(sx, up, nn), region="hat_accent", segs=8, rings=5)
    knot = head_point(D(180), D(-14), 0.07)
    p.ellipsoid(knot, (0.034, 0.026, 0.03), region="hat", segs=12, rings=8)
    for side in (1, -1):
        tail = bezier([knot, knot + Vector((side * 0.03, 0.04, -0.05)), knot + Vector((side * 0.06, 0.06, -0.14))], 7)
        p.tube(tail, taper(len(tail), (0.03, 0.007), (0.02, 0.005)), "hat", segs=6, caps=(False, True))
    return p


def wizard_hat():
    """A wizard's tall pointed hat (hat) with a wide floppy brim, its tip bending back, a band and three stars
    (hat_accent)."""
    p = Part("WizardHat")
    line = lambda az: hairline(az, D(34), D(10), D(-2))   # noqa: E731
    shell(p, line, 0.06, 0.03, "hat", rows=9)
    # the brim: a wide ring out from the crown's edge, drooping a little at its rim
    n = kit.lod(56, 20)
    rows = [[], [], [], []]
    for k in range(n):
        az = 2 * math.pi * k / n
        base = head_point(az, line(az), 0.058)
        nrm = head_normal(az, line(az))
        flat = Vector((nrm.x, nrm.y, 0)).normalized()
        tip = base + flat * 0.17 + Vector((0, 0, -0.035 + 0.012 * math.cos(3 * az)))
        rows[0].append(base + Vector((0, 0, 0.005)))
        rows[1].append(tip + Vector((0, 0, 0.004)))
        rows[2].append(tip - Vector((0, 0, 0.008)))
        rows[3].append(base - Vector((0, 0, 0.008)))
    p.grid(rows, "hat", closed=False, loop=True)
    # the cone: from the crown up, bending back near its tip
    top = head_point(0, math.pi / 2, 0.04)
    path = bezier([top - Vector((0, 0, 0.02)), top + Vector((0, 0.01, 0.2)), top + Vector((0, 0.06, 0.34)),
                   top + Vector((0, 0.2, 0.4))], kit.lod(12, 5))
    p.tube(path, [(lerp(0.17, 0.01, (k / (len(path) - 1)) ** 0.9),) * 2 for k in range(len(path))], "hat", segs=18,
           caps=(False, True))
    band = [top + Vector((math.cos(a) * 0.168, math.sin(a) * 0.168, 0.02)) for a in [2 * math.pi * k / 32 for k in range(32)]]
    p.ring(band, (0.02, 0.008), "hat_accent", segs=8, front=Vector((0, 0, 1)))
    for (dz, ang, r) in ((0.1, -0.5, 0.04), (0.19, 0.6, 0.03), (0.06, 1.4, 0.032)):
        c = top + Vector((math.sin(ang) * 0.13, -math.cos(ang) * 0.13 + 0.01, dz))
        nn = Vector((math.sin(ang), -math.cos(ang), 0.15)).normalized()
        sx, up, nn2 = surface_frame(nn)
        p.slab(star_outline(r, r * 0.45), c, sx, up, nn2, 0.008, "hat_accent")
    return p


def armor():
    """A knight's armour over a tunic (Shpata!): the tunic (top) with its sleeves and their cuffs (top_trim), a steel
    breastplate front and back (top_accent) with a sun emblem on the chest (top_trim), round pauldrons over the shoulders
    (top_accent) and a belt with a buckle (top_trim). The skirt of the tunic flares a little over the hips."""
    p = Part("Armor", kit.torso_weights)
    p.grid(torso_rows(0.022, 0.43, 0.874), "top", weights=kit.torso_weights)
    p.ring(loop_at(0.03, 0.435), (0.016, 0.012), "top_trim", segs=8)
    p.ring(loop_at(0.016, 0.872), (0.014, 0.012), "top_trim", segs=8)
    # the breastplate: a shell over the chest and the back, a little proud of the tunic
    p.grid(torso_rows(0.046, 0.55, 0.84, steps=10), "top_accent", weights=kit.torso_weights)
    p.ring(loop_at(0.05, 0.548), (0.012, 0.012), "top_accent", segs=8)
    p.ring(loop_at(0.044, 0.842), (0.012, 0.012), "top_accent", segs=8)
    # the belt and its buckle
    p.ring(loop_at(0.05, 0.52), (0.026, 0.014), "top_trim", segs=8)
    pt, sx, up, nn = on_front(0.0, 0.52)
    p.slab(rounded_rect(0.04, 0.03), pt + nn * 0.066, sx, up, nn, 0.012, "top_accent", side_region="top_trim")
    # the sun on the chest
    pt, sx, up, nn = on_front(0.0, 0.70)
    p.slab(star_outline(0.07, 0.04, n=8, rot=90.0), pt + nn * 0.05, sx, up, nn, 0.008, "top_trim")
    disc = [(math.cos(2 * math.pi * k / 20) * 0.036, math.sin(2 * math.pi * k / 20) * 0.036) for k in range(20)]
    p.slab(disc, pt + nn * 0.058, sx, up, nn, 0.006, "top_accent")
    for side in (1, -1):
        sleeve(p, side, UPPER_ARM + FOREARM - 0.03, ARM_R + 0.028, ARM_R + 0.03, cuff="top_trim")
        # the pauldron: a rounded plate over the shoulder and the top of the arm
        d = mirror(ARM_DIR, side)
        sh = mirror(SHOULDER, side)
        c = sh + d * 0.03 + Vector((0, 0, 0.03))
        p.ellipsoid(c, (0.105, 0.098, 0.072), axes=(Vector((side, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))),
                    region="top_accent", segs=16, rings=8, weights=kit.arm_weights(side))
        p.ring(superellipse(c - Vector((0, 0, 0.03)) + d * 0.025, Vector((side, 0, 0)), Vector((0, 1, 0)), 0.1, 0.092, 2.0, 18),
               0.01, "top_trim", segs=6, front=Vector((0, 0, 1)), weights=kit.arm_weights(side))
    return p


def robe():
    """A wizard's robe (Shpata!): a long robe flaring from the chest to the shins (top), wide bell sleeves, a trim at the
    hem, the cuffs and the neck (top_trim) and stars scattered on it (top_accent)."""
    p = Part("Robe", kit.torso_weights)
    rows = torso_rows(0.022, 0.49, 0.874)
    p.grid(rows, "top", weights=kit.torso_weights)
    p.ring(loop_at(0.016, 0.872), (0.016, 0.012), "top_trim", segs=8)
    # the skirt of the robe: from the waist flaring down over the legs to the shins
    steps = kit.lod(9, 4)
    skirt = []
    for k in range(steps):
        t = k / (steps - 1)
        z = lerp(0.58, 0.2, t)
        cy, hw, hd, pw = kit.torso_section(max(0.47, z))
        flare = 0.03 + 0.14 * t ** 1.3
        skirt.append(superellipse(Vector((0, cy, z)), Vector((1, 0, 0)), Vector((0, 1, 0)), hw + flare, hd + flare * 0.9,
                                  2.2, 32))
    p.grid(skirt, "top", weights=kit.lower_weights)
    last = skirt[-1]
    p.ring(last, (0.016, 0.012), "top_trim", segs=8, front=Vector((0, 0, -1)), weights=kit.lower_weights)
    for side in (1, -1):
        sleeve(p, side, UPPER_ARM + FOREARM - 0.03, ARM_R + 0.03, ARM_R + 0.07, cuff="top_trim")
    for (x, z, r) in ((0.06, 0.74, 0.03), (-0.08, 0.62, 0.026), (0.1, 0.4, 0.03), (-0.06, 0.3, 0.028), (0.0, 0.52, 0.022)):
        if z >= 0.47:
            pt, sx, up, nn = on_front(x, z)
            p.slab(star_outline(r, r * 0.45), pt + nn * 0.026, sx, up, nn, 0.006, "top_accent")
        else:
            t = (0.5 - z) / 0.3
            cy, hw, hd, pw = kit.torso_section(0.47)
            flare = 0.03 + 0.14 * t ** 1.3
            pt = Vector((x, cy - (hd + flare * 0.9) * 0.98 - 0.004, z))
            nn = Vector((x * 0.3, -1, 0)).normalized()
            sx, up, nn2 = surface_frame(nn)
            p.slab(star_outline(r, r * 0.45), pt, sx, up, nn2, 0.006, "top_accent", weights=kit.lower_weights)
    return p


def eye_patch():
    """A pirate's eye patch (acc) over the left eye on a thin strap round the head (acc_accent)."""
    bvh = body.head_bvh()
    p = Part("EyePatch")
    cx = body.EYE_X
    n = kit.lod(24, 12)
    rows = [[], [], []]
    for k in range(n):
        a = 2 * math.pi * k / n
        x, z = math.cos(a) * 0.07, math.sin(a) * 0.062 - (0.012 if math.sin(a) < 0 else 0.0)
        rows[0].append(body.on_face(bvh, cx + x, body.EYE_Z + z, 0.018)[0])
        rows[1].append(body.on_face(bvh, cx + x * 0.98, body.EYE_Z + z * 0.98, 0.03)[0])
        rows[2].append(body.on_face(bvh, cx + x * 0.5, body.EYE_Z + z * 0.5, 0.036)[0])
    p.grid(rows, "acc", loop=True, caps=(False, body.on_face(bvh, cx, body.EYE_Z, 0.037)[0]))
    # the strap: from the patch's top up across the forehead and round the head, and from its side round the back
    a = body.on_face(bvh, cx - 0.05, body.EYE_Z + 0.05, 0.026)[0]
    strap = bezier([a, head_point(D(-20), D(36), 0.02), head_point(D(-90), D(30), 0.02), head_point(D(-150), D(14), 0.02),
                    head_point(D(150), D(4), 0.02), head_point(D(90), D(-2), 0.02), body.on_face(bvh, cx + 0.07, body.EYE_Z, 0.024)[0]], 24)
    p.tube(strap, (0.005, 0.012), "acc_accent", segs=6, caps=(False, False))
    return p


def beard():
    """A big fluffy beard from the cheeks down over the chin and the chest, with a moustache over the mouth left clear:
    the wizard's (white) and the pirate captain's (red). In the ears slot (ears = the beard: the accessory slot keeps the
    eye patch free for the captain)."""
    bvh = body.head_bvh()
    p = Part("Beard")
    # the beard: puffs along the jaw and the chin, longer in the middle
    for k in range(9):
        t = k / 8
        x = lerp(-0.2, 0.2, t)
        drop = 0.06 + 0.11 * (1 - abs(x) / 0.2) ** 1.5
        c, n = body.on_face(bvh, x, 0.985 - 0.02 * (1 - abs(x) / 0.2), 0.03)
        p.ellipsoid(c + Vector((0, -0.01, -drop * 0.5)), (0.06, 0.05, 0.05 + drop * 0.5), region="ears", segs=12, rings=8)
    tip = body.on_face(bvh, 0.0, 0.94, 0.03)[0] + Vector((0, -0.02, -0.17))
    p.ellipsoid(tip, (0.05, 0.04, 0.06), region="ears", segs=12, rings=8)
    # the moustache: two curls under the nose, over the mouth
    for side in (1, -1):
        c = body.on_face(bvh, side * 0.045, 1.035, 0.03)[0]
        path = bezier([c - Vector((side * 0.035, 0, 0)), c + Vector((side * 0.02, -0.01, -0.008)), c + Vector((side * 0.06, -0.004, 0.018))], 7)
        p.tube(path, taper(len(path), (0.022, 0.018), (0.008, 0.007)), "ears", segs=8, caps=(True, True))
    return p


# ---------------------------------------------------------------------------------------------------- everything

def all_pieces(bvh):
    return {"hair": hairs(), "hat": hats(), "ears": ears_parts(), "top": tops(), "bottom": bottoms(),
            "shoes": shoes_parts(), "acc": accessories(), "back": backs()}


FACE = ["Head", "Body", "Eyes", "Mouth"]

# previews: the reference sheet's four characters, the plain one, and a few more
LOOKS = [
    (FACE + ["Tee", "Pants", "Sneakers"],
     {"top": "#F7F5F9", "top_trim": "#E9E6EE", "bottom": "#F7F5F9", "bottom_accent": "#E9E6EE", "shoes": "#FFFFFF",
      "shoes_accent": "#EEEEF2", "soles": "#E0DDE6"}),
    (FACE + ["Hair_Short_Hat", "CapBack", "TrackJacket", "Shorts", "Sneakers"],
     {"hair": "#2A1A14", "hat": "#E8403A", "hat_accent": "#FFFFFF", "top": "#E8403A", "top_accent": "#E8403A",
      "top_trim": "#FFFFFF", "bottom": "#24305E", "bottom_accent": "#24305E", "shoes": "#E8403A",
      "shoes_accent": "#FFFFFF"}),
    (FACE + ["Hair_Fluffy_Hood", "CatHood", "HoodieStar", "Shorts", "Sneakers"],
     {"hair": "#FF8FC0", "hat": "#FFF6F8", "hat_accent": "#FFB3C7", "top": "#FF9AC4", "top_accent": "#FFFFFF",
      "top_trim": "#FFE3EE", "bottom": "#FF9AC4", "bottom_accent": "#FFB8D6", "shoes": "#FFB8D6",
      "shoes_accent": "#FFFFFF"}),
    (FACE + ["Hair_Shaggy", "DevilHorns", "DevilWings", "DevilTail", "TeeStar", "Skirt", "HighTops"],
     {"hair": "#A27BFF", "ears": "#5B2E8C", "ears_inner": "#2E1450", "back": "#3A1E5C", "back_accent": "#7B4FB5",
      "top": "#26203A", "top_accent": "#A27BFF", "top_trim": "#3A3054", "bottom": "#7B4FB5", "bottom_accent": "#26203A",
      "shoes": "#26203A", "shoes_accent": "#FFFFFF"}),
    (FACE + ["Hair_Spiky", "Headphones", "Jacket", "Pants", "Sneakers"],
     {"hair": "#7A4526", "acc": "#2457C8", "acc_accent": "#1B1726", "top": "#2E6FE8", "top_accent": "#1E1A2C",
      "top_trim": "#1E1A2C", "bottom": "#1E1A2C", "bottom_accent": "#1E1A2C", "shoes": "#2E6FE8",
      "shoes_accent": "#FFFFFF"}),
    (FACE + ["Hair_Buns", "RoundGlasses", "BearHoodie", "Shorts", "Sneakers", "BearEars"],
     {"hair": "#2A1A3A", "hair_accent": "#FF5A8A", "acc": "#D4A836", "top": "#FFF1DC", "top_accent": "#9A6234",
      "top_trim": "#E8C9A0", "ears": "#9A6234", "ears_inner": "#E8C9A0", "bottom": "#9A6234", "shoes": "#FFF1DC"}),
    (FACE + ["Hair_Spiky", "Crown", "Checkered", "Pants", "HighTops", "AngelWings"],
     {"hair": "#F2D35C", "hat": "#F6C33B", "hat_accent": "#E8403A", "top": "#1E1A2C", "top_accent": "#F7F5F9",
      "top_trim": "#1E1A2C", "bottom": "#3A3E5C", "shoes": "#F7F5F9", "shoes_accent": "#1E1A2C"}),
    (FACE + ["Hair_Fluffy_Hat", "FrogHat", "ZipHoodie", "Shorts", "Sneakers", "RaccoonTail"],
     {"hair": "#F2F2F7", "hat": "#5DB04E", "hat_accent": "#FFFFFF", "top": "#4E9A44", "top_trim": "#2F6A2A",
      "bottom": "#2F6A2A", "back": "#8A7D78", "back_accent": "#3A3438", "shoes": "#2F6A2A"}),
    # the astronauts (Yjet!): white suits, a coloured collar and cuffs, a silver jetpack
    (FACE + ["Hair_Short", "SpaceSuit", "SpacePants", "SpaceBoots", "Jetpack"],
     {"hair": "#2A1A14", "top": "#F4F2F8", "top_accent": "#E8403A", "top_trim": "#B9BDCC", "bottom": "#F4F2F8",
      "bottom_accent": "#E8403A", "shoes": "#F4F2F8", "shoes_accent": "#E8403A", "soles": "#3A3E5C",
      "back": "#DDE1EC", "back_accent": "#5A6178"}),
    (FACE + ["Hair_Buns", "SpaceSuit", "SpacePants", "SpaceBoots", "Jetpack"],
     {"hair": "#6B3D22", "hair_accent": "#31C6F4", "top": "#F4F2F8", "top_accent": "#31C6F4", "top_trim": "#B9BDCC",
      "bottom": "#F4F2F8", "bottom_accent": "#31C6F4", "shoes": "#F4F2F8", "shoes_accent": "#31C6F4",
      "soles": "#3A3E5C", "back": "#DDE1EC", "back_accent": "#5A6178"}),
    # the fairies (Zana!): the rose dress with long golden hair, the sea dress with a dark ponytail
    (FACE + ["Hair_Long", "Tiara", "FairyTop", "PetalSkirt", "FairyBoots"],
     {"hair": "#F2C56B", "hair_accent": "#FF8FC4", "top": "#FF7FB2", "top_accent": "#FFD1E4", "top_trim": "#FFC93C",
      "bottom": "#FF9CC6", "bottom_accent": "#FFE0EE", "shoes": "#FF7FB2", "shoes_accent": "#FFD1E4",
      "soles": "#FFC93C", "hat": "#FFE15A", "hat_accent": "#FFE15A"}),
    # the boxers (Superboks!): the hero, a sparring partner, a robot, an alien
    (FACE + ["Hair_Spiky", "HeroMask", "HeroSuit", "Trunks", "SpaceBoots"],
     {"hair": "#3A2418", "acc": "#E8403A", "acc_accent": "#B8262C", "top": "#2E6FE8", "top_accent": "#FFC93C",
      "top_trim": "#E8403A", "bottom": "#E8403A", "bottom_accent": "#FFC93C", "shoes": "#E8403A", "shoes_accent": "#FFC93C",
      "soles": "#8A1E22"}),
    (FACE + ["Hair_Short_Hat", "Headgear", "Tee", "Trunks", "HighTops"],
     {"hair": "#5A3420", "hat": "#E8403A", "hat_accent": "#F4F2F8", "top": "#F4F2F8", "top_trim": "#E8403A",
      "bottom": "#2E6FE8", "bottom_accent": "#F4F2F8", "shoes": "#F4F2F8", "shoes_accent": "#2E6FE8"}),
    (FACE + ["Hair_Shaggy", "Headband", "Tee", "Trunks", "HighTops"],
     {"hair": "#1E1A2C", "hat": "#FFC93C", "hat_accent": "#E8403A", "top": "#1E1A2C", "top_trim": "#FFC93C",
      "bottom": "#FFC93C", "bottom_accent": "#1E1A2C", "shoes": "#1E1A2C", "shoes_accent": "#FFC93C"}),
    (FACE + ["RobotHead", "SpaceSuit", "SpacePants", "SpaceBoots"],
     {"skin": "#C9D3E2", "blush": "#9FB4D6", "hat": "#8C98AE", "hat_accent": "#FFC93C", "top": "#8C98AE",
      "top_accent": "#FFC93C", "top_trim": "#56607A", "bottom": "#8C98AE", "bottom_accent": "#FFC93C", "shoes": "#56607A",
      "shoes_accent": "#FFC93C", "soles": "#2E3446"}),
    (FACE + ["Antennae", "SpaceSuit", "SpacePants", "SpaceBoots"],
     {"skin": "#8EE07A", "blush": "#5FBF5A", "ears": "#5FBF5A", "ears_inner": "#FF5AD2", "top": "#7B4FB5",
      "top_accent": "#FF5AD2", "top_trim": "#4E2E80", "bottom": "#7B4FB5", "bottom_accent": "#FF5AD2", "shoes": "#4E2E80",
      "shoes_accent": "#FF5AD2", "soles": "#2E1450"}),
    (FACE + ["Hair_Pony", "Tiara", "FairyTop", "PetalSkirt", "FairyBoots"],
     {"hair": "#5A3420", "hair_accent": "#7DF2FF", "top": "#39C6E6", "top_accent": "#C8F2FF", "top_trim": "#FFFFFF",
      "bottom": "#58D4F0", "bottom_accent": "#D9F7FF", "shoes": "#2E9BD8", "shoes_accent": "#C8F2FF",
      "soles": "#FFFFFF", "hat": "#FFE15A", "hat_accent": "#FF8FC4"}),
    # Shpata!'s fighters: a knight, a pirate captain, a wizard, the Dragon Knight
    (FACE + ["KnightHelm", "Armor", "Pants", "SpaceBoots"],
     {"hat": "#C9D3E2", "hat_accent": "#FFC93C", "hair": "#E8403A", "top": "#2E6FE8", "top_accent": "#D6DEEA", "top_trim": "#FFC93C",
      "bottom": "#3A3E5C", "bottom_accent": "#3A3E5C", "shoes": "#8C98AE", "shoes_accent": "#D6DEEA", "soles": "#3A3E5C"}),
    (FACE + ["Hair_Shaggy_Hat", "PirateHat", "EyePatch", "Beard", "Jacket", "Pants", "HighTops"],
     {"hair": "#C0392B", "hat": "#1E1A2C", "hat_accent": "#F4F2F8", "acc": "#1E1A2C", "acc_accent": "#3A3048", "ears": "#C0392B",
      "top": "#B8262C", "top_accent": "#B8262C", "top_trim": "#FFC93C", "bottom": "#F4E8D0", "shoes": "#3A2418",
      "shoes_accent": "#FFC93C"}),
    (FACE + ["WizardHat", "Beard", "Robe", "Pants", "HighTops"],
     {"hat": "#4E2E9A", "hat_accent": "#FFE15A", "ears": "#F4F2F8", "top": "#5B3CC4", "top_accent": "#FFE15A",
      "top_trim": "#7DF2FF", "bottom": "#2E1A5C", "shoes": "#2E1A5C", "shoes_accent": "#FFE15A"}),
    (FACE + ["KnightHelm", "DevilHorns", "Armor", "Pants", "SpaceBoots", "DevilWings", "DevilTail"],
     {"skin": "#F1D2C2", "hat": "#2A2238", "hat_accent": "#FF8A2E", "hair": "#FF3A2E", "ears": "#F4E8D0", "ears_inner": "#C9B8A0",
      "top": "#5A1E2E", "top_accent": "#3A3048", "top_trim": "#FF8A2E", "bottom": "#2A2238", "shoes": "#2A2238",
      "shoes_accent": "#FF5A2E", "back": "#5A1E2E", "back_accent": "#2A2238"}),
    # Superboks!'s referee
    (FACE + ["Hair_Short", "RefShirt", "Pants", "Sneakers"],
     {"hair": "#4A3020", "top": "#F4F2F8", "top_accent": "#22202E", "top_trim": "#22202E", "bottom": "#22202E",
      "bottom_accent": "#22202E", "shoes": "#22202E", "shoes_accent": "#F4F2F8", "soles": "#F4F2F8"}),
]
