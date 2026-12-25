"""The valley (2026-12-23): six stretches of 24 m that fit each other in any order, each with one thing one remembers (a flower meadow, palms, a
nest, the umbrella trees, elephant ears, old mossy rocks). What makes a stretch is placed by hand (HEROES); the undergrowth fills the room between
by rule: low things at the path's edge, higher ones behind, trees from 9 m out, a thicket, then the sandstone walls. So near the path nothing is
taller than Dino's knees, the obstacles are always the first thing one sees, and yet it's a jungle.

Every stretch has a clearing on one side: that's where a long-neck finds room to stand."""
import math
import random

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import bake
import plants
import vk
from bake import Mesh
from vk import mix, ramp, spot

LENGTH = 24.0
HALF_PATH = 3.65
WALL = 27.0             # where the sandstone begins
UP = Vector((0, 1, 0))
# how high the ground is at so many metres from the middle
RISE = [(0.0, 0.0), (HALF_PATH, 0.0), (4.4, 0.07), (6.5, 0.20), (9.0, 0.42), (12.0, 0.95), (16.0, 1.9), (21.0, 3.1), (27.0, 4.6), (31.0, 5.6), (99.0, 5.6)]


def height(x):
    a = abs(x)
    for (x0, y0), (x1, y1) in zip(RISE, RISE[1:]):
        if a <= x1:
            return y0 + (y1 - y0) * (a - x0) / (x1 - x0)
    return RISE[-1][1]


def at_ends(z):
    """0 where two stretches meet .. 1 inside: whatever differs from stretch to stretch does so in between."""
    return vk.ease(min(z, LENGTH - z) / 2.2)


NEAR_X = [0.0, 0.5, 1.0, 1.4, 1.8, 2.2, 2.6, 3.0, 3.35, 3.65, 4.0, 4.4, 4.9, 5.5, 6.2, 7.0, 7.9, 9.0, 10.4, 12.0, 14.0, 16.0, 18.5, 21.0, 24.0, 27.0, 29.0]
FAR_X = [0.0, 1.1, 2.2, 3.0, 3.62, 3.90, 6.5, 9.0, 12.0, 16.0, 21.0, 29.0]


def ground(chunk, far, tree):
    """The floor, its own material (Tundu/VrapoGround): the colour is the grass's, W is how trodden the sand is (the three lanes: that's what shows them, and
    how fast they come). The light is soft: shadows of what stands on it, darker under leaves."""
    xs = FAR_X if far else NEAR_X
    xs = [-x for x in xs[:0:-1]] + xs
    n = 6 if far else 34
    P, N, C, W, L = [], [], [], [], []
    for i in range(n + 1):
        z = LENGTH * i / n
        inside = at_ends(z)
        for x in xs:
            a = abs(x)
            y = height(x)
            slope = (height(x + 0.3) - height(x - 0.3)) / 0.6
            nn = Vector((-slope, 1, 0)).normalized()
            # big soft patches of lighter and deeper grass; the banks a little cooler
            t = 0.60 + 0.20 * inside * spot((x * 0.16, 0, z * 0.16 + chunk * 40), 1.0, 5) + 0.10 * inside * spot((x * 0.5, 0, z * 0.5 + chunk * 40), 1.0, 8) - 0.16 * vk.ease((a - 8) / 14)
            grass = ramp([(0.0, "#3E9A4C"), (0.5, "#6BBF52"), (1.0, "#A5DC5F")], t)
            lane = min(abs(x), abs(a - 2.2))
            trod = max(0.0, 1 - (lane / 0.62) ** 2) * (0.70 + 0.55 * inside * spot((round(x / 2.2) * 7.0, 0, z * 0.42 + chunk * 31), 1.0, 2))
            sky, sun = 0.76 + 0.24 * nn.y, 1.0
            if tree is not None:
                c = Vector((x, y + 0.03, z))
                shut = 1 - bake.openness(tree, c, nn, 1.8, False)
                blocked = sum(1 for w in bake.SUNS if tree.ray_cast(c, w, 14.0)[0] is not None) / len(bake.SUNS)
                sky *= 1 - 0.55 * shut * inside
                sun = 1 - 0.94 * blocked * inside
            face = max(0.0, -nn.dot(bake.SUN))
            sun *= vk.ease((face + 0.10) / 0.88)
            P.append((x, y, z)); N.append(tuple(nn)); C.append([vk.lin(q) for q in grass]); W.append(max(0.0, min(1.0, trod))); L.append((sky, sun))
    F = []
    w = len(xs)
    for i in range(n):
        for j in range(w - 1):
            a, b, c, d = i * w + j, i * w + j + 1, (i + 1) * w + j, (i + 1) * w + j + 1
            F += [(a, c, b), (b, c, d)] if (i + j) % 2 else [(a, c, d), (a, d, b)]
    return Mesh(P, N, C, W, L, F)


