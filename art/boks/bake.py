"""A place as the game draws it (2026-12-25): art/boks/run.sh bake sea|club|night [--quick]. The place of scenes.py with few corners, its light worked out by
Cycles: the big flat things into one picture (boks_<place>.png), everything else into the corners' colours; a white ball and a shiny one in the
ring's middle say how the light falls on a boxer, seen from either side (boks_<place>_light.png). -> Assets/Games/Ring/Art/Boks<Place>.fbx:
Place, Near and Far (the posts and ropes of the two sides one looks over), Crowd0..3 (far, near, left, right), Sky.
The game multiplies and adds nothing: a corner's colour is what is seen."""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy
import numpy as np
from mathutils import Vector

import kit
import places as pl
import scenes
from export import srgb

SIZE = 2048
EXPOSURE = {"sea": -0.06, "club": 0.05, "night": 0.12}
# what goes into the picture, and how many of its pixels a metre gets
FLAT = {"canvas": 125, "border": 80, "circle": 125, "ground": 40, "floor": 34, "wall": 36, "dado": 34, "sillwall": 26, "poster": 120, "poster foot": 40, "face": 150, "screen": 40, "mirror": 24}
PLACES = {"sea": {"wall": 0, "house": 26, "ground": 34}, "club": {}, "night": {"ground": 12}}


def word(ob):
    return ob.name.rsplit(".", 1)[0] if ob.name[-3:].isdigit() and ob.name[-4] == "." else ob.name


class Soup:
    """Triangles from many things: (place, normal, uv, uv2, material) a corner."""
    def __init__(self, name):
        self.name, self.at, self.n, self.uv, self.uv2, self.faces, self.mats = name, [], [], [], [], [], []
        self.index, self.slots = {}, {}

    def corner(self, at, n, uv, uv2, mat):
        key = (round(at.x, 4), round(at.y, 4), round(at.z, 4), round(n.x, 2), round(n.y, 2), round(n.z, 2), round(uv[0], 4), round(uv[1], 4), round(uv2[0], 3), uv2[1], mat)
        i = self.index.get(key)
        if i is None:
            i = self.index[key] = len(self.at)
            self.at.append(at), self.n.append(n), self.uv.append(uv), self.uv2.append(uv2)
        return i

    def face(self, corners, mat):
        slot = self.slots.setdefault(mat, len(self.slots))
        f = [self.corner(*c, slot) for c in corners]
        if len(set(f)) == len(f):
            self.faces.append(f), self.mats.append(slot)

    def object(self):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(self.at, [], self.faces)
        for name in sorted(self.slots, key=self.slots.get):
            me.materials.append(bpy.data.materials[name])
        me.polygons.foreach_set("material_index", self.mats)
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        vi = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get("vertex_index", vi)
        for name, data in (("UVMap", self.uv), ("UV2", self.uv2)):
            me.uv_layers.new(name=name).data.foreach_set("uv", np.array(data, np.float32)[vi].ravel())
        me.normals_split_custom_set([self.n[i] for i in vi])
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def cut(ob):
    """Long edges cut, so that there are corners for the light to stand in."""
    import bmesh
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    me.transform(ob.matrix_world)
    mid = sum((v.co for v in me.vertices), Vector()) / max(1, len(me.vertices))
    if word(ob) in FLAT or len(me.polygons) > 400:
        return me
    bm = bmesh.new()
    bm.from_mesh(me)
    for _ in range(4):
        long_ = [e for e in bm.edges if e.calc_length() > max(1.3, 0.22 * min((v.co.xy.length for v in e.verts)))]
        if not long_ or len(bm.faces) > 900:
            break
        bmesh.ops.subdivide_edges(bm, edges=long_, cuts=1, use_grid_fill=True)
    bm.to_mesh(me)
    bm.free()
    return me


