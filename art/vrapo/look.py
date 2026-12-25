"""Pictures of the models as the game draws them (its sums, its colours): art/vrapo/run.sh --preview"""
import math
import os
import sys

import bpy
import numpy as np

import vk

sys.path.append(os.path.join(vk.REPO, "art", "ring"))
import common as k  # noqa: E402


def linear(h):
    return np.array([vk.lin(v) for v in vk.rgb(h)], np.float32)


# the hours' light, as RunnerWorld.cs has it: the sky's, the sun's, the haze's, the top of the sky
HOUR = dict(sky="#A9B6E0", sun="#F2D6A4", haze="#F3E6D8", far="#C3D8F2", top="#5BA4EA")


def daylight(m, start=26.0, end=150.0, curve=True, fixed=None, hour=HOUR):
    """What the game's shader makes of a mesh (Tundu/VrapoPlace)."""
    A, S, Hz = linear(hour["sky"]), linear(hour["sun"]), linear(hour["haze"])
    P = m.P.copy()
    c = m.C * (A * m.L[:, :1] + S * m.L[:, 1:2])
    k_ = np.clip((P[:, 2] - start) / (end - start), 0, 1)[:, None] if fixed is None else np.broadcast_to(fixed, (len(P), 1))
    c = c * (1 - k_) + (Hz * (1 - k_) + linear(hour["far"]) * k_) * k_
    if curve:
        P[:, 1] -= 0.0009 * P[:, 2] ** 2
    return P, c


def floor(m, sand="#EDB870", trod="#C98B52", shade=None, **kw):
    """What Tundu/VrapoGround makes of the floor, without its picture."""
    q = type(m)(m.P, m.N, m.C.copy(), m.W, m.L, m.F)
    on = np.abs(m.P[:, 0]) < 3.9
    q.C[on] = (linear(sand) * (1 - 0.6 * m.W[:, None]) + linear(trod) * 0.6 * m.W[:, None])[on]
    return daylight(q, **kw)


def show(name, P, c, F, alpha=None):
    me = bpy.data.meshes.new(name)
    B = np.stack([-P[:, 0], -P[:, 2], P[:, 1]], 1)
    me.from_pydata(B.tolist(), [], F[:, ::-1].tolist())
    a = me.color_attributes.new("Look", "FLOAT_COLOR", "POINT")
    a.data.foreach_set("color", np.concatenate([c, np.ones((len(c), 1))], 1).astype(np.float32).ravel())
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    m = bpy.data.materials.get("Look")
    if not m:
        m = bpy.data.materials.new("Look")
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        o, e, v = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeEmission"), nt.nodes.new("ShaderNodeVertexColor")
        v.layer_name = "Look"
        nt.links.new(v.outputs[0], e.inputs[0])
        nt.links.new(e.outputs[0], o.inputs[0])
        m.use_backface_culling = True
    me.materials.append(m)
    return ob


def shot(name, eye, look, fov, size=(900, 600), back="#BFDDF4"):
    k.FAR = 600
    path = os.path.join(vk.PREVIEWS, name + ".png")
    k.render(path, eye, look, fov, size, back)
    return path


def sheet(names, out, cols):
    """Several pictures side by side."""
    ims = []
    for n in names:
        im = bpy.data.images.load(os.path.join(vk.PREVIEWS, n + ".png"))
        a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
        im.pixels.foreach_get(a)
        ims.append(a.reshape(im.size[1], im.size[0], 4))
        bpy.data.images.remove(im)
        os.remove(os.path.join(vk.PREVIEWS, n + ".png"))
    h, w = ims[0].shape[:2]
    rows = (len(ims) + cols - 1) // cols
    big = np.ones((rows * h, cols * w, 4), np.float32)
    for i, a in enumerate(ims):
        r, c = rows - 1 - i // cols, i % cols
        big[r * h:(r + 1) * h, c * w:(c + 1) * w] = a
    im = bpy.data.images.new(out, cols * w, rows * h)
    im.pixels.foreach_set(big.ravel())
    im.filepath_raw = os.path.join(vk.PREVIEWS, out + ".png")
    im.file_format = "PNG"
    im.save()


def hide_all():
    for o in list(bpy.data.objects):
        o.hide_render = True


