"""What moves or comes up on the ride, into the game (inside Blender: art/ride/run.sh --things, or the text "Export to Tundu" in ride.blend): every model of ride.blend that is a thing of its own, the half
boards cut to the riders' shapes (shapes.json), and what lies far away on every side: hills, sea, clouds. -> Assets/Games/Arcade/Art/ride_things.bytes

A mesh in it: its name, how many corners, how many triangles x 3, half its size; a corner is 24 bytes: place 3 floats, way 4 int8, colour 4 uint8 (root of the linear one; the wind's share), light 4 uint8 (how much
sky it sees, glow, gloss, 0)."""
import json
import math
import os
import random
import struct

import bpy
import numpy as np
from mathutils import Vector

import kit
import models
import vk
import world_plan as W
from kit import TAU, Cage, ease, mix, rgb

MINE = ["Car", "Balloon", "BigBalloon", "Beam", "BeamPosts", "BoardPosts", "WheelRim", "Cabin0", "Cabin1", "Cabin2", "Cabin3", "CarouselTop", "Horse0", "Horse1", "Horse2", "Boat0", "Boat1", "Boat2", "Boat3"]
SHARE = {"WheelRim": 0.55, "Cabin0": 0.4, "Cabin1": 0.4, "Cabin2": 0.4, "Cabin3": 0.4, "CarouselTop": 0.7, "Horse0": 0.55, "Horse1": 0.55, "Horse2": 0.55}
GLOSS = {"Car": 0.55, "Balloon": 0.9, "BigBalloon": 0.9, "Beam": 0.25}
THICK = 0.075


def lin(c):
    return np.array([vk.lin(v) for v in rgb(c)], np.float32)


class Flat:
    """A form made from numbers."""

    def __init__(self):
        self.P, self.N, self.C, self.W, self.open, self.glow, self.F = [], [], [], [], [], [], []

    def corner(self, p, n, c, w=0.0, open_=1.0, glow=0.0):
        self.P.append(p); self.N.append(n); self.C.append(c); self.W.append(w); self.open.append(open_); self.glow.append(glow)
        return len(self.P) - 1

    def done(self):
        for k in ("P", "N", "C", "W", "open", "glow"):
            setattr(self, k, np.array(getattr(self, k), np.float32))
        self.F = np.array(self.F, np.int64).reshape(-1, 3)
        return self