def walls(chunk, far):
    """The sandstone on both sides: strata stepping back, a grassy top, bushes on its ledges."""
    out = []
    ny = 12 if not far else 8
    nz = 14 if not far else 6          # (a row where a stretch is cut in two)
    for side in (-1, 1):
        P, C = [], []
        tall = 15.0
        for i in range(nz + 1):
            z = LENGTH * i / nz
            k = at_ends(z) if 0 < i < nz else 0.0
            for j in range(ny + 1):
                t = j / ny
                y = 3.6 + tall * t + (1.6 * k * spot((z * 0.10 + side * 9, 1.0, chunk * 7.0), 1.0, 3) if j else 0)
                step = math.floor(t * 4.0 + 1e-6) / 4.0
                x = WALL + 3.4 * step + 1.6 * t - 2.2 * k * spot((z * 0.13 + chunk * 11, y * 0.10, side * 5), 1.0, 7) - 0.8 * k * spot((z * 0.4 + chunk * 11, y * 0.3, side * 5), 1.0, 9)
                band = (0.15, 0.75, 1.0, 0.45)[j % 4]        # layers of red and pale stone
                c = ramp("sand", 0.22 + 0.62 * band + 0.14 * spot((x * 0.3, y * 0.3, z * 0.3 + chunk * 9), 1.0, 4) * k)
                P.append((side * x, y, z)); C.append([vk.lin(q) for q in c])
            # the top: grass, going back
            P.append((side * (WALL + 12.0), 3.6 + tall + 1.0, z)); C.append([vk.lin(q) for q in ramp("leaf", 0.72)])
        w = ny + 2
        F = []
        for i in range(nz):
            for j in range(w - 1):
                a, b, c, d = i * w + j, i * w + j + 1, (i + 1) * w + j, (i + 1) * w + j + 1
                F += [(a, b, c), (b, d, c)] if side < 0 else [(a, c, b), (b, c, d)]
        P, F = np.array(P, np.float32), np.array(F, np.int32)
        N = np.zeros_like(P)
        fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        for q in range(3):
            np.add.at(N, F[:, q], fn)
        N /= np.maximum(1e-6, np.linalg.norm(N, axis=1, keepdims=True))
        # (where stretches meet both must be lit the same)
        for i in (0, nz):
            N[i * w:(i + 1) * w, 2] = 0
        N /= np.maximum(1e-6, np.linalg.norm(N, axis=1, keepdims=True))
        sky = 0.70 + 0.30 * N[:, 1]
        out.append(Mesh(P, N, C, np.zeros(len(P)), np.stack([sky, np.zeros(len(P))], 1), F))
    return Mesh.join(out)


# ---- what stands where. (thing, x, z, turn, size)

