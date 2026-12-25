"""One garment out of wardrobe.blend into the game's shape: its pieces laid out flat on one picture, the light of the studio baked into it, a lighter
mesh, how every corner follows the body, and the soft shade it throws on the body. Run by run.sh --export (every item its own Blender, four at a time):
    blender --background wardrobe.blend --python export.py -- <item> [--size 1024] [--samples 96]
writes baked/<item>.npz; pack.py puts them together. The doll goes first: the others' shade is measured on its mesh."""
import argparse
import hashlib
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kit  # noqa: E402
import ties  # noqa: E402

BAKED = os.path.join(HERE, "baked")
VERSION = 16                                  # of this script: a new one bakes everything again
# the most triangles a piece may have in the game, by layer (kit.Piece)
MOST = dict(top=5200, bottom=6500, sleeve=1600, hair=5200, back=5200, head=2600, face=1500, hand=2200, doll=11000)
MOST["face of the doll"] = 1100                # each pair of eyes, each mouth
SMALL = ("head", "face", "hand")            # half the picture's size is plenty
BASE = 0.67                                 # the grey a chosen-colour stuff is made in = the colour itself in full light
OVER = 1.6                                  # the brightest light kept (times full light)


def signature(obs):
    """What a garment is made of, as one number: unchanged = no need to bake again."""
    h = hashlib.sha1(str(VERSION).encode())
    for ob in sorted(obs, key=lambda o: o.name):
        me = ob.data
        a = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", a)
        h.update(ob.name.encode() + a.tobytes())
        b = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get("vertex_index", b)
        h.update(b.tobytes())
        for s in ob.material_slots:
            m = s.material
            if not m:
                continue
            h.update(m.name.encode() + str(m.get("tint", 0)).encode())
            for n in m.node_tree.nodes if m.use_nodes else ():
                for i in n.inputs:
                    if hasattr(i, "default_value"):
                        v = i.default_value
                        h.update(str(tuple(round(x, 4) for x in v) if hasattr(v, "__len__") and not isinstance(v, str) else v).encode())
        h.update(str(sorted((k, str(v)) for k, v in ob.items() if not k.startswith("cycles"))).encode())
        h.update(str([(m.type, m.name) for m in ob.modifiers]).encode())
        for c in me.color_attributes:       # what is painted on it by hand (the doll's blush)
            a = np.empty(len(c.data) * 4, np.float32)
            c.data.foreach_get("color", a)
            h.update(c.name.encode() + np.round(a, 3).tobytes())
        if ob.name.startswith("doll."):     # how she is cut for her picture (a garment laid out anew by hand: --force)
            a = np.empty(len(me.loops) * 2, np.float32)
            me.uv_layers["atlas"].data.foreach_get("uv", a)
            h.update(np.round(a, 4).tobytes())
    return h.hexdigest()


def select(obs):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]


def lay_out(obs, size):
    """Every patch of every piece side by side on one square, 16 px between them: seen small on the TV the picture is read from its smaller copies,
    where closer neighbours run into each other (a gold chain on a fur edge)."""
    for k, ob in enumerate(obs):
        uv = ob.data.uv_layers["atlas"].data
        a = np.empty(len(uv) * 2, np.float32)
        uv.foreach_get("uv", a)
        a = a.reshape(-1, 2)
        if obs[0].name.startswith("doll."):   # her head is drawn nearly twice as big as it is made: more of the picture for it
            tie = np.empty(len(ob.data.vertices), np.int32)
            ob.data.attributes["tie"].data.foreach_get("value", tie)
            vi = np.empty(len(ob.data.loops), np.int32)
            ob.data.loops.foreach_get("vertex_index", vi)
            a[tie[vi] == list(ties.TIES).index("head")] *= 1.5
        a[:, 1] -= 60 * k                     # pieces apart: patches that lie on each other are twins (the mirrored half) and stay together
        uv.foreach_set("uv", a.ravel())
        ob.data.uv_layers.active = ob.data.uv_layers["atlas"]
    select(obs)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="AXIS_ALIGNED", scale=True, merge_overlap=True, margin_method="ADD", margin=(8.0 if obs[0].name != "back_cloak.cloth" and obs[-1].name != "back_cloak.cloth" else 26.0) / size, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT")


