"""Building blocks for Vrapo!'s models (2026-12-23; inside Blender 5.1, headless). Everything is written in UNITY coordinates (x right, y up,
z ahead, metres; U() turns them into Blender's) and made the way a modeller would: clean quads (Dino and the obstacles as low cages with a live
Subdivision modifier), every part closed and set into the one it grows from, its origin on the ground, scale 1.

The look is in the paint: a soft gradient over every part (dark teal under a crown to lime on top of it), kept in the corners as the colour
attribute "Paint" (alpha: how much the wind moves it), so art/vrapo/vrapo.blend can be opened, reshaped and repainted by hand (README.md). Small
things of one colour have a plain material instead."""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.noise import noise

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Runner", "Art")
PREVIEWS = os.path.join(HERE, "previews")

# the plain colours, by what they are (a material each). The word says how it shines: see GLOSS
COLOURS = {
    "Dino Skin": "#93EC83", "Dino Belly": "#FFF2C6", "Dino Plate": "#FFFFFF", "Dino Claw": "#FFF1D6", "Dino Eye White": "#FFFFFF", "Dino Eye": "#1B1730", "Dino Glint": "#FFFFFF",
    "Dino Mouth": "#3A1E2C", "Dino Tongue": "#FF7A8A", "Dino Line": "#1F6A4C", "Dino Blush": "#FF8F86", "Dino Scarf": "#FF5148",
    "Painted": "#FFFFFF", "Horn": "#FFF1D6", "Beast Eye": "#1B1730", "Beast Eye White": "#FFFFFF", "Beast Blush": "#FF9C94", "Beast Line": "#3D3566",
    "Egg Teal": "#2EC4B6", "Egg Coral": "#FF6B5A", "Flag Coral": "#FF5A4E", "Flag Sun": "#FFC93C", "Flag Sky": "#3FB2F0", "Rope": "#E9C48C",
    "Petal White": "#FFFDF6", "Petal Pink": "#FF8DB8", "Petal Sun": "#FFD33E", "Petal Coral": "#FF7A5E", "Petal Lilac": "#B79BFF", "Petal Heart": "#FFC22E", "Berry": "#F0436A",
    "Cap Spot": "#FFF6E4", "Lava": "#FF7A33",
}
# the painted ones: dark and cool below, light and warm above (the old valley's own colours, their darkest a little lifted: nothing goes black)
RAMPS = {
    "leaf": [(0.0, "#237058"), (0.34, "#319358"), (0.68, "#62BC4E"), (1.0, "#BCE263")],
    "dark": [(0.0, "#24695D"), (0.45, "#328858"), (0.8, "#55AA52"), (1.0, "#9AD062")],
    "fern": [(0.0, "#1C6250"), (0.45, "#2F8F52"), (1.0, "#96D25E")],
    "palm": [(0.0, "#22704B"), (0.5, "#52A54A"), (1.0, "#B4DE5E")],
    "grass": [(0.0, "#2B7449"), (0.35, "#4BA04E"), (0.75, "#8ACB58"), (1.0, "#C6E672")],
    "far": [(0.0, "#327C6A"), (0.4, "#45A066"), (0.8, "#7CC265"), (1.0, "#B4DB76")],
    "bark": [(0.0, "#5B3A30"), (0.35, "#80533A"), (1.0, "#AB7648")],
    "palmbark": [(0.0, "#7A4E35"), (0.5, "#A66F45"), (1.0, "#C48D58")],
    "cycad": [(0.0, "#8E4B36"), (0.5, "#BC6A42"), (1.0, "#DB9152")],
    "rock": [(0.0, "#7F706C"), (0.45, "#B3A293"), (1.0, "#EFE2CD")],
    "sand": [(0.0, "#A9684A"), (0.5, "#DC9A68"), (1.0, "#F7CE9F")],
    "blue": [(0.0, "#C9E6FF"), (0.30, "#A8D2F8"), (0.45, "#86C0F1"), (1.0, "#6FB0EC")],
    "violet": [(0.0, "#6F5FC9"), (0.45, "#8E7DEB"), (1.0, "#AD9CFA")],
}
GLOSS = {"White": 0.35, "Eye": 0.9, "Skin": 0.22, "Plate": 0.30, "Claw": 0.35, "Scarf": 0.10, "Tongue": 0.4}
GLOW = {"Glint": 1.0, "Lava": 0.75}


def U(p):
    return Vector((-p[0], -p[2], p[1]))


def back(v):
    return Vector((-v.x, v.z, -v.y))


