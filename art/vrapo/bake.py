"""The light, painted into the corners once and for all (2026-12-23). The box's GPU is the bottleneck, so the valley has no lighting sum at all:
each corner carries its own colour, how open it is to the sky (uv x) and how much sun reaches it (uv y); the game multiplies those with the sky's
and the sun's colours of the hour. The sun never moves, only its colour does, so shadows stay right from morning to night.

What costs nothing here is therefore spent freely: a stretch's plants shade each other and the ground, the light is soft (a wide sun), and every
shape has the thin warm rim that sets it off from what's behind it, seen from where the runner's camera is.

A made thing is a Mesh here: P (n,3) places in Unity's axes, N (n,3) which way they face, C (n,3) linear colours, W (n) how much the wind moves them,
L (n,2) sky and sun, F (m,3) triangles."""
import math

import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import vk

# the way the sunlight goes: from behind and the left, high. So things are lit on the side the runner sees, and Dino's shadow falls ahead of him
# to the right, where the player sees it leave his feet when he jumps
SUN = Vector((0.42, -0.78, 0.46)).normalized()
EYE = (0.0, 4.0, -12.0)         # about where one sees a thing from (from its own place)


class Mesh:
    def __init__(self, P, N, C, W, L, F):
        self.P, self.N, self.C = (np.asarray(q, np.float32).reshape(-1, 3) for q in (P, N, C))
        self.W, self.L, self.F = np.asarray(W, np.float32).reshape(-1), np.asarray(L, np.float32).reshape(-1, 2), np.asarray(F, np.int32).reshape(-1, 3)

    @staticmethod
    def join(meshes):
        F, o = [], 0
        for m in meshes:
            F.append(m.F + o)
            o += len(m.P)
        return Mesh(*(np.concatenate([getattr(m, k) for m in meshes]) for k in "PNCWL"), np.concatenate(F))

    def only(self, faces):
        """These triangles, and the corners they need."""
        F = self.F[faces]
        used, inv = np.unique(F, return_inverse=True)
        return Mesh(self.P[used], self.N[used], self.C[used], self.W[used], self.L[used], inv.reshape(-1, 3))

    def moved(self, by):
        return Mesh(self.P + np.array(by, np.float32), self.N, self.C, self.W, self.L, self.F)

    def weld(self):
        key = np.concatenate([np.round(self.P * 2000), np.round(np.sqrt(np.maximum(self.C, 0)) * 255), np.round(self.L * 100), np.round(self.W[:, None] * 50)], 1).astype(np.int64)
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        F = inv.reshape(-1)[self.F]
        F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
        return Mesh(self.P[first], self.N[first], self.C[first], self.W[first], self.L[first], F)

    def tree(self):
        return BVHTree.FromPolygons(self.P.tolist(), self.F.tolist(), epsilon=0.0)


def hemisphere(n):
    out = []
    for i in range(n):
        z = (i + 0.5) / n
        a = i * 2.399963
        r = math.sqrt(1 - z * z)
        out.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
    return out


DIRS = hemisphere(26)
# the sun is a wide soft one: six ways it comes from
_a = SUN.orthogonal().normalized()
_b = SUN.cross(_a)
SUNS = [(-SUN + (_a * math.cos(k * 2.4) + _b * math.sin(k * 2.4)) * 0.045 * math.sqrt(k)).normalized() for k in range(6)]


def openness(tree, c, n, reach, ground=True, dirs=DIRS):
    """How much of the sky a corner sees; what's near shuts more than what's far."""
    q = n.to_track_quat("Z", "Y")
    o = c + n * 0.012
    hit = 0.0
    for d in dirs:
        w = q @ d
        h = tree.ray_cast(o, w, reach)
        far = h[3] if h[0] is not None else None
        if ground and w.y < -0.02:
            g = max(0.0, o.y) / -w.y
            if g < reach and (far is None or g < far):
                far = g
        if far is not None:
            hit += 1 - 0.5 * far / reach
    return 1 - hit / len(dirs)


