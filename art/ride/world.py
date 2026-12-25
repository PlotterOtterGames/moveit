"""Lunapark!'s fair for the game (2026-12-25; inside Blender: art/ride/run.sh --world, a few minutes).

The camera is on rails too: behind the car, always on the same way. So every stretch of the ride gets a mesh of its own with just what its cameras see, each thing as coarse as it may be from there,
the light already worked out in every corner: the box draws one mesh for the whole fair. What is seen is found out by looking: Cycles renders, from places all along the stretch, which
triangle is at every dot of the picture.

    --world                 everything into the game (Art/ride_world.bytes, ride_ground.png, ride_ground_light.png)
    --world --only 5 --no-ground      one stretch, for a look at the numbers"""
import math
import os
import struct
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import kit
import models
import scenery
import vk
import world_plan as W
from track import STAND, Track

LENGTH = 24.0                       # a stretch (m)
SUN = Vector((-0.50, 0.66, -0.38)).normalized()      # toward it (Unity's axes): behind the left shoulder as the ride drops toward the sea
FOV, WIDTH, HEIGHT = 63.0, 1200, 675
_a = SUN.orthogonal().normalized()
_b = SUN.cross(_a)
SUNS = [(SUN + (_a * math.cos(k * 2.4) + _b * math.sin(k * 2.4)) * 0.05 * math.sqrt(k)).normalized() for k in range(5)]
S = np.array([[-1, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0], [0, 0, 0, 1.0]])        # Unity's axes -> Blender's
SI = np.linalg.inv(S)


def upright(x, y, z, turn, size):
    """The plan's place, degrees about the upright, size -> a matrix in Unity's axes."""
    a = math.radians(turn)
    m = np.eye(4)
    m[:3, :3] = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]]) * size
    m[:3, 3] = (x, z, y)
    return m


GONE = {"Tuft": 34, "GrassTall": 40, "FlowersA": 40, "FlowersB": 40, "FlowerBed": 95, "FlowerBedSun": 95, "BushFlower": 120, "Bush": 130}


class Thing:
    def __init__(self, name, forms, ends, m=None, tone=1.0, ground=False):
        self.name, self.forms, self.ends, self.m, self.tone, self.ground = name, forms, ends, np.eye(4) if m is None else m, tone, ground
        P = forms[0].P
        lo, hi = P.min(0), P.max(0)
        c = (lo + hi) / 2
        k = np.linalg.norm(self.m[:3, 0])
        self.mid = self.m[:3, :3] @ c + self.m[:3, 3]
        self.radius = float(np.linalg.norm(hi - lo) / 2 * k)

    def form(self, far):
        i = 0
        while i < len(self.ends) and far > self.ends[i]:
            i += 1
        return min(i, len(self.forms) - 1)


def things(track):
    kinds = models.plants_and_things()
    out = []
    for kind, x, y, z, turn, size, tone in scenery.scene(track):
        forms, ends = kinds[kind]
        out.append(Thing(kind, forms, [e * max(0.7, size) for e in ends], upright(x, y, z, turn, size), tone))
    g = lambda x, y: float(W.land(x, y))
    out.append(Thing("WheelLegs", *kinds["WheelLegs"], upright(*W.WHEEL, g(*W.WHEEL), W.WHEEL_TURN, 1.0)))
    out.append(Thing("CarouselFoot", *kinds["CarouselFoot"], upright(*W.CAROUSEL, g(*W.CAROUSEL), 0, W.CAROUSEL_SIZE)))
    # the station stands by the ride, level with it
    c, r, t, u = track.at(14.0)
    m = np.eye(4)
    a = math.atan2(t[0], t[1])
    m[:3, :3] = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
    m[:3, 3] = models.U3(c)
    out.append(Thing("Station", *kinds["Station"], m))
    for i, (forms, ends) in enumerate(models.ride(track, W.land)):
        out.append(Thing(f"Ride{i}", forms, ends))
    out.append(Thing("LoopArch", [models.loop_arches(track, W.land)], []))
    out.append(Thing("LongTent", [models.long_tent(track, W.land)], []))
    out.append(Thing("Land", [models.land_form(W.land)], [], ground=True))
    return out


