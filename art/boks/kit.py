"""Building blocks for Boks!'s own look (2026-12-25; inside Blender 5.1, headless). Shapes are written in UNITY coordinates (x right, y up, z ahead,
metres) with art/ring/common.py's Piece; every stuff is an ordinary Principled material, so that anybody can change it in Blender by hand."""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.append(os.path.join(REPO, "art", "ring"))
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
import common as k  # noqa: E402
from common import Piece, U, WHITE, linear, rgb  # noqa: E402,F401



def load(name, *path):
    """Another folder's module under a name of its own."""
    import importlib.util
    spec = importlib.util.spec_from_file_location(name, os.path.join(REPO, "art", *path))
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


rb = load("ring_boxers", "ring", "boxers.py")  # the head's shape, the way hair is made
ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Ring", "Art")
FACES = os.path.join(ART, "boks_faces.png")
PREVIEWS = os.path.join(HERE, "previews")
TAU = 2 * math.pi
k.ART, k.PREVIEWS = ART, PREVIEWS


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def back(v):
    """A Blender place in Unity's axes."""
    return Vector((-v.x, v.z, -v.y))


def stuff(name, colour, rough=0.55, spec=0.4, coat=0.0, sheen=0.0, glow=0.0, metal=0.0):
    """A plain material, once per name."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
    c = (*linear(colour), 1.0)
    m.diffuse_color = c
    for key, v in {"Base Color": c, "Roughness": rough, "Specular IOR Level": spec, "Coat Weight": coat, "Coat Roughness": 0.18, "Sheen Weight": sheen, "Metallic": metal}.items():
        n.inputs[key].default_value = v
    if glow:
        n.inputs["Emission Color"].default_value, n.inputs["Emission Strength"].default_value = c, glow
    return m


def node_of(m, kind="BSDF_PRINCIPLED"):
    return next(q for q in m.node_tree.nodes if q.type == kind)


def give(ob, *mats, rule=None):
    """Its materials; rule(centre of a face in Unity's axes, its normal) -> which of them."""
    ob.data.materials.clear()
    for m in mats:
        ob.data.materials.append(m)
    if rule:
        for f in ob.data.polygons:
            f.material_index = rule(back(f.center), back(f.normal))
    return ob


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def cycles(samples=64, bounces=6, exposure=0.0):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = kind
            prefs.get_devices()
            for d in prefs.devices:
                d.use = d.type == kind
            s.cycles.device = "GPU"
            break
        except TypeError:
            continue
    s.cycles.samples, s.cycles.use_denoising, s.cycles.max_bounces, s.cycles.sample_clamp_indirect = samples, True, bounces, 4.0
    s.cycles.transparent_max_bounces = 16
    s.cycles.denoising_use_gpu = False      # (two at once ran out of its memory)
    s.view_settings.view_transform, s.view_settings.look, s.view_settings.exposure = "Standard", "None", exposure


def film(path, eye, pitch=None, look=None, yaw=0.0, fov=30.0, size=(1920, 1080), roll=0.0, clear_back=False):
    """What a Unity camera there sees (fov upright, pitch down in degrees)."""
    s = bpy.context.scene
    cam = bpy.data.cameras.new("cam")
    ob = bpy.data.objects.new("cam", cam)
    s.collection.objects.link(ob)
    a = U(eye)
    if look is None:
        p, w = math.radians(pitch), math.radians(yaw)
        look = (eye[0] + math.sin(w) * math.cos(p), eye[1] - math.sin(p), eye[2] + math.cos(w) * math.cos(p))
    ob.location = a
    ob.rotation_euler = (U(look) - a).to_track_quat("-Z", "Y").to_euler()
    cam.sensor_fit, cam.angle, cam.clip_start, cam.clip_end = "VERTICAL", math.radians(fov), 0.02, 900
    s.camera = ob
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = *size, 100
    s.render.film_transparent = clear_back
    s.render.image_settings.file_format, s.render.image_settings.color_mode = "PNG", "RGBA" if clear_back else "RGB"
    os.makedirs(os.path.dirname(path), exist_ok=True)
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(ob, do_unlink=True)


def lamp(kind, at, to, power, colour="#FFFFFF", size=2.0, angle=None):
    L = bpy.data.lights.new(kind, kind)
    L.energy, L.color = power, linear(colour)
    if kind == "AREA":
        L.shape, L.size = "DISK", size
    elif kind == "SUN":
        L.angle = math.radians(angle or 3)
    elif kind == "SPOT":
        L.spot_size, L.spot_blend, L.shadow_soft_size = math.radians(angle or 40), 0.6, size
    else:
        L.shadow_soft_size = size
    ob = bpy.data.objects.new(kind, L)
    a, b = U(at), U(to)
    ob.location, ob.rotation_euler = a, (b - a).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(ob)
    return ob


def sky(stops, strength=1.0, seen=1.0):
    """A world of upright bands: [(how high -1 .. 1, colour)]. `seen`: how bright the camera itself sees it."""
    s = bpy.context.scene
    w = s.world = bpy.data.worlds.new("sky")
    w.use_nodes = True
    nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    tc, sep, ramp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    m = nt.nodes.new("ShaderNodeMath")
    m.operation = "MULTIPLY_ADD"
    m.inputs[1].default_value = m.inputs[2].default_value = 0.5
    nt.links.new(sep.outputs[2], m.inputs[0])
    nt.links.new(m.outputs[0], ramp.inputs[0])
    e = ramp.color_ramp.elements
    while len(e) > 1:
        e.remove(e[-1])
    for i, (h, c) in enumerate(stops):
        q = e[0] if i == 0 else e.new(h * 0.5 + 0.5)
        q.position, q.color = h * 0.5 + 0.5, (*linear(c), 1)
    nt.links.new(ramp.outputs[0], bg.inputs[0])
    lp, mix = nt.nodes.new("ShaderNodeLightPath"), nt.nodes.new("ShaderNodeMix")
    mix.inputs[2].default_value, mix.inputs[3].default_value = strength, seen
    nt.links.new(lp.outputs[0], mix.inputs[0])
    nt.links.new(mix.outputs[0], bg.inputs[1])
