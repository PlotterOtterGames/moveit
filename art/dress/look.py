"""Pictures of the wardrobe while it's being made: blender --background --factory-startup --python look.py -- <out.png> <what...>"""
import importlib
import math
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kit  # noqa: E402
import ties  # noqa: E402


def weights(ob):
    """n x bones, worked out from the ties (weights past 1 kept)."""
    names = list(ties.TIES)
    me = ob.data
    tie = [0] * len(me.vertices)
    me.attributes["tie"].data.foreach_get("value", tie)
    W = np.zeros((len(me.vertices), len(ties.BONES)))
    for i, v in enumerate(me.vertices):
        for b, w in ties.TIES[names[tie[i]]](v.co).items():
            W[i, ties.B[b]] = w
    return W


def pose(ob, M, shift=(0, 0, 0)):
    """A posed copy (as the game's vertex shader does it)."""
    me = ob.data
    P = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", P)
    P = np.concatenate([P.reshape(-1, 3), np.ones((len(me.vertices), 1))], 1)
    W = weights(ob)
    A = np.array([M[b] for b in ties.BONES])
    Q = np.einsum("nb,bij,nj->ni", W, A, P)[:, :3] + np.array(shift)
    c = ob.copy()
    c.data = me.copy()
    c.data.vertices.foreach_set("co", Q.ravel())
    c.data.update()
    bpy.context.scene.collection.objects.link(c)
    return c


POSES = {
    "rest": dict(),
    "stand": dict(lu=0.14, lf=0.10, ru=0.14, rf=0.10),
    "up": dict(lu=2.6, lf=2.75, ru=1.6, rf=2.4),
    "hips": dict(lu=0.75, lf=-1.2, ru=0.75, rf=-1.2),
    "reach": dict(lu=1.35, lf=1.5, ru=0.5, rf=0.4, rfwd=(1.1, 1.3)),
}


def tint(colours):
    """The chosen colours on the tinted stuffs, per object (the game does it with the mask)."""
    for ob in list(bpy.context.scene.collection.objects):
        c = colours.get(ob.get("item", ""))
        if not c or ob.type != "MESH":
            continue
        for i, slot in enumerate(ob.material_slots):
            m = slot.material
            if m and m.get("tint"):
                n = m.name + " " + c
                k = bpy.data.materials.get(n)
                if k is None:
                    k = m.copy()
                    k.name = n
                    p = k.node_tree.nodes["Principled BSDF"]
                    base = p.inputs["Base Color"].default_value[:]
                    rgb = kit.srgb(c)
                    p.inputs["Base Color"].default_value = tuple(min(1, b / 0.67 * v) for b, v in zip(base[:3], rgb)) + (1,)
                ob.data.materials[i] = k


def rows(wear, out, poses=("rest",), turns=(0,), doll=False, colours=None, zoom=None, w=560, h=840):
    """One picture a pose and turn, side by side."""
    import subprocess
    obs = [o for o in bpy.context.scene.collection.objects if o.type == "MESH"]
    tint(colours or {})
    shots = []
    for pn in poses:
        for t in turns:
            made = []
            if pn != "rest" or doll:
                j = ties.person(doll=doll, **POSES[pn]) if pn != "rest" else ties.person(lu=ties.ARM, lf=ties.ARM, ru=ties.ARM, rf=ties.ARM, doll=doll)
                j = ties.turned(j, math.radians(t))
                M = ties.bones(j, yaw=math.radians(t), wide_s=0.335 if doll else 0.40, wide_h=0.215 if doll else 0.24, head_scale=ties.DOLL_HEAD if doll else 1.0)
                made = [pose(o, M) for o in obs]
                for o in obs:
                    o.hide_render = True
                turn = 0
            else:
                turn = -math.radians(t)
            at, height = ((0, -8, -1.05), 4.5) if zoom is None else zoom
            kit.camera(at, height, w, h, turn)
            p = f"{out}.{len(shots)}.png"
            kit.shoot(p)
            shots.append(p)
            for c in made:
                bpy.data.objects.remove(c)
            for o in obs:
                o.hide_render = False
    print("SHOTS " + " ".join(shots))


def build(names, face="open,smile"):
    """face: which of the doll's eyes and mouths show."""
    _build(names)
    for o in list(bpy.context.scene.collection.objects):
        if o.get("shows") and o.name.split()[-1] not in face.split(","):
            bpy.data.objects.remove(o)


def _build(names):
    """`module.function`: made by a script. `@item`: as it is in wardrobe.blend."""
    items = [n[1:] for n in names if n[0] == "@"]
    if items:
        with bpy.data.libraries.load(os.path.join(HERE, "wardrobe.blend"), link=False) as (there, here):
            here.collections = items
        for c in here.collections:
            for o in list(c.objects):
                if o.type == "MESH" and not o.name.startswith("body for "):
                    bpy.context.scene.collection.objects.link(o)
                    o.location = (0, 0, 0)
                    o.hide_render = False
                    o.hide_set(False)
    for n in names:
        if n[0] == "@":
            continue
        mod, _, fn = n.partition(".")
        m = importlib.import_module(mod)
        for f in (m.ALL if not fn else [getattr(m, fn)]):
            f()


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("what", nargs="+")
    ap.add_argument("--poses", default="rest")
    ap.add_argument("--turns", default="0")
    ap.add_argument("--doll", action="store_true")
    ap.add_argument("--zoom", help="x,z,height")
    ap.add_argument("--colour", action="append", default=[], help="item=#RRGGBB")
    ap.add_argument("--face", default="open,smile", help="the doll's eyes (open, shut, happy) and mouth (smile, grin, oh)")
    ap.add_argument("--samples", type=int, default=40)
    ap.add_argument("--size", default="560x840")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    kit.clear()
    build(a.what, a.face)
    kit.studio(a.samples)
    z = None
    if a.zoom:
        x, zz, hh = map(float, a.zoom.split(","))
        z = ((x, -8, zz), hh)
    w, h = map(int, a.size.split("x"))
    rows(a.what, a.out, a.poses.split(","), [float(t) for t in a.turns.split(",")], a.doll, dict(c.split("=") for c in a.colour), z, w, h)
