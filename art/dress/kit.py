"""The tools Vishu!'s wardrobe is made with (Blender 5.1, headless): smooth surfaces in the template body's space, fabrics, real cloth simulation
for the folds, the weights that tie a garment to the body, a studio to look at it in.

THE TEMPLATE BODY. One unit = one torso length (shoulder line to hip line). x to the viewer's right, z up, the viewer at -y. The game stretches this
space onto the joints the camera sees (Games/Dress/Scripts/OutfitBody.cs), so a garment only has to fit this one body:

    shoulders (+-0.40, 0, 0)    elbows / wrists along an arm 40 degrees out from hanging, 0.64 and 1.21 from the shoulder
    hips      (+-0.24, 0, -1)   knees (+-0.25, 0, -1.92)   ankles (+-0.25, 0, -2.85)
    head      its middle (0, 0, 0.47), the eyes 0.15 in front of it and 0.064 either side; the skull 0.15 wide each way, chin 0.26, top 0.68
"""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, noise

from ties import TIES

ARM = math.radians(40)              # the arms at rest: between hanging and raised, so neither bends a sleeve too far
SHOULDER, ELBOW, WRIST = 0.40, 0.64, 1.21
HEAD = Vector((0, 0, 0.47))


def arm_point(side, along, out=0.0, front=0.0):
    """A point on the resting arm: `along` from the shoulder, `out` away from the body, `front` toward the viewer."""
    d = Vector((side * math.sin(ARM), 0, -math.cos(ARM)))
    n = Vector((side * math.cos(ARM), 0, math.sin(ARM)))
    return Vector((side * SHOULDER, 0, 0)) + d * along + n * out + Vector((0, -front, 0))


def clamp(x, a=0.0, b=1.0):
    return max(a, min(b, x))


def ease(a, b, x):
    t = clamp((x - a) / (b - a))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def curve(stops, x):
    """A smooth line through (x, y) stops (monotone cubic: never overshoots)."""
    xs = [s[0] for s in stops]
    ys = [s[1] for s in stops]
    if x <= xs[0]:
        return ys[0]
    if x >= xs[-1]:
        return ys[-1]
    n = len(xs)
    d = [(ys[i + 1] - ys[i]) / (xs[i + 1] - xs[i]) for i in range(n - 1)]
    m = [d[0]] + [0 if d[i - 1] * d[i] <= 0 else 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]) for i in range(1, n - 1)] + [d[-1]]
    i = max(k for k in range(n - 1) if xs[k] <= x)
    h = xs[i + 1] - xs[i]
    t = (x - xs[i]) / h
    return (ys[i] * (1 + 2 * t) * (1 - t) ** 2 + m[i] * h * t * (1 - t) ** 2 + ys[i + 1] * t * t * (3 - 2 * t) - m[i + 1] * h * t * t * (1 - t))


# ------------------------------------------------------------------------------------------------ the body's shape

# (z, half width, half depth, how far the middle sits behind the joints' plane)
TORSO = [(0.34, 0.082, 0.085, 0.015), (0.20, 0.085, 0.087, 0.01), (0.125, 0.120, 0.102, 0.01), (0.085, 0.245, 0.118, 0.01), (0.035, 0.360, 0.132, 0.005),
         (-0.06, 0.405, 0.155, 0.0), (-0.15, 0.385, 0.176, -0.005), (-0.25, 0.350, 0.188, -0.008), (-0.36, 0.322, 0.188, -0.01), (-0.50, 0.292, 0.172, -0.005),
         (-0.66, 0.274, 0.163, 0.0), (-0.82, 0.300, 0.18, 0.005), (-1.0, 0.345, 0.205, 0.012), (-1.14, 0.352, 0.205, 0.012), (-1.30, 0.33, 0.18, 0.01)]


def torso(z):
    """(half width, half depth, middle's y) of the body at height z."""
    s = [(-a, b, c, d) for a, b, c, d in TORSO]
    return tuple(curve([(q[0], q[k]) for q in s], -z) for k in (1, 2, 3))