# ------------------------------------------------------------------------------------------------ who is seen

class Eyes:
    def __init__(self, all_):
        """Every thing in the scene once, its forms as meshes that say which triangle they are."""
        self.all = all_
        s = bpy.context.scene
        s.render.engine = "CYCLES"
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "OPTIX"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == "OPTIX"
        c = s.cycles
        c.device, c.samples, c.use_denoising, c.use_adaptive_sampling, c.max_bounces = "GPU", 1, False, False, 0
        c.pixel_filter_type, c.filter_width = "BOX", 0.01
        s.render.use_persistent_data = True
        s.render.resolution_x, s.render.resolution_y = WIDTH, HEIGHT
        i = s.render.image_settings
        i.file_format, i.color_depth, i.color_mode, i.exr_codec = "OPEN_EXR", "32", "RGB", "NONE"
        m = bpy.data.materials.new("Which")
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        info, attr, join, em, out = (nt.nodes.new(t) for t in ("ShaderNodeObjectInfo", "ShaderNodeAttribute", "ShaderNodeCombineColor", "ShaderNodeEmission", "ShaderNodeOutputMaterial"))
        attr.attribute_name = "tri"
        nt.links.new(info.outputs["Object Index"], join.inputs[0])
        nt.links.new(attr.outputs["Fac"], join.inputs[1])
        nt.links.new(join.outputs[0], em.inputs[0])
        nt.links.new(em.outputs[0], out.inputs[0])
        self.which = m
        self.meshes, self.obs = {}, []
        for k, t in enumerate(all_):
            o = bpy.data.objects.new(t.name, self.mesh(t.forms[-1]))
            o.pass_index = k + 1
            o.matrix_world = Matrix((S @ t.m @ SI).tolist())
            s.collection.objects.link(o)
            self.obs.append(o)
        cam = bpy.data.cameras.new("Eye")
        cam.sensor_fit, cam.sensor_height = "VERTICAL", 24
        cam.lens = 12 / math.tan(math.radians(FOV) / 2)
        cam.clip_start, cam.clip_end = 0.1, 2000
        self.cam = bpy.data.objects.new("Eye", cam)
        s.collection.objects.link(self.cam)
        s.camera = self.cam

    def mesh(self, f):
        me = self.meshes.get(id(f))
        if me is None:
            me = bpy.data.meshes.new("Form")
            co = f.P @ S[:3, :3].T
            n = len(f.F)
            me.vertices.add(len(co)); me.vertices.foreach_set("co", co.astype(np.float32).ravel())
            me.loops.add(n * 3); me.loops.foreach_set("vertex_index", f.F.ravel().astype(np.int32))
            me.polygons.add(n); me.polygons.foreach_set("loop_start", np.arange(0, n * 3, 3)); me.polygons.foreach_set("loop_total", np.full(n, 3))
            me.update()
            me.attributes.new("tri", "FLOAT", "FACE").data.foreach_set("value", np.arange(1, n + 1).astype(np.float32))
            me.materials.append(self.which)
            self.meshes[id(f)] = me
        return me

    def look(self, eyes, how=None):
        """eyes: [(from, to, up, fov or None)] in the plan's axes -> {thing: (which form, which triangles)}"""
        import OpenImageIO as oiio
        E = np.array([e[0] for e in eyes])[:, (0, 2, 1)]
        s = bpy.context.scene
        used = {}
        A = np.array([e[1] for e in eyes])[:, (0, 2, 1)] - E
        A /= np.linalg.norm(A, axis=1, keepdims=True)
        for k, t in enumerate(self.all):
            d = t.mid - E
            far = np.linalg.norm(d, axis=1)
            along = (d * A).sum(1)
            side = np.sqrt(np.maximum(0, far ** 2 - along ** 2))
            seen = (along > -t.radius) & (side < along * 1.22 + t.radius * 1.7 + 1.0)
            o = self.obs[k]
            o.hide_render = not seen.any()
            if seen.any():
                near = float(np.maximum(0, far[seen] - t.radius * 0.85).min()) if t.name != "Land" else 0
                if near > GONE.get(t.name, 1e9):        # (smaller than a dot of the TV)
                    o.hide_render = True
                    continue
                used[k] = t.form(near)
                me = self.mesh(t.forms[used[k]])
                if o.data != me:
                    o.data = me
        found = {}
        path = os.path.join(kit.OUT, "which.exr")
        for e, a, u, fov in eyes:
            z = lambda q: Vector((-q[0], -q[1], q[2]))       # (the plan in Blender's axes, as S does)
            q = lambda p: Vector((S[:3, :3] @ np.array((p[0], p[2], p[1]))).tolist())
            e_, a_, u_ = q(e), q(a), Vector((S[:3, :3] @ np.array((u[0], u[2], u[1]))).tolist())
            f = (a_ - e_).normalized()
            r = f.cross(u_).normalized()
            up = r.cross(f)
            m = Matrix((r, up, -f)).transposed().to_4x4()
            m.translation = e_
            self.cam.matrix_world = m
            self.cam.data.lens = 12 / math.tan(math.radians(fov or FOV) / 2)
            s.render.filepath = path
            bpy.ops.render.render(write_still=True)
            img = oiio.ImageInput.open(path)
            px = img.read_image(0, 0, 0, 2, "float")
            img.close()
            ids = np.round(px[..., :2]).astype(np.int64).reshape(-1, 2)
            key = np.unique(ids[:, 0] * (1 << 24) + ids[:, 1])
            for v in key:
                k, t_ = int(v >> 24), int(v & 0xFFFFFF)
                if k > 0 and t_ > 0:
                    found.setdefault(k - 1, set()).add(t_ - 1)
        return {k: (used[k], np.array(sorted(v), np.int64)) for k, v in found.items() if k in used}