T, U_, M, MT, TF, TT, Y, YB = "TreeRound", "Araucaria", "Palm", "PalmTall", "TreeFern", "TreeFernTall", "Cycad", "CycadBig"
HEROES = [
    ("Meadow", 1, (9.0, 15.0), [(T, -10.6, 6.5, 20, 1.05), (T, 11.8, 19.0, 200, 1.1), ("FlowerBed", -5.6, 4.2, 0, 1.15), ("FlowerBedSun", -6.4, 9.6, 40, 1.2), ("FlowersA", 5.0, 9.4, 0, 1.2), ("FlowersB", 6.4, 11.0, 60, 1.2), ("FlowersA", 5.6, 13.2, 130, 1.15), ("FlowersB", 7.8, 14.2, 10, 1.2), ("FlowersA", 8.0, 9.2, 200, 1.1),
                                 ("BushFlower", -7.4, 15.4, 40, 1.1), (TF, -11.0, 18.0, 0, 1.0), (T, 13.2, 3.6, 0, 0.95), (M, -13.6, 12.0, 60, 1.0)]),
    ("Palms", -1, (3.4, 9.4), [(M, 9.6, 4.6, 200, 1.05), (MT, 11.6, 8.8, 160, 1.0), (MT, -10.4, 15.6, 0, 1.0), (M, -12.6, 19.6, 10, 1.1), (Y, 7.6, 7.6, 0, 1.0), (Y, -7.6, 17.0, 0, 0.95), ("RockBig", 8.0, 17.6, 30, 0.85), (YB, 11.4, 21.0, 0, 1.0), ("FlowerBedSun", 5.7, 12.0, 0, 1.1), ("RockSmall", -5.6, 12.6, 0, 1.1), (M, -13.6, 11.8, 100, 0.95)]),
    ("Nest", 1, (4.6, 10.8), [("Nest", -7.3, 12.2, 0, 1.15), (TF, -10.6, 8.2, 0, 1.05), (TT, -11.6, 15.6, 40, 1.0), ("FernBig", -9.8, 11.6, 0, 1.0), ("FernBig", -7.0, 16.2, 70, 0.95), ("FlowerBed", -5.6, 9.2, 0, 1.0), (TF, 9.8, 16.6, 0, 1.0), (T, 12.6, 20.2, 60, 1.05), ("Mushrooms", -5.5, 14.8, 0, 1.2), (TT, 12.6, 3.0, 0, 0.95), ("BushBerry", 7.4, 19.2, 0, 1.0), (T, -13.0, 3.0, 0, 1.0)]),
    ("Umbrellas", -1, (10.0, 16.0), [(U_, -10.2, 4.6, 0, 0.95), (U_, 10.4, 11.6, 40, 1.05), (U_, 13.4, 18.6, 20, 1.1), (U_, -13.2, 19.8, 10, 1.05), ("Mushrooms", 5.7, 8.4, 0, 1.6), ("Mushrooms", 6.8, 9.8, 100, 1.2), ("FernBig", 8.0, 6.2, 0, 1.0), ("FernBig", -7.4, 20.0, 30, 1.0), ("RockBig", -7.4, 6.6, 200, 0.7), (Y, 9.4, 3.0, 0, 1.0), ("BushBerry", 7.6, 17.4, 40, 1.05)]),
    ("Ears", 1, (13.4, 19.4), [("GiantLeafBig", -7.2, 6.2, 0, 1.05), ("GiantLeafBig", -8.4, 10.6, 60, 1.15), ("GiantLeaf", -6.3, 14.4, 20, 1.1), ("GiantLeafBig", 7.6, 8.2, 30, 1.05), ("GiantLeaf", 6.4, 4.6, 80, 1.05), (TT, -11.8, 7.4, 0, 1.0), (T, -12.0, 17.4, 0, 1.1), (TF, 10.8, 10.6, 0, 1.0), (T, 11.6, 3.4, 90, 1.0), ("FlowerBed", 5.5, 22.0, 0, 1.0), ("FlowersA", 6.2, 16.0, 0, 1.2), (M, -10.4, 21.4, 60, 1.0)]),
    ("Rocks", -1, (13.8, 19.8), [("RockBig", -8.6, 7.4, 30, 1.25), ("RockBig", -11.0, 10.6, 140, 1.7), ("RockSmall", -6.4, 10.2, 0, 1.2), ("RockBig", 8.8, 13.4, 200, 1.1), (YB, 9.4, 17.6, 0, 1.0), (U_, 11.8, 7.0, 0, 0.95), (TF, -11.6, 4.0, 60, 0.95), (MT, 11.8, 21.6, 170, 1.0), ("FernBig", -6.8, 4.4, 0, 0.9), ("BushFlower", 6.9, 9.4, 0, 1.0), ("FlowersB", -5.8, 16.4, 0, 1.2), (T, -13.2, 21.4, 0, 1.05)]),
]
# what grows between them: (thing, how often, smallest, largest)
VERGE = [("Tuft", 5, 0.9, 1.3), ("GrassTall", 3, 0.7, 1.0), ("FlowersA", 2, 0.9, 1.1), ("FlowersB", 2, 0.9, 1.1), ("Fern", 2, 0.65, 0.85), ("RockSmall", 1, 0.7, 1.0), ("Mushrooms", 1, 0.8, 1.1), ("FlowerBed", 1, 0.8, 0.95)]
EDGE = [("Bush", 3, 0.8, 1.05), ("Fern", 3, 1.0, 1.25), ("FernBig", 2, 0.8, 1.0), ("GiantLeaf", 2, 0.85, 1.05), ("BushFlower", 1, 0.85, 1.05), ("BushBerry", 1, 0.8, 1.0), ("FlowerBedSun", 1, 0.9, 1.15), ("FlowerBed", 1, 0.9, 1.15), ("GrassTall", 2, 0.9, 1.2)]
BACK = [("Bush", 3, 1.1, 1.6), ("FernBig", 2, 1.0, 1.25), ("GiantLeafBig", 1, 0.9, 1.1), ("Cycad", 1, 0.9, 1.1), ("GrassTall", 2, 1.1, 1.4)]
LOW = {"Tuft", "GrassTall", "FlowersA", "FlowersB", "Mushrooms", "RockSmall", "FlowerBed", "FlowerBedSun"}      # (a long-neck steps over these)