def round_at(z, a, ease_w=0.0, ease_d=None, square=2.3):
    """A point on the body's skin at height z in the direction a (0 = behind, half a turn = the front), `ease` away from it."""
    w, d, y = torso(z)
    w += ease_w
    d += ease_w if ease_d is None else ease_d
    c, s = math.sin(a), math.cos(a)
    k = 2.0 / square
    return Vector((math.copysign(abs(c) ** k, c) * w * -1, math.copysign(abs(s) ** k, s) * d + y, z))


_ARC = None


def down_the_side(z0, z1, v):
    """The height v of the way from z0 to z1 measured along the body's side, so the shoulders get their share of the cloth."""
    global _ARC
    if _ARC is None:
        zs = np.linspace(0.34, -1.6, 400)
        w = np.array([torso(z)[0] for z in zs])
        _ARC = (zs, np.concatenate([[0], np.cumsum(np.hypot(np.diff(zs), np.diff(w)))]))
    zs, s = _ARC
    a, b = np.interp(-z0, -zs, s), np.interp(-z1, -zs, s)
    return float(np.interp(a + (b - a) * v, s, zs))


# ------------------------------------------------------------------------------------------------ materials

MATS = {}


def srgb(h):
    h = h.lstrip("#")
    v = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92 for c in v)


def material(name, colour="#D6D6D6", tint=False, rough=0.8, sheen=0.0, metal=0.0, bump=None, coat=0.0, alpha=1.0, spec=0.5, aniso=0.0, second=None):
    """A stuff. `tint`: takes the colour the player chose (its Base Color is then a grey: how light the cloth is). `bump`: ("weave" | "knit" |
    "sequins" | "strands" | "fleece" | "scales" | "straw" | "glitter", size, depth): a texture too fine to model, along the surface's own
    directions. Everything here is an ordinary Principled material: change it by hand in the .blend as you like."""
    if name in MATS and MATS[name].name in bpy.data.materials:
        return MATS[name]
    m = bpy.data.materials.new(name)
    MATS[name] = m
    m.use_nodes = True
    m["tint"] = 1 if tint else 0
    nt = m.node_tree
    p = nt.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*srgb(colour), 1)
    p.inputs["Roughness"].default_value = rough
    p.inputs["Metallic"].default_value = metal
    p.inputs["Specular IOR Level"].default_value = spec
    p.inputs["Sheen Weight"].default_value = sheen
    p.inputs["Sheen Roughness"].default_value = 0.4
    p.inputs["Coat Weight"].default_value = coat
    p.inputs["Coat Roughness"].default_value = 0.12
    p.inputs["Anisotropic"].default_value = aniso
    p.inputs["Alpha"].default_value = alpha
    m.diffuse_color = (*srgb(colour), 1)
    if bump:
        kind, size, depth = bump
        uv = nt.nodes.new("ShaderNodeUVMap")
        uv.uv_map = "size"                              # laid out in torso lengths: a stitch is as big on a sleeve as on the body
        mp = nt.nodes.new("ShaderNodeMapping")
        nt.links.new(uv.outputs[0], mp.inputs[0])
        b = nt.nodes.new("ShaderNodeBump")
        b.inputs["Strength"].default_value = depth
        b.inputs["Distance"].default_value = size * 0.4
        mp.inputs["Scale"].default_value = (1 / size, 1 / size, 1)
        out = None
        if kind == "weave":
            w = nt.nodes.new("ShaderNodeTexNoise")
            w.inputs["Scale"].default_value = 1.0
            w.inputs["Detail"].default_value = 3
            out = w.outputs[0]
        elif kind == "knit":
            # columns of V stitches
            sep = nt.nodes.new("ShaderNodeSeparateXYZ")
            nt.links.new(mp.outputs[0], sep.inputs[0])
            out = _math(nt, "knit", sep)
        elif kind in ("sequins", "scales", "glitter"):
            v = nt.nodes.new("ShaderNodeTexVoronoi")
            v.inputs["Scale"].default_value = 1.0
            v.inputs["Randomness"].default_value = {"sequins": 0.25, "scales": 0.0, "glitter": 1.0}[kind]
            nt.links.new(mp.outputs[0], v.inputs["Vector"])
            if kind == "scales":
                sep = nt.nodes.new("ShaderNodeSeparateXYZ")
                nt.links.new(mp.outputs[0], sep.inputs[0])
                out = _math(nt, "scales", sep)
            else:
                # every sequin its own tilt: a flat disc facing a little its own way catches the light by itself
                n = nt.nodes.new("ShaderNodeNormalMap")
                n.space = "TANGENT"
                n.uv_map = "size"
                mix = nt.nodes.new("ShaderNodeMix")
                mix.data_type = "RGBA"
                mix.inputs["Factor"].default_value = depth
                mix.inputs["A"].default_value = (0.5, 0.5, 1, 1)
                nt.links.new(v.outputs["Color"], mix.inputs["B"])
                nt.links.new(mix.outputs["Result"], n.inputs["Color"])
                nt.links.new(n.outputs[0], b.inputs["Normal"])
                out = v.outputs["Distance"]
                b.invert = True
                b.inputs["Strength"].default_value = 0.25
        elif kind == "strands":
            mp.inputs["Scale"].default_value = (1 / size, 0.9, 1)      # long along the hair, fine across it
            w = nt.nodes.new("ShaderNodeTexNoise")
            w.inputs["Scale"].default_value = 1.0
            w.inputs["Detail"].default_value = 4
            nt.links.new(mp.outputs[0], w.inputs["Vector"])
            out = w.outputs[0]
        elif kind == "fleece":
            w = nt.nodes.new("ShaderNodeTexVoronoi")
            w.feature = "SMOOTH_F1"
            w.inputs["Scale"].default_value = 1.0
            nt.links.new(mp.outputs[0], w.inputs["Vector"])
            out = w.outputs["Distance"]
            b.invert = True
        elif kind == "straw":
            sep = nt.nodes.new("ShaderNodeSeparateXYZ")
            nt.links.new(mp.outputs[0], sep.inputs[0])
            out = _math(nt, "straw", sep)
        if kind == "weave":
            nt.links.new(mp.outputs[0], w.inputs["Vector"])
        nt.links.new(out, b.inputs["Height"])
        nt.links.new(b.outputs[0], p.inputs["Normal"])
    if second:                                          # a print: (kind, colour, size)
        _print(nt, p, *second)
    return m


