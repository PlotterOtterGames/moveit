"""Pictures to check the ride's models on (Cycles)."""
import math

import bpy
import numpy as np

import kit
import vk
from kit import V


def light():
    s = bpy.context.scene
    w = bpy.data.worlds.new("Sky")
    s.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.75, 1.0, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    d = bpy.data.lights.new("Sun", "SUN")
    d.energy, d.color, d.angle = 4.0, (1.0, 0.80, 0.55), 0.05
    o = bpy.data.objects.new("Sun", d)
    o.rotation_euler = V((0.55, 0.5, 0.75)).to_track_quat("Z", "Y").to_euler()
    s.collection.objects.link(o)


def shoot(path, samples=32, w=1920, h=1080):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    s.cycles.device = "GPU"
    s.cycles.samples, s.cycles.use_denoising, s.cycles.max_bounces = samples, True, 4
    s.view_settings.view_transform = "Standard"
    s.render.resolution_x, s.render.resolution_y = w, h
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("SHOT", path)


def sheet(path):
    """Every model of ride.blend, each scaled to the same size, in rows."""
    bpy.ops.wm.open_mainfile(filepath=kit.BLEND)
    obs = [o for o in bpy.data.objects if o.type == "MESH"]
    cols = 7
    for i, o in enumerate(obs):
        bpy.context.view_layer.update()
        c = np.array([list(q) for q in o.bound_box])
        lo, hi = c.min(0), c.max(0)
        s = 1.7 / max(hi - lo)
        o.scale = (s, s, s)
        o.rotation_euler = (0, 0, math.radians(28))
        m = (lo + hi) / 2 * s
        a = math.radians(28)
        o.location = ((i % cols) * 2.0 - m[0] * math.cos(a) + m[1] * math.sin(a), -m[0] * math.sin(a) - m[1] * math.cos(a), -(i // cols) * 2.0 - m[2])
    light()
    rows = (len(obs) + cols - 1) // cols
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    bpy.context.scene.collection.objects.link(cam)
    cam.data.type, cam.data.ortho_scale = "ORTHO", max(cols * 2.0, rows * 2.0 * 16 / 9) + 0.2
    mid = V(((cols - 1) * 1.0, 0, -(rows - 1) * 1.0))
    cam.location = mid + V((0, -20, 7))
    cam.rotation_euler = (mid - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam
    print("NOTE", [(i // cols, i % cols, o.name) for i, o in enumerate(obs)])
    shoot(path)