def lin(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def srgb(v):
    v = max(0.0, min(1.0, v))
    return v * 12.92 if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055


def rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def mix(a, b, t):
    a, b = rgb(a) if isinstance(a, str) else a, rgb(b) if isinstance(b, str) else b
    t = max(0.0, min(1.0, t))
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def ramp(stops, t):
    stops = RAMPS[stops] if isinstance(stops, str) else stops
    t = max(0.0, min(1.0, t))
    for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
        if t <= t1:
            return mix(c0, c1, (t - t0) / max(1e-6, t1 - t0))
    return rgb(stops[-1][1])


def spot(p, freq=1.0, seed=0.0):
    """Soft patches, -1 .. 1."""
    return noise(Vector(p) * freq + Vector((seed * 1.7, seed * 2.9, seed * 0.3)))


def material(name, painted=False):
    """One of the plain colours; painted: times the corners' own paint."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    c = (*[lin(v) for v in rgb(COLOURS[name])], 1.0)
    m.diffuse_color = c
    n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
    n.inputs["Base Color"].default_value = c
    n.inputs["Roughness"].default_value = 0.6
    if painted:
        a = m.node_tree.nodes.new("ShaderNodeVertexColor")
        a.layer_name = "Paint"
        x = m.node_tree.nodes.new("ShaderNodeMix")
        x.data_type, x.blend_type = "RGBA", "MULTIPLY"
        x.inputs["Factor"].default_value = 1.0
        for q in x.inputs:
            if q.type == "RGBA" and q.name == "B":
                q.default_value = c
        m.node_tree.links.new(a.outputs[0], next(q for q in x.inputs if q.type == "RGBA" and q.name == "A"))
        m.node_tree.links.new(next(q for q in x.outputs if q.type == "RGBA"), n.inputs["Base Color"])
    return m


def over(name, rule):
    """A paint that shows as the rule's colours on that material."""
    own = [lin(v) for v in rgb(COLOURS[name])]
    return lambda p, n, i, j: tuple(srgb(min(1.0, lin(v) / max(0.02, o))) for v, o in zip(rule(p, n, i, j), own))


def is_painted(m):
    n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None) if m and m.node_tree else None
    return bool(n and n.inputs["Base Color"].is_linked)


def colour_of(m):
    """A material's own colour (of a painted one: what its paint is multiplied with)."""
    n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None) if m and m.node_tree else None
    if n and n.inputs["Base Color"].is_linked:
        x = n.inputs["Base Color"].links[0].from_node
        return tuple(next(q for q in x.inputs if q.type == "RGBA" and q.name == "B").default_value[:3]) if x.type == "MIX" else (1.0, 1.0, 1.0)
    return tuple((n.inputs["Base Color"].default_value if n else m.diffuse_color)[:3])


def paints(me):
    """Every corner's paint (linear r, g, b, sway), or None."""
    a = me.color_attributes.get("Paint")
    if a is None:
        return None
    import numpy as np
    d = np.empty(len(a.data) * 4, np.float32)
    a.data.foreach_get("color", d)
    d = d.reshape(-1, 4)
    if a.domain == "CORNER":
        return d
    v = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", v)
    return d[v]


def by_word(table, name, default=0.0):
    return next((v for w, v in table.items() if w in name.split(" ")), default)


def upward(stops, y0, y1, seed=0.0, wobble=0.10, freq=0.9):
    """A ramp by height, nudged by soft patches."""
    return lambda p, n, i, j: ramp(stops, (p.y - y0) / max(1e-6, y1 - y0) + wobble * spot(p, freq, seed))


