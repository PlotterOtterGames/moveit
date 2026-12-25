"""Dueli!'s field (2026-12-25): two old cherry trees facing each other over long grass in the wind, a trodden way between them; more trees, hills
and a white mountain far off. No walls, no edge: whoever is driven back ends up against their own tree.

    art/blade/run.sh --field [--preview [wide]] [--ground] [--export]

Metres; here x to the right, y from your tree to the other's, z up (in the game x, z, y). The light is painted into the corners: every surface has
three tones (in shade, itself, in the sun) and how much light a corner gets is worked out with rays. A corner's alpha: how far the wind moves it.
--ground renders the way between the trees from straight above, once, with its short grass, fallen petals and the trees' shade."""
import math
import os
import random
import sys

import numpy as np

import bpy
import bmesh
from mathutils.bvhtree import BVHTree

import pk
from pk import TAU, Matrix, Vector, noise, srgb

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Blade", "Art")
PREVIEWS = os.path.join(HERE, "previews")
TREE = 5.35                                      # BladeRules.TreeAt + the trunk
SUN = Vector((-0.60, -0.40, 0.60)).normalized()  # toward it: BladeStage.Sun
WIND = Vector((1.0, 0.10, 0.0)).normalized()
NEAR_X, NEAR_Y = 5.0, 9.0                        # what the ground's picture covers
HAZE = "#F6DCCB"


def mix(a, b, t):
    a, b = srgb(a) if isinstance(a, str) else a, srgb(b) if isinstance(b, str) else b
    t = max(0.0, min(1.0, t))
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def tones(c, dark=None, bright=None):
    c = srgb(c) if isinstance(c, str) else c
    d = srgb(dark) if isinstance(dark, str) else dark or mix(tuple(v * 0.40 for v in c), "#2E3A6E", 0.16)
    b = srgb(bright) if isinstance(bright, str) else bright or mix(tuple(min(1, v * 1.35) for v in c), "#FFE9A8", 0.14)
    return d, c, b