def layout(i, radius):
    """Everything that stands in a stretch."""
    name, side_free, clear, heroes = HEROES[i]
    rnd = random.Random(100 + i)
    out = [h for h in heroes]
    taken = [(x, z, radius[n] * s) for n, x, z, t, s in heroes]

    def fits(x, z, r, low, close):
        if not low and x * side_free > 0 and abs(x) < 16.5 and clear[0] - r * 0.8 < z < clear[1] + r * 0.8:
            return False
        return all((x - a) ** 2 + (z - b) ** 2 > (close * (r + c)) ** 2 for a, b, c in taken)
    for side in (-1, 1):
        for kinds, x0, x1, count, close in ((VERGE, 4.15, 5.2, 16, 0.58), (EDGE, 6.0, 8.8, 8, 0.70), (BACK, 9.0, 14.5, 6, 0.72)):
            bag = [k for k in kinds for _ in range(k[1])]
            made = 0
            for _ in range(160):
                if made == count:
                    break
                n, _w, s0, s1 = rnd.choice(bag)
                s = rnd.uniform(s0, s1)
                r = radius[n] * s
                z = rnd.uniform(0.6, LENGTH - 0.6)
                x = side * rnd.uniform(max(x0, HALF_PATH + 0.20 + 0.72 * r), max(x1, HALF_PATH + 0.45 + 0.72 * r))
                if fits(x, z, r, n in LOW, close):
                    out.append((n, x, z, rnd.uniform(0, 360) if n not in ("FlowersA", "FlowersB", "BushFlower", "BushBerry", "FlowerBed", "FlowerBedSun", "Mushrooms") else rnd.uniform(-25, 25), s))
                    taken.append((x, z, r))
                    made += 1
        # the forest behind, seen side on
        for k, z in enumerate((6.0, 18.0)):
            out.append(("ThicketA" if (i + k + (side > 0)) % 2 else "ThicketB", side * (18.2 + 1.2 * ((i + k) % 2)), z, 90 * side + rnd.uniform(-6, 6), rnd.uniform(0.92, 1.12)))
        for k, z in enumerate((3.0, 12.0, 21.0)):
            out.append(("Bush", side * rnd.uniform(23.6, 25.6), z + rnd.uniform(-1.5, 1.5), rnd.uniform(0, 360), rnd.uniform(2.0, 2.7)))
    return out


