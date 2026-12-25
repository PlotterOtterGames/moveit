"""Pictures of Zana while she's being made: blender ... --python look.py -- out [--turns 0,40,180] [--face open,smile,calm] [--samples 48] [--mid 0.62 --height 1.45]"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import vk  # noqa: E402

# roughness, coat, how much light goes into it, sheen, metal
SHINE = {"Zana Skin": (0.50, 0.0, 0.14, 0, 0), "Zana Hair": (0.36, 0.0, 0, 0, 0), "Zana Dress": (0.42, 0.25, 0, 0.25, 0), "Zana Boot": (0.42, 0.25, 0, 0.25, 0), "Zana Gold": (0.28, 0, 0, 0, 0.55), "Zana Iris": (0.35, 0, 0, 0, 0), "Zana Rim": (0.35, 0, 0, 0, 0),
         "Zana Pupil": (0.30, 0, 0, 0, 0), "Zana White": (0.35, 0, 0, 0, 0), "Zana Glint": (0.5, 0, 0, 0, 0)}


def shine():
    for m in bpy.data.materials:
        if m.name in SHINE and m.node_tree:
            n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
            I = n.inputs
            I["Roughness"].default_value, I["Coat Weight"].default_value, sub, I["Sheen Weight"].default_value, I["Metallic"].default_value = SHINE[m.name]
            I["Coat Roughness"].default_value = 0.25
            if sub:
                I["Subsurface Weight"].default_value = sub
                I["Subsurface Radius"].default_value = (0.03, 0.012, 0.007)
            if m.name == "Zana Glint":
                I["Emission Color"].default_value, I["Emission Strength"].default_value = (1, 1, 1, 1), 0.9


def light(name, at, size, power, colour, to=(0, 0, 0.95)):
    d = bpy.data.lights.new(name, "AREA")
    d.shape, d.size, d.energy, d.color = "DISK", size, power, colour
    o = bpy.data.objects.new(name, d)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)
    return o


def gpu(samples):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    p = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            p.compute_device_type = kind
            p.get_devices()
            if any(d.type == kind for d in p.devices):
                for d in p.devices:
                    d.use = d.type == kind
                s.cycles.device = "GPU"
                break
        except TypeError:
            pass
    s.cycles.samples, s.cycles.use_denoising = samples, True


def studio(samples=48, backdrop="#A9BBC6", clear=False):
    gpu(samples)
    s = bpy.context.scene
    s.view_settings.view_transform = "Standard"
    s.render.film_transparent = clear
    w = bpy.data.worlds.new("Studio")
    s.world = w
    w.use_nodes = True
    n = w.node_tree.nodes["Background"]
    n.inputs[0].default_value, n.inputs[1].default_value = (*[vk.lin(v) for v in vk.rgb(backdrop)], 1), 0.60
    light("Key", (-2.0, -2.8, 3.0), 1.4, 105, (1.0, 0.95, 0.88))
    light("Fill", (2.8, -2.4, 1.2), 2.4, 24, (0.90, 0.95, 1.0))
    light("Rim", (1.5, 2.3, 2.6), 1.2, 90, (1.0, 0.95, 0.85))


def camera(turn=0, height=2.05, mid=0.92, w=820, h=900, up=4):
    s = bpy.context.scene
    c = s.camera or bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    if not s.camera:
        s.collection.objects.link(c)
        s.camera = c
    c.data.lens, c.data.sensor_height, c.data.sensor_fit = 85, 24, "VERTICAL"
    d = height / (24 / 85)
    a, e = math.radians(turn), math.radians(up)
    c.location = (math.sin(a) * d * math.cos(e), -math.cos(a) * d * math.cos(e), mid + d * math.sin(e))
    c.rotation_euler = (Vector((0, 0, mid)) - Vector(c.location)).to_track_quat("-Z", "Y").to_euler()
    s.render.resolution_x, s.render.resolution_y = w, h


def show(face):
    for o in bpy.data.objects:
        if o.name.startswith(("eyes", "mouth", "brows")):
            o.hide_render = o.name.split()[1] not in face


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("--turns", default="0,38,180")
    ap.add_argument("--face", default="open,smile,calm")
    ap.add_argument("--samples", type=int, default=40)
    ap.add_argument("--mid", type=float, default=0.92)
    ap.add_argument("--height", type=float, default=2.05)
    ap.add_argument("--fine", type=int, default=2)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    clear()
    import zana
    obs = zana.build()
    print("TRIS", {o.name: (len(o.data.polygons) * 2, vk.tris(vk.made(o))) for o in obs})
    for o in obs:
        for m in o.modifiers:
            if m.type == "SUBSURF":
                m.levels = m.render_levels = a.fine
    shine()
    studio(a.samples)
    k = 0
    for f in a.face.split("/"):
        for t in a.turns.split(","):
            show(f.split(","))
            camera(float(t), a.height, a.mid)
            shoot(f"{a.out}.{k}.png")
            k += 1
    print("SHOTS", k)
