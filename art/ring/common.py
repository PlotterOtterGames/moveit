"""Building blocks for Boks!'s art (inside Blender 5.1, headless): geometry written in UNITY coordinates (x right, y up, z
ahead, metres), no pictures but the faces: every corner has its own colour (sRGB numbers as designed: 8 linear bits are
too few for the dark of the hall; the shaders take them to linear) and, in its alpha, how much of the material's colour it takes (1: all of it, its own colour multiplies: 1, 1, 1 = just the material's;
0: its own only). The previews draw as Tundu/RingShine does: the same light ball, the same sums (SHINE in step with the
shader's look table, RingLooks.cs)."""
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Ring", "Art")
PREVIEWS = os.path.join(os.path.dirname(__file__), "previews")


def U(p):
    """A Unity place in Blender's axes."""
    return Vector((-p[0], -p[2], p[1]))


def lin1(v):
    v = max(0.0, min(1.0, v))
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def rgb(c):
    if isinstance(c, str):
        c = c.lstrip("#")
        return tuple(int(c[i:i + 2], 16) / 255 for i in (0, 2, 4))
    return tuple(c[:3])


def linear(c):
    return tuple(lin1(v) for v in rgb(c))


WHITE = ((1, 1, 1), 1.0)  # just the material's colour


def own(c):
    """A colour of its own, whatever the material's."""
    return (rgb(c), 0.0)


def mat(shade=1.0):
    """The material's colour, darker (a shade worked in by hand: under a chin, inside a cuff)."""
    return ((shade, shade, shade), 1.0)