def sunshine(m, tree, fade=None, rays=6):
    """The sun on every corner (as far as it's turned to it and nothing stands between), and the rim: into L. fade: 0..1 a corner, how much shadows count."""
    P, N = m.P, m.N
    facing = -(N @ np.array(SUN, np.float32))
    side = np.clip((facing + 0.10) / 0.72, 0, 1)
    side = side * side * (3 - 2 * side)
    free = np.ones(len(P), np.float32)
    cast = tree.ray_cast
    for i in np.nonzero(side > 0.01)[0]:
        o = Vector(P[i]) + Vector(N[i]) * 0.03
        blocked = 0
        for w in SUNS[:rays]:
            if cast(o, w, 14.0)[0] is not None:
                blocked += 1
        free[i] = 1 - blocked / rays
    if fade is not None:
        free = 1 - (1 - free) * fade
    eye = np.stack([-P[:, 0] * 0.8, EYE[1] - P[:, 1], np.full(len(P), -EYE[2])], 1) * np.array([1, 1, -1], np.float32)
    eye /= np.linalg.norm(eye, axis=1, keepdims=True)
    rim = np.clip(1 - np.maximum(0, (N * eye).sum(1)), 0, 1) ** 2.4 * np.clip(0.35 + 0.65 * N[:, 1], 0, 1) * np.clip(m.L[:, 0], 0, 1)
    m.L[:, 1] = side * free + 0.34 * rim * (0.4 + 0.6 * free)
    m.L[:, 0] += 0.12 * rim
    return m


class Piece:
    """One model made ready to be put about: its triangles, colours and how open each corner is by itself."""

    def __init__(self, ob, detail=True, reach=1.6, ground=True, most=None):
        subs = [q for q in ob.modifiers if q.type == "SUBSURF"]
        if not detail:
            for q in subs:
                q.show_viewport = False
        me = vk.made(ob)
        for q in subs:
            q.show_viewport = True
        me.calc_loop_triangles()
        self.name, n = ob.name, len(me.loop_triangles)
        loops, mats = np.empty(n * 3, np.int32), np.empty(n, np.int32)
        me.loop_triangles.foreach_get("loops", loops)
        me.loop_triangles.foreach_get("material_index", mats)
        verts, normals, co = np.empty(len(me.loops), np.int32), np.empty(len(me.loops) * 3, np.float32), np.empty(len(me.vertices) * 3, np.float32)
        me.loops.foreach_get("vertex_index", verts)
        me.corner_normals.foreach_get("vector", normals)
        me.vertices.foreach_get("co", co)
        co, normals = co.reshape(-1, 3), normals.reshape(-1, 3)
        unity = lambda a: np.stack([-a[:, 0], a[:, 2], -a[:, 1]], 1)
        P, N = unity(co)[verts[loops]], unity(normals)[loops]
        m3 = np.repeat(mats, 3)
        paint = vk.paints(me)
        C = np.array([vk.colour_of(q) for q in me.materials] or [(1, 1, 1)], np.float32)[m3]
        W = np.zeros(len(loops), np.float32)
        if paint is not None:
            W = paint[loops, 3].copy()
            mine = np.array([vk.is_painted(q) for q in me.materials], bool)[m3]
            C = np.where(mine[:, None], paint[loops, :3] * C, C)
        glow = np.array([vk.by_word(vk.GLOW, q.name) for q in me.materials] or [0.0], np.float32)[m3]
        key = np.concatenate([verts[loops][:, None], np.round(N * 40), np.round(C * 400)], 1).astype(np.int64)
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        self.P, self.N, self.C, self.W, self.glow = P[first], N[first], C[first], W[first], glow[first]
        self.F = inv.reshape(-1, 3)[:, ::-1]      # (Unity's axes are the mirror of Blender's)
        self.tree = BVHTree.FromPolygons(self.P.tolist(), self.F.tolist(), epsilon=0.0)
        self.open = np.array([openness(self.tree, Vector(c), Vector(k).normalized(), reach, ground) for c, k in zip(self.P, self.N)], np.float32)
        self.radius = float(np.sqrt((self.P[:, 0] ** 2 + self.P[:, 2] ** 2).max()))
        self.tall = float(self.P[:, 1].max())

    def put(self, at=(0, 0, 0), turn=0.0, scale=1.0, tone=1.0):
        """A copy at a place in the valley (its sun still to come). turn: degrees about the upright; tone: a little lighter or darker than its sisters."""
        a = math.radians(turn)
        R = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]], np.float32)
        P, N = self.P @ R.T * scale + np.array(at, np.float32), self.N @ R.T
        sky = (0.76 + 0.24 * N[:, 1]) * (0.42 + 0.58 * self.open)
        L = np.stack([np.where(self.glow > 0, 1.3, sky), np.zeros(len(P))], 1)
        m = Mesh(P, N, self.C * tone, self.W * min(1.0, scale), L, self.F)
        return m

    def alone(self):
        """As it stands on the path by itself, its light on it."""
        m = sunshine(self.put(), self.tree)
        m.L[self.glow > 0] = (1.3, 1.0)
        return m


