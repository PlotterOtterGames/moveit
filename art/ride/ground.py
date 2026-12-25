"""The picture the ground wears (2026-12-25; inside Blender, called by world.py): its colours (grass in soft patches, sandy paths, the beach), and, apart, the light on it: how much sun
(red) and sky (green) reaches every spot past the trees, the tents and the ride; blue: how much of it is grass (the game lays fine dabs on that)."""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

import kit
import models
import vk
import world_plan as W

WIDE = 2048


def colours():
    x0, x1, y0, y1 = models.W_X0, models.W_X1, models.W_Y0, models.W_Y1
    h = int(round(WIDE * (y1 - y0) / (x1 - x0)))
    x, y = np.meshgrid(x0 + (np.arange(WIDE) + 0.5) * (x1 - x0) / WIDE, y0 + (np.arange(h) + 0.5) * (y1 - y0) / h)
    z = W.land(x, y)
    s = W.smooth
    g, g2, g3, sand, wet = [np.array(vk.rgb(c)) for c in ("#6CC457", "#B2E063", "#33965E", "#F9DCA2", "#E7C08A")]
    a = 0.5 + 0.60 * W.cloudy(x * 0.075, y * 0.10, 11) + 0.2 * W.cloudy(x * 0.22, y * 0.3, 12)
    c = g + (g2 - g) * s(0.40, 0.95, a)[..., None] + (g3 - g) * (0.8 * s(0.50, 0.02, a))[..., None]
    c = c * (1 + 0.05 * W.cloudy(x * 2.2, y * 0.9, 21))[..., None]
    d = W.path_far(x, y) + 0.35 * W.cloudy(x * 0.8, y * 0.8, 7) + 0.10 * W.cloudy(x * 2.6, y * 2.6, 8)
    on = 1 - s(1.50, 1.68, d)
    c = c + (g3 * 0.95 - c) * (0.45 * (1 - s(1.6, 2.5, d)) * (1 - on))[..., None]
    path = np.array(vk.rgb("#FFD9A0")) * (1 + 0.03 * W.cloudy(x * 3, y * 3, 5))[..., None]
    path = path * (1 - 0.10 * s(1.15, 1.55, d))[..., None]
    c = c + (path - c) * on[..., None]
    b = s(1.95, 1.35, z + 0.14 * W.cloudy(x * 0.6, y * 0.6, 9) + 0.05 * W.cloudy(x * 2.2, y * 2.2, 10)) * s(60, 80, y)
    c = c + (sand * (1 + 0.025 * W.cloudy(x * 1.4, y * 4.0, 6))[..., None] - c) * b[..., None]
    c = c + (wet - c) * (s(0.35, 0.05, z) * 0.8)[..., None]
    grass = (1 - on) * (1 - b)
    return np.clip(c, 0, 1), grass