# from where it's only haze and a few dots of the picture, what's knee-high is left out
SMALL = {"Tuft", "GrassTall", "FlowersA", "FlowersB", "Mushrooms", "RockSmall", "Fern", "GiantLeaf"}


# where a stretch begins (m ahead of Dino) while it's drawn in each way: RunnerWorld.Go (NearUntil, LastFrom, OverFrom). From OVER on the path itself is
# behind the bend of the world, and only what's tall looks over it
NEAR, LAST, OVER = 26.0, 50.0, 98.0


def compose(i, rows, radius, level=0):
    """One stretch's meshes as it's drawn near (level 0), its second half when only that is further off (1), all of it further off (2), and where the haze
    takes over (3: its floor with it, twice: before the bend of the world and behind it). A piece the box draws costs its processor as much as many leaves,
    and what the camera has passed needn't be drawn at all: so near ones come in halves, the others whole."""
    far = level > 0
    rnd = random.Random(7 + i)
    put, half = [], []
    for n, x, z, turn, s in layout(i, radius):
        tone = rnd.uniform(0.93, 1.06)
        if n == "Tuft" and far or level == 3 and n in SMALL:
            continue
        a, sink = abs(x), 0.03
        # the further from the path, the plainer: nobody runs past what stands back in the forest
        m = rows[2 if a > 12.5 or n.startswith("Thicket") else 1 if a > 9.0 else 0][n].put((x, height(x) - sink - 0.02 * s, z), turn, s, tone)
        put.append(m)
        half.append(np.full(len(m.F), z >= LENGTH / 2))
    things, half = Mesh.join(put), np.concatenate(half)
    tree = things.tree()
    wall = walls(i, far)
    bake.sunshine(things, tree, rays=(6, 4, 4, 3)[level])
    glow = things.L[:, 0] >= 1.3
    things.L[glow, 1] = 1.0
    bake.sunshine(wall, tree, rays=3)
    floor = ground(i, far, tree)
    of_half = lambda k: (things.only(half == k), wall.only((wall.P[wall.F, 2].mean(1) >= LENGTH / 2) == k))

    def drawn(parts, z0, z1, *more):
        return Mesh.join([bake.seen(parts[0], z0, z1, tree=tree, height=height), *(bake.seen(q, z0, z1) for q in parts[1:]), *more]).weld()
    name = f"Stretch{i}"
    if level == 0:
        return {name + "A": drawn(of_half(False), -34, NEAR), name + "B": drawn(of_half(True), -34, NEAR - LENGTH / 2), f"Floor{i}": floor}
    if level == 1:
        return {name + "BFar": drawn(of_half(True), NEAR - LENGTH / 2, NEAR)}
    if level == 2:
        return {name + "Far": drawn((things, wall), NEAR, LAST), f"Floor{i}Far": floor}
    floor = painted(floor)
    return {name + "Last": drawn((things, wall), LAST, OVER, floor), name + "Over": drawn((things, wall, floor), OVER, 160)}


SAND, TROD = (0.953, 0.745, 0.463), (0.80, 0.545, 0.33)       # Tundu/VrapoGround's colours


def painted(floor):
    """A floor for so far off that its picture (blades, pebbles) has long faded: the sand in its corners, too."""
    m = Mesh(floor.P, floor.N, floor.C.copy(), np.zeros(len(floor.P)), floor.L, floor.F)
    on = np.abs(m.P[:, 0]) < 3.7
    sand, trod = (np.array([vk.lin(q) for q in c], np.float32) for c in (SAND, TROD))
    k = floor.W[:, None] * 0.62
    m.C[on] = (sand * (1 - k) + trod * k)[on]
    return m


def neck_room(radius):
    """Where a long-neck can stand beside the path: (stretch, side, from, to). Nothing taller than a flower may be in him."""
    out = []
    for i in range(len(HEROES)):
        all_ = layout(i, radius)
        for side in (-1, 1):
            free = []
            for k in range(int(LENGTH / 0.5) + 1):
                z = k * 0.5
                ok = 2.0 <= z <= LENGTH - 2.0
                for what, x, zz, turn, size in all_:
                    if what in LOW or x * side < 0 or abs(x) > 17:
                        continue
                    r = radius[what] * size * 0.8
                    if 3.9 - r < abs(x) < 15.6 + r and abs(zz - z) < 1.7 + r:
                        ok = False
                free.append(ok)
            k = 0
            while k < len(free):
                if free[k]:
                    e = k
                    while e + 1 < len(free) and free[e + 1]:
                        e += 1
                    out.append((i, side, k * 0.5, e * 0.5))
                    k = e
                k += 1
    return out