def gather(where):
    """Everything there sorted into soups; the flat things as charts."""
    soups = {k: Soup(k) for k in ("Place", "Near", "Far", "Crowd0", "Crowd1", "Crowd2", "Crowd3")}
    charts = []
    density = {**FLAT, **PLACES[where]}
    for ob in [o for o in bpy.data.objects if o.type == "MESH"]:
        w = word(ob)
        me = cut(ob)
        normals, uv = me.corner_normals, me.uv_layers.get("UVMap")
        uv2 = me.uv_layers.get("UV2")
        mats = [s.material.name for s in ob.material_slots]
        flip = ob.matrix_world.to_3x3().inverted().transposed()
        key = "Near" if w in ("post near", "rope near") else "Far" if w in ("post far", "rope far") else "Place"
        if w == "fan":
            c = kit.back(me.vertices[0].co)
            key = ("Crowd0" if c.z > 0 else "Crowd1") if abs(c.z) > abs(c.x) * 0.85 else "Crowd2" if c.x < 0 else "Crowd3"
        groups = {}
        for p in me.polygons:
            corners = []
            for i in p.loop_indices:
                n = Vector(normals[i].vector)
                corners.append((me.vertices[me.loops[i].vertex_index].co.copy(), n.normalized(), tuple(uv.data[i].uv) if w in ("fan", "face") and uv else (0.0, 0.0), tuple(uv2.data[i].uv) if w == "fan" and uv2 else (0.0, 0.0)))
            mat = mats[min(p.material_index, len(mats) - 1)]
            d = density.get(w, 0)
            if d and p.area > 0.02 or w == "circle":
                n = p.normal
                groups.setdefault((mat, round(n.x, 2), round(n.y, 2), round(n.z, 2), round(n.dot(corners[0][0]), 2)), []).append(corners)
            else:
                soups[key].face([(c[0], c[1], c[2], c[3]) for c in corners], mat)
        for (mat, *n, _), faces in groups.items():
            n = Vector(n).normalized()
            x = Vector((1, 0, 0)) if abs(n.z) > 0.9 else Vector((0, 0, 1)).cross(n).normalized()
            y = n.cross(x).normalized()
            pts = [(c[0].dot(x), c[0].dot(y)) for f in faces for c in f]
            x0, y0 = min(q[0] for q in pts), min(q[1] for q in pts)
            wide, high = max(q[0] for q in pts) - x0, max(q[1] for q in pts) - y0
            if w == "canvas":  # (one square is enough: its light is in the picture)
                z = faces[0][0][0].z
                h = pl.HALF
                faces = [[(Vector((a, b, z)), n, None, (0, 0)) for a, b in ((-h, -h), (h, -h), (h, h), (-h, h))]]
            charts.append(dict(name=w, mat=mat, n=n, x=x, y=y, x0=x0, y0=y0, w=wide, h=high, faces=faces, d=density[w]))
    return soups, charts


