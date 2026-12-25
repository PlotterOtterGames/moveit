"""art/space/run.sh --make [--again] | --export | --preview [names]   (README.md)"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
import numpy as np  # noqa: E402

import kit  # noqa: E402
import vk  # noqa: E402

flags = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BLEND = os.path.join(HERE, "yjet.blend")
SCRIPT = '''# Writes Yjet!'s models into the game (Alt+P)
import bpy, importlib, os, sys
here = os.path.dirname(bpy.data.filepath)
if here not in sys.path:
    sys.path.insert(0, here)
import export
importlib.reload(export)
export.everything()
'''


def make():
    import things
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for d in (bpy.data.meshes, bpy.data.materials):
        for m in list(d):
            d.remove(m)
    scene = bpy.context.scene

    def shelf(name, objects):
        c = bpy.data.collections.new(name)
        scene.collection.children.link(c)
        for o in objects:
            for q in list(o.users_collection):
                q.objects.unlink(o)
            c.objects.link(o)
            if "tags" in o:
                del o["tags"]
    x, out = 0.0, []
    for i, (n, f) in enumerate(things.THINGS.items()):
        o = f()
        wide = max((v.co.x ** 2 + v.co.y ** 2) ** 0.5 for v in o.data.vertices) + 0.4
        x += wide
        o.location = (-x, 0, 0)
        x += wide
        out.append(o)
    shelf("Things", out)
    t = bpy.data.texts.new("Export to Tundu")
    t.write(SCRIPT)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("made", os.path.basename(BLEND))


def preview(only):
    """Every model as the game lights it (Shaders/YjetThing: roughly), from two sides, then in its other planets' colours: previews/things.png, previews/coats.png."""
    import export
    import look
    vk.PREVIEWS = kit.PREVIEWS
    os.makedirs(kit.PREVIEWS, exist_ok=True)
    look.hide_all()
    look.k.FAR = 400

    def lit(m, sun=(-0.45, 0.72, -0.53)):
        d = np.clip((m.N @ np.array(sun, np.float32) + 0.35) / 1.35, 0, 1)[:, None]
        sky = (0.62 + 0.38 * m.N[:, 1:2]) * (0.30 + 0.70 * m.U[:, :1])
        c = m.C * (look.linear("#8E9BD8") * sky * 0.95 + look.linear("#FFE9C4") * d * (0.45 + 0.55 * m.U[:, :1]))
        return np.clip(c + (m.C * 1.1 - c) * m.U[:, 1:2], 0, 1)

    def pictures(what, out, cols, views, size):
        names = []
        for n, (model, coat, glow) in what.items():
            m = export.Made((model,), coat, glow)
            lo, hi = m.P.min(0), m.P.max(0)
            lo[1] = max(lo[1], 0.0) if n != "Star" else lo[1]
            c, r = (lo + hi) / 2, float(np.linalg.norm(hi - lo)) / 2
            d = r / math.sin(math.radians(13)) * 0.98
            ob = look.show("m", m.P, lit(m), m.F)
            floor = np.array(((-9, 0, -9), (9, 0, -9), (9, 0, 9), (-9, 0, 9)), np.float32)
            g = look.show("g", floor, np.tile(look.linear("#8FCB73" if out == "things" else "#B9C4DA"), (4, 1)), np.array(((0, 2, 1), (0, 3, 2)))) if n != "Star" else None
            for k, (x, y, z) in enumerate(views):
                look.shot(f"t_{n}_{k}", (c[0] + x * d, c[1] + y * d, c[2] + z * d), tuple(c), 26, (size, size), "#A9D8F2")
                names.append(f"t_{n}_{k}")
            for o in (ob, g):
                if o:
                    bpy.data.objects.remove(o, do_unlink=True)
            if out == "things":
                print(n, len(m.F), "triangles", (hi - lo).round(2))
        look.sheet(names, out, cols)
    own = {o.name: (o.name, None, 0.0) for o in bpy.data.collections["Things"].objects if o.type == "MESH" and (not only or o.name in only)}
    pictures(own, "things", 6, ((0.32, 0.30, -0.90), (-0.75, 0.10, 0.65)), 380)
    coats = {n: q for n, q in kit.COATS.items() if q[0] in own}
    if coats and "nocoats" not in only:
        pictures(coats, "coats", 5, ((0.32, 0.30, -0.90),), 380)


if "--make" in flags:
    if os.path.exists(BLEND) and "--again" not in flags:
        print("yjet.blend is there already: --make --again throws its changes away")
    else:
        make()
if any(f in flags for f in ("--export", "--preview")):
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    import export
    if "--export" in flags:
        export.everything()
    if "--preview" in flags:
        preview([f for f in flags if not f.startswith("--")])