def fuller(f, tris):
    """Also what lies between triangles that are seen (too small for a dot of the picture)."""
    # (corners that are in one place count as one)
    key = np.unique(np.round(f.P * 500).astype(np.int64), axis=0, return_inverse=True)[1].reshape(-1)
    n = np.zeros(key.max() + 1, bool)
    n[key[f.F[tris]].reshape(-1)] = True
    keep = n[key[f.F]].all(1)
    keep[tris] = True
    return np.nonzero(keep)[0]


# ------------------------------------------------------------------------------------------------ the light

class Light:
    def __init__(self, all_):
        self.all = all_
        verts, tris, o = [], [], 0
        for t in all_:
            if t.ground:
                continue
            f = t.forms[min(1, len(t.forms) - 1)]
            P = f.P @ t.m[:3, :3].T + t.m[:3, 3]
            verts.append(P); tris.append(f.F + o)
            o += len(P)
        self.tree = BVHTree.FromPolygons(np.concatenate(verts).tolist(), np.concatenate(tris).tolist(), epsilon=0.0)
        self.known = {}

    def of(self, k, form, idx):
        """-> (sky, sun) of these corners of thing k."""
        t = self.all[k]
        f = t.forms[form]
        have = self.known.setdefault((k, form), np.full((len(f.P), 2), -1, np.float32))
        need = idx[have[idx, 0] < 0]
        if len(need):
            R = t.m[:3, :3] / np.linalg.norm(t.m[:3, 0])
            P, N = f.P[need] @ t.m[:3, :3].T + t.m[:3, 3], f.N[need] @ R.T
            facing = N @ np.array(SUN)
            side = np.clip((facing + 0.12) / 0.80, 0, 1)
            side = side * side * (3 - 2 * side)
            free = np.ones(len(need), np.float32)
            if not t.ground:
                cast = self.tree.ray_cast
                off = 0.05 if t.name.startswith(("Ride", "Station", "Loop", "Long")) else 0.16
                for i in np.nonzero(side > 0.02)[0]:
                    o = Vector(P[i]) + Vector(N[i]) * off
                    free[i] = 1 - sum(cast(o, w, 40.0)[0] is not None for w in SUNS) / len(SUNS)
            sky = (0.76 + 0.24 * N[:, 1]) * (0.40 + 0.60 * f.open[need])
            # a little of the grass's light from below
            have[need, 0] = sky + 0.06 * np.clip(-N[:, 1], 0, 1)
            have[need, 1] = side * free
        return have[idx]