# ---- what's far away: it never comes nearer

def mesh_of(P, C, F, glow=None):
    P, F = np.array(P, np.float32), np.array(F, np.int32)
    N = np.zeros_like(P)
    fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    for q in range(3):
        np.add.at(N, F[:, q], fn)
    N /= np.maximum(1e-6, np.linalg.norm(N, axis=1, keepdims=True))
    side = np.clip((-(N @ np.array(bake.SUN)) + 0.25) / 0.95, 0, 1)
    L = np.stack([0.74 + 0.26 * N[:, 1], side], 1)
    m = Mesh(P, N, [[vk.lin(q) for q in c] for c in C], np.zeros(len(P)), L, F)
    if glow is not None:
        g = np.array(glow, np.float32)[:, None]
        m.L = m.L * (1 - g) + np.array([[1.35, 1.0]], np.float32) * g
    return m


def ridge(z, x0, x1, base, tops, wide, stops, rough, seed):
    """A line of hills or mountains: each top a bump of its own (where, how tall, how wide), folded, so that light and shade run down them."""
    P, C, F = [], [], []
    n, rows = wide, 7
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        top = base + max(t * math.exp(-((x - m) / w) ** 2) for m, t, w in tops)
        for j in range(rows):
            t = j / (rows - 1)
            y = -30 + (top + 30) * t
            fold = rough * (1 - 0.6 * t) * (spot((x * 0.045, t * 1.6, seed), 1.0, seed) + 0.5 * spot((x * 0.11, t * 3.0, seed), 1.0, seed + 2))
            P.append((x, y + (0.35 * rough * spot((x * 0.09, 0, seed), 1.0, seed) if j == rows - 1 else 0), z - 34 * (1 - t) + fold))
            C.append(ramp(stops, max(0.0, y) / max(1.0, max(q[1] for q in tops)) * 0.9 + 0.12 * spot((x * 0.05, y * 0.06, 3), 1.0, seed)))
    for i in range(n):
        for j in range(rows - 1):
            a, b, d, e = i * rows + j, i * rows + j + 1, i * rows + rows + j, i * rows + rows + j + 1
            F += [(a, b, d), (d, b, e)]
    return mesh_of(P, C, F)


def far_hills():
    return ridge(205, -280, 280, -6, [(-215, 36, 60), (-120, 24, 42), (-60, 14, 30), (0, 8, 34), (58, 13, 34), (130, 26, 44), (220, 38, 60)], 60, "far", 9, 4)


def mountains():
    stops = [(0.0, "#4E7FC0"), (0.55, "#6E9CD6"), (1.0, "#B4D2F2")]
    return ridge(300, -420, 420, -4, [(-330, 82, 66), (-215, 64, 46), (-128, 50, 34), (18, 24, 24), (72, 40, 30), (138, 56, 36), (226, 72, 48), (330, 88, 66)], 90, stops, 20, 11)