# the runner's camera: where it can be (RunnerCamera: over the lanes, from the title's height to a jump's), always looking along the path; how wide it
# sees (a little more than it does); the world's fall (RunnerWorld.Fall)
CAM_X, CAM_Y, CAM_Z, WIDE, FALL = (-2.8, 0.0, 2.8), (1.2, 2.7, 5.4), -6.6, 1.25, 0.0009


def seen(m, z0, z1, side=0.0, tree=None, height=None, bends=True):
    """Without the triangles no picture can show, which is about half of them, and nobody can tell: the camera only ever looks ahead, so it never sees
    what faces away from all the places it can be in, nor what's under the ground, inside its neighbour or behind the bend of the world. z0..z1: how far ahead of Dino this mesh's z = 0 is
    while it is drawn; side: how far off the middle it may be put; tree: everything that stands round it; bends: it
    sinks with the world as it's further off (what never comes nearer doesn't)."""
    P, F = m.P.astype(np.float64), m.F
    keep = np.zeros(len(F), bool)
    # leaves lean in the wind: a little more of them can turn up
    slack = 0.05 + 0.22 * np.clip(m.W[F].max(1) * 2, 0, 1)
    xs = [x + s for x in CAM_X for s in ((0.0,) if side == 0 else (-side, 0.0, side))]
    far = max(z0, 14.0 - float(P[:, 2].min()))
    zs = np.unique(np.clip(np.concatenate([np.arange(z0, min(z1, far), 1.5), np.arange(far, z1, 9.0), [z1]]), z0, z1))
    places = []
    for z in zs:
        Q = P.copy()
        Q[:, 2] += z
        fall = 2 * FALL * bends * Q[F, 2].mean(1)
        Q[:, 1] -= FALL * bends * Q[:, 2] ** 2
        a, b, c = Q[F[:, 0]], Q[F[:, 1]], Q[F[:, 2]]
        n = np.cross(b - a, c - a)
        n /= np.maximum(1e-12, np.linalg.norm(n, axis=1, keepdims=True))
        mid = (a + b + c) / 3
        for x in xs:
            for y in CAM_Y:
                to = np.array((x, y, CAM_Z)) - mid
                deep = -to[:, 2]
                sees = (deep > -0.3) & (np.abs(to[:, 0]) < WIDE * np.maximum(deep, 0) + 1.0)
                sees &= (n * to).sum(1) / np.maximum(0.05, np.linalg.norm(to, axis=1)) > -slack
                if tree is not None and sees.any():
                    # the way to the camera from there, straightened (the world bends under it)
                    way = to.copy()
                    way[:, 1] += fall * to[:, 2]
                    places.append((sees, way / np.maximum(0.05, np.linalg.norm(way, axis=1, keepdims=True))))
                keep |= sees
    # the highest the camera gets, and the line from there over the path's bend: what never rises above it is hidden behind the ground
    eye, top = max(CAM_Y), P[F, 1].max(1)
    bend = CAM_Z + math.sqrt(CAM_Z ** 2 + eye / FALL)
    over = np.zeros(len(F), bool)
    for z in zs:
        away = P[F, 2].mean(1) + z
        over |= (not bends) | (away < bend) | (top - FALL * away ** 2 > eye - 2 * FALL * bend * (away - CAM_Z) - 0.25)
    keep &= over
    if height is not None:
        ground = np.array([height(float(x)) for x in m.P[:, 0]])
        keep &= ~((m.P[:, 1] < ground - 0.07)[F].all(1))
    if tree is not None:
        a, b, c = P[F[:, 0]], P[F[:, 1]], P[F[:, 2]]
        mid = (a + b + c) / 3
        n = np.cross(b - a, c - a)
        n /= np.maximum(1e-12, np.linalg.norm(n, axis=1, keepdims=True))
        spots = [mid + n * 0.006] + [mid + (q - mid) * 0.8 + n * 0.006 for q in (a, b, c)]
        order = np.random.RandomState(3).permutation(len(places))[:40]
        open_ = np.zeros(len(F), bool)
        cast = tree.ray_cast
        for k in order:
            sees, way = places[k]
            for i in np.nonzero(sees & keep & ~open_)[0]:
                w = Vector(way[i])
                for q in spots:
                    if cast(Vector(q[i]), w, 12.0)[0] is None:
                        open_[i] = True
                        break
        # and their neighbours (what a look from in between would show)
        shown = np.zeros(len(P), np.int32)
        shown[F[open_].reshape(-1)] = 1
        keep &= open_ | (shown[F].sum(1) >= 2)
    return m.only(keep)