# ------------------------------------------------------------------------------------------------ written

def pack(all_, light, seen, middle):
    """-> [(corners as 16 bytes, triangles)] for things, for the ground; from near to far."""
    groups = {False: [], True: []}
    order = sorted(seen, key=lambda k: float(np.linalg.norm(all_[k].mid - middle)) - all_[k].radius)
    for k in order:
        form, tris = seen[k]
        t = all_[k]
        f = t.forms[form]
        tris = fuller(f, tris) if len(tris) else tris
        F = f.F[tris]
        used, inv = np.unique(F, return_inverse=True)
        groups[t.ground].append((k, form, used, inv.reshape(-1, 3)))
    out = []
    for ground in (False, True):
        P, C, L, X, F, o = [], [], [], [], [], 0
        for k, form, used, tri in groups[ground]:
            t = all_[k]
            f = t.forms[form]
            P.append(f.P[used] @ t.m[:3, :3].T + t.m[:3, 3])
            C.append(np.sqrt(np.clip(f.C[used] * t.tone, 0, 1)))
            l = light.of(k, form, used)
            L.append(l)
            X.append(np.stack([f.glow[used], np.minimum(1, f.W[used])], 1))
            F.append(tri + o)
            o += len(used)
        if not o:
            out.append((np.zeros((0, 16), np.uint8), np.zeros((0, 3), np.uint32), (np.zeros(3), np.ones(3))))
            continue
        P, C, L, X, F = np.concatenate(P), np.concatenate(C), np.concatenate(L), np.concatenate(X), np.concatenate(F)
        # (which way they face is in their light by now: corners that lie together and look the same are one)
        key = np.concatenate([np.round(P * 100), np.round(C * 36), np.round(L * 14), np.round(X * 8)], 1).astype(np.int64)
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        inv = inv.reshape(-1)
        n = len(first)
        m = np.bincount(inv, minlength=n)[:, None]
        mean = lambda a: np.stack([np.bincount(inv, weights=a[:, j], minlength=n) for j in range(a.shape[1])], 1) / m
        P, C, L, X, F = mean(P), mean(C), mean(L), mean(X), inv[F]
        F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
        # (in the order they are first drawn: near things first)
        _, at = np.unique(F.reshape(-1), return_index=True)
        ids = F.reshape(-1)[np.sort(at)]
        turn = np.empty(n, np.int64)
        turn[ids] = np.arange(len(ids))
        P, C, L, X, F = P[ids], C[ids], L[ids], X[ids], turn[F]
        lo, hi = P.min(0), P.max(0)
        mid, half = (lo + hi) / 2, np.maximum(1.0, (hi - lo) / 2)
        q = np.round((P - mid) / half * 32767).astype("<i2")
        v = np.zeros(len(P), np.dtype([("p", "<i2", 3), ("w", "<i2"), ("c", "u1", 4), ("l", "u1", 4)]))
        v["p"], v["w"] = q, np.round(X[:, 1] * 32767)
        v["c"][:, :3], v["c"][:, 3] = np.round(C * 255), 255
        v["l"][:, 0], v["l"][:, 1], v["l"][:, 2] = np.clip(np.round(L[:, 0] * 200), 0, 255), np.clip(np.round(L[:, 1] * 200), 0, 255), np.round(X[:, 0] * 255)
        out.append((np.frombuffer(v.tobytes(), np.uint8).reshape(-1, 16), F.astype(np.uint32), (mid, half)))
    return out