def pack(charts):
    pad = 5
    k = 1.0
    while True:
        sky = np.zeros(SIZE, np.int32)
        sky[:16] = 16
        ok = True
        for c in sorted(charts, key=lambda c: -c["h"] * c["d"]):
            pw, ph = max(6, int(c["w"] * c["d"] * k)), max(6, int(c["h"] * c["d"] * k))
            c["turned"] = pw > SIZE - 2 * pad
            pw, ph = min(pw, SIZE - 2 * pad), min(ph, SIZE - 2 * pad)
            tops = np.lib.stride_tricks.sliding_window_view(sky, pw + 2 * pad).max(1)
            px = int(tops.argmin())
            py = int(tops[px])
            if py + ph + 2 * pad > SIZE:
                ok = False
                break
            sky[px:px + pw + 2 * pad] = py + ph + 2 * pad
            c["at"] = (px + pad, py + pad, pw, ph)
        if ok:
            print(f"packed {len(charts)} at {k:.2f}, up to {sky.max()} of {SIZE}")
            return
        k *= 0.94


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    where, quick = a[0], "--quick" in a
    pl.FINE = False
    kit.clear()
    skies = {}
    was = kit.sky
    scenes.sky = lambda stops, strength=1.0, seen=1.0: (skies.update(stops=stops, seen=seen), was(stops, strength, seen))[1]
    getattr(scenes, where)()
    bpy.context.view_layer.update()
    things = [o for o in bpy.data.objects if o.type == "MESH"]
    soups, charts = gather(where)
    pack(charts)
    # what lies on the canvas (Flat2) has none of its shadow under it: the canvas would be black round its edges
    flat, laid = Soup("Flat"), Soup("Flat2")
    for c in charts:
        px, py, pw, ph = c["at"]
        for f in c["faces"]:
            (laid if c["name"] in ("circle", "border") else flat).face([(q[0], c["n"], ((px + (q[0].dot(c["x"]) - c["x0"]) / max(1e-6, c["w"]) * pw) / SIZE, (py + (q[0].dot(c["y"]) - c["y0"]) / max(1e-6, c["h"]) * ph) / SIZE), q[2] or (0, 0)) for q in f], c["mat"])
    for o in things:
        bpy.data.objects.remove(o)
    obs = {k: s.object() for k, s in {**soups, "Flat": flat, "Flat2": laid}.items() if s.faces}
    kit.cycles(48 if quick else 160)
    s = bpy.context.scene
    b = s.render.bake
    b.use_pass_glossy = b.use_pass_transmission = False
    b.use_pass_direct = b.use_pass_indirect = b.use_pass_diffuse = b.use_pass_emit = b.use_pass_color = True
    gain = 2 ** EXPOSURE[where]
    enc = np.vectorize(srgb, otypes=[np.float32])

    def bake(ob, kind):
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.bake(type=kind)
    # the picture
    full = np.zeros((SIZE, SIZE), bool)
    full[:14, :14] = True
    for c in charts:
        x, y, w, h = c["at"]
        full[y - 4:y + h + 4, x - 4:x + w + 4] = True
    im = bpy.data.images.new("picture", SIZE, SIZE, alpha=False, float_buffer=True)
    for m in {m for k in ("Flat", "Flat2") for m in obs[k].data.materials}:
        nodes = m.node_tree.nodes
        for q in [q for q in nodes if q.type == "TEX_IMAGE"]:   # (a portrait: by its own coordinates, which are the second ones here)
            u = nodes.new("ShaderNodeUVMap")
            u.uv_map = "UV2"
            m.node_tree.links.new(u.outputs[0], q.inputs[0])
        t = nodes.new("ShaderNodeTexImage")
        t.image = im
        nodes.active = t
    b.target, b.margin, b.use_clear = "IMAGE_TEXTURES", 6, True
    obs["Flat2"].hide_render = True
    bake(obs["Flat"], "COMBINED")
    obs["Flat2"].hide_render = False
    b.use_clear = False
    bake(obs["Flat2"], "COMBINED")
    px = np.empty(SIZE * SIZE * 4, np.float32)
    im.pixels.foreach_get(px)
    px = px.reshape(SIZE, SIZE, 4)
    px[..., :3] = enc(px[..., :3] * gain)
    px[:14, :14] = 1.0
    px[..., 3] = 1.0
    px[..., :3] = spread(px[..., :3], full)
    save(px, os.path.join(kit.ART, f"boks_{where}.png"))
    # the corners
    b.target = "VERTEX_COLORS"
    s.cycles.samples = 96 if quick else 384
    for k, ob in obs.items():
        me = ob.data
        if k.startswith("Flat"):
            continue
        at = me.color_attributes.new("light", "FLOAT_COLOR", "POINT")
        me.color_attributes.active_color = at
        crowd = k.startswith("Crowd")
        b.use_pass_color = not crowd
        bake(ob, "DIFFUSE" if crowd else "COMBINED")
        b.use_pass_color = True
    out = []
    # the picture's part and the corners' part of the place become one mesh
    for k in ("Place", "Near", "Far", "Crowd0", "Crowd1", "Crowd2", "Crowd3"):
        if k not in obs:
            continue
        parts = [obs[k]] + ([obs["Flat"], obs["Flat2"]] if k == "Place" else [])
        out.append(joined(k, parts, gain, enc, where))
    out.append(dome(skies, gain))
    path = os.path.join(kit.ART, f"Boks{where.capitalize()}.fbx")
    bpy.ops.object.select_all(action="DESELECT")
    for ob in out:
        ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True, bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="OFF", use_mesh_modifiers=False, colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    print("exported", path, "  ".join(f"{o.name} {sum(len(p.vertices) - 2 for p in o.data.polygons)}/{len(o.data.vertices)}" for o in out))
    for ob in out:
        bpy.data.objects.remove(ob)
    balls(where, obs, quick, gain)