class Piece:
    """One mesh being made."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.col = self.bm.loops.layers.float_color.new("Col")
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.uv2 = self.bm.loops.layers.uv.new("UV2")
        self.flat = False
        self.lit = False  # alpha is the light on it, not the share of a material's colour (the crowd)

    def grid(self, rows, colour=WHITE, uv=None, around=False, out=None, uv2=None, cap0=False, cap1=False):
        """A surface through rows of points (every row as many). `around`: each row closes on itself. `out`: a point its front
        faces away from (or a function point -> direction); colour: one, or a function (row, column) -> one."""
        n = len(rows[0])
        vs = [[self.bm.verts.new(U(p)) for p in row] for row in rows]
        faces = []
        cols = n if around else n - 1

        def c(i, j):
            return colour(i, j % n if not around or j < n else 0) if callable(colour) else colour

        for i in range(len(rows) - 1):
            for j in range(cols):
                k = (j + 1) % n
                q = [(vs[i][j], i, j), (vs[i][k], i, j + 1), (vs[i + 1][k], i + 1, j + 1), (vs[i + 1][j], i + 1, j)]
                seen, use = set(), []
                for v in q:
                    if v[0] not in seen:
                        seen.add(v[0]); use.append(v)
                try:
                    f = self.bm.faces.new([v[0] for v in use])
                except ValueError:
                    continue
                for loop, (_, a, b) in zip(f.loops, use):
                    self.paint(loop, c(a, b))
                    if uv:
                        loop[self.uv].uv = uv(a, b)
                    if uv2:
                        loop[self.uv2].uv = uv2
                faces.append(f)
        for on, row, i in ((cap0, vs[0], 0), (cap1, vs[-1], len(rows) - 1)):
            if on:
                f = self.bm.faces.new(row)
                for j, loop in enumerate(f.loops):
                    self.paint(loop, c(i, j))
                    if uv2:
                        loop[self.uv2].uv = uv2
                faces.append(f)
        if out is not None:
            self.face_out(faces, out)
        return faces

    def paint(self, loop, c):
        colour, a = c
        # (a multiplier is one of light: its root, as the shader squares them all)
        loop[self.col] = (*(v ** (1 / 2.2) for v in colour), 1.0) if a >= 1.0 and not self.lit else (*colour, a)

    def face_out(self, faces, out):
        """All of them turned so that most of their area faces away from `out`."""
        total = 0.0
        for f in faces:
            f.normal_update()
            mid = f.calc_center_median()
            way = out(mid) if callable(out) else mid - U(out)
            total += f.normal.dot(way) * f.calc_area()
        if total < 0:
            bmesh.ops.reverse_faces(self.bm, faces=faces)

    def egg(self, at, radii, colour=WHITE, turn=None, around=16, along=10, uv2=None, pow_=1.0):
        rows = []
        m = turn or Matrix.Identity(3)
        for i in range(along + 1):
            v = math.pi * i / along
            row = []
            for j in range(around):
                u = 2 * math.pi * j / around
                d = Vector((math.cos(u) * math.sin(v), math.cos(v), math.sin(u) * math.sin(v)))
                q = m @ Vector((d.x * radii[0], d.y * radii[1], d.z * radii[2]))
                row.append((at[0] + q.x, at[1] + q.y, at[2] + q.z))
            rows.append(row)
        # the poles as one point each
        return self.grid(rows, colour, around=True, out=at, uv2=uv2)

    def lathe(self, profile, colour=WHITE, around=20, axis="y", at=(0, 0, 0), inside=False, uv2=None, squash=1.0):
        """Round an axis: profile = (along, radius) pairs; colour may be a function (row, column)."""
        rows = []
        for a, r in profile:
            row = []
            for j in range(around):
                u = 2 * math.pi * j / around
                x, y = r * math.cos(u), r * math.sin(u) * squash
                p = (x, a, y) if axis == "y" else (x, y, a)
                row.append((p[0] + at[0], p[1] + at[1], p[2] + at[2]))
            rows.append(row)
        ax = Vector(U(at))

        def way(mid):
            d = mid - ax
            if axis == "y":
                d.z = 0
            else:
                d.y = 0
            return -d if inside else d
        return self.grid(rows, colour, around=True, out=way, uv2=uv2)

    def tube(self, pts, radius, colour=WHITE, around=8, uv2=None, closed=False, caps=True):
        """A round tube through Unity points; radius one number or one a point."""
        P = [Vector(p) for p in pts]
        n = len(P)
        rows = []
        up = None
        for i in range(n):
            a, b = P[(i - 1) % n] if closed or i > 0 else P[i], P[(i + 1) % n] if closed or i < n - 1 else P[i]
            t = (b - a).normalized()
            if up is None:
                up = t.orthogonal().normalized()
            up = (up - t * up.dot(t)).normalized()
            side = t.cross(up)
            r = radius[i] if isinstance(radius, (list, tuple)) else radius
            rows.append([tuple(P[i] + (up * math.cos(2 * math.pi * j / around) + side * math.sin(2 * math.pi * j / around)) * r) for j in range(around)])
        if closed:
            rows.append(rows[0])
        mids = [U(p) for p in P]

        def way(mid):
            return mid - min(mids, key=lambda m: (m - mid).length)
        return self.grid(rows, colour, around=True, out=way, uv2=uv2, cap0=caps and not closed, cap1=caps and not closed)

    def add(self, obj_mesh, matrix=None):
        self.bm.from_mesh(obj_mesh)

    def finish(self, weld=0.0002, sharp=None):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=weld)
        bmesh.ops.dissolve_degenerate(self.bm, edges=self.bm.edges, dist=1e-5)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        me.shade_smooth() if not self.flat else me.shade_flat()
        if sharp is not None:
            me.set_sharp_from_angle(angle=math.radians(sharp))
        return ob


def clear():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


# ---- previews

# how each stuff looks in Tundu/RingShine: dark = how deep its shade goes (per colour: skin's stays warm), sheen, gloss, edge
SHINE = {
    "skin": dict(dark=(0.30, 0.17, 0.13), sheen=0.15, gloss=0.03),
    "hair": dict(dark=(0.20, 0.20, 0.24), sheen=0.17, gloss=0.05),
    "cloth": dict(dark=(0.16, 0.20, 0.28), sheen=0.10, gloss=0.0),
    "leather": dict(dark=(0.16, 0.16, 0.22), sheen=0.10, gloss=0.75),
    "pad": dict(dark=(0.18, 0.18, 0.24), sheen=0.05, gloss=0.45),
    "plain": dict(dark=(1, 1, 1), sheen=0.0, gloss=0.0),
}


def shine(name, stuff, colour="#FFFFFF", decal=None, tile=None, alpha=1.0, lit_decal=False):
    """A preview material: emission worked out as the game's shader does."""
    key = f"{name}"
    m = bpy.data.materials.get(key)
    if m:
        return m
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, L = nt.nodes, nt.links

    def node(t, **kw):
        n = N.new(t)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def math_(op, a, b=None):
        n = node("ShaderNodeMath", operation=op)
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                L.new(v, n.inputs[i])
        return n.outputs[0]

    def mixc(kind, fac, a, b):
        n = node("ShaderNodeMix", data_type="RGBA", blend_type=kind)
        n.inputs[0].default_value = 1.0
        if isinstance(fac, (int, float)):
            n.inputs[0].default_value = fac
        else:
            L.new(fac, n.inputs[0])
        for s, v in ((6, a), (7, b)):
            if isinstance(v, tuple):
                n.inputs[s].default_value = v
            else:
                L.new(v, n.inputs[s])
        return n.outputs[2]
    look = SHINE[stuff]
    vc = node("ShaderNodeVertexColor", layer_name="Col")
    tint = (*linear(colour), 1)
    raw = node("ShaderNodeGamma")
    raw.inputs[1].default_value = 2.2
    L.new(vc.outputs[0], raw.inputs[0])
    base = mixc("MULTIPLY", 1.0, raw.outputs[0], mixc("MIX", vc.outputs[1], (1, 1, 1, 1), tint))
    if decal:
        uv = node("ShaderNodeUVMap", uv_map="UVMap")
        mp = node("ShaderNodeMapping")
        cols, rows, c, r = tile
        mp.inputs["Scale"].default_value = (1 / cols, 1 / rows, 1)
        mp.inputs["Location"].default_value = (c / cols, 1 - (r + 1) / rows, 0)
        L.new(uv.outputs[0], mp.inputs[0])
        im = node("ShaderNodeTexImage")
        im.image = bpy.data.images.load(decal, check_existing=True)
        im.extension = "EXTEND"
        L.new(mp.outputs[0], im.inputs[0])
        ink = im.outputs[0]
        if lit_decal:
            dim = node("ShaderNodeCombineColor")
            for i in range(3):
                L.new(vc.outputs[1], dim.inputs[i])
            ink = mixc("MULTIPLY", 1.0, ink, dim.outputs[0])
        base = mixc("MIX", im.outputs[1], base, ink)
    geo = node("ShaderNodeNewGeometry")
    vt = node("ShaderNodeVectorTransform", vector_type="NORMAL", convert_from="WORLD", convert_to="CAMERA")
    L.new(geo.outputs["Normal"], vt.inputs[0])
    sep = node("ShaderNodeSeparateXYZ")
    L.new(vt.outputs[0], sep.inputs[0])
    comb = node("ShaderNodeCombineXYZ")
    L.new(math_("ADD", math_("MULTIPLY", sep.outputs[0], 0.49), 0.5), comb.inputs[0])
    L.new(math_("ADD", math_("MULTIPLY", sep.outputs[1], 0.49), 0.5), comb.inputs[1])
    ball = node("ShaderNodeTexImage")
    ball.image = bpy.data.images.load(os.path.join(ART, globals().get("LIGHT", "ring_light.png")), check_existing=True)
    ball.image.colorspace_settings.name = "Non-Color"
    ball.image.alpha_mode = "CHANNEL_PACKED"
    ball.extension = "EXTEND"
    L.new(comb.outputs[0], ball.inputs[0])
    ch = node("ShaderNodeSeparateColor")
    L.new(ball.outputs[0], ch.inputs[0])
    lit = mixc("MIX", ch.outputs[0], (*look["dark"], 1), (1.06, 1.05, 1.02, 1))
    col = mixc("MULTIPLY", 1.0, base, lit)
    add = math_("ADD", math_("MULTIPLY", ch.outputs[1], look["sheen"]), math_("MULTIPLY", ch.outputs[2], look["gloss"]))
    g = node("ShaderNodeCombineColor")
    for i, k in enumerate((1.0, 0.99, 0.97)):
        L.new(math_("MULTIPLY", add, k), g.inputs[i])
    col = mixc("ADD", 1.0, col, g.outputs[0])
    em = node("ShaderNodeEmission")
    L.new(col, em.inputs[0])
    out = node("ShaderNodeOutputMaterial")
    if alpha < 1:
        tr = node("ShaderNodeBsdfTransparent")
        mx = node("ShaderNodeMixShader")
        mx.inputs[0].default_value = alpha
        L.new(tr.outputs[0], mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2]); L.new(mx.outputs[0], out.inputs[0])
        m.surface_render_method = "BLENDED"
        m.show_transparent_back = False
    else:
        L.new(em.outputs[0], out.inputs[0])
    m.use_backface_culling = True
    return m