class Paint:
    def __init__(self, name, casts=False):
        self.name, self.casts = name, casts
        self.v, self.n, self.t, self.o, self.s, self.f, self.lit = [], [], [], [], [], [], []

    def add(self, verts, tone, faces, normals, open_=1.0, sway=0.0, lit=True):
        """tone: one or a list; open_: how much of the sky it gets by where it is on its plant; sway: 0..1."""
        k, m = len(self.v), len(verts)
        many = lambda q: list(q) if isinstance(q, list) else [q] * m
        self.v += [tuple(p) for p in verts]
        self.n += [tuple(q) for q in (normals if isinstance(normals, list) else [normals] * m)]
        self.t += many(tone)
        self.o += many(open_)
        self.s += many(sway)
        self.lit += [lit] * m
        self.f += [tuple(k + i for i in q) for q in faces]

    def tube(self, path, rad, tone, around=10, knots=0.10, smooth=0):
        path, rad = [Vector(p) for p in path], list(rad)
        if smooth:
            P, R, m = [], [], len(path)
            for i in range(m - 1):
                p0, p1, p2, p3 = path[max(0, i - 1)], path[i], path[i + 1], path[min(m - 1, i + 2)]
                for k in range(smooth):
                    t = k / smooth
                    P.append(((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3) * 0.5)
                    R.append(rad[i] + (rad[i + 1] - rad[i]) * t)
            path, rad = P + [path[-1]], R + [rad[-1]]
        n, prev = len(path), None
        V, T, N = [], [], []
        for i, p in enumerate(path):
            d = (path[min(n - 1, i + 1)] - path[max(0, i - 1)]).normalized()
            ref = prev if prev is not None else (Vector((0, -1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0)))
            s = d.cross(ref).normalized()
            u = s.cross(d).normalized()
            prev = u
            for k in range(around):
                a = TAU * k / around
                w = s * math.cos(a) + u * math.sin(a)
                r = rad[i] * (1 + knots * noise.noise(p * 2.3 + w * 1.4))
                V.append(p + w * r)
                N.append(w)
                T.append(tone(V[-1]) if callable(tone) else tone)
        F = [(i * around + k, i * around + (k + 1) % around, (i + 1) * around + (k + 1) % around, (i + 1) * around + k) for i in range(n - 1) for k in range(around)]
        V.append(path[-1]); T.append(T[-1]); N.append((path[-1] - path[-2]).normalized())
        F += [((n - 1) * around + k, (n - 1) * around + (k + 1) % around, len(V) - 1) for k in range(around)]
        self.add(V, T, F, N)


# ------------------------------------------------------------------------------------------------ light

def rays(n, seed=3):
    out = []
    for i in range(n):
        z = (i + 0.5) / n
        a = i * 2.399963 + seed
        r = math.sqrt(1 - z * z)
        out.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    return out


def shine(pieces, sky=9, suns=5):
    """How much light every corner gets -> its colour."""
    V, F = [], []
    for p in pieces:
        if p.casts:
            k = len(V)
            V += [Vector(v) for v in p.v]
            F += [tuple(k + i for i in f) for f in p.f]
    tree = BVHTree.FromPolygons(V, F, epsilon=0.0) if V else None
    t1 = SUN.orthogonal().normalized()
    t2 = SUN.cross(t1)
    disk = [(SUN + (t1 * math.cos(q) + t2 * math.sin(q)) * r).normalized() for q, r in ((0, 0.0), (0.6, 0.07), (2.2, 0.07), (3.9, 0.06), (5.3, 0.07))][:suns]
    dome = [r for r in rays(sky) if r.z > 0.15]
    seen = {}

    def reach(q, n):
        key = (round(q.x * 6), round(q.y * 6), round(q.z * 8), round(n.x * 2), round(n.y * 2), round(n.z * 2))
        if key in seen:
            return seen[key]
        at = q + n * 0.05 + Vector((0, 0, 0.02))
        if tree is None or q.length > 60:
            r = (1.0, 1.0)
        else:
            r = (sum(1 for s in disk if tree.ray_cast(at, s, 14.0)[0] is None) / len(disk), sum(1 for s in dome if tree.ray_cast(at, s, 7.0)[0] is None) / len(dome))
        seen[key] = r
        return r
    for p in pieces:
        out = np.empty((len(p.v), 4), np.float32)
        for i, (v, n, t, o, s, on) in enumerate(zip(p.v, p.n, p.t, p.o, p.s, p.lit)):
            if not on:
                out[i] = (*t[1], s)
                continue
            q, n = Vector(v), Vector(n)
            sun, open_ = reach(q, n)
            wrap = max(0.0, (n.dot(SUN) + 0.35) / 1.35)
            L = 0.06 + 0.60 * sun * wrap * (0.35 + 0.65 * o) + 0.36 * open_ * o * (0.62 + 0.38 * n.z)
            d, c, b = t
            r = mix(d, c, L * 2) if L < 0.5 else mix(c, b, (L - 0.5) * 2)
            h = 1 - math.exp(-max(0.0, q.length - 9) / 190)
            out[i] = (*mix(r, HAZE, h * 0.9), s)
        p.colour = out


# ------------------------------------------------------------------------------------------------ the ground

def height(x, y):
    """The field's own rise and fall; level where the two walk."""
    r = math.hypot(x * 1.15, y * 0.75)
    k = pk.ease(3.4, 17.0, r)
    big = 0.75 * noise.noise(Vector((x * 0.045, y * 0.045, 1.7))) + 0.18 * noise.noise(Vector((x * 0.15, y * 0.15, 5.0)))
    return k * (big + 0.0020 * max(0.0, r - 8) ** 1.5)


def way(x, y):
    """How trodden it is here (1 the way between the trees, 0 the long grass)."""
    w = 1.40 + 0.20 * noise.noise(Vector((y * 0.42, 3.3, 0))) + 0.25 * pk.ease(3.4, 5.2, abs(y))
    c = 0.12 * noise.noise(Vector((y * 0.30, 8.1, 0)))
    return (1 - pk.ease(w - 0.35, w + 0.40, abs(x - c))) * (1 - pk.ease(TREE + 0.7, TREE + 2.0, abs(y)))


SHORT, SHORT2, EARTH = "#8DB04A", "#B7C75E", "#CDAA74"
DEEP, LONG, GOLD, PALE = "#4F8038", "#86AC48", "#DCC768", "#F7EBCF"


def patch(x, y):
    """The meadow in broad drifts: green here, gone to gold there."""
    m = 0.5 + 0.62 * noise.noise(Vector((x * 0.115, y * 0.115, 7.0))) + 0.22 * noise.noise(Vector((x * 0.4, y * 0.4, 2.0)))
    return max(0.0, min(1.0, m + 0.10 * pk.ease(8, 40, math.hypot(x, y))))


def meadow(x, y):
    return mix(mix(DEEP, LONG, 0.45), mix(LONG, GOLD, 0.62), patch(x, y))


def trodden(x, y):
    n = 0.5 + 0.5 * noise.noise(Vector((x * 0.9, y * 0.9, 2.0)))
    f = 0.5 + 0.5 * noise.noise(Vector((x * 2.3, y * 2.3, 6.0)))
    return mix(mix(SHORT, SHORT2, 0.25 + 0.6 * n), EARTH, 0.80 * pk.ease(0.50, 0.95, 0.55 * f + 0.5 * n) * pk.ease(1.05, 0.15, abs(x)))


def ground_colour(x, y):
    return mix(meadow(x, y), trodden(x, y), way(x, y))


def axis(stops):
    return sorted({round(s * v, 3) for s in (-1, 1) for v in stops})


def ground(p, near=False):
    xs = axis([0, .4, .8, 1.2, 1.6, 2.0, 2.5, 3.1, 3.8, NEAR_X] + ([] if near else [6.2, 7.6, 9.5, 12, 15, 19, 24, 31, 40, 52, 70, 95, 130]))
    ys = axis([0, .7, 1.4, 2.1, 2.8, 3.5, 4.2, 4.8, 5.4, 6.1, 7, 8, NEAR_Y] + ([] if near else [11, 14, 17, 21, 26, 33, 42, 55, 72, 95, 130]))
    V = [Vector((x, y, height(x, y))) for y in ys for x in xs]
    n = len(xs)
    N = [Vector((height(v.x - .2, v.y) - height(v.x + .2, v.y), height(v.x, v.y - .2) - height(v.x, v.y + .2), 0.4)).normalized() for v in V]
    # (its alpha: how much of the picture shows, none where it ends)
    A = [min(pk.ease(NEAR_X, NEAR_X - 1.2, abs(v.x)), pk.ease(NEAR_Y, NEAR_Y - 1.0, abs(v.y))) for v in V]
    p.add(V, [tones(ground_colour(v.x, v.y)) for v in V], [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(len(ys) - 1) for i in range(n - 1)], N, 0.92, A)


# ------------------------------------------------------------------------------------------------ what grows

UP = Vector((0, 0, 1))


def strip(p, x, y, h, wide, blades, turn, rnd, gold=0.0, bent=0.30, plain=False):
    """A sheaf of blades in a row, each a slim curved leaf (plain: one triangle, for further off); the ground's colour at its foot, light at its
    tips."""
    d = Vector((math.cos(turn), math.sin(turn), 0))
    e = Vector((-d.y, d.x, 0))
    foot = ground_colour(x, y)
    V, T, O, S, F = [], [], [], [], []
    m = patch(x, y)
    for i in range(blades):
        a = (i + rnd.uniform(0.1, 0.9)) / blades - 0.5
        q = Vector((x, y, 0)) + d * (a * wide) + e * rnd.uniform(-0.16, 0.16) * wide
        q.z = height(q.x, q.y) - 0.015
        k = h * rnd.uniform(0.58, 1.12) * (1 - 0.8 * a * a)
        w = d * ((0.016 + 0.034 * k if plain else 0.008 + 0.019 * k) * rnd.uniform(0.8, 1.2))
        lean = WIND * (bent + rnd.uniform(-0.08, 0.28)) + d * a * 0.5 + e * rnd.uniform(-0.15, 0.15)
        mid = q + UP * (k * 0.56) + lean * (k * 0.22)
        tip = q + UP * (k * (1 - 0.15 * bent)) + lean * (k * 0.80)
        g = max(0.0, min(1.0, m * 0.95 + gold + rnd.uniform(-0.20, 0.20)))
        top = mix(mix(LONG, "#B4C95A", 0.5), mix(GOLD, PALE, 0.35), g)
        low = tones(mix(foot, DEEP, 0.30))
        b = len(V)
        if plain:
            V += [q - w, q + w, tip]
            T += [low, low, tones(top)]
            O += [0.50, 0.50, 1.0]
            S += [0.0, 0.0, 0.85 * k]
            F.append((b, b + 1, b + 2))
            continue
        half = tones(mix(foot, top, 0.55))
        V += [q - w, q + w, mid - w * 0.85, mid + w * 0.85, tip]
        T += [low, low, half, half, tones(top)]
        O += [0.50, 0.50, 0.82, 0.82, 1.0]
        S += [0.0, 0.0, 0.30 * k, 0.30 * k, 0.85 * k]
        F += [(b, b + 1, b + 3, b + 2), (b + 2, b + 3, b + 4)]
    p.add(V, T, F, (UP + SUN * 0.4).normalized(), O, S)


def grass(p, far_, seed=5):
    rnd = random.Random(seed)
    # (from, to, how many, how high, how wide a sheaf, blades)
    for r0, r1, n, hh, wide, blades, into, plain in ((0.0, 1.4, 330, 0.40, 0.38, 7, p, False), (1.4, 3.4, 420, 0.46, 0.50, 8, p, True), (3.4, 7.5, 560, 0.62, 0.95, 8, p, True), (7.5, 15.0, 420, 0.90, 1.80, 8, far_, True), (15.0, 34.0, 330, 1.35, 4.2, 8, far_, True)):
        made = 0
        while made < n:
            x, y = rnd.uniform(-r1 - 1.2, r1 + 1.2), rnd.uniform(-r1 - TREE, r1 + TREE)
            d = max(abs(x) - 1.2, abs(y) - TREE)
            if not r0 <= d < r1:
                continue
            t = way(x, y)
            if t > 0.42:
                continue
            made += 1
            h = hh * (0.70 + 0.55 * (0.5 + 0.5 * noise.noise(Vector((x * 0.35, y * 0.35, 4))))) * (1 - 0.55 * pk.ease(0.0, 0.42, t))
            strip(into, x, y, h, wide * rnd.uniform(0.8, 1.2), blades, rnd.uniform(-0.75, 0.75) + (math.pi if rnd.random() < 0.5 else 0), rnd, plain=plain)
    # feather grass: pale plumes over the rest
    for _ in range(900):
        r1 = 10.5
        x, y = rnd.uniform(-r1, r1), rnd.uniform(-r1 - 2, r1 + 3)
        if way(x, y) > 0.05 or abs(x) < 2.7 or 0 < x < 6.6 and abs(y) < 7.5 or noise.noise(Vector((x * 0.30, y * 0.30, 31))) < 0.04:
            continue
        plume(p if max(abs(x), abs(y)) < 7 else far_, x, y, rnd.uniform(0.62, 0.95), rnd)


def plume(p, x, y, h, rnd):
    q = Vector((x, y, height(x, y)))
    d = (WIND + Vector((0, rnd.uniform(-0.5, 0.5), 0))).normalized()
    s = Vector((-d.y, d.x, 0))
    st, lo, pl, hi = tones("#A9B45C"), tones("#E3CFA6", "#B59F8E", "#FFF1D6"), tones("#F4E6C8", "#C0AC98", "#FFFAEC"), tones("#FFF8E8", "#CDBBA8", "#FFFFFF")
    line = [(0.0, 0.0, 0.0035), (0.60, 0.05, 0.0035), (0.72, 0.11, 0.016), (0.84, 0.21, 0.024), (0.93, 0.34, 0.020), (0.97, 0.48, 0.0)]
    V, T, O, S, F = [], [], [], [], []
    for i, (up, out, w) in enumerate(line):
        c = q + UP * (h * up) + d * (h * out)
        side = (s * 0.75 + UP * 0.65 * (0.3 + out)).normalized() * (w * h * 1.5)
        V += [c - side, c + side] if i < 5 else [c]
        T += [(st, st), (st, st), (lo, pl), (pl, hi), (pl, hi), (hi,)][i]
        O += [0.6 if i < 1 else 1.0] * (2 if i < 5 else 1)
        S += [h * up * up] * (2 if i < 5 else 1)
    F = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(4)] + [(8, 9, 10)]
    p.add(V, T, F, (UP + SUN * 0.5).normalized(), O, S)