def board(polys):
    """Half a board: yellow, a cream edge all round it, as thick as foam. Its place: x from the ride's middle, y over the rails."""
    from mathutils.geometry import tessellate_polygon
    f = Flat()
    yellow, edge, rim = lin("#FFC93C"), lin("#FFF3DC"), lin("#E8982C")
    for poly in polys:
        p = np.array(poly, float)
        p[np.abs(p[:, 0]) < 0.016, 0] = 0.0              # (the halves meet in one straight line)
        p = p[np.linalg.norm(p - np.roll(p, 1, 0), axis=1) > 0.012]
        if p.shape[0] < 3:
            continue
        area = 0.5 * np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])
        if area < 0:
            p = p[::-1]                                  # (counterclockwise: the inside is on the left)
        n = len(p)
        # the way out at each corner
        d = np.roll(p, -1, 0) - p
        d /= np.maximum(1e-9, np.linalg.norm(d, axis=1, keepdims=True))
        o = np.stack([d[:, 1], -d[:, 0]], 1)
        m = o + np.roll(o, 1, 0)
        m /= np.maximum(0.35, np.linalg.norm(m, axis=1, keepdims=True))
        middle = np.abs(p[:, 0]) < 0.004                 # (where the two halves meet there is no edge)
        inner = p - m * np.where(middle, 0.0, 0.075)[:, None]
        y01 = lambda y: ease((y - 1.0) / 1.5)
        for z, s in ((-THICK, -1), (THICK, 1)):
            a = [f.corner((*q, z), (0, 0, s), edge, 0, 1, 1) for q in p]          # (glow: it keeps its own colour when the board turns green)
            b = [f.corner((*q, z), (0, 0, s), edge, 0, 1, 1) for q in inner]
            shade = lambda q: yellow * (0.86 + 0.14 * y01(q[1])) if s < 0 else yellow * 0.9
            c = [f.corner((*q, z), (0, 0, s), shade(q)) for q in inner]
            for i in range(n):
                j = (i + 1) % n
                for t in ((a[i], a[j], b[j]), (a[i], b[j], b[i])):
                    f.F.append(t if s > 0 else t[::-1])
            tri = tessellate_polygon([[Vector((*q, 0)) for q in inner]])
            for t in tri:
                q = [inner[k] for k in t]
                up = (q[1][0] - q[0][0]) * (q[2][1] - q[0][1]) - (q[1][1] - q[0][1]) * (q[2][0] - q[0][0])
                if abs(up) < 1e-9:
                    continue
                t = [c[k] for k in t]
                if (up > 0) != (s > 0):
                    t = t[::-1]
                f.F.append(tuple(t))
        # its thickness
        for i in range(n):
            j = (i + 1) % n
            if middle[i] and middle[j]:
                continue
            w = (o[i][0], o[i][1], 0)
            q = [f.corner((*p[i], -THICK), w, rim, 0, 0.8), f.corner((*p[j], -THICK), w, rim, 0, 0.8), f.corner((*p[j], THICK), w, rim, 0, 0.8), f.corner((*p[i], THICK), w, rim, 0, 0.8)]
            f.F += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]
    f = f.done()
    # Unity's triangles are clockwise seen from their front
    P, N = f.P[f.F], f.N[f.F].mean(1)
    front = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N).sum(1)
    f.F[front < 0] = f.F[front < 0][:, ::-1]
    return f


# ------------------------------------------------------------------------------------------------ far away

def grid(nx, ny, at, colour, up=(0, 1, 0), around=False, glow=0.0):
    """at(i, j) -> a place (Unity's axes); colour(i, j) linear."""
    f = Flat()
    for j in range(ny):
        for i in range(nx):
            f.corner(at(i, j), up, colour(i, j), 0, 1, glow)
    for j in range(ny - 1):
        for i in range(nx - (0 if around else 1)):
            a, b, c, d = j * nx + i, j * nx + (i + 1) % nx, (j + 1) * nx + (i + 1) % nx, (j + 1) * nx + i
            f.F += [(a, d, c), (a, c, b)]
    return f.done()