def garden(things, out, cols=6, cell=(330, 330), ground="#7DBB58"):
    """Every thing by itself, near and as its far twin is, on a bit of ground."""
    hide_all()
    names = []
    for n, m, r, tall in things:
        P, c = daylight(m, curve=False, fixed=0.0)
        a = show("g", P, c, m.F)
        w = max(r * 1.05, tall * 0.55, 0.3)
        b = show("floor", np.array([(-60, -0.001, -60), (60, -0.001, -60), (60, -0.001, 60), (-60, -0.001, 60)], np.float32), np.tile(linear(ground) * 0.9, (4, 1)), np.array([(0, 2, 1), (0, 3, 2)]))
        d = w * 4.6
        shot("g_" + n, (0.25 * d, tall * 0.5 + 0.42 * d, -d), (0, tall * 0.46, 0), 26, cell, "#BFDDF4")
        names.append("g_" + n)
        for o in (a, b):
            bpy.data.objects.remove(o, do_unlink=True)
    sheet(names, out, cols)


# ---- Dino, as Tundu/VrapoToy draws him

DARK = (0.27, 0.34, 0.52)       # (the shader's numbers)
RIM = (1.0, 0.93, 0.72)


def ball():
    im = bpy.data.images.load(os.path.join(vk.ART, "vrapo_light.png"))
    im.colorspace_settings.name = "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)


def toy(ob, eye, light):
    """His mesh as posed now, coloured for an eye at that place."""
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    me = ob.evaluated_get(dg).to_mesh()
    me.calc_loop_triangles()
    n = len(me.loops)
    v, no, co = np.empty(n, np.int32), np.empty(n * 3, np.float32), np.empty(len(me.vertices) * 3, np.float32)
    me.loops.foreach_get("vertex_index", v)
    me.corner_normals.foreach_get("vector", no)
    me.vertices.foreach_get("co", co)
    c, sh = np.empty(n * 4, np.float32), np.empty(n * 2, np.float32)
    me.color_attributes["Col"].data.foreach_get("color", c)
    me.uv_layers["Shine"].data.foreach_get("uv", sh)
    F = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("loops", F)
    P, no, c, sh, F = co.reshape(-1, 3)[v], no.reshape(-1, 3), c.reshape(-1, 4), sh.reshape(-1, 2), F.reshape(-1, 3)
    unity = lambda a: np.stack([-a[:, 0], a[:, 2], -a[:, 1]], 1)
    P, no = unity(P), unity(no)
    f = P - np.array(eye, np.float32)
    f /= np.linalg.norm(f, axis=1, keepdims=True)
    r = np.cross(np.array([0, 1, 0], np.float32), f)
    r /= np.linalg.norm(r, axis=1, keepdims=True)
    u = np.cross(f, r)
    x, y = (no * r).sum(1), (no * u).sum(1)
    h, w = light.shape[:2]
    m = light[np.clip(((y * 0.49 + 0.5) * h).astype(int), 0, h - 1), np.clip(((x * 0.49 + 0.5) * w).astype(int), 0, w - 1)]
    ao, glow = c[:, 3:4], sh[:, 1:2]
    k_ = m[:, :1] * ao
    lit = c[:, :3] * (np.array(DARK) * (1 - k_) + k_)
    lit = lit + ao * (m[:, 1:2] * 0.07 + m[:, 2:3] * sh[:, :1] + m[:, 3:4] * 0.52 * np.array(RIM))
    lit = lit * (1 - glow) + c[:, :3] * glow
    ob.evaluated_get(dg).to_mesh_clear()
    return show("toy", P, np.clip(lit, 0, 1), F[:, ::-1])


def dino_shot(ob, light, name, eye, look, fov, size, back="#A8D88A"):
    a = toy(ob, eye, light)
    b = show("floor", np.array([(-60, -0.001, -60), (60, -0.001, -60), (60, -0.001, 60), (-60, -0.001, 60)], np.float32), np.tile(linear("#EDB870"), (4, 1)), np.array([(0, 2, 1), (0, 3, 2)]))
    shot(name, eye, look, fov, size, back)
    for o in (a, b):
        bpy.data.objects.remove(o, do_unlink=True)