def flowers(p, seed=8):
    """Red ones in drifts beside the way, a few white."""
    rnd = random.Random(seed)
    spots = [(-2.5, 1.8), (-3.7, 3.4), (2.7, 3.4), (6.9, 1.6), (-2.4, -1.6), (7.2, -2.4), (4.6, 5.0), (-4.8, 5.6), (-4.4, 0.0), (6.4, -5.4), (-3.0, -4.4)]
    red, white, stalk = tones("#E9483A", "#9C2440", "#FF8A5C"), tones("#FFF1E0", "#C9B4C6", "#FFFFFF"), tones("#6E9A40")
    for k, (cx, cy) in enumerate(spots):
        for i in range(11):
            x, y = cx + rnd.gauss(0, 0.50), cy + rnd.gauss(0, 0.62)
            if way(x, y) > 0.35:
                continue
            c = red if k % 4 != 3 else white
            h = rnd.uniform(0.34, 0.54)
            at = Vector((x, y, height(x, y)))
            top = at + UP * h + WIND * h * 0.25
            s = Vector((0.006, 0, 0))
            p.add([at - s, at + s, top + s, top - s], stalk, [(0, 1, 2, 3)], UP, [0.5, 0.5, 1, 1], [0, 0, 0.7 * h, 0.7 * h])
            r = rnd.uniform(0.046, 0.066)
            T = Matrix.Rotation(rnd.uniform(-1.0, -0.35), 3, "X") @ Matrix.Rotation(rnd.uniform(0, TAU), 3, "Z")
            n = (T @ UP + UP * 0.6 + SUN * 0.5).normalized()
            dark = (c[0], mix(c[0], c[1], 0.45), c[1])
            V, C, F = [top], [dark], []
            for j in range(5):
                q, w = TAU * j / 5, 0.52
                at_ = lambda a, k, z: top + T @ Vector((math.cos(a) * r * k, math.sin(a) * r * k, z * r))
                m = len(V)
                V += [at_(q - w, 0.62, 0.20), at_(q - w * 0.5, 0.98, 0.34), at_(q + w * 0.5, 0.98, 0.34), at_(q + w, 0.62, 0.20)]
                C += [c] * 4
                F += [(0, m, m + 1, m + 2, m + 3)]
            p.add(V, C, F, n, 1.0, 0.7 * h)