def hills():
    """The land on every side past the fair's own, one ridge behind the other; toward the sea it goes down into it."""
    x0, x1, y0, y1 = models.W_X0, models.W_X1, models.W_Y0, models.W_Y1
    cx, cy, n = (x0 + x1) / 2, (y0 + y1) / 2 - 6, 192
    f = Flat()
    rnd = np.random.RandomState(5)
    wave = lambda a, seed, k: sum(math.sin(a * q + seed * 1.7 + q) / q ** 0.8 for q in k)
    rings = [0.0, 6.0, 18.0, 36.0, 62.0, 100.0, 150.0, 215.0, 300.0, 420.0]
    near, mid, far = lin("#4FA84B"), lin("#4E9E78"), lin("#7FB4B8")
    H = np.zeros((len(rings), n))
    P = np.zeros((len(rings), n, 3))
    for r, out in enumerate(rings):
        for i in range(n):
            a = TAU * i / n
            c, s = math.cos(a), math.sin(a)
            k = min((x1 - cx - 1.0) / max(1e-6, abs(c)), ((y1 - 12 - cy) if s > 0 else (cy - y0 - 1.0)) / max(1e-6, abs(s)))
            x, y = cx + c * (k + out), cy + s * (k + out)
            sea = float(W.smooth(-14, 10, y - W.shore(np.clip(x, -130, 130)) + max(0, abs(x) - 80) * 0.10))
            base = float(W.land(np.clip(x, -96, 96), min(y, 92)))
            t = min(1.0, out / 130.0)
            hill = 13 + 15 * t + 9 * wave(a, 1 + r * 0.35, (3, 5, 8)) * (0.4 + 0.6 * t) + 26 * ease((out - 120) / 260)
            h = base * (1 - min(1, out / 45.0)) + hill * min(1, out / 45.0)
            h = h * (1 - sea) - 3.0 * sea
            if out == 0.0:
                h = base * (1 - sea) - 3.0 * sea - 0.5
            if abs(x) < x1 - 3 and y > y1 - 40:
                h = -4.0                                 # (before the fair's own beach there is only sea)
            H[r, i] = h
            P[r, i] = (x, h, y)
    for r in range(len(rings)):
        for i in range(n):
            e = P[r, (i + 1) % n] - P[r, i - 1]
            g = P[min(r + 1, len(rings) - 1), i] - P[max(0, r - 1), i]
            w = np.cross(g, e)
            w = w / max(1e-9, np.linalg.norm(w))
            if w[1] < 0:
                w = -w
            out = rings[r]
            c = near * (1 - ease(out / 120)) + mid * ease(out / 120)
            c = c * (1 - ease((out - 120) / 260)) + far * ease((out - 120) / 260)
            c = c * (0.92 + 0.16 * W.cloudy(P[r, i][0] * 0.05, P[r, i][2] * 0.05, 9))
            low = ease((1.6 - P[r, i][1]) / 1.4)
            c = c * (1 - low) + lin("#F2D9A2") * low
            f.corner(tuple(P[r, i]), tuple(w), tuple(c))
    for r in range(len(rings) - 1):
        for i in range(n):
            a, b, c, d = r * n + i, r * n + (i + 1) % n, (r + 1) * n + (i + 1) % n, (r + 1) * n + i
            f.F += [(a, d, c), (a, c, b)]
    f = f.done()
    face(f)
    keep = f.P[f.F][:, :, 1].max(1) > -1.2
    f.F = f.F[keep]
    return f


def peaks():
    """Across the bay: blue mountains, three rows of them, paler the further off (a corner's sway: how much of the distance's air it takes)."""
    f = Flat()
    for row, (far, high, seed, c) in enumerate(((760.0, 62.0, 3, "#6FA9B8"), (930.0, 128.0, 8, "#7FB0DE"), (1120.0, 190.0, 14, "#9CC4EE"))):
        n, m0 = 150, len(f.P)
        rnd = random.Random(seed)
        tops = [(rnd.uniform(-0.15, math.pi + 0.15), rnd.uniform(0.35, 1.0), rnd.uniform(0.07, 0.17)) for _ in range(17)]
        colour = lin(c)
        hs = []
        for i in range(n):
            a = -0.75 + (math.pi + 1.5) * i / (n - 1)
            h = max(q * math.exp(-abs((a - b) / w) ** 1.5) for b, q, w in tops)
            h *= 0.90 + 0.06 * math.sin(a * 61 + seed) + 0.04 * math.sin(a * 113)
            hs.append(max(0.02, h) * high * ease((a + 0.75) / 0.5) * ease((math.pi + 0.75 - a) / 0.5))
        for y01, out in ((0.0, 0.0), (0.45, 26.0), (0.80, 44.0), (1.0, 52.0)):
            for i in range(n):
                a = -0.75 + (math.pi + 1.5) * i / (n - 1)
                y = -4.0 + (hs[i] + 4.0) * y01
                slope = (hs[min(n - 1, i + 1)] - hs[max(0, i - 1)]) / (2 * far * (math.pi + 1.5) / (n - 1))
                # (which way it faces: toward us, turned aside where a side falls off: that shows its light and its shade)
                t = np.array((-math.sin(a), 0, math.cos(a)))
                w = -np.array((math.cos(a), 0, math.sin(a))) * 0.75 - t * slope * 1.5 + np.array((0, 0.55, 0))
                w /= np.linalg.norm(w)
                snow = 0.0 if row == 0 else ease((y / high - 0.62) / 0.16) * 0.75
                f.corner((math.cos(a) * (far + out), y, 30 + math.sin(a) * (far + out)), tuple(w), tuple(colour * (1 - snow) + lin("#F4F8FF") * snow), (0.62, 0.66, 0.74)[row])
        for r in range(3):
            for i in range(n - 1):
                a, b, c_, d = m0 + r * n + i, m0 + r * n + i + 1, m0 + (r + 1) * n + i + 1, m0 + (r + 1) * n + i
                f.F += [(a, d, c_), (a, c_, b)]
    f = f.done()
    face(f)
    return f