def spread(rgb, full):
    """What the picture doesn't use takes the colours beside it: small copies of the picture (its mips) mix in nothing dark."""
    levels = [(rgb * full[..., None], full.astype(np.float32))]
    while levels[-1][0].shape[0] > 1:
        c, w = levels[-1]
        c = c[0::2, 0::2] + c[1::2, 0::2] + c[0::2, 1::2] + c[1::2, 1::2]
        w = w[0::2, 0::2] + w[1::2, 0::2] + w[0::2, 1::2] + w[1::2, 1::2]
        k = np.maximum(w, 1e-6)
        levels.append((np.where(w[..., None] > 0, c / k[..., None], 0), (w > 0).astype(np.float32)))
    out = levels[-1][0]
    for c, w in levels[-2::-1]:
        up = out.repeat(2, 0).repeat(2, 1)
        out = np.where(w[..., None] > 0, c, up)
    return out


def save(px, path):
    im = bpy.data.images.new("out", px.shape[1], px.shape[0], alpha=True)
    im.colorspace_settings.name = "Non-Color"
    im.alpha_mode = "STRAIGHT"
    im.pixels.foreach_set(px.astype(np.float32).ravel())
    im.filepath_raw, im.file_format = path, "PNG"
    im.save()
    print("saved", path)


def joined(name, parts, gain, enc, where):
    at, nor, col, uv, uv2, faces = [], [], [], [], [], []
    for ob in parts:
        me = ob.data
        base = len(at)
        n = len(me.vertices)
        vi = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get("vertex_index", vi)
        pick = lambda layer: dict(zip(vi, [tuple(q.uv) for q in me.uv_layers[layer].data]))
        u1, u2 = pick("UVMap"), pick("UV2")
        nn = dict(zip(vi, [Vector(q.vector) for q in me.corner_normals]))
        if ob.name.startswith("Flat"):
            c = np.ones((n, 4), np.float32)
        else:
            c = np.empty(n * 4, np.float32)
            me.color_attributes["light"].data.foreach_get("color", c)
            c = c.reshape(n, 4)
            c[:, :3] *= gain
            if name.startswith("Crowd"):    # their stuff's colour times the light; how light it is there for their painted faces
                base_c = np.ones((n, 3), np.float32)
                for p in me.polygons:
                    m = me.materials[p.material_index]
                    q = kit.node_of(m).inputs["Base Color"].default_value
                    base_c[list(p.vertices)] = q[:3]
                light = c[:, :3].copy()
                c[:, :3] = light * base_c
                c[:, 3] = np.clip(light @ np.array([0.3, 0.55, 0.15], np.float32), 0, 1)
                c[:, 3] = enc(c[:, 3])
            else:
                c[:, 3] = 1
                for p in me.polygons:   # (thin cloth: the light comes through it)
                    m = me.materials[p.material_index]
                    if m.name.startswith("Flag "):
                        q = np.array(kit.node_of(m).inputs["Base Color"].default_value[:3], np.float32) * 0.86
                        c[list(p.vertices), :3] = np.maximum(c[list(p.vertices), :3], q)
            c[:, :3] = enc(np.clip(c[:, :3], 0, 1))
        for i, v in enumerate(me.vertices):
            at.append(v.co.copy()), nor.append(nn.get(i, Vector((0, 0, 1)))), col.append(tuple(c[i])), uv.append(u1.get(i, (0, 0)) if ob.name.startswith("Flat") or name.startswith("Crowd") else (6 / SIZE, 6 / SIZE)), uv2.append(u2.get(i, (0, 0)))
        faces += [[base + i for i in p.vertices] for p in me.polygons]
    return mesh(name, at, nor, col, uv, uv2, faces)


def mesh(name, at, nor, col, uv, uv2, faces):
    me = bpy.data.meshes.new(name + " out")
    me.from_pydata(at, [], faces)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER").data.foreach_set("color", np.array(col, np.float32)[vi].ravel())
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(uv, np.float32)[vi].ravel())
    me.uv_layers.new(name="UV2").data.foreach_set("uv", np.array(uv2, np.float32)[vi].ravel())
    me.normals_split_custom_set([nor[i] for i in vi])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if ob.name != name:
        old = bpy.data.objects[name]
        old.name = name + " baked"
        ob.name = name
    return ob