def stretches(track):
    """[(name, from, to, eyes)]"""
    out = []
    n = int(round(track.length / LENGTH))
    L = track.length / n
    rnd = np.random.RandomState(2)
    for i in range(n):
        eyes = []
        for s in np.arange(i * L - 1.0, (i + 1) * L + 1.3, 1.9):
            e, a, u = track.view(s % track.length)
            r = np.cross(a - e, u)
            r /= np.linalg.norm(r)
            j = rnd.uniform(-1, 1, 3) * np.array((0.45, 0.45, 0.3))
            eyes.append((e + r * j[0] + u * j[1], a + r * j[0] * 0.6, u, None))
        out.append((f"Way{i}", i * L, (i + 1) * L, eyes))
    # the title, the end: from beside the station; the picture that is taken in the drop
    for name, cams in (("Station", station_eyes(track)), ("Photo", photo_eyes(track))):
        out.append((name, -1.0, -1.0, cams))
    return out


def station_eyes(track):
    out = []
    for k in np.linspace(0, 1, 9):
        e, a, fov = track.title(k)
        out.append((e, a, np.array((0, 0, 1.0)), fov + 9))
    return out


SHOT = 104.0


def photo_eyes(track):
    e, a, u = photo(track)
    r = np.cross(a - e, u)
    r /= np.linalg.norm(r)
    return [(e + r * d, a, u, 48.0) for d in (-0.25, 0.0, 0.25)] + [(e + u * d, a, u, 48.0) for d in (-0.2, 0.2)]


def photo(track, s=None):
    """Where the ride's own camera hangs that takes the picture: before the car, a little below, looking up at them and the hill they come down (RideTrack.Photo)."""
    s = SHOT if s is None else s
    c, r, t, u = track.at(s)
    e = c + t * 4.4 + r * 0.9 + u * 1.45
    m = u * 0.55 + np.array((0, 0, 1.0)) * 0.45
    return e, c + u * 1.30 - r * 0.05, m / np.linalg.norm(m)


def main(flags):
    began = time.time()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    track = Track()
    all_ = things(track)
    for o in list(bpy.context.scene.collection.objects):
        o.hide_render = True
    print(f"NOTE {len(all_)} things, {time.time() - began:.0f} s")
    light = Light(all_)
    print(f"NOTE the light's tree, {time.time() - began:.0f} s")
    if "--no-ground" not in flags:
        import ground
        ground.make(all_, track)
        print(f"NOTE the ground, {time.time() - began:.0f} s")
    eyes = Eyes(all_)
    blob = []
    todo = stretches(track)
    if "--only" in flags:
        i = flags.index("--only")
        want = flags[i + 1].split(",")
        todo = [q for q in todo if q[0] in want or q[0][3:] in want]
    for name, s0, s1, cams in todo:
        seen = eyes.look(cams)
        mid = np.mean([c[0] for c in cams], 0)[[0, 2, 1]]
        parts = pack(all_, light, seen, mid)
        (v, f, _), (gv, gf, _) = parts
        kinds = {}
        for k, (form, tris) in seen.items():
            key = "Ride" if all_[k].name.startswith("Ride") else all_[k].name.rstrip("0123456789")
            kinds[key] = kinds.get(key, 0) + len(tris)
        top = sorted(kinds.items(), key=lambda q: -q[1])[:5]
        print(f"NOTE {name}: {len(seen)} things, {len(v)} corners, {len(f)} triangles; ground {len(gf)}; {top}; {time.time() - began:.0f} s")
        blob.append((name, s0, s1, parts))
    if "--only" in flags:
        return
    write(os.path.join(kit.ART, "ride_world.bytes"), track, blob, light)
    print(f"NOTE written, {time.time() - began:.0f} s")