def face(f):
    P, N = f.P[f.F], f.N[f.F].mean(1)
    front = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N).sum(1)
    f.F[front < 0] = f.F[front < 0][:, ::-1]


def woods():
    """Round trees on the near hills outside the map: soft clumps."""
    rnd = random.Random(8)
    f = Flat()
    x0, x1, y0 = models.W_X0, models.W_X1, models.W_Y0
    dark, light = lin("#2C8A57"), lin("#8CCB4E")
    cx, cy = (x0 + x1) / 2, (y0 + models.W_Y1) / 2 - 6
    H = hills()
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons(H.P.tolist(), H.F.tolist(), epsilon=0.0)
    n = 0
    while n < 230:
        a, out = rnd.uniform(0, TAU), 4 + 150 * rnd.random() ** 1.6
        c, s = math.cos(a), math.sin(a)
        k = min((x1 - cx) / max(1e-6, abs(c)), ((models.W_Y1 - 12 - cy) if s > 0 else (cy - y0)) / max(1e-6, abs(s)))
        x, y = cx + c * (k + out), cy + s * (k + out)
        h = tree.ray_cast(Vector((x, 200, y)), Vector((0, -1, 0)))
        if h[0] is None or h[0].y < 2.2:
            continue
        n += 1
        r = rnd.uniform(2.6, 4.6) * (1 + out / 130)
        m0 = len(f.P)
        around = 7
        tone = rnd.uniform(0.85, 1.12)
        for q, (rr, yy) in enumerate(((0.80, 0.10), (1.0, 0.55), (0.72, 1.10), (0.0, 1.38))):
            for i in range(around):
                b = TAU * (i + 0.5 * (q % 2)) / around
                w = Vector((math.cos(b) * rr, (yy - 0.6) * 1.1, math.sin(b) * rr)).normalized()
                col = (dark + (light - dark) * ease(yy / 1.3) * 0.8) * tone
                f.corner((x + math.cos(b) * rr * r, h[0].y + (yy - 0.25) * r, y + math.sin(b) * rr * r), tuple(w), tuple(col), 0, 0.55 + 0.45 * yy / 1.38)
        for q in range(3):
            for i in range(around):
                a_, b_, c_, d_ = m0 + q * around + i, m0 + q * around + (i + 1) % around, m0 + (q + 1) * around + (i + 1) % around, m0 + (q + 1) * around + i
                f.F += [(a_, d_, c_), (a_, c_, b_)]
    f = f.done()
    face(f)
    return f


def sea():
    """From the beach to the horizon; its corners know how deep it is (colour's red: 1/6 at the water's edge, less where the land is over it, 1 where it is 3 m deep)."""
    f = Flat()
    xs = np.concatenate([[-900, -500, -300, -200, -150], np.linspace(-120, 120, 97), [150, 200, 300, 500, 900]])
    offs = [-9, -5, -3, -2, -1.2, -0.5, 0.0, 0.5, 1.0, 1.6, 2.3, 3.2, 4.5, 6.5, 9, 13, 20, 34, 60, 110, 200, 380, 900]
    for o in offs:
        for x in xs:
            y = float(W.shore(np.clip(x, -130, 130))) + o - max(0, abs(x) - 80) * 0.10
            z = float(W.land(np.clip(x, -96, 96), y)) if abs(x) < 100 else -3
            f.corner((x, 0.0, y), (0, 1, 0), (min(1.0, max(0.0, (0.6 - z) / 3.6)), 0, 0))
    n = len(xs)
    for j in range(len(offs) - 1):
        for i in range(n - 1):
            a, b, c, d = j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i
            f.F += [(a, d, c), (a, c, b)]
    return f.done()