def shade(pieces_tree, x0, x1, z0, z1, height, step=0.17):
    """What a thing takes from the light on the ground round it: a patch the game multiplies the ground with (C: 1 = the full shade)."""
    nx, nz = max(2, int((x1 - x0) / step) + 1), max(2, int((z1 - z0) / step) + 1)
    P, A = [], []
    up = Vector((0, 1, 0))
    dirs = hemisphere(14)
    for i in range(nz):
        for j in range(nx):
            x, z = x0 + (x1 - x0) * j / (nx - 1), z0 + (z1 - z0) * i / (nz - 1)
            y = height(x)
            o = Vector((x, y + 0.02, z))
            blocked = sum(1 for w in SUNS if pieces_tree.ray_cast(o, w, 14.0)[0] is not None) / len(SUNS)
            shut = 1 - openness(pieces_tree, o, up, 1.3, False, dirs)
            edge = min(1.0, min(j, nx - 1 - j, i, nz - 1 - i) / 1.0)
            P.append((x, y + 0.012, z)); A.append(min(1.0, 0.92 * blocked + 0.75 * shut) * edge)
    F = []
    for i in range(nz - 1):
        for j in range(nx - 1):
            a, b, c, d = i * nx + j, i * nx + j + 1, (i + 1) * nx + j, (i + 1) * nx + j + 1
            if max(A[a], A[b], A[c], A[d]) > 0.03:
                F += [(a, c, b), (b, c, d)] if abs(A[a] - A[d]) > abs(A[b] - A[c]) else [(a, c, d), (a, d, b)]
    used = sorted({q for f in F for q in f})
    at = {q: k for k, q in enumerate(used)}
    n = len(used)
    a = np.array([A[q] for q in used], np.float32)
    return Mesh([P[q] for q in used], [(0, 1, 0)] * n, np.stack([a, a, a], 1), np.ones(n), np.ones((n, 2)), [[at[q] for q in f] for f in F])