def volcano():
    """The valley's landmark, always ahead and a little to the left: a dark cone, lava running down from its glowing mouth."""
    n, rows = 40, 13
    P, C, G, F = [], [], [], []
    streaks = ((205, 0.95), (262, 1.0), (300, 0.72), (338, 0.9), (150, 0.8), (30, 0.8))
    tall, r0, r1 = 56.0, 60.0, 9.0
    for k in range(rows):
        t = k / (rows - 1)
        for j in range(n):
            a = 360.0 * j / n
            r = (r1 + (r0 - r1) * (1 - t) ** 2.0) * (1 + 0.06 * spot((math.cos(math.radians(a)) * 2, math.sin(math.radians(a)) * 2, t * 3), 1.0, 4) * (1 - t * 0.5)) * (1 - 0.05 * abs(math.sin(math.radians(a * 3.5))) * t)
            lava = 0.0
            for s, l in streaks:
                d = abs((a - s - 5 * math.sin(t * 7 + s) + 180) % 360 - 180)
                lava = max(lava, vk.ease((8.5 - 3.0 * (1 - t) - d) / 5.0) * vk.ease((t - (1 - l)) / 0.16))
            if t > 0.96:
                lava = 1.0
            rock = ramp([(0.0, "#5B4F78"), (0.6, "#75648C"), (1.0, "#957A96")], t + 0.12 * spot((j * 0.6, t * 5, 1), 1.0, 2))
            P.append((math.cos(math.radians(a)) * r, tall * t - 2, math.sin(math.radians(a)) * r))
            C.append(mix(rock, mix("#FF5A2C", "#FFC24A", t ** 2), lava)); G.append(lava)
    for k, (r, y) in enumerate(((7.0, tall - 4.0), (0.0, tall - 5.0))):
        for j in range(n):
            a = 2 * math.pi * j / n
            P.append((math.cos(a) * r, y, math.sin(a) * r)); C.append(vk.rgb("#FFC24A")); G.append(1.0)
    for k in range(rows + 1):
        for j in range(n):
            a, b, d, e = k * n + j, k * n + (j + 1) % n, (k + 1) * n + j, (k + 1) * n + (j + 1) % n
            F += [(a, d, b), (b, d, e)]
    m = mesh_of(P, C, F, G)
    return m.moved((-40, 0, 330))


CLOUDS = [(-108, 44, 300), (34, 42, 330), (140, 54, 300), (-160, 84, 310), (70, 92, 340)]      # three where the run's view has sky, two higher for the title


def backdrop(clouds):
    """Everything that never comes nearer, as one mesh; how much of the distance's haze is on it lies in W (the shader's _FAR; the clouds' little is how it
    knows them: they drift)."""
    parts = [(volcano(), 0.40), (mountains(), 0.50), (far_hills(), 0.55)]
    for i, at in enumerate(CLOUDS):
        c = clouds[i % len(clouds)]
        parts.append((Mesh(c.P * (1.9 + 0.3 * (i % 3)), c.N, c.C, c.W, c.L, c.F).moved(at), 0.10))
    for m, haze in parts:
        m.W = np.full(len(m.P), haze, np.float32)
    return bake.seen(Mesh.join([m for m, _ in parts]), 0, 0, bends=False).weld()


def cloud(seed):
    """A heap of soft balls, white above, lavender below."""
    p = vk.Cage(f"Cloud{seed}")
    shapes = [[((0, 1.6, 0), (6.2, 4.4, 4.2)), ((-6.2, 0.2, 0.4), (4.4, 3.0, 3.4)), ((6.4, 0.3, -0.3), (4.7, 3.3, 3.6)), ((2.6, 3.8, 0.8), (3.8, 3.0, 3.0)), ((-2.8, 3.0, 0.2), (3.4, 2.7, 2.8))],
              [((0, 1.2, 0), (4.8, 3.5, 3.4)), ((5.0, 0.2, 0.3), (3.6, 2.4, 2.8)), ((-4.4, 0.1, -0.2), (3.5, 2.5, 2.7)), ((1.4, 3.0, 0.4), (2.9, 2.2, 2.3))],
              [((0, 0.6, 0), (7.4, 2.8, 3.4)), ((-5.4, 0.6, 0.2), (4.0, 2.7, 2.9)), ((4.6, 1.2, 0.4), (4.2, 3.1, 3.0)), ((-0.8, 2.4, 0), (3.6, 2.5, 2.6)), ((9.4, 0.0, 0), (2.8, 1.8, 2.2))]][seed]
    for i, (at, r) in enumerate(shapes):
        plants.puff(p, at, r, lambda q, n, a, b: mix("#C9C4EE", "#FFFFFF", 0.20 + 0.80 * max(0.0, min(1.0, 0.45 + 0.75 * n.y))), seed * 9 + i, 18, 11, 0.045, 0.55)
    return p.finish(0)