def cloud(seed):
    """A heap of soft balls with a flat foot, about 1 x 0.4."""
    rnd = random.Random(seed)
    p = Cage(f"Cloud{seed}")
    n = 5 + seed % 2
    lo, hi = "#B9C8EE", "#FFFFFF"
    for k in range(n):
        t = (k + 0.5) / n * 2 - 1
        r = 0.20 * (1 - 0.55 * t * t) * rnd.uniform(0.85, 1.15)
        rows = []
        m, around = 7, 12
        for i in range(m + 1):
            a = math.pi * i / m
            y = -math.cos(a) * r
            y = max(y, -0.35 * r)
            rr = math.sin(a) * r
            rows.append([(t * 0.42 + math.cos(TAU * j / around) * rr * 1.25, y + r * 0.35, rnd.uniform(-0.0, 0.0) + math.sin(TAU * j / around) * rr) for j in range(around)] if 0 < i < m else [(t * 0.42, y + r * 0.35, 0)])
        p.rows(rows, paint=lambda q, nn, i, j: mix(lo, hi, ease(0.05 + 3.0 * q.y)))
    return p.finish(0)


# ------------------------------------------------------------------------------------------------ written

def write(path, forms):
    with open(path, "wb") as f:
        f.write(b"RTHG" + struct.pack("<ii", 1, len(forms)))
        for name, q, gloss in forms:
            b = name.encode()
            n = len(q.P)
            f.write(struct.pack("<i", len(b)) + b + struct.pack("<ii", n, len(q.F) * 3))
            v = np.zeros(n, np.dtype([("p", "<f4", 3), ("n", "i1", 4), ("c", "u1", 4), ("l", "u1", 4)]))
            v["p"] = q.P
            v["n"][:, :3] = np.round(np.clip(q.N, -1, 1) * 127)
            v["c"][:, :3] = np.round(np.sqrt(np.clip(q.C, 0, 1)) * 255)
            v["c"][:, 3] = np.round(np.clip(q.W, 0, 1) * 255)
            v["l"][:, 0], v["l"][:, 1], v["l"][:, 2] = np.round(np.clip(q.open, 0, 1) * 255), np.round(q.glow * 255), round(gloss * 255)
            f.write(v.tobytes())
            f.write(q.F.astype("<u2" if n < 65536 else "<u4").tobytes())
            print(f"NOTE {name}: {n} corners, {len(q.F)} triangles")
    print("NOTE", path, os.path.getsize(path) // 1024, "KB")


def things():
    if bpy.data.filepath != kit.BLEND:
        bpy.ops.wm.open_mainfile(filepath=kit.BLEND)
    out = []
    for n in MINE:
        o = bpy.data.objects[n]
        q = models.coarse(o, (SHARE.get(n, 1.0),), reach=0.7 if n == "Car" else 1.6, ground=False)[0]
        out.append((n, q, GLOSS.get(n, 0.0)))
    for n, polys in json.load(open(os.path.join(kit.HERE, "shapes.json"))).items():
        out.append((n, board(polys), 0.0))
    out += [("Hills", hills(), 0.0), ("Peaks", peaks(), 0.0), ("Woods", woods(), 0.0), ("Sea", sea(), 0.0)]
    for k in range(4):
        o = cloud(k + 1)
        out.append((f"Cloud{k}", models.Form(vk.made(o), looks=False), 0.0))
        bpy.data.objects.remove(o, do_unlink=True)
    write(os.path.join(kit.ART, "ride_things.bytes"), out)