ROSE = [tones("#F391B4", "#C97BAA", "#FFC2D3"), tones("#F8A6C1", "#D389B3", "#FFD8E2"), tones("#FCBDD0", "#DB9ABE", "#FFE9EE"), tones("#FFD0DE", "#E2A8C6", "#FFF4F4")]


def inside(q, pads, own):
    """Deep in another cushion: nobody sees it."""
    for i, (c, R) in enumerate(pads):
        if i != own and ((q.x - c.x) / R.x) ** 2 + ((q.y - c.y) / R.y) ** 2 + ((q.z - c.z) / R.z) ** 2 < 0.74:
            return True
    return False


def clump(p, at, R, rnd, petals, crown, big=1.0, fine=False, pads=(), own=0):
    """A cushion of blossom: a soft lump and petals standing off it, lit as part of the whole crown."""
    at = Vector(at)
    sd = Vector((rnd.uniform(0, 50), 0, 0))
    mid, C = crown

    def normal(q, d):
        w = Vector(((q.x - mid.x) / C.x ** 2, (q.y - mid.y) / C.y ** 2, (q.z - mid.z) / C.z ** 2)).normalized()
        return (w * 0.50 + d * 0.70 + UP * 0.10).normalized()
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3 if fine else 2, radius=1)
    bm.verts.index_update()
    V, N, T, O, S = [], [], [], [], []
    for v in bm.verts:
        d = v.co.normalized()
        q = at + Vector((d.x * R.x, d.y * R.y, d.z * R.z)) * (0.90 + 0.24 * noise.noise(d * 1.9 + sd) + (0.13 * noise.noise(d * 5.5 + sd) if fine else 0))
        V.append(q); N.append(normal(q, d)); T.append(ROSE[max(0, min(3, int(1.55 + 1.5 * noise.noise(q * 3.1) + 0.9 * d.z + rnd.uniform(-0.6, 0.6))))]); O.append(0.80 + 0.2 * d.z); S.append(0.10)
    gone = [inside(q, pads, own) for q in V]
    faces = [tuple(v.index for v in f.verts) for f in bm.faces if not all(gone[v.index] for v in f.verts)]
    used = sorted({i for f in faces for i in f})
    to = {i: k for k, i in enumerate(used)}
    p.add([V[i] for i in used], [T[i] for i in used], [tuple(to[i] for i in f) for f in faces], [N[i] for i in used], [O[i] for i in used], [S[i] for i in used])
    bm.free()
    for _ in range(petals):
        a, e = rnd.uniform(0, TAU), math.asin(rnd.uniform(-0.80, 1))
        d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
        q = at + Vector((d.x * R.x, d.y * R.y, d.z * R.z)) * rnd.uniform(0.95, 1.10)
        if inside(q, pads, own):
            continue
        s = rnd.uniform(0.040, 0.075) * big
        t1 = (Matrix.Rotation(rnd.uniform(0, TAU), 3, d) @ d.orthogonal().normalized() + d * rnd.uniform(-0.35, 0.65)).normalized()
        t2 = d.cross(t1).normalized()
        k = rnd.choice((1, 2, 2, 3, 3))
        p.add([q - t1 * s, q + t2 * s * 0.70, q + t1 * s, q - t2 * s * 0.70], [ROSE[max(0, k - 1)], ROSE[k], ROSE[min(3, k + 1)], ROSE[k]], [(0, 1, 2, 3)], normal(q, d), 1.0, [0.10, 0.14, 0.18, 0.14])