def write(path, track, blob, light):
    f = open(path, "wb")
    w = lambda fmt, *a: f.write(struct.pack("<" + fmt, *a))

    def text(s):
        b = s.encode()
        w("i", len(b)); f.write(b)
    f.write(b"RIDE")
    w("i", 1)
    # the way: every STEP metres where, right, up, how fast
    n = len(track.P)
    w("iffff", n, track.step, track.top, STAND, SHOT)
    f.write(np.concatenate([track.P[:, (0, 2, 1)], track.R[:, (0, 2, 1)], track.U[:, (0, 2, 1)], track.v[:, None]], 1).astype("<f4").tobytes())
    w("fff", *SUN)
    g = lambda x, y: float(W.land(x, y))
    w("ffff", W.WHEEL[0], g(*W.WHEEL), W.WHEEL[1], W.WHEEL_TURN)
    w("ffff", W.CAROUSEL[0], g(*W.CAROUSEL), W.CAROUSEL[1], W.CAROUSEL_SIZE)
    w("ffff", models.W_X0, models.W_X1, models.W_Y0, models.W_Y1)
    w("i", len(blob))
    for name, s0, s1, parts in blob:
        text(name)
        w("ff", s0, s1)
        for v, tri, (mid, half) in parts:
            w("fff", *mid); w("fff", *half)
            w("ii", len(v), len(tri) * 3)
            f.write(v.tobytes())
            f.write(tri.astype("<u2" if len(v) < 65536 else "<u4").tobytes())
    f.close()
    print("NOTE", path, os.path.getsize(path) // 1024, "KB")


def clear():
    """Does anything of the fair pass between the camera and the two in the car, or right before the lens? (run.sh --clear)"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    track = Track()
    all_ = things(track)
    names, verts, tris, o = [], [], [], 0
    for t in all_:
        f = t.forms[min(1, len(t.forms) - 1)]
        P = f.P @ t.m[:3, :3].T + t.m[:3, 3]
        verts.append(P); tris.append(f.F + o); names += [t.name] * len(f.F)
        o += len(P)
    tree = BVHTree.FromPolygons(np.concatenate(verts).tolist(), np.concatenate(tris).tolist(), epsilon=0.0)
    u3 = lambda p: Vector((float(p[0]), float(p[2]), float(p[1])))
    found = {}
    for s in np.arange(0, track.length, 0.5):
        e, a, _ = track.view(s)
        c, r, t, u = track.at(s)
        for what, p in (("rider", c - r * 0.76 + u * 1.6 - t * 0.42), ("Dino", c + r * 0.76 + u * 1.2 - t * 0.42), ("car", c + u * 0.9 - t * 1.1)):
            d = u3(p) - u3(e)
            h = tree.ray_cast(u3(e), d.normalized(), d.length)
            if h[0] is not None:
                found.setdefault((what, names[h[2]]), []).append(round(float(s), 1))
        h = tree.find_nearest(u3(e))
        if h[0] is not None and h[3] < 0.9:
            found.setdefault(("lens", names[h[2]]), []).append((round(float(s), 1), round(h[3], 2)))
    c, r, t, u = track.at(STAND)
    for k in (0, 0.5, 1):
        e = track.title(k)[0]
        for what, p in (("rider", c - r * 0.76 + u * 1.6), ("Dino", c + r * 0.76 + u * 1.2), ("the wheel", np.array((*W.WHEEL, float(W.land(*W.WHEEL)) + 15.0)))):
            d = u3(p) - u3(e)
            h = tree.ray_cast(u3(e), d.normalized(), d.length - 1.5)
            if h[0] is not None:
                found.setdefault(("title", what, names[h[2]]), []).append(k)
    for k, v in found.items():
        print("NOTE", k, v[:14], len(v))
    print("NOTE clear checked")