def lit(all_):
    """(sun, sky) as pictures the same way up as colours()."""
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    c = s.cycles
    c.device, c.samples, c.use_denoising, c.use_adaptive_sampling, c.max_bounces, c.diffuse_bounces = "GPU", 48, True, False, 0, 0
    c.pixel_filter_type, c.filter_width = "BLACKMAN_HARRIS", 1.5
    s.view_settings.view_transform = "Raw"
    from world import S, SI, SUN
    m = bpy.data.materials.new("White")
    m.use_nodes = True
    n = m.node_tree
    n.nodes.clear()
    d, o = n.nodes.new("ShaderNodeBsdfDiffuse"), n.nodes.new("ShaderNodeOutputMaterial")
    d.inputs[0].default_value = (1, 1, 1, 1)
    n.links.new(d.outputs[0], o.inputs[0])
    made, meshes = [], {}
    for t in all_:
        f = t.forms[min(1, len(t.forms) - 1)]
        me = meshes.get(id(f))
        if me is None:
            me = bpy.data.meshes.new("Lit")
            co = f.P @ S[:3, :3].T
            k = len(f.F)
            me.vertices.add(len(co)); me.vertices.foreach_set("co", co.astype(np.float32).ravel())
            me.loops.add(k * 3); me.loops.foreach_set("vertex_index", f.F.ravel().astype(np.int32))
            me.polygons.add(k); me.polygons.foreach_set("loop_start", np.arange(0, k * 3, 3)); me.polygons.foreach_set("loop_total", np.full(k, 3))
            me.polygons.foreach_set("use_smooth", np.ones(k, bool))
            me.update()
            me.materials.append(m)
            meshes[id(f)] = me
        ob = bpy.data.objects.new("Lit", me)
        ob.matrix_world = Matrix((S @ t.m @ SI).tolist())
        ob.visible_camera = t.ground
        s.collection.objects.link(ob)
        made.append(ob)
    x0, x1, y0, y1 = models.W_X0, models.W_X1, models.W_Y0, models.W_Y1
    cam = bpy.data.objects.new("Above", bpy.data.cameras.new("Above"))
    s.collection.objects.link(cam)
    cam.data.type, cam.data.ortho_scale, cam.data.clip_end = "ORTHO", x1 - x0, 500
    # (Blender's axes have x and y the other way round: S)
    cam.matrix_world = Matrix.Translation((-(x0 + x1) / 2, -(y0 + y1) / 2, 200)) @ Matrix.Rotation(math.pi, 4, "Z")
    s.camera = cam
    h = int(round(WIDE * (y1 - y0) / (x1 - x0)))
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = WIDE, h, 100
    s.render.image_settings.file_format, s.render.image_settings.color_mode, s.render.image_settings.color_depth = "OPEN_EXR", "RGB", "32"
    w = bpy.data.worlds.new("Sky")
    s.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (1, 1, 1, 1)
    lamp = bpy.data.lights.new("Sun", "SUN")
    lamp.angle = math.radians(3.5)
    sun = bpy.data.objects.new("Sun", lamp)
    way = Vector((S[:3, :3] @ np.array(SUN)).tolist())
    sun.rotation_euler = way.to_track_quat("Z", "Y").to_euler()
    s.collection.objects.link(sun)
    import OpenImageIO as oiio
    out = []
    for name, power, sky in (("sun", math.pi, 0.0), ("sky", 0.0, 1.0)):
        lamp.energy, bg.inputs[1].default_value = power, sky
        p = os.path.join(kit.OUT, f"ground_{name}.exr")
        s.render.filepath = p
        bpy.ops.render.render(write_still=True)
        q = oiio.ImageInput.open(p)
        a = q.read_image(0, 0, 0, 1, "float").reshape(h, WIDE)
        q.close()
        out.append(a[::-1])
    for ob in made + [cam, sun]:
        bpy.data.objects.remove(ob, do_unlink=True)
    return np.clip(out[0] / SUN.y, 0, 1), np.clip(out[1], 0, 1)


def save(name, a):
    """a: rows from the south (y0) up; as a picture north is up."""
    import OpenImageIO as oiio
    p = os.path.join(kit.ART, name)
    q = oiio.ImageOutput.create(p)
    a = np.clip(np.round(a[::-1] * 255), 0, 255).astype(np.uint8)
    q.open(p, oiio.ImageSpec(a.shape[1], a.shape[0], 3, "uint8"))
    q.write_image(a.copy())
    q.close()


def make(all_, track):
    c, grass = colours()
    sun, sky = lit(all_)
    save("ride_ground.png", c)
    save("ride_ground_light.png", np.stack([sun, 0.40 + 0.60 * sky, grass], -1))
    save("ride_ground_look.png", np.clip(c * (0.55 * (0.4 + 0.6 * sky)[..., None] * np.array((0.8, 0.9, 1.1)) + 0.62 * sun[..., None] * np.array((1.0, 0.92, 0.75))), 0, 1))
    os.replace(os.path.join(kit.ART, "ride_ground_look.png"), os.path.join(kit.PREVIEWS, "ground.png"))