def _math(nt, kind, sep):
    """Little patterns worked out from the surface's own coordinates."""
    def op(o, a, b=None, c=None):
        n = nt.nodes.new("ShaderNodeMath")
        n.operation = o
        for i, v in enumerate((a, b, c)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                nt.links.new(v, n.inputs[i])
        return n.outputs[0]
    x, y = sep.outputs[0], sep.outputs[1]
    if kind == "knit":
        fx = op("ABSOLUTE", op("SUBTRACT", op("FRACT", x), 0.5))                  # 0 in the column's middle, 0.5 at its sides
        fy = op("FRACT", op("ADD", op("MULTIPLY", y, 1.25), op("MULTIPLY", fx, 1.3)))
        ridge = op("SUBTRACT", 1.0, op("ABSOLUTE", op("SUBTRACT", op("MULTIPLY", fy, 2.0), 1.0)))
        side = op("SUBTRACT", 1.0, op("POWER", op("ABSOLUTE", op("SUBTRACT", op("MULTIPLY", fx, 4.0), 1.0)), 2.0))
        return op("MULTIPLY", op("POWER", ridge, 0.5), side)
    if kind == "scales":
        row = op("FLOOR", op("MULTIPLY", y, 1.3))
        sx = op("SUBTRACT", op("FRACT", op("ADD", x, op("MULTIPLY", op("MODULO", row, 2.0), 0.5))), 0.5)
        sy = op("FRACT", op("MULTIPLY", y, 1.3))
        r = op("SQRT", op("ADD", op("MULTIPLY", op("MULTIPLY", sx, sx), 3.6), op("MULTIPLY", op("SUBTRACT", 1.0, sy), op("SUBTRACT", 1.0, sy))))
        return op("SUBTRACT", 1.0, op("POWER", r, 3.0), None)
    if kind == "straw":
        a = op("ABSOLUTE", op("SUBTRACT", op("FRACT", y), 0.5))
        b = op("ABSOLUTE", op("SUBTRACT", op("FRACT", op("ADD", op("MULTIPLY", x, 0.7), op("MULTIPLY", op("FLOOR", y), 0.5))), 0.5))
        return op("SUBTRACT", 1.0, op("ADD", op("MULTIPLY", a, 1.2), op("MULTIPLY", b, 0.6)))
    raise KeyError(kind)


def _print(nt, p, kind, colour, size):
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "size"
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1 / size, 1 / size, 1)
    nt.links.new(uv.outputs[0], mp.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "EASE"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    base = p.inputs["Base Color"].default_value[:]
    mix.inputs["A"].default_value = base
    mix.inputs["B"].default_value = (*srgb(colour), 1)
    v = nt.nodes.new("ShaderNodeTexVoronoi")
    v.inputs["Scale"].default_value = 1
    v.inputs["Randomness"].default_value = 0 if kind == "dots" else 0.6
    nt.links.new(mp.outputs[0], v.inputs["Vector"])
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = 0.24, 0.27
    ramp.color_ramp.elements[0].color, ramp.color_ramp.elements[1].color = (1, 1, 1, 1), (0, 0, 0, 1)
    nt.links.new(v.outputs["Distance"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], mix.inputs["Factor"])
    nt.links.new(mix.outputs["Result"], p.inputs["Base Color"])


# ------------------------------------------------------------------------------------------------ building

class Piece:
    """One thing the game draws at one depth of the picture: any number of surfaces in one object. `ties` says how it follows the body
    (ties.py's names); `layer` when it's drawn: back, bottom, top, sleeve, hair, head, face, hand, doll."""

    def __init__(self, name, ties, layer):
        self.name, self.ties, self.layer = name, ties, layer
        self.v, self.f, self.uv, self.m, self.t = [], [], [], [], []
        self.tie = ties                 # the next surfaces' (change it on the way: a sleeve on a coat)
        self.mats = []
        self.x = 0.0                    # where the next surface's patch goes on the flat layout

    def slot(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def grid(self, fn, nu, nv, mat, closed=True, flip=False, cap0=None, cap1=None, skip=None, tag=None):
        """A surface: fn(u, v) for u, v in 0..1, nu quads round (closed: the last meets the first) and nv along. v runs from the top down on
        clothes. cap0 / cap1: "flat" closes that end, "in" turns the hem in (a cloth's thickness)."""
        cols = nu if closed else nu + 1
        P = np.array([[fn(i / nu, j / nv) for i in range(cols)] for j in range(nv + 1)], float)
        if cap1 == "in" or cap0 == "in":
            rows = [r for r in P]
            for end, on in ((0, cap0 == "in"), (-1, cap1 == "in")):
                if not on:
                    continue
                c = rows[end].mean(0)
                edge = rows[end]
                inward = (c - edge)
                inward[:, 2] = 0
                n = np.linalg.norm(inward, axis=1, keepdims=True) + 1e-9
                back = rows[1 if end == 0 else -2]
                up = back - edge
                fold = edge + inward / n * 0.012 + up * 0.15
                deep = edge + inward / n * 0.016 + up / (np.linalg.norm(up, axis=1, keepdims=True) + 1e-9) * 0.05
                rows = [deep, fold] + rows if end == 0 else rows + [fold, deep]
            P = np.array(rows)
        nr = len(P)
        # the flat layout, as the cloth would lie: widths and heights measured on the surface
        ring = np.concatenate([P, P[:, :1]], 1) if closed else P
        du = np.linalg.norm(np.diff(ring, axis=1), axis=2)
        dv = np.linalg.norm(np.diff(P, axis=0), axis=2)
        W = float(du.sum(1).max())
        hs = np.concatenate([[0], np.cumsum(dv.mean(1))])
        us = np.concatenate([[0], np.cumsum(du.mean(0))])
        us = us / max(us[-1], 1e-9) * W
        base = len(self.v)
        self.v += [Vector(p) for row in P for p in row]
        s = self.slot(mat)
        for j in range(nr - 1):
            for i in range(nu):
                if skip and skip((i + 0.5) / nu, (j + 0.5) / (nr - 1)):
                    continue
                a, b = base + j * cols + i, base + j * cols + (i + 1) % cols
                c, d = b + cols, a + cols
                q = [a, d, c, b]
                t = [(us[i], -hs[j]), (us[i], -hs[j + 1]), (us[i + 1], -hs[j + 1]), (us[i + 1], -hs[j])]
                if flip:
                    q, t = q[::-1], t[::-1]
                self.f.append(q)
                self.uv.append([(self.x + p[0], p[1]) for p in t])
                self.m.append(s)
        self.x += W + 0.05
        self._tag()
        for row, on in ((0, cap0 == "flat"), (nr - 1, cap1 == "flat")):
            if on:
                self._cap(base + row * cols, cols, s, (row == 0) != flip)
        return base, len(self.v)

    def _cap(self, start, n, s, first):
        ring = [self.v[start + i] for i in range(n)]
        c = sum(ring, Vector()) / n
        k = len(self.v)
        self.v.append(c)
        r = max((p - c).length for p in ring)
        for i in range(n):
            a, b = start + i, start + (i + 1) % n
            A, B = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            q = [k, a, b] if first else [k, b, a]
            t = [(0, 0), (math.cos(A) * r, math.sin(A) * r), (math.cos(B) * r, math.sin(B) * r)]
            if not first:
                t = [t[0], t[2], t[1]]
            self.f.append(q)
            self.uv.append([(self.x + r + p[0], -r + p[1]) for p in t])
            self.m.append(s)
        self.x += 2 * r + 0.05
        self._tag()

    def _tag(self):
        self.t += [self.tie] * (len(self.v) - len(self.t))

    def tube(self, path, radius, mat, around=10, caps=True, squash=1.0, up=None, closed=False, twist=0.0):
        """A round thing along a path. radius: a number, a list or a function of 0..1; squash: thickness / width."""
        path = [Vector(p) for p in path]
        n = len(path)
        rad = radius if callable(radius) else (lambda t: radius[min(n - 1, int(round(t * (n - 1))))]) if isinstance(radius, (list, tuple)) else (lambda t: radius)
        frames = []
        prev = None
        for i, p in enumerate(path):
            a, b = path[(i - 1) % n if closed else max(0, i - 1)], path[(i + 1) % n if closed else min(n - 1, i + 1)]
            d = (b - a).normalized()
            if prev is None:
                ref = Vector(up) if up else (Vector((0, -1, 0)) if abs(d.y) < 0.9 else Vector((0, 0, 1)))
            else:
                ref = prev if up is None else Vector(up)
            side = d.cross(ref).normalized()
            nrm = side.cross(d).normalized()
            prev = nrm
            frames.append((p, side, nrm))

        def at(u, v):
            i = min(n - 1, int(round(v * (n if closed else n - 1)))) if not closed else int(round(v * n)) % n
            p, side, nrm = frames[i]
            r = rad(i / max(1, n - 1))
            a = 2 * math.pi * u + twist * i / max(1, n - 1)
            return p + side * (math.cos(a) * r) + nrm * (math.sin(a) * r * squash)
        cap = "flat" if caps and not closed else None
        return self.grid(at, around, n if closed else n - 1, mat, closed=True, cap0=cap, cap1=cap)

    def ball(self, at, r, mat, around=14, along=8, turn=None, shape=None):
        r = Vector((r, r, r)) if isinstance(r, (int, float)) else Vector(r)
        at = Vector(at)
        turn = turn or Matrix.Identity(3)

        def fn(u, v):
            a, b = 2 * math.pi * u, math.pi * clamp(v, 0.012, 0.988)
            d = Vector((-math.sin(a) * math.sin(b), math.cos(a) * math.sin(b), math.cos(b)))
            p = Vector((d.x * r.x, d.y * r.y, d.z * r.z))
            if shape:
                p = shape(d, p)
            return at + turn @ p
        return self.grid(fn, around, along, mat, cap0="flat", cap1="flat")

    def plate(self, outline, mat, thick=0.012, at=None, turn=None, puff=0.0, back=True, rings=3):
        """A flat shape with a soft rim: outline is a list of (x, z) going round; it faces the viewer (-y)."""
        at = Vector(at or (0, 0, 0))
        turn = turn or Matrix.Identity(3)
        pts = [Vector((p[0], 0, p[1])) for p in outline]
        c = sum(pts, Vector()) / len(pts)
        area = sum(pts[i].x * pts[(i + 1) % len(pts)].z - pts[(i + 1) % len(pts)].x * pts[i].z for i in range(len(pts)))
        if area > 0:
            pts = pts[::-1]
        n = len(pts)

        def fn(u, v):
            p = pts[int(round(u * n)) % n]
            # from the back's rim over the edge to the front's middle
            if v <= 0.0001 and back:
                q, y = c.lerp(p, 0.96), thick * 0.5
            else:
                t = v
                k = 1 - max(0.0, (t - 0.34) / 0.66) ** 1.4 * 0.985
                q = c.lerp(p, k if t > 0.34 else 1.0)
                y = lerp(thick * 0.25, -thick * 0.5, clamp(t / 0.34)) - puff * math.sqrt(max(0, 1 - k * k))
            return at + turn @ Vector((q.x, y, q.z))
        self.grid(fn, n, 2 + rings, mat, cap1="flat", cap0="flat" if back else None)

    # -------------------------------------------------------------------------------------------- the object

    def mirrored(self, first=0):
        """The other side too: everything made since vertex `first` again, mirrored in x."""
        nv, nf = len(self.v), len(self.f)
        k = nv - first
        self.v += [Vector((-p.x, p.y, p.z)) for p in self.v[first:nv]]
        self.t += self.t[first:nv]
        for i in range(nf):
            if min(self.f[i]) >= first:
                self.f.append([q + k for q in self.f[i]][::-1])
                self.uv.append(self.uv[i][::-1])          # the same patch of the picture: a mirrored twin costs no texture
                self.m.append(self.m[i])

    def finish(self, smooth=True, sharp=None):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        for m in self.mats:
            me.materials.append(m)
        for layer in ("atlas", "size"):
            L = me.uv_layers.new(name=layer)
            for poly, t in zip(me.polygons, self.uv):
                for li, uv in zip(poly.loop_indices, t):
                    L.data[li].uv = uv
        for poly, mi in zip(me.polygons, self.m):
            poly.material_index = mi
            poly.use_smooth = smooth
        names = list(TIES)
        me.attributes.new("tie", "INT", "POINT").data.foreach_set("value", [names.index(t) for t in self.t])
        me.update()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob["item"] = self.name.split(".")[0]
        ob["layer"] = self.layer
        ob["ties"] = self.ties
        if sharp is not None:
            with bpy.context.temp_override(object=ob, selected_editable_objects=[ob], active_object=ob):
                bpy.ops.object.shade_smooth_by_angle(angle=math.radians(sharp))
        return ob


def right_way_out(ob, sheets=True):
    """Turns every patch its right side out: closed ones and tubes away from their own middle, open two-sided petals away from the middle of
    the whole (only that side of them is painted with the light)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.faces.ensure_lookup_table()
    size = sum(f.calc_area() for f in bm.faces) or 1
    middle = sum((f.calc_center_median() * f.calc_area() for f in bm.faces), Vector()) / size
    seen, turn = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        seen.add(f.index)
        todo, patch = [f], []
        while todo:
            g = todo.pop()
            patch.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        todo.append(h)
        rim = any(len(e.link_faces) == 1 for g in patch for e in g.edges)
        own = sum((g.calc_center_median() * g.calc_area() for g in patch), Vector()) / max(1e-9, sum(g.calc_area() for g in patch))
        if rim and ob.get("shows"):             # a patch of the doll's face looks at the viewer
            out = -sum(g.calc_area() * g.normal.y for g in patch)
        elif rim and ob.get("both", 0):
            if not sheets or ob.get("sheets") != "petals":
                continue
            out = sum(g.calc_area() * g.normal.dot(own - middle) for g in patch)
        else:
            out = sum(g.calc_area() * g.normal.dot(g.calc_center_median() - own) for g in patch)
        if out < 0:
            turn += patch
    for g in turn:
        g.normal_flip()
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return len(turn)


def bind(ob):
    """Ties the finished garment to the body: every corner's bones, as vertex groups (paint them by hand if you like)."""
    names = list(TIES)
    tie = [0] * len(ob.data.vertices)
    ob.data.attributes["tie"].data.foreach_get("value", tie)
    ob.vertex_groups.clear()
    groups = {}
    for v, t in zip(ob.data.vertices, tie):
        for bone, w in TIES[names[t]](v.co).items():
            if abs(w) > 0.002:
                if bone not in groups:
                    groups[bone] = ob.vertex_groups.new(name=bone)
                groups[bone].add([v.index], max(0.0, min(1.0, w)), "REPLACE")
    # (a skirt's line goes on past the knees: weights over 1 don't fit a vertex group, export.py works skirts, tails and capes out again)
    return ob


def displace(ob, fn):
    """Moves every corner: fn(place, normal) -> new place."""
    me = ob.data
    ns = [v.normal.copy() for v in me.vertices]
    for v, n in zip(me.vertices, ns):
        v.co = fn(v.co.copy(), n)
    me.update()


def wrinkle(ob, size=0.12, depth=0.006, where=None, seed=0, squeeze=(1, 1, 1)):
    """Soft creases: a smooth noise along the normal, stronger where `where(place)` says."""
    off = Vector((seed * 7.3, seed * 3.1, seed * 5.7))
    s = Vector(squeeze)

    def f(p, n):
        q = Vector((p.x * s.x, p.y * s.y, p.z * s.z)) / size + off
        k = noise.noise(q) * 0.7 + noise.noise(q * 2.1) * 0.3
        w = where(p) if where else 1.0
        return p + n * (k * depth * w)
    displace(ob, f)


def drape(ob, body, frames=70, pin=None, stiff=0.6, bend=0.3, mass=0.25, air=1.2, gravity=1.0, shrink=0.0, gap=0.010, quality=8, self_hit=False, pressure=0.0):
    """Lets the cloth fall: Blender's own cloth simulation over the body, then keeps what came out. pin(place) -> 0..1 how firmly a corner is held."""
    scene = bpy.context.scene
    if pin:
        g = ob.vertex_groups.new(name="pin")
        for v in ob.data.vertices:
            w = clamp(pin(v.co))
            if w > 0:
                g.add([v.index], w, "REPLACE")
    # a torso length is half a metre: the simulation is told the size it would really have... in a space twice as big gravity is twice as strong
    scene.gravity = (0, 0, -9.81 * 2 * gravity)
    mod = ob.modifiers.new("Cloth", "CLOTH")
    c = mod.settings
    c.quality = quality
    c.mass = mass
    c.air_damping = air
    c.tension_stiffness = c.compression_stiffness = 15 * stiff + 3
    c.shear_stiffness = 5 * stiff + 1
    c.bending_stiffness = bend
    c.tension_damping = c.compression_damping = c.shear_damping = 5
    c.bending_damping = 0.5
    c.shrink_min = shrink
    if pressure:
        c.use_pressure = True
        c.uniform_pressure_force = pressure
    if pin:
        c.vertex_group_mass = "pin"
        c.pin_stiffness = 1.0
    k = mod.collision_settings
    k.collision_quality = 4
    k.distance_min = gap
    k.use_self_collision = self_hit
    k.self_distance_min = gap
    for b in body:
        if not any(m.type == "COLLISION" for m in b.modifiers):
            b.modifiers.new("Collision", "COLLISION")
        b.collision.thickness_outer = 0.008
        b.collision.cloth_friction = 6
    mod.point_cache.frame_start, mod.point_cache.frame_end = 1, frames
    for f in range(1, frames + 1):
        scene.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    co = np.empty(len(ob.data.vertices) * 3, np.float32)
    ev.data.vertices.foreach_get("co", co)
    ob.modifiers.remove(mod)
    ob.data.vertices.foreach_set("co", co)
    ob.data.update()
    if pin:
        ob.vertex_groups.remove(ob.vertex_groups["pin"])
    scene.frame_set(1)


def relax(ob, times=2, much=0.5, keep=None):
    """Smooths what the simulation left rough (Blender's smooth, along the mesh)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    vs = [v for v in bm.verts if not v.is_boundary and (keep is None or not keep(v.co))]
    for _ in range(times):
        bmesh.ops.smooth_vert(bm, verts=vs, factor=much, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


# ------------------------------------------------------------------------------------------------ looking at it

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()


def studio(samples=48, bake=False):
    """The light everything is painted with: a wide soft light from the front, high and to the left, a paler one from the right, a bright room."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = kind
            prefs.get_devices()
            for d in prefs.devices:
                d.use = d.type == kind
            scene.cycles.device = "GPU"
            break
        except TypeError:
            continue
    scene.cycles.samples = samples
    scene.cycles.use_denoising = not bake
    scene.cycles.max_bounces = 5
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    w = bpy.data.worlds.new("Room")
    scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    tc, sep, ramp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    m = nt.nodes.new("ShaderNodeMath")
    m.operation = "MULTIPLY_ADD"
    m.inputs[1].default_value = m.inputs[2].default_value = 0.5
    nt.links.new(sep.outputs[2], m.inputs[0])
    nt.links.new(m.outputs[0], ramp.inputs[0])
    e = ramp.color_ramp.elements
    e[0].position, e[0].color = 0.0, (0.42, 0.36, 0.36, 1)
    e[1].position, e[1].color = 1.0, (0.95, 0.97, 1.0, 1)
    mid = ramp.color_ramp.elements.new(0.5)
    mid.color = (0.62, 0.60, 0.62, 1)
    nt.links.new(ramp.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = 0.62

    def area(name, at, size, power, colour, to=(0, 0, -0.8)):
        L = bpy.data.lights.new(name, "AREA")
        L.shape, L.size, L.energy, L.color = "DISK", size, power, colour
        o = bpy.data.objects.new(name, L)
        o.location = at
        o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(o)
        return o
    area("Key", (-3.0, -4.6, 3.6), 2.2, 330, (1.0, 0.97, 0.93))
    area("Fill", (4.2, -3.4, 0.6), 3.0, 70, (0.93, 0.95, 1.0))
    area("Behind", (1.6, 5.0, 3.0), 2.6, 190, (1.0, 0.97, 0.95))


def camera(at=(0, -8, -1.05), height=4.6, w=560, h=840, turn=0.0):
    scene = bpy.context.scene
    cam = bpy.data.objects.get("Look") or bpy.data.objects.new("Look", bpy.data.cameras.new("Look"))
    if cam.name not in scene.collection.objects:
        scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = height * max(1.0, w / h)
    r = Matrix.Rotation(turn, 4, "Z")
    cam.location = r @ Vector((at[0], at[1], 0)) + Vector((0, 0, at[2]))
    cam.rotation_euler = (math.radians(90), 0, turn)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = w, h
    return cam


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.context.scene.render.film_transparent = False
    bpy.ops.render.render(write_still=True)