def bark(q):
    n = 0.5 + 0.5 * noise.noise(Vector((q.x * 6, q.y * 6, q.z * 1.4)))
    return tones(mix("#7A5048", "#A06E60", n), "#54404F", mix("#B98570", "#DDAE92", n))


def cherry(wood, bloom, foot, size, seed, lean=(0.2, 0.0), detail=2, low=1.95):
    """An old tree: a thick turning trunk, boughs reaching out level, cushions of blossom along them. detail 2: by the way; 1, 0: further off."""
    rnd = random.Random(seed)
    foot = Vector((foot[0], foot[1], height(foot[0], foot[1]) - 0.06))
    L = Vector((lean[0], lean[1], 0))
    top = foot + L * size + UP * (1.74 * size)
    trunk = [foot, foot + Vector((0.02, 0, 0.14 * size)), foot + L * 0.15 * size + Vector((-0.05, 0.02, 0.58 * size)), foot + L * 0.55 * size + Vector((0.04, 0, 1.12 * size)), top]
    wood.tube(trunk, [q * size for q in (0.42, 0.31, 0.235, 0.215, 0.225)], bark, (6, 8, 14)[detail], smooth=(0, 0, 3)[detail])
    if detail == 2:
        for k in range(5):    # roots
            a = TAU * k / 5 + 0.4 + rnd.uniform(-0.2, 0.2)
            d = Vector((math.cos(a), math.sin(a), 0))
            wood.tube([foot + d * 0.15 * size + UP * 0.30 * size, foot + d * 0.38 * size + UP * 0.12 * size, foot + d * 0.72 * size - UP * 0.02], [0.13 * size, 0.095 * size, 0.03 * size], bark, 7)
    crown = (top + UP * (0.95 * size), Vector((2.7 * size, 2.5 * size, 1.5 * size)))
    pads = []
    n = (5, 6, 9)[detail]
    for k in range(n):
        a = TAU * k / n + rnd.uniform(-0.22, 0.22)
        up = (0.40, 0.95, 0.25, 0.70)[k % 4]
        d = Vector((math.cos(a), math.sin(a), 0))
        ln = size * rnd.uniform(1.75, 2.45) * (0.78 if up > 0.8 else 1)
        q = [top - UP * 0.15 * size, top + d * ln * 0.33 + UP * (ln * 0.24 * up + 0.05), top + d * ln * 0.68 + UP * (ln * 0.44 * up), top + d * ln + UP * (ln * 0.50 * up - 0.10 * size)]
        wood.tube([top - UP * 0.42 * size] + q[1:], [r * size for r in (0.20, 0.115, 0.066, 0.018)], bark, (4, 5, 9)[detail], 0.05, smooth=(0, 0, 3)[detail])
        pads += [(q[3], 0.62), (q[2] + UP * 0.22 * size, 0.60)]
        if detail:
            pads += [(q[3] + d * 0.42 * size - UP * 0.16 * size, 0.42), (q[2].lerp(q[3], 0.5) + UP * 0.32 * size, 0.50)]
        if detail == 2:
            for s_ in (-1, 1):
                s = Vector((-d.y, d.x, 0)) * s_
                q4 = q[2] + s * rnd.uniform(0.5, 0.8) * size + UP * rnd.uniform(0.0, 0.2) * size
                pads.append((q4, 0.46))
    for _ in range((3, 4, 7)[detail]):
        pads.append((top + Vector((rnd.uniform(-0.9, 0.9), rnd.uniform(-0.9, 0.9), rnd.uniform(0.95, 1.75))) * size, 0.70))
    all_ = []
    for q, r in pads:
        r *= size * rnd.uniform(0.85, 1.15)
        all_.append((Vector((q.x, q.y, max(q.z, foot.z + low * size + 0.35 * r))), Vector((r, r * 0.95, r * 0.60))))
    for i, (q, R) in enumerate(all_):
        clump(bloom, q, R, rnd, (5, 10, 22)[detail], crown, size * (1.9, 1.5, 1.0)[detail], detail == 2, all_, i)


TREES = [(-8.2, 9.5, 1.05, 1), (8.0, 11.5, 1.15, 1), (-14, 20, 1.4, 0), (5.5, 24, 1.35, 0), (17, 23, 1.5, 0), (-4.5, 31, 1.5, 0), (-26, 30, 1.6, 0), (13, 40, 1.7, 0), (31, 38, 1.8, 0), (-16, 46, 1.8, 0),
         (-9.5, -9.5, 1.1, 1), (8.8, -11.5, 1.2, 1), (-6, -25, 1.4, 0), (15, -26, 1.5, 0), (-20, -22, 1.5, 0), (-19, 4, 1.4, 0), (20, -3, 1.4, 0), (30, 9, 1.7, 0), (-34, -6, 1.8, 0)]


