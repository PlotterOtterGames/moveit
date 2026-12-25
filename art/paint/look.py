"""Pictures of the character while it's being made: look.py -- out.png [--turns 0,40,180] [--face open,smile] [--samples 48] [--blend]"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import vk  # noqa: E402

SHINE = {"Pal Blue": (0.30, 0.35, 0), "Pal Foot": (0.34, 0.35, 0), "Pal Gold": (0.30, 0.25, 0.55), "Pal Bristle": (0.62, 0.0, 0), "Pal Eye": (0.12, 0.6, 0), "Pal Glint": (0.5, 0, 0), "Pal Mouth": (0.6, 0, 0), "Pal Tongue": (0.4, 0.2, 0), "Pal Blush": (0.7, 0, 0), "Pal Line": (0.5, 0, 0), "Pal Wood": (0.45, 0.2, 0)}


def shine():
    for m in bpy.data.materials:
        if m.name in SHINE and m.node_tree:
            n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
            r, coat, metal = SHINE[m.name]
            n.inputs["Roughness"].default_value, n.inputs["Coat Weight"].default_value, n.inputs["Metallic"].default_value = r, coat, metal
            n.inputs["Coat Roughness"].default_value = 0.08
            if m.name in ("Pal Blue", "Pal Foot", "Pal Bristle", "Pal Blush"):
                n.inputs["Subsurface Weight"].default_value = 0.08
                n.inputs["Subsurface Radius"].default_value = (0.05, 0.03, 0.02)
            if m.name == "Pal Glint":
                n.inputs["Emission Color"].default_value, n.inputs["Emission Strength"].default_value = (1, 1, 1, 1), 0.7


def light(name, at, size, power, colour, to=(0, 0, 0.6)):
    d = bpy.data.lights.new(name, "AREA")
    d.shape, d.size, d.energy, d.color = "DISK", size, power, colour
    o = bpy.data.objects.new(name, d)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)
    return o


def studio(samples=48, backdrop="#F3E4BF", clear=False):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.samples, s.cycles.use_denoising = samples, True
    s.cycles.device = "CPU"
    s.view_settings.view_transform = "Standard"
    s.render.film_transparent = clear
    w = bpy.data.worlds.new("Studio")
    s.world = w
    w.use_nodes = True
    n = w.node_tree.nodes["Background"]
    n.inputs[0].default_value, n.inputs[1].default_value = (*[vk.lin(v) for v in vk.rgb(backdrop)], 1), 0.62
    light("Key", (-2.2, -2.6, 3.2), 1.6, 105, (1.0, 0.96, 0.90))
    light("Fill", (2.8, -2.4, 1.4), 2.4, 26, (0.92, 0.95, 1.0))
    light("Rim", (1.4, 2.4, 2.6), 1.2, 70, (1.0, 0.97, 0.92))


def camera(turn=0, height=1.36, mid=0.575, w=420, h=560, up=6):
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
        if o.name.startswith(("eyes", "mouth")):
            o.hide_render = o.name.split()[1] not in face


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("--turns", default="0,35,180")
    ap.add_argument("--face", default="open,smile")
    ap.add_argument("--samples", type=int, default=40)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    import pal
    obs = pal.build()
    print("TRIS", {o.name: vk.tris(vk.made(o)) for o in obs})
    shine()
    studio(a.samples)
    faces = a.face.split("/")
    k = 0
    for f in faces:
        for t in a.turns.split(","):
            show(f.split(","))
            camera(float(t))
            shoot(f"{a.out}.{k}.png")
            k += 1
    print("SHOTS", k)