def dome(skies, gain):
    """The sky's bands on a big ball."""
    stops = [(h, [srgb(v * gain * skies["seen"]) for v in kit.linear(c)]) for h, c in skies["stops"]]
    n, R = 24, 600.0
    hs = sorted({h for h, _ in stops if -0.3 < h < 1} | {-0.3, 0.5, 0.75, 0.995})

    def colour(h):
        for (a, ca), (b, cb) in zip(stops, stops[1:]):
            if h <= b:
                t = max(0.0, (h - a) / max(1e-6, b - a))
                return [x + (y - x) * t for x, y in zip(ca, cb)]
        return stops[-1][1]
    at, col, faces = [], [], []
    for h in hs:
        r = math.sqrt(max(0.0, 1 - h * h))
        for j in range(n):
            a = math.tau * j / n
            at.append(Vector((R * r * math.cos(a), R * r * math.sin(a), R * h))), col.append((*colour(h), 1))
    for i in range(len(hs) - 1):
        for j in range(n):
            k = (j + 1) % n
            faces.append([i * n + j, (i + 1) * n + j, (i + 1) * n + k, i * n + k])
    faces.append([(len(hs) - 1) * n + j for j in range(n)][::-1])
    return mesh("Sky", at, [(-v).normalized() for v in at], col, [(6 / SIZE, 6 / SIZE)] * len(at), [(0, 0)] * len(at), faces)


def balls(where, obs, quick, gain):
    """How the light falls on somebody in the ring's middle: a white ball and a shiny one, seen from either side. Kept as roots, 2 = as bright as twice white."""
    n = 256
    kit.cycles(64 if quick else 200)
    at = (0.0, 0.95, 0.0)
    out = np.zeros((n, 2 * n, 4), np.float32)
    white = kit.stuff("ball white", "#FFFFFF", rough=1.0, spec=0.0)
    kit.node_of(white).inputs["Base Color"].default_value = (0.8, 0.8, 0.8, 1)
    shiny = kit.stuff("ball shiny", "#000000", rough=0.22, spec=0.5)
    ob = pl.egg("ball", at, (0.42,) * 3, white, 96, 64)
    s = bpy.context.scene
    cam = bpy.data.cameras.new("cam")
    cam.type, cam.ortho_scale = "ORTHO", 0.84 * 1.0
    co = bpy.data.objects.new("cam", cam)
    s.collection.objects.link(co)
    s.camera = co
    s.render.resolution_x = s.render.resolution_y = n
    s.render.resolution_percentage = 100
    s.view_settings.view_transform = "Raw"
    s.render.image_settings.file_format, s.render.image_settings.color_mode, s.render.image_settings.color_depth = "OPEN_EXR", "RGB", "16"
    y, x = np.mgrid[0:n, 0:n]
    fx, fy = (x + 0.5) / n * 2 - 1, (y + 0.5) / n * 2 - 1
    r = np.hypot(fx, fy)
    for i, (side, m) in enumerate(((-1, white), (-1, shiny), (1, white), (1, shiny))):
        ob.data.materials[0] = m
        co.location = kit.U((0, at[1], side * 2.0))
        co.rotation_euler = (kit.U(at) - co.location).to_track_quat("-Z", "Y").to_euler()
        cam.clip_start = 0.5
        path = os.path.join(bpy.app.tempdir, f"ball{i}.exr")
        s.render.filepath = path
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(path)
        px = np.empty(n * n * 4, np.float32)
        im.pixels.foreach_get(px)
        px = px.reshape(n, n, 4)[..., :3] * gain
        # past its edge: the edge
        k = np.minimum(1.0, 0.965 / np.maximum(r, 1e-6))
        sx, sy = np.clip(((fx * k + 1) / 2 * n).astype(int), 0, n - 1), np.clip(((fy * k + 1) / 2 * n).astype(int), 0, n - 1)
        px = px[sy, sx]
        if m is white:
            px = px / 0.8
            out[:, i // 2 * n:(i // 2 + 1) * n, :3] = np.sqrt(np.clip(px / 2, 0, 1))
        else:
            out[:, i // 2 * n:(i // 2 + 1) * n, 3] = np.sqrt(np.clip(px @ np.array([0.3, 0.55, 0.15], np.float32), 0, 1))
    save(out, os.path.join(kit.ART, f"boks_{where}_light.png"))


main()