def far(p):
    """Hills one behind the other into the haze, and the white mountain."""
    for r, h, c, hz, sd in ((78, 5.5, "#9DB764", 0.16, 3), (125, 15, "#86AD78", 0.34, 11), (200, 33, "#7FA3A6", 0.50, 19), (300, 54, "#8C9BC0", 0.62, 31)):
        n = 96
        V, T = [], []
        for i in range(n):
            a = TAU * i / n
            d = Vector((math.sin(a), math.cos(a), 0))
            e = h * (0.60 + 0.62 * noise.noise(Vector((math.cos(a) * 2.2 + sd, math.sin(a) * 2.2, 0))) + 0.13 * noise.noise(Vector((math.cos(a) * 6 + sd, math.sin(a) * 6, 0))))
            for k, (o, z) in enumerate(((0, -4), (0.02, e * 0.5), (0.05, max(1.0, e)))):
                V.append(d * (r * (1 + o)) + UP * z)
                T.append(tones(mix(c, HAZE, hz + (0.30, 0.13, 0.0)[k])))
        p.add(V, T, [(i * 3 + k, i * 3 + k + 1, ((i + 1) % n) * 3 + k + 1, ((i + 1) % n) * 3 + k) for i in range(n) for k in range(2)], UP, lit=False)
    V, T = [], []
    n, m = 40, 10
    mid = Vector((-150, 520, 0))
    for j in range(m + 1):
        t = j / m
        for i in range(n):
            a = TAU * i / n
            rr = 250 * (1 - t) ** 1.55 + 13
            q = 1 + 0.05 * noise.noise(Vector((math.cos(a) * 3, math.sin(a) * 3, t * 3)))
            V.append(mid + Vector((math.cos(a) * rr * q, math.sin(a) * rr * 0.5 * q, 168 * t)))
            snow = pk.ease(0.48, 0.62, t + 0.12 * noise.noise(Vector((math.cos(a) * 5, math.sin(a) * 5, 1))))
            light = 0.5 - 0.5 * math.cos(a)
            T.append(tones(mix(mix(mix("#7F8FBC", "#A3A9CA", light), mix("#CDD5EF", "#FFFDF8", light), snow), HAZE, 0.70 - 0.62 * t)))
    p.add(V, T, [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(m) for i in range(n)], UP, lit=False)


# ------------------------------------------------------------------------------------------------ all of it

def make():
    """Every piece the game draws, its light worked out."""
    g, near, mid_, wood, bloom, fw, fb, f = Paint("Ground"), Paint("Grass"), Paint("GrassFar"), Paint("Wood", True), Paint("Blossom", True), Paint("WoodFar", True), Paint("BlossomFar", True), Paint("Hills")
    ground(g)
    grass(near, mid_)
    flowers(near)
    cherry(wood, bloom, (0.10, TREE), 1.0, 4, (0.10, 0.05), low=2.22)
    cherry(wood, bloom, (-0.10, -TREE), 1.0, 12, (-0.12, -0.05), low=2.22)
    for i, (x, y, s, d) in enumerate(TREES):
        cherry(fw, fb, (x, y), s, 20 + i, (0.25 * (-1) ** i, 0.0), d, 1.8)
    far(f)
    ps = [g, near, mid_, wood, bloom, fw, fb, f]
    shine(ps)
    return ps


def stump(p):
    """What the things to be cut stand on: a piece of an old trunk (its middle the origin, 0.42 high)."""
    n, rnd = 18, random.Random(9)
    rim = [1 + 0.05 * math.sin(3 * TAU * k / n) + rnd.uniform(-0.02, 0.02) for k in range(n)]
    ring = lambda r, z: [Vector((math.cos(TAU * k / n) * r * rim[k], math.sin(TAU * k / n) * r * rim[k], z)) for k in range(n)]
    out = [Vector((math.cos(TAU * k / n), math.sin(TAU * k / n), 0)) for k in range(n)]
    V, T, N, F = [], [], [], []
    for r, z in ((0.33, -0.02), (0.27, 0.10), (0.255, 0.38), (0.24, 0.42)):
        V += ring(r, z); N += out; T += [bark(q) for q in ring(r, z)]
    F = [(j * n + k, j * n + (k + 1) % n, (j + 1) * n + (k + 1) % n, (j + 1) * n + k) for j in range(3) for k in range(n)]
    p.add(V, T, F, N)
    # its top: pale wood in rings
    light, dark = tones("#F0D2A4", "#A8785E", "#FFF0CF"), tones("#D9AE7A", "#986A54", "#F4D9A8")
    for i, (r0, r1, c) in enumerate(((0.0, 0.06, dark), (0.06, 0.115, light), (0.115, 0.135, dark), (0.135, 0.195, light), (0.195, 0.212, dark), (0.212, 0.24, light))):
        V = ring(r0, 0.42) + ring(r1, 0.42)
        p.add(V, c, [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], UP)


def joined(name, pieces, half=0):
    """Several pieces as one, or only what stands on one side of the middle; colours as the screen's numbers (eight bits a colour are enough
    for those)."""
    out, C = Paint(name), []
    for p in pieces:
        V, k = np.array(p.v), len(out.v)
        F = p.f
        if half:
            F = [f for f in p.f if (sum(V[i, 1] for i in f) >= 0) == (half > 0)]
        used = sorted({i for f in F for i in f})
        to = {i: k + j for j, i in enumerate(used)}
        out.v += [p.v[i] for i in used]
        out.f += [tuple(to[i] for i in f) for f in F]
        c = p.colour[used].copy()
        q = np.clip(c[:, :3], 0, 1)
        c[:, :3] = np.where(q <= 0.0031308, q * 12.92, 1.055 * q ** (1 / 2.4) - 0.055)
        C.append(c)
    out.colour = np.concatenate(C)
    return out