def render(path, eye, look, fov, size=(1280, 720), back="#1A1512", clear=False):
    """What a Unity camera there sees (fov vertical)."""
    sc = bpy.context.scene
    cam = bpy.data.cameras.new("cam")
    ob = bpy.data.objects.new("cam", cam)
    sc.collection.objects.link(ob)
    a, b = U(eye), U(look)
    ob.location = a
    ob.rotation_euler = (b - a).to_track_quat("-Z", "Y").to_euler()
    cam.sensor_fit = "VERTICAL"
    cam.angle = math.radians(fov)
    cam.clip_start = 0.02
    cam.clip_end = globals().get("FAR", 200)
    sc.camera = ob
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = e
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = clear
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA" if clear else "RGB"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.world = sc.world or bpy.data.worlds.new("w")
    sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (*linear(back), 1)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(ob, do_unlink=True)


def export(objects, name):
    """The pieces as one FBX (no materials: the game gives them theirs)."""
    os.makedirs(ART, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
        ob.data.materials.clear()
    bpy.context.view_layer.objects.active = objects[0]
    path = os.path.join(ART, name)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True, bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="OFF", use_mesh_modifiers=True, colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    print("exported", path, {o.name: (len(o.data.vertices), sum(len(p.vertices) - 2 for p in o.data.polygons)) for o in objects})