class Cage:
    """One object being made: quads, a material a face."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []
        self.crease = self.bm.edges.layers.float.new("crease_edge")
        self.tags = []          # (faces, tag): what they hang on (Dino's bones)
        self.bm.verts.layers.int.new("part")
        self.bm.verts.layers.float_color.new("Paint")
        self.layer, self.col = self.bm.verts.layers.int["part"], self.bm.verts.layers.float_color["Paint"]      # (a new layer moves the others)
        self.paint = []         # (vertex, its colour's rule, its sway's, its row, its column)
        self.painted = set()

    def slot(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def rows(self, rows, mat="Painted", around=True, cap0=True, cap1=True, out=None, tag=None, paint=None, sway=0.0):
        """A surface through rows of Unity points. A row of one point closes it. mat: a name or a function (row, column). paint: a rule
        (place, normal, row, column) -> sRGB, or a ramp's (name, y0, y1); sway: a number or the same kind of rule."""
        self.tags.append(tag)
        t = len(self.tags)
        vs = [[self.bm.verts.new(U(p)) for p in r] for r in rows]
        for r in vs:
            for v in r:
                v[self.layer] = t
        if paint is not None:
            if isinstance(paint, tuple):
                paint = upward(*paint)
        self.paint += [(v, paint, sway, i, j) for i, r in enumerate(vs) for j, v in enumerate(r)]
        n = max(len(r) for r in vs)
        cols = n if around else n - 1
        pick = mat if callable(mat) else (lambda i, j: mat)
        faces = []
        for i in range(len(vs) - 1):
            a, b = vs[i], vs[i + 1]
            for j in range(cols):
                k = (j + 1) % n
                q = [a[j % len(a)], a[k % len(a)], b[k % len(b)], b[j % len(b)]]
                use = []
                for v in q:
                    if v not in use:
                        use.append(v)
                if len(use) < 3:
                    continue
                f = self.bm.faces.new(use)
                f.material_index = self.slot(pick(i, j))
                if paint is not None:
                    self.painted.add(pick(i, j))
                f.smooth = True
                faces.append(f)
        if isinstance(cap1, list):      # (an end of several faces: which columns, which material)
            for q, m in cap1:
                f = self.bm.faces.new([vs[-1][j] for j in q])
                f.material_index = self.slot(m)
                f.smooth = True
                faces.append(f)
        for on, r, i in ((cap0, vs[0], 0), (cap1 is True, vs[-1], len(vs) - 2)):
            if on and len(r) > 2 and around:
                f = self.bm.faces.new(r if r is vs[-1] else r[::-1])
                f.material_index = self.slot(pick(i, 0))
                f.smooth = True
                faces.append(f)
        self.outward(faces, out)
        return faces

    def outward(self, faces, out=None):
        """All of them turned so that they face away from their own middle (or a Unity point, or along a function)."""
        for f in faces:
            f.normal_update()
        if out is None:
            c = sum((f.calc_center_median() for f in faces), Vector()) / len(faces)
            # (a bent tube's middle may lie outside of it: the signed volume says which way it is)
            vol = 0.0
            for f in faces:
                q = [v.co - c for v in f.verts]
                for i in range(1, len(q) - 1):
                    vol += q[0].dot(q[i].cross(q[i + 1]))
            wrong = vol < 0
        else:
            way = out if callable(out) else (lambda m: m - U(out))
            wrong = sum(f.normal.dot(way(f.calc_center_median())) * f.calc_area() for f in faces) < 0
        if wrong:
            bmesh.ops.reverse_faces(self.bm, faces=faces)

    def egg(self, at, r, mat="Painted", turn=None, around=10, along=6, tag=None, paint=None, sway=0.0):
        rows = []
        m = turn or Matrix.Identity(3)
        for i in range(along + 1):
            v = math.pi * i / along
            row = []
            for j in range(1 if i in (0, along) else around):
                u = 2 * math.pi * j / around
                q = m @ Vector((math.cos(u) * math.sin(v) * r[0], math.cos(v) * r[1], math.sin(u) * math.sin(v) * r[2]))
                row.append((at[0] + q.x, at[1] + q.y, at[2] + q.z))
            rows.append(row)
        return self.rows(rows, mat, tag=tag, paint=paint, sway=sway)

    def tube(self, pts, radii, mat="Painted", around=8, tag=None, squash=None, caps=True, paint=None, sway=0.0, groove=0.0, out=None):
        """A round tube through Unity points. groove: every other column this much further in."""
        P = [Vector(p) for p in pts]
        n = len(P)
        up = None
        rows = []
        for i in range(n):
            t = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized()
            if up is None:
                up = (Vector((0, 1, 0)) - t * t.y).normalized() if abs(t.y) < 0.9 else (Vector((0, 0, 1)) - t * t.z).normalized()
            up = (up - t * up.dot(t)).normalized()
            side = up.cross(t)
            r = radii[i] if isinstance(radii, (list, tuple)) else radii
            s = squash[i] if squash else 1.0
            rows.append([tuple(P[i] + (side * math.cos(2 * math.pi * (j + 0.5) / around) + up * math.sin(2 * math.pi * (j + 0.5) / around) * s) * r * (1 - groove * (j % 2))) for j in range(around)])
        return self.rows(rows, mat, tag=tag, cap0=caps, cap1=caps, paint=paint, sway=sway, out=out)

    def sharpen(self, faces, much=1.0):
        for f in faces:
            for e in f.edges:
                e[self.crease] = max(e[self.crease], much)

    def finish(self, subdivide=1, smooth_angle=None):
        me = bpy.data.meshes.new(self.name)
        for m in self.mats:
            me.materials.append(material(m, m in self.painted))
        self.bm.normal_update()
        col = self.col
        for v, rule, sway, i, j in self.paint:
            p, n = back(v.co), back(v.normal)
            c = rule(p, n, i, j) if rule else (1.0, 1.0, 1.0)
            v[col] = (*[lin(q) for q in c], max(0.0, min(1.0, sway(p, n, i, j) if callable(sway) else sway)))
        bmesh.ops.dissolve_degenerate(self.bm, edges=self.bm.edges, dist=1e-6)
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        if smooth_angle is not None:
            me.set_sharp_from_angle(angle=math.radians(smooth_angle))
        if subdivide:
            s = ob.modifiers.new("Subdivision", "SUBSURF")
            s.levels = s.render_levels = subdivide
            s.boundary_smooth = "PRESERVE_CORNERS"
        ob["tags"] = [str(t) for t in self.tags]
        return ob


def made(ob):
    """An object's mesh as its modifiers leave it (a new mesh, the armature left out), with its materials."""
    off = [m for m in ob.modifiers if m.type == "ARMATURE" and m.show_viewport]
    for m in off:
        m.show_viewport = False
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    for m in off:
        m.show_viewport = True
    return me


def tree_of(meshes):
    verts, tris = [], []
    for me in meshes:
        me.calc_loop_triangles()
        o = len(verts)
        verts += [v.co.copy() for v in me.vertices]
        tris += [tuple(i + o for i in t.vertices) for t in me.loop_triangles]
    return BVHTree.FromPolygons(verts, tris, epsilon=0.0)


def tris(me):
    me.calc_loop_triangles()
    return len(me.loop_triangles)


def ease(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)