def mesh_of(p, turn=False):
    me = bpy.data.meshes.new(p.name)
    V = np.array(p.v)
    if turn:                # (as the game's importer takes it)
        V[:, 0], V[:, 1] = -V[:, 0].copy(), -V[:, 1].copy()
    me.from_pydata(V.tolist(), [], p.f)
    a = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    idx = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", idx)
    a.data.foreach_set("color", p.colour[idx].ravel())
    me.polygons.foreach_set("use_smooth", [True] * len(p.f))
    me.update()
    ob = bpy.data.objects.new(p.name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def glowing(picture=None):
    """Just the corners' colours, as the game shows them; the ground's picture over them where there is one."""
    m = bpy.data.materials.new("Shown")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    a = nt.nodes.new("ShaderNodeVertexColor"); a.layer_name = "Col"
    e = nt.nodes.new("ShaderNodeEmission")
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(a.outputs[0], e.inputs[0])
    nt.links.new(e.outputs[0], o.inputs[0])
    if picture:
        geo, mp, im, mx = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeMapping"), nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeMix")
        mp.inputs["Location"].default_value, mp.inputs["Scale"].default_value = (0.5, 0.5, 0), (0.5 / NEAR_X, 0.5 / NEAR_Y, 1)
        im.image = bpy.data.images.load(picture)
        im.extension = "EXTEND"
        mx.data_type = "RGBA"
        nt.links.new(geo.outputs["Position"], mp.inputs[0])
        nt.links.new(mp.outputs[0], im.inputs[0])
        nt.links.new(a.outputs[1], mx.inputs["Factor"])
        nt.links.new(a.outputs[0], mx.inputs["A"])
        nt.links.new(im.outputs[0], mx.inputs["B"])
        nt.links.new(mx.outputs["Result"], e.inputs[0])
    return m


def sky():
    nt, bg, ramp = pk.world("#FFDFC6", "#5FAAE8", 1.0)
    e = ramp.color_ramp.elements
    e[1].position = 0.60
    for q, c in ((0.10, "#FFE3CF"), (0.24, "#C4DDEE")):
        n = e.new(q)
        n.color = (*srgb(c), 1)
    return nt, bg, ramp


def picture():
    """The way between the trees from straight above: short grass, bare earth, fallen petals, the trees' shade. One picture, 2048 x 2048."""
    pk.clear()
    wood, bloom = Paint("Wood"), Paint("Blossom")
    cherry(wood, bloom, (0.10, TREE), 1.0, 4, (0.10, 0.05), low=2.22)
    cherry(wood, bloom, (-0.10, -TREE), 1.0, 12, (-0.12, -0.05), low=2.22)
    for p in (wood, bloom):
        p.colour = np.ones((len(p.v), 4), np.float32)
        ob = mesh_of(p)
        ob.visible_camera = False
        ob.data.materials.append(pk.mat("Leaves" if p is bloom else "Bark", "#F7B6CB" if p is bloom else "#6B4440", rough=0.9, wander=0))
    rnd = random.Random(77)
    g = Paint("Near")
    ground(g, near=True)
    # finer than the game's own
    n = 110
    g = Paint("Near")
    xs, ys = np.linspace(-NEAR_X - 0.2, NEAR_X + 0.2, n), np.linspace(-NEAR_Y - 0.2, NEAR_Y + 0.2, n * 2)
    V = [Vector((x, y, height(x, y))) for y in ys for x in xs]
    g.add(V, [tones(ground_colour(v.x, v.y)) for v in V], [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(n * 2 - 1) for i in range(n - 1)], UP)
    g.colour = np.array([(*t[1], 1) for t in g.t], np.float32)
    own = pk.mat("Own", "#FFFFFF", rough=0.95, spec=0.05, wander=0)
    nt = own.node_tree
    c = nt.nodes.new("ShaderNodeVertexColor"); c.layer_name = "Col"
    nt.links.new(c.outputs[0], next(q for q in nt.nodes if q.type == "BSDF_PRINCIPLED").inputs["Base Color"])
    mesh_of(g).data.materials.append(own)
    # blades of short grass, thick, lying with the wind
    s = Paint("Short")
    for _ in range(60000):
        x, y = rnd.uniform(-NEAR_X - 0.1, NEAR_X + 0.1), rnd.uniform(-NEAR_Y - 0.1, NEAR_Y + 0.1)
        t = way(x, y)
        bare = pk.ease(0.50, 0.95, 0.5 + 0.5 * noise.noise(Vector((x * 2.3, y * 2.3, 6.0)))) * pk.ease(1.05, 0.15, abs(x))
        if t > 0.5 and rnd.random() < 0.25 + 0.72 * bare:
            continue
        base = ground_colour(x, y)
        a = rnd.gauss(0.15, 0.75)
        d, h = Vector((math.cos(a), math.sin(a), 0)), rnd.uniform(0.035, 0.075) * (1.8 - 0.8 * t)
        w = Vector((-d.y, d.x, 0)) * rnd.uniform(0.004, 0.007) * (1.7 - 0.7 * t)
        q = Vector((x, y, height(x, y)))
        k = mix(base, mix(SHORT2, GOLD, rnd.random() * 0.7) if rnd.random() < 0.6 else DEEP, rnd.uniform(0.08, 0.34))
        s.add([q - w, q + w, q + d * h * 0.6 + UP * h * 0.45 + w * 0.7, q + d * h * 0.6 + UP * h * 0.45 - w * 0.7, q + d * h * 1.2 + UP * h * 0.6], [(0, k, 0)] * 4 + [(0, mix(k, "#F4ECA8", 0.25), 0)], [(0, 1, 2, 3), (3, 2, 4)], UP)
    # small stones, petals: thick under the trees
    for _ in range(170):
        x, y = rnd.gauss(0, 0.8), rnd.uniform(-TREE, TREE)
        r = rnd.uniform(0.010, 0.030)
        ring = [Vector((x + math.cos(TAU * i / 7) * r * rnd.uniform(0.8, 1.2), y + math.sin(TAU * i / 7) * r, height(x, y) + 0.002)) for i in range(7)]
        s.add(ring + [Vector((x, y, height(x, y) + r * 0.8))], [(0, srgb(rnd.choice(("#D9CBB4", "#BDB0A2", "#E6DAC4"))), 0)] * 8, [(i, (i + 1) % 7, 7) for i in range(7)], UP)
    for i in range(7600):
        if i < 4300:
            e = rnd.choice((-1, 1))
            x, y = rnd.gauss(0.3, 1.5), e * TREE + rnd.gauss(0, 1.25)
        else:
            x, y = rnd.uniform(-NEAR_X, NEAR_X), rnd.uniform(-NEAR_Y, NEAR_Y)
            if noise.noise(Vector((x * 0.7, y * 0.7, 12))) < rnd.uniform(-0.3, 0.5):
                continue
        z = height(x, y) + (0.010 if way(x, y) > 0.5 else 0.07)
        R = pk.Euler((rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4), rnd.uniform(0, TAU))).to_matrix()
        k = rnd.uniform(0.018, 0.031)
        sh = [(-1, 0), (-0.45, 0.62), (0.45, 0.62), (0.80, 0.18), (0.62, 0.0), (0.80, -0.18), (0.45, -0.62), (-0.45, -0.62)]
        s.add([Vector((x, y, z)) + R @ Vector((a * k, b * k, 0)) for a, b in sh], [(0, srgb(rnd.choice(("#FFC4D6", "#FFD9E4", "#FBB0C8", "#FFEDF1"))), 0)] * 8, [tuple(range(8))], UP)
    s.colour = np.array([(*t[1], 1) for t in s.t], np.float32)
    ob = mesh_of(s)
    ob.data.materials.append(own)
    pk.world("#DCE6F2", "#BFD8F2", 0.62)
    pk.sun(SUN, 3.3, "#FFE6B8", 3.0)
    sc = bpy.context.scene
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    sc.collection.objects.link(cam)
    cam.data.type, cam.data.ortho_scale = "ORTHO", 2 * NEAR_Y
    cam.location = (0, 0, 40)
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1140, 2052
    out = os.path.join(ART, "blade_ground.png")
    sc.render.resolution_percentage = 180
    pk.shoot(out, 64, 1.8, bounces=4)
    im = bpy.data.images.load(out)
    im.scale(2048, 2048)
    im.filepath_raw = out
    im.save()