def bake(obs, size, samples):
    """(what the stuff itself shows, all of it with the shine, where the chosen colour goes), each size x size x 3."""
    scene = bpy.context.scene
    img = bpy.data.images.new("bake", size, size, float_buffer=True, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    mats = {s.material for o in obs for s in o.material_slots if s.material}
    for m in mats:
        n = m.node_tree.nodes.new("ShaderNodeTexImage")
        n.image = img
        m.node_tree.nodes.active = n
    b = scene.render.bake
    b.margin, b.margin_type, b.use_clear = max(4, size // 128), "EXTEND", True
    b.view_from = "ABOVE_SURFACE"
    scene.cycles.samples = samples
    select(obs)

    def run(kind, **kw):
        for i, ob in enumerate(obs):        # one after the other into the same picture
            for o in obs:                       # a waistband of its own throws no shade on its skirt: it moves a little, and the shade came out as a stripe
                o.hide_render = o.name.endswith(".band") and o is not ob
            select([ob])
            bpy.ops.object.bake(type=kind, uv_layer="atlas", use_clear=i == 0, margin=b.margin, margin_type="EXTEND", **kw)
        a = np.empty(size * size * 4, np.float32)
        img.pixels.foreach_get(a)
        return np.nan_to_num(a.reshape(size, size, 4)[:, :, :3], nan=0.0, posinf=1.0, neginf=0.0)     # (a colour divided out of nothing)
    whole = run("COMBINED", pass_filter={"DIRECT", "INDIRECT", "DIFFUSE", "GLOSSY", "TRANSMISSION", "EMIT"})
    stuff = run("DIFFUSE", pass_filter={"DIRECT", "INDIRECT", "COLOR"})
    scene.cycles.samples = 4
    plain = run("DIFFUSE", pass_filter={"COLOR"})
    for m in mats:                          # where the chosen colour goes: white; metal in the chosen colour: its shine is the colour's too (blue)
        p = m.node_tree.nodes.get("Principled BSDF")
        t = bool(m.get("tint"))
        metal = t and p.inputs["Metallic"].default_value > 0.3
        p.inputs["Emission Color"].default_value = (1.0 if t else 0.0, 0, 1.0 if metal else 0.0, 1)
        p.inputs["Emission Strength"].default_value = 1.0
    scene.cycles.samples = 1
    mask = run("EMIT")
    return whole, stuff, mask, plain


def srgb(x):
    x = np.clip(x, 0, 1)
    return np.where(x > 0.0031308, 1.055 * x ** (1 / 2.4) - 0.055, 12.92 * x)


def lum(a):
    return a @ np.array([0.30, 0.59, 0.11], np.float32)


def beside(a, s, x):
    """The picture moved by s along x; its edge goes on (never the other side of the picture coming in)."""
    n = a.shape[x]
    return a.take(np.clip(np.arange(n) - s, 0, n - 1), x)


def filled(a, dark, there):
    """What was buried in something else while the light was painted (hair in a shoulder, a feather under its neighbour) came out black and shows as
    soon as the body moves: such places take the light around them, from the nearest places that have any. there: where a patch lies at all (the empty
    places between them are no light: counted as black they darkened every waistband's ends, and half a band was dark from behind)."""
    dark = np.where(there, dark, 1.0)
    for r in (1, 2):                        # and a little beyond their edge, where they only just came out
        dark = np.minimum.reduce([dark] + [beside(dark, s * r, x) for x in (0, 1) for s in (-1, 1)])
    w = np.clip((dark - 0.14) / 0.20, 0, 1)
    w = w * w * (3 - 2 * w)
    if not there.any() or w[there].min() > 0.99:
        return a
    lit = w * there
    levels = [(a * lit[:, :, None], lit)]
    while levels[-1][1].shape[0] > 8:
        s, k = levels[-1]
        n = k.shape[0] // 2
        levels.append((s.reshape(n, 2, n, 2, -1).mean((1, 3)), k.reshape(n, 2, n, 2).mean((1, 3))))
    whole = levels[-1][0].sum((0, 1)) / max(float(levels[-1][1].sum()), 1e-4)          # (nothing lit anywhere near: the picture's own average)
    fill = np.where(levels[-1][1][:, :, None] > 1e-3, levels[-1][0] / np.maximum(levels[-1][1], 1e-4)[:, :, None], whole)
    for s, k in reversed(levels[:-1]):
        up = fill.repeat(2, 0).repeat(2, 1)
        up = (4 * up + sum(beside(up, d, x) for x in (0, 1) for d in (-1, 1))) / 8
        c = np.clip(k * 2, 0, 1)[:, :, None]
        fill = s / np.maximum(k, 1e-4)[:, :, None] * c + up * (1 - c)
    return a * w[:, :, None] + fill * 0.88 * (1 - w[:, :, None])


def picture(whole, stuff, mask, plain):
    """The game's picture: red = the light on the stuff, green = the shine over it, alpha = 1 where the chosen colour goes; elsewhere the colours as they are."""
    t = np.clip(mask[:, :, 0], 0, 1)
    there = (t > 0) | (lum(plain) > 0) | (lum(whole) > 0)
    metal = np.clip(mask[:, :, 2], 0, 1)
    light = lum(stuff) / BASE
    shine = np.clip(lum(whole) - lum(stuff), 0, None)
    light = light * (1 - metal) + np.minimum(lum(whole) / BASE, 1.25) * metal
    shine = shine * (1 - metal) + np.clip(lum(whole) / BASE - 1.25, 0, None) * 0.7 * metal
    on = (t > 0.5) & (light > 0.2)
    if on.any():                            # a dark stuff (scales, sequins) shows the colour the child picked as well as a pale one does
        light = light * np.clip(1.02 / np.percentile(light[on], 80), 0.9, 1.6)
    chosen = np.stack([light, np.clip(shine, 0, 1), np.zeros_like(light)], 2)
    chosen = filled(chosen, np.where(t > 0.5, light, 1.0), t > 0.5)
    chosen[:, :, 0] /= OVER
    bright = lum(whole) / np.maximum(lum(plain), 0.02)          # the light on paint: a buried place shows its own paint in the light around it
    seen = np.where((t > 0.5) | (lum(plain) < 0.02), 1.0, bright)
    around = filled(np.where(t > 0.5, light, np.minimum(bright, 1.4))[:, :, None], seen, there)
    k = np.clip((seen - 0.14) / 0.20, 0, 1)[:, :, None]
    own = np.clip((whole * k + plain * around * (1 - k)) * 1.10, 0, 1)
    rgb = np.where(t[:, :, None] > 0.5, chosen, own)
    return (np.dstack([srgb(rgb), t]) * 255 + 0.5).astype(np.uint8)[::-1]


def swatches(face, pic, block=40):
    """The doll's eyes and mouths are plain colours: each stuff gets a square of its own in an empty place of the picture, and everything made of it
    reads the square's middle. (Laid out like cloth, patches this small run into their neighbours when she is seen small: a white mouth, a red eye.)"""
    size = pic.shape[0]
    full = np.zeros((size + 1, size + 1), np.int64)
    full[1:, 1:] = np.cumsum(np.cumsum(pic.max(2) > 0, 0), 1)
    place = {}
    for ob in face:
        for s in ob.material_slots:
            if s.material.name in place:
                continue
            free = ((y, x) for y in range(8, size - block - 8, 8) for x in range(8, size - block - 8, 8)
                    if full[y + block, x + block] - full[y, x + block] - full[y + block, x] + full[y, x] == 0
                    and all(abs(y - q[0]) >= block or abs(x - q[1]) >= block for q in place.values()))
            y, x = place[s.material.name] = next(free)
            rgb = np.array(s.material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value[:3])
            pic[y:y + block, x:x + block, :3] = np.round(srgb(rgb) * 255).astype(np.uint8)
            pic[y:y + block, x:x + block, 3] = 0
        uv = ob.data.uv_layers["atlas"].data
        for p in ob.data.polygons:
            y, x = place[ob.material_slots[p.material_index].material.name]
            for li in p.loop_indices:
                uv[li].uv = ((x + block / 2) / size, 1 - (y + block / 2) / size)
    return pic


def lighter(ob, most):
    """A copy with at most `most` triangles, its layout kept."""
    c = ob.copy()
    c.data = ob.data.copy()
    bpy.context.scene.collection.objects.link(c)
    n = sum(len(p.vertices) - 2 for p in c.data.polygons)
    if n > most:
        m = c.modifiers.new("lighter", "DECIMATE")
        m.ratio = most / n
        m.use_collapse_triangulate = True
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(c.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    bpy.data.objects.remove(c)
    return me


def corners(ob, me):
    """The mesh as the graphics chip wants it: a corner per place on the picture. (positions, normals, uvs, ties, triangles)"""
    n = len(me.loops)
    vi = np.empty(n, np.int32)
    me.loops.foreach_get("vertex_index", vi)
    uv = np.empty(n * 2, np.float32)
    me.uv_layers["atlas"].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    P = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", P)
    P = P.reshape(-1, 3)
    N = np.empty(len(me.vertices) * 3, np.float32)
    me.vertex_normals.foreach_get("vector", N)
    N = N.reshape(-1, 3)
    names = list(ties.TIES)
    tie = np.full(len(P), names.index(ob.get("ties", "torso")), np.int32)
    if "tie" in me.attributes and len(me.attributes["tie"].data) == len(P):
        me.attributes["tie"].data.foreach_get("value", tie)
        if ob.get("ties", "torso") not in ("torso", "arm"):         # corners added by hand come as 0 = torso: they go with their object
            tie[tie == names.index("torso")] = names.index(ob["ties"])
    key = np.concatenate([vi[:, None], np.round(uv * 8192).astype(np.int32)], 1)
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    tri = inv.ravel().reshape(-1, 3)
    good = (tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])
    return P[vi[first]], N[vi[first]], uv[first], tie[vi[first]], tri[good].astype(np.int32)


def weigh(P, tie):
    """Four bones a corner and their shares (a skirt's below the knees go past 1), and how much it swings."""
    names = list(ties.TIES)
    B, W, S = np.zeros((len(P), 4), np.uint8), np.zeros((len(P), 4), np.float32), np.zeros(len(P), np.float32)
    for i, p in enumerate(P):
        p = [float(x) for x in p]
        w = [(b, v) for b, v in ties.TIES[names[tie[i]]](p).items() if abs(v) > 1e-4]
        w.sort(key=lambda q: -abs(q[1]))
        for k, (b, v) in enumerate(w[:4]):
            B[i, k], W[i, k] = ties.B[b], v
        S[i] = ties.sway(names[tie[i]], p)
    return B, W, S


def shade_on_body(obs, body):
    """How much of the light around it each corner of the body still sees with the garment on (0..255)."""
    P, N = body["P"], body["N"]
    keys, back = np.unique(np.round(P * 4096).astype(np.int64), axis=0, return_inverse=True)
    first = np.zeros(len(keys), np.int64)
    first[back.ravel()] = np.arange(len(P))
    vs, fs = [], []
    for ob in obs:
        k = len(vs)
        vs += [v.co.copy() for v in ob.data.vertices]
        fs += [[k + i for i in p.vertices] for p in ob.data.polygons]
    tree = BVHTree.FromPolygons(vs, fs)
    # 40 directions, more of them straight up
    dirs = []
    for i in range(40):
        r, a = math.sqrt((i + 0.5) / 40), i * 2.399963
        dirs.append((r * math.cos(a), r * math.sin(a), math.sqrt(max(0, 1 - r * r))))
    lo, hi = np.array([v[:] for v in vs]).min(0) - 0.35, np.array([v[:] for v in vs]).max(0) + 0.35
    out = np.ones(len(keys), np.float32)
    for q, i in enumerate(first):
        p = P[i]
        if (p < lo).any() or (p > hi).any():
            continue
        n = Vector(N[i])
        s = n.orthogonal().normalized()
        t = n.cross(s)
        o = Vector(p) + n * 0.004
        got = 0.0
        for a, b, c in dirs:
            hit = tree.ray_cast(o, s * a + t * b + n * c, 0.35)
            if hit[0] is not None:
                got += 1 - 0.75 * hit[3] / 0.35
        out[q] = 1 - got / len(dirs)
    return (np.clip(out[back.ravel()], 0, 1) * 255 + 0.5).astype(np.uint8)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("item")
    ap.add_argument("--size", type=int, default=0)
    ap.add_argument("--samples", type=int, default=96)
    ap.add_argument("--force", action="store_true")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    t0 = time.time()
    scene = bpy.context.scene
    col = bpy.data.collections[a.item]
    obs = [o for o in col.objects if o.type == "MESH" and not o.name.startswith("body for ")]
    for o in obs:
        o.hide_set(False)
    doll = [bpy.data.objects["doll.body"]]
    os.makedirs(BAKED, exist_ok=True)
    out = os.path.join(BAKED, a.item + ".npz")
    sig = signature(obs) + (signature(doll) if a.item != "doll" else "")
    was = str(np.load(out)["sig"]) if os.path.exists(out) and not a.force else ""
    if was == sig:
        print("BAKED", a.item, "unchanged")
        return
    if was[:40] == sig[:40] and a.item != "doll":       # only the doll changed: the garment's picture stays, its shade on her is measured again
        for o in obs:
            kit.right_way_out(o)
        data = dict(np.load(out))
        body = np.load(os.path.join(BAKED, "doll.npz"))
        data.update(sig=sig, shade=shade_on_body(obs, dict(P=body["doll.body/P"], N=body["doll.body/N"])))
        np.savez_compressed(out, **data)
        print("BAKED", a.item, "its shade on the doll", f"{time.time() - t0:.0f} s")
        return
    # its own file from here on: only this garment, on the body, in the middle
    keep = set(obs) | set(doll)
    for o in list(bpy.data.objects):
        if o not in keep:
            bpy.data.objects.remove(o)
    for o in keep:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        scene.collection.objects.link(o)
        o.location = (0, 0, 0)
        o.hide_render = False
        o.hide_set(False)
    if a.item != "doll":                    # the body in the way of the light, in a middling colour that stains nothing
        grey = bpy.data.materials.new("body")
        grey.use_nodes = True
        grey.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.55, 0.50, 0.48, 1)
        for o in doll:
            o.data = o.data.copy()
            for i in range(len(o.material_slots)):
                o.data.materials[i] = grey
            for v in o.data.vertices:           # a finger slimmer from the waist down: where her shorts touched a top's inside they left a dark stain on it
                k = 1 - 0.09 * min(1.0, max(0.0, (-0.66 - v.co.z) / 0.10)) * (abs(v.co.x) < 0.45)
                v.co.x, v.co.y = v.co.x * k, 0.008 + (v.co.y - 0.008) * k
    if a.item.startswith("hand_"):          # held things are modelled round the hand's own middle: nobody stands there
        for o in doll:
            bpy.data.objects.remove(o)
        bpy.context.view_layer.update()
    for o in obs:
        kit.right_way_out(o)
    kit.studio(a.samples, bake=True)
    size = a.size or (512 if all(o["layer"] in SMALL for o in obs) else 1024)
    face = [o for o in obs if o.get("shows")]      # the doll's eyes and mouths: plain colours, no light of their own
    cloth = [o for o in obs if o not in face]
    for o in face:
        o.hide_render = True
    lay_out(cloth, size)
    big = size * 2 if size == 512 else size     # small ones baked twice as fine and shrunk: smoother
    pic = picture(*bake(cloth, big, a.samples))
    if big != size:
        p = pic.reshape(size, 2, size, 2, 4).astype(np.float32).mean((1, 3))
        pic = (p + 0.5).astype(np.uint8)
    if face:
        pic = swatches(face, pic.copy())
    data = dict(sig=sig, picture=pic)
    names = []
    body = None
    if a.item != "doll":
        body = dict(np.load(os.path.join(BAKED, "doll.npz")))
        body = dict(P=body["doll.body/P"], N=body["doll.body/N"])
    used = np.zeros((64, 64), bool)
    for ob in obs:
        me = lighter(ob, MOST[ob["layer"]])
        P, N, uv, tie, tri = corners(ob, me)
        used[np.clip((uv[:, 1] * 64).astype(int), 0, 63), np.clip((uv[:, 0] * 64).astype(int), 0, 63)] = True
        bone, weight, sway = weigh(P, tie)
        n = ob.name
        names.append(n)
        for k, v in dict(P=P, N=N, uv=uv, tie=tie, tri=tri, bone=bone, weight=weight, sway=sway).items():
            data[n + "/" + k] = v
        data[n + "/info"] = np.array([str(ob["layer"]), str(ob["ties"]), str(int(ob.get("both", 0))), str(float(ob.get("alpha", 1.0))), str(ob.get("mode", "")),
                                      ",".join(str(x) for x in ob.get("tip", ()))])
        print("PIECE", n, len(P), "corners", len(tri), "triangles")
    data["pieces"] = np.array(names)
    if body is not None:
        data["shade"] = shade_on_body(obs, body)
    np.savez_compressed(out, **data)
    print("BAKED", a.item, size, f"{time.time() - t0:.0f} s, picture used {used.mean():.0%}")


main()
