"""The fair's things made ready to be put about (inside Blender): their triangles in Unity's axes, coarser and coarser copies for where they are small on the screen, the ride itself and the
long tent it goes through."""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import kit
import vk
import world_plan as W
from kit import CORAL, CREAM, PLUM, SUN, TAU, Cage, ease, mix, rgb, white


def smooth01(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def hemisphere(n):
    out = []
    for i in range(n):
        z = (i + 0.5) / n
        a = i * 2.399963
        r = math.sqrt(1 - z * z)
        out.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
    return out


DIRS = hemisphere(14)


class Form:
    """P places, N which way they face, C linear colours, W how much the wind moves them, open 0..1 how much of the sky they see, glow; F triangles (Unity's winding)."""

    def __init__(self, me, reach=1.6, ground=True, looks=True, open_=None):
        me.calc_loop_triangles()
        n = len(me.loop_triangles)
        loops, mats = np.empty(n * 3, np.int32), np.empty(n, np.int32)
        me.loop_triangles.foreach_get("loops", loops)
        me.loop_triangles.foreach_get("material_index", mats)
        verts, normals, co = np.empty(len(me.loops), np.int32), np.empty(len(me.loops) * 3, np.float32), np.empty(len(me.vertices) * 3, np.float32)
        me.loops.foreach_get("vertex_index", verts)
        me.corner_normals.foreach_get("vector", normals)
        me.vertices.foreach_get("co", co)
        unity = lambda a: np.stack([-a[:, 0], a[:, 2], -a[:, 1]], 1)
        P, N = unity(co.reshape(-1, 3))[verts[loops]], unity(normals.reshape(-1, 3))[loops]
        m3 = np.repeat(mats, 3)
        paint = vk.paints(me)
        C = np.array([vk.colour_of(q) for q in me.materials] or [(1, 1, 1)], np.float32)[m3]
        Wd = np.zeros(len(loops), np.float32)
        if paint is not None:
            mine = np.array([vk.is_painted(q) for q in me.materials], bool)[m3]
            Wd = np.where(mine, paint[loops, 3], 0)
            C = np.where(mine[:, None], paint[loops, :3] * C, C)
        glow = np.array([1.0 if "Glow" in q.name else 0.0 for q in me.materials] or [0.0], np.float32)[m3]
        key = np.concatenate([verts[loops][:, None], np.round(N * 24), np.round(C * 250)], 1).astype(np.int64)
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        self.P, self.N, self.C, self.W, self.glow = P[first], N[first], C[first], Wd[first], glow[first]
        self.F = inv.reshape(-1, 3)[:, ::-1].copy()
        self.open = np.ones(len(self.P), np.float32)
        if open_ is not None:
            self.open = open_(self.P, self.N)
        elif looks:
            tree = BVHTree.FromPolygons(self.P.tolist(), self.F.tolist(), epsilon=0.0)
            self.open = np.array([self.sees(tree, Vector(c), Vector(k), reach, ground) for c, k in zip(self.P, self.N)], np.float32)
        bpy.data.meshes.remove(me)

    @staticmethod
    def sees(tree, c, n, reach, ground):
        if n.length < 0.5:
            return 1.0
        q = n.to_track_quat("Z", "Y")
        o = c + n * 0.012
        hit = 0.0
        for d in DIRS:
            w = q @ d
            h = tree.ray_cast(o, w, reach)
            far = h[3] if h[0] is not None else None
            if ground and w.y < -0.02:
                g = max(0.0, o.y) / -w.y
                if g < reach and (far is None or g < far):
                    far = g
            if far is not None:
                hit += 1 - 0.5 * far / reach
        return 1 - hit / len(DIRS)


def coarse(ob, shares, **how):
    """The model as it is and with fewer triangles; -> [Form]"""
    out = []
    for k in shares:
        q = ob.copy()
        bpy.context.scene.collection.objects.link(q)
        if k < 0.99:
            m = q.modifiers.new("Fewer", "DECIMATE")
            m.ratio = k
        out.append(Form(vk.made(q), **how))
        bpy.data.objects.remove(q, do_unlink=True)
    return out


def onlookers():
    """art/volley/beach.py, whose own kit.py has the same name as ours."""
    mine, colours = sys.modules.pop("kit"), dict(vk.COLOURS)
    sys.path.insert(0, os.path.join(mine.REPO, "art", "volley"))
    import beach
    sys.path.pop(0)
    sys.modules["kit"] = mine
    vk.COLOURS.update(colours)
    return beach


def plants_and_things():
    """kind -> ([its forms from fine to coarse], [up to how far each is drawn (m)])"""
    names = ["TreeRound", "Palm", "PalmTall", "Bush", "BushFlower", "FlowerBed", "FlowerBedSun", "GrassTall", "Tuft", "FlowersA", "FlowersB"]
    src = kit.lib(names, "vrapo/vrapo.blend")
    out = {}
    how = {"TreeRound": ((0.75, 0.28, 0.09, 0.035, 0.016), (14, 30, 62, 110)), "Palm": ((0.8, 0.45, 0.22, 0.10), (14, 30, 70)), "PalmTall": ((0.8, 0.45, 0.22, 0.10), (14, 30, 70)),
           "Bush": ((0.7, 0.28, 0.09), (12, 30)), "BushFlower": ((0.6, 0.30, 0.12), (11, 26)), "FlowerBed": ((0.6, 0.32, 0.14), (10, 24)), "FlowerBedSun": ((0.6, 0.32, 0.14), (10, 24)),
           "GrassTall": ((1.0, 0.5), (12,)), "Tuft": ((1.0, 0.5), (12,)), "FlowersA": ((0.8, 0.4), (12,)), "FlowersB": ((0.8, 0.4), (12,))}
    for n in names:
        shares, ends = how[n]
        out[n] = (coarse(src[n], shares), ends)
    things = kit.lib(["TentBig", "TentCoral", "TentSky", "TentTeal", "TentSun", "WheelLegs", "CarouselFoot", "Station", "Lamp", "Cart"], "ride/ride.blend")
    for n in things:
        out[n] = (coarse(things[n], (1.0, 0.4) if n not in ("WheelLegs", "CarouselFoot") else (1.0,), reach=3.0), (45,) if n not in ("WheelLegs", "CarouselFoot") else ())
        if n in ("Lamp", "Cart"):
            out[n] = (out[n][0], (26,))
    # people on the paths: Volejboll!'s onlookers, standing
    beach = onlookers()
    for i in range(9):
        o = beach.watcher(i, stands=True)
        out[f"Folk{i}"] = (coarse(o, (0.9, 0.35, 0.12), reach=0.6), (16, 40))
        bpy.data.objects.remove(o, do_unlink=True)
    for k, (f, e) in out.items():
        print("NOTE", k, [len(q.F) for q in f], e)
    return out


# ------------------------------------------------------------------------------------------------ the ride

U3 = lambda p: (float(p[0]), float(p[2]), float(p[1]))      # a place of the plan in Unity's axes
SEG = 6.0


def on(track, s, x=0.0, z=0.0):
    c, r, t, u = track.at(s)
    return U3(c + r * x + u * z)


def legs_free(P, foot, r, g, slope):
    """Neither of the two legs stands where the car, its riders or the camera over them come by."""
    side = np.array((r[0], r[1])) / max(1e-6, math.hypot(r[0], r[1]))
    h = foot[2] - g
    for z in np.arange(g, foot[2] - 2.5, 0.7):
        for d in (-1, 1):
            x, y = np.array(foot[:2]) + side * d * (0.12 + (0.13 + slope * h) * (foot[2] - z) / h)
            near = np.hypot(P[:, 0] - x, P[:, 1] - y) < 2.9
            if (near & (P[:, 2] > z - 4.4) & (P[:, 2] < z + 0.9)).any():
                return False
    return True


def ride(track, land):
    """The ride in pieces SEG long, each in three finenesses: two cream rails on red ties over a red spine, white legs down to the ground."""
    out = []
    red = lambda q, n, i, j: mix(mix(CORAL, "#5A2A6B", 0.24), mix(CORAL, "#FFFFFF", 0.10), ease(0.5 + 0.5 * n.y))
    pale = lambda q, n, i, j: mix(mix(CREAM, "#5A2A6B", 0.18), "#FFFFFF", ease(0.45 + 0.5 * n.y))
    n = int(round(track.length / SEG))
    step = track.length / n
    legs = {}
    for k in range(int(track.length / 7.5)):
        s = 3.0 + k * 7.5
        c, r, t, u = track.at(s)
        foot = c - u * 0.45
        g = float(land(foot[0], foot[1]))
        i = int(s // step)
        inside = track.inside[int(s / track.step) % len(track.P)] > 0.15 or u[2] < 0.45
        # (no leg down through the ride where it passes under itself)
        if foot[2] - g < 0.7 or inside:
            continue
        for slope in (0.16, 0.09, 0.03):
            if legs_free(track.P, foot, r, g, slope):
                legs.setdefault(i, []).append((foot, r, g, slope))
                break
    for i in range(n):
        forms = []
        for fine in range(3):
            p = Cage("Ride")
            ds = (0.6, 1.0, 2.0)[fine] if fine else 0.5
            m = max(2, int(round(step / ds)))
            S = [i * step + step * j / m for j in range(m + 1)]
            for x in (-0.62, 0.62):
                p.tube([on(track, s, x) for s in S], 0.066 if fine < 2 else 0.075, around=(8, 5, 3)[fine], caps=False, paint=pale)
            p.tube([on(track, s, 0, -0.42) for s in S], 0.17, around=(12, 7, 4)[fine], caps=False, paint=red)
            gap = (1.0, 1.0, 2.0)[fine]
            a = math.ceil(i * step / gap)
            while a * gap < (i + 1) * step:
                s = a * gap
                a += 1
                pts = [(-0.62, -0.02), (-0.45 * 0.62, -0.24), (0, -0.33), (0.45 * 0.62, -0.24), (0.62, -0.02)] if fine == 0 else [(-0.62, -0.02), (0, -0.34), (0.62, -0.02)]
                p.tube([on(track, s, x, z) for x, z in pts], ([0.045, 0.055, 0.075, 0.055, 0.045] if fine == 0 else [0.05, 0.075, 0.05]), around=(6, 4, 3)[fine], caps=fine == 0, paint=red)
            for foot, r, g, slope in legs.get(i, []):
                out_ = np.array((r[0], r[1], 0.0))
                out_ /= max(1e-6, np.linalg.norm(out_))
                h = foot[2] - g
                a_ = (9, 5, 3)[fine]
                for d in (-1, 1):
                    p.tube([U3(np.array((foot[0], foot[1], g - 0.8)) + out_ * d * (0.25 + slope * h)), U3(foot + out_ * d * 0.12)], 0.115, around=a_, caps=False, paint=white)
                z = g + 2.6
                while z < foot[2] - 1.2 and fine < 2:
                    w = 0.25 * (foot[2] - z) / max(0.1, h) + slope * (foot[2] - z)
                    p.tube([U3(np.array((foot[0], foot[1], z)) - out_ * w), U3(np.array((foot[0], foot[1], z)) + out_ * w)], 0.07, around=a_ - 1, caps=False, paint=white)
                    z += 3.0
            o = p.finish(0)
            forms.append(Form(vk.made(o), looks=False, open_=lambda P, N: np.clip(0.80 + 0.2 * N[:, 1], 0, 1)))
            bpy.data.objects.remove(o, do_unlink=True)
        out.append((forms, (16, 46)))
    # the loop hangs in two slim white arches
    return out


def loop_arches(track, land):
    """What the loop hangs in: one tall white arch across its middle."""
    k = np.nonzero(track.inside > 0.5)[0]
    top = k[np.argmax(track.P[k, 2])]
    c, r, t, u = track.at(top * track.step)
    p = Cage("LoopArch")
    side = np.array((r[0], r[1], 0.0))
    side /= np.linalg.norm(side)
    c = c - u * 0.45        # (its spine is on the outside: above)
    lo, hi = track.P[k[0]], track.P[k[-1]]
    pts = []
    for a in np.linspace(-1, 1, 33):
        x = 6.6 * np.sign(a) * (1 - (1 - abs(a)) ** 2.2)
        z = c[2] + 0.25 - (c[2] + 1.2) * max(0.0, abs(a) - 0.25) ** 2.0 / 0.5625
        pts.append(U3(np.array((c[0], c[1], 0)) + side * x + np.array((0, 0, z))))
    p.tube(pts, 0.17, around=9, paint=white)
    for q in (pts[0], pts[-1]):         # (its feet stand on blocks, in the water too)
        kit.lathe(p, [(0.62, 0.0), (0.62, 1.45), (0.50, 1.60), (0.0, 1.62)], "Cream", at=(q[0], q[1] - 0.2, q[2]), n=12, cap0=False)
    o = p.finish(0)
    f = Form(vk.made(o), looks=False)
    bpy.data.objects.remove(o, do_unlink=True)
    return f


def long_tent(track, land, s0=203.0, s1=229.0):
    """The striped tent the ride goes through: dark inside, with stars."""
    p = Cage("LongTent")
    a, b = track.at(s0)[0], track.at(s1)[0]
    way = (b - a) * np.array((1, 1, 0))
    L = np.linalg.norm(way)
    way /= L
    side = np.array((way[1], -way[0], 0.0))
    n = 11
    rail = track.at((s0 + s1) / 2)[0][2]

    def prof(k, inner):
        """Round the tent: from the ground on the left over the ridge to the ground on the right."""
        w, wall, ridge = (4.75, 3.0, 7.3) if inner else (4.95, 3.1, 7.55)
        out = [(-w, -3.6), (-w, wall)]
        for t in np.linspace(0, 1, 7)[1:-1]:
            out.append((-w * (1 - t), wall + (ridge - wall) * (t ** 1.35)))
        out.append((0.0, ridge))
        out += [(-x, z) for x, z in out[-2::-1]]
        return out
    at = lambda q, x, z: U3(a + way * q + side * x + np.array((0, 0, rail - a[2] + z)))
    mid = Vector(at(L / 2, 0, 1.0))
    for k in range(n):
        c = CORAL if k % 2 == 0 else CREAM
        q0, q1 = L * k / n, L * (k + 1) / n
        rows = [[at(q0 + (q1 - q0) * t, x * (1 + 0.035 * math.sin(math.pi * t)), z + (0.16 * math.sin(math.pi * t) - 0.10 if z > 3.6 else 0)) for x, z in prof(k, False)] for t in (0, 0.33, 0.67, 1)]
        p.rows(rows, around=False, cap0=False, cap1=False, out=lambda m: m - vk.U(tuple(Vector(at((q0 + q1) / 2, 0, 0.5)))), paint=lambda q, nn, i, j, c=c: mix(mix(c, "#6B2F70", 0.20), mix(c, "#FFFFFF", 0.12), ease(0.5 + 0.6 * nn.y)))
        rows = [[at(q, x, z) for x, z in prof(k, True)] for q in (q0, q1)]
        p.rows(rows, around=False, cap0=False, cap1=False, out=lambda m: vk.U(tuple(Vector(at((q0 + q1) / 2, 0, 2.0)))) - m, paint=lambda q, nn, i, j: mix("#2B1F5C", "#4A2E86", ease(0.5 + 0.6 * nn.y)))
    # its mouths: a thick scalloped hem in cream round each
    for q, d in ((0.0, -1), (L, 1)):
        o_, i_ = prof(0, False), prof(0, True)
        ring0 = [at(q + d * 0.10, x * 1.03, z + 0.08) for x, z in o_]
        ring1 = [at(q + d * 0.16, x * 0.93, z - 0.30 if z > 1.0 else z) for x, z in i_]
        ring2 = [at(q - d * 0.3, x * 0.98, z - 0.05) for x, z in i_]
        p.rows([ring0, ring1, ring2], "Cream", around=False, cap0=False, cap1=False, out=lambda m, d=d: vk.U(tuple(Vector(U3(way * d)))))
        for x in (-4.95, 0, 4.95):
            z = 3.1 if x else 7.55
            p.tube([at(q, x, z - 0.2), at(q, x, z + 1.3)], 0.06, "Cream", around=5)
            p.egg(at(q, x, z + 1.4), (0.16, 0.16, 0.16), "Sun", around=8, along=6)
    # stars on the inside
    rnd = random.Random(8)
    pr = prof(0, True)
    for k in range(64):
        j = rnd.randrange(1, len(pr) - 2)
        t = rnd.random()
        x, z = pr[j][0] + (pr[j + 1][0] - pr[j][0]) * t, pr[j][1] + (pr[j + 1][1] - pr[j][1]) * t
        q = rnd.uniform(0.6, L - 0.6)
        w = 0.93
        c = np.array(at(q, x * w, 1.0 + (z - 1.0) * w))
        e1 = Vector(U3(way))
        inn = (Vector(at(q, 0, 2.0)) - Vector(c)).normalized()
        e2 = inn.cross(e1).normalized()
        r = rnd.uniform(0.10, 0.24)
        star = [tuple(Vector(c) + (e1 * math.cos(TAU * m / 10) + e2 * math.sin(TAU * m / 10)) * r * (1 if m % 2 == 0 else 0.45)) for m in range(10)]
        p.rows([star, [tuple(Vector(c) + inn * 0.04)]], "Star Glow", cap0=False, out=lambda m, inn=inn: vk.U(tuple(inn)))
    o = p.finish(0)
    f = Form(vk.made(o), reach=7.0, ground=False)
    bpy.data.objects.remove(o, do_unlink=True)
    return f


def land_form(land):
    """The ground near the ride: a grid the picture ground.png lies on."""
    xs = np.linspace(W_X0, W_X1, 86)
    ys = np.linspace(W_Y0, W_Y1, 73)
    x, y = np.meshgrid(xs, ys)
    z = land(x, y)
    e = 0.4
    N = np.stack([-(land(x + e, y) - land(x - e, y)) / (2 * e), np.ones_like(x), -(land(x, y + e) - land(x, y - e)) / (2 * e)], -1)
    N /= np.linalg.norm(N, axis=-1, keepdims=True)
    f = Form.__new__(Form)
    f.P = np.stack([x, z, y], -1).reshape(-1, 3).astype(np.float32)
    f.N = N.reshape(-1, 3).astype(np.float32)
    f.C = np.ones_like(f.P)
    f.W = f.glow = np.zeros(len(f.P), np.float32)
    f.open = np.ones(len(f.P), np.float32)
    nx, ny = len(xs), len(ys)
    i = np.arange(nx * ny).reshape(ny, nx)
    a, b, c, d = i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]
    # (Unity: clockwise from above)
    F = np.concatenate([np.stack([a, d, c], -1).reshape(-1, 3), np.stack([a, c, b], -1).reshape(-1, 3)])
    keep = f.P[F][:, :, 1].max(1) > -0.6
    # the waterline: cells that cross it are cut in four by four, else the beach has corners
    q = z.astype(float)
    lo = np.minimum.reduce([q[:-1, :-1], q[:-1, 1:], q[1:, 1:], q[1:, :-1]])
    hi = np.maximum.reduce([q[:-1, :-1], q[:-1, 1:], q[1:, 1:], q[1:, :-1]])
    edge = (lo < 0.55) & (hi > -0.7)
    keep &= ~np.concatenate([edge.reshape(-1), edge.reshape(-1)])
    m, P, N, T = 4, [], [], []
    at = lambda j, i: 0 <= j < ny - 1 and 0 <= i < nx - 1 and edge[j, i]
    for j, i in zip(*np.nonzero(edge)):
        o = len(f.P) + len(P)
        for v in range(m + 1):
            for u in range(m + 1):
                X, Y = xs[i] + (xs[i + 1] - xs[i]) * u / m, ys[j] + (ys[j + 1] - ys[j]) * v / m
                # (beside a cell that isn't cut the corners lie on its straight side: no gap)
                flat = u == 0 and not at(j, i - 1) or u == m and not at(j, i + 1) or v == 0 and not at(j - 1, i) or v == m and not at(j + 1, i)
                h = (q[j, i] * (1 - u / m) + q[j, i + 1] * u / m) * (1 - v / m) + (q[j + 1, i] * (1 - u / m) + q[j + 1, i + 1] * u / m) * v / m if flat else float(land(X, Y))
                n = np.array((-(float(land(X + e, Y)) - float(land(X - e, Y))) / (2 * e), 1.0, -(float(land(X, Y + e)) - float(land(X, Y - e))) / (2 * e)))
                P.append((X, h, Y)); N.append(n / np.linalg.norm(n))
        for v in range(m):
            for u in range(m):
                a_, b_, c_, d_ = o + v * (m + 1) + u, o + v * (m + 1) + u + 1, o + (v + 1) * (m + 1) + u + 1, o + (v + 1) * (m + 1) + u
                T += [(a_, d_, c_), (a_, c_, b_)]
    k = len(P)
    f.F = np.concatenate([F[keep], np.array(T, np.int64).reshape(-1, 3)])
    f.P, f.N = np.concatenate([f.P, np.array(P, np.float32)]), np.concatenate([f.N, np.array(N, np.float32)])
    f.C, f.open = np.ones_like(f.P), np.ones(len(f.P), np.float32)
    f.W = f.glow = np.zeros(len(f.P), np.float32)
    print("NOTE the land:", len(f.F), "triangles,", k, "corners at the waterline")
    return f


W_X0, W_X1, W_Y0, W_Y1 = -84.0, 84.0, -40.0, 104.0