def main(flags):
    if "--ground" in flags:
        picture()
    pk.clear()
    ps = make()
    print("CORNERS", {p.name: len(p.v) for p in ps}, "all", sum(len(p.v) for p in ps), "triangles", sum(len(f) - 2 for p in ps for f in p.f))
    if "--export" in flags:
        by = {p.name: p for p in ps}
        st = Paint("Stump")
        stump(st)
        shine([st])
        # what stands before one tree and what before the other: from behind you only one of the two is drawn
        out = [joined("Ground", [by["Ground"]]), joined("Far", [by["Hills"]]), joined("Stump", [st])]
        rest = [by[n] for n in ("Wood", "Blossom", "Grass", "WoodFar", "BlossomFar", "GrassFar")]
        out += [joined("Front", rest, 1), joined("Back", rest, -1)]
        print("OUT", {p.name: len(p.v) for p in out})
        obs = [mesh_of(p, turn=True) for p in out]
        bpy.ops.object.select_all(action="DESELECT")
        for o in obs:
            o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=os.path.join(ART, "BladeField.fbx"), use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", colors_type="LINEAR", add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
        print("EXPORTED BladeField.fbx")
        for o in obs:
            bpy.data.objects.remove(o)
    if "--preview" in flags:
        gp = os.path.join(ART, "blade_ground.png")
        shown, floor = glowing(), glowing(gp if os.path.exists(gp) else None)
        for p in ps:
            ob = mesh_of(p)
            ob.data.materials.append(floor if p.name == "Ground" else shown)
            for q in ("visible_diffuse", "visible_glossy", "visible_shadow"):
                setattr(ob, q, False)
        sky()
        pk.sun(SUN, 2.6, "#FFE2B4", 3)
        a = math.radians(28)
        ready = dict(torso=(8, 14, 0), head=(2, -12, 0), hand_r=(0.30, 1.02, 0.14), hand_l=(-0.20, 0.80, 0.24), blade=(0.55, 0.78, 0.05), edge=(-1, -0.3, 0.4), crouch=0.07, feet=((-0.14, 0.17), (0.15, -0.17)))
        guard = dict(torso=(3, 0, 0), hand_r=(0.40 * math.cos(a), 0.92 - 0.40 * math.sin(a), 0.33), hand_l=(-0.40 * math.cos(a), 0.92 + 0.40 * math.sin(a), 0.33), blade=(-math.cos(a), math.sin(a), 0), edge=(math.sin(a), math.cos(a), 0), crouch=0.07, feet=((-0.15, 0.12), (0.15, -0.12)))
        pk.person("You", (0, -0.98, 0), 0, ready, team="#2F6FE4")
        pk.person("Bora", (0, 0.98, 0), 180, guard, team="#E8413C")
        shots = dict(behind=((0.86, -2.96, 1.52), (0.18, 0.2, 1.05), 48), wide=((9.5, -7.5, 3.2), (-0.4, 0.6, 1.4), 46), left=((-0.90, -2.96, 1.52), (-0.10, 0.2, 1.05), 48), side=((7.5, 0.4, 1.5), (0, 0, 1.0), 40))
        for n in [q for q in flags if q in shots] or ["behind"]:
            pk.camera(*shots[n])
            pk.shoot(os.path.join(PREVIEWS, f"field_{n}.png"), 40, 0.6, bounces=3)
