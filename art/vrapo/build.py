"""art/vrapo/run.sh --make [--again] | --export | --preview | --dino (only a look at a newly made Dino)   (README.md)"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
import numpy as np  # noqa: E402

import vk  # noqa: E402

flags = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BLEND = os.path.join(HERE, "vrapo.blend")
SCRIPT = '''# Writes Vrapo!'s models into the game (Alt+P)
import bpy, importlib, os, sys
here = os.path.dirname(bpy.data.filepath)
if here not in sys.path:
    sys.path.insert(0, here)
import export
importlib.reload(export)
export.everything()
'''


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for d in (bpy.data.meshes, bpy.data.materials, bpy.data.armatures, bpy.data.actions):
        for m in list(d):
            d.remove(m)


def make():
    import dino
    import pieces
    import plants
    import rig
    import valley
    clear()
    scene = bpy.context.scene

    def shelf(name, objects):
        c = bpy.data.collections.new(name)
        scene.collection.children.link(c)
        for o in objects:
            for q in list(o.users_collection):
                q.objects.unlink(o)
            c.objects.link(o)
    b = dino.body()
    d, f, face = dino.details(b)
    arm = rig.rig([b, d, f], face)
    rig.animate(arm)
    shelf("Dino", [arm, b, d, f])
    x = 4.0
    obs = []
    for n, f in pieces.OBSTACLES.items():
        o = f()
        w = max(3.0, (max(v.co.x for v in o.data.vertices) - min(v.co.x for v in o.data.vertices)) + 1.5)
        o.location = (-(x + w / 2), 0, 0)
        x += w
        obs.append(o)
    shelf("Obstacles", obs)
    x, sc, twins = 0.0, [], []
    for n, f in list(plants.SCENERY.items()) + [("Nest", pieces.nest)]:
        o = f()
        w = max((v.co.x ** 2 + v.co.y ** 2) ** 0.5 for v in o.data.vertices) + 0.6
        x += w
        o.location = (-x, -14, 0)
        sc.append(o)
        if n != "Nest":
            q = plants.twin(f)
            q.location = (-x, -30, 0)
            twins.append(q)
        x += w
    shelf("Plants", sc)
    shelf("Plants further off", twins)
    cl = [valley.cloud(i) for i in range(3)]
    for i, o in enumerate(cl):
        o.location = (-(i * 30), -50, 6)
    shelf("Clouds", cl)
    for o in bpy.data.objects:
        if "tags" in o:
            del o["tags"]
    t = bpy.data.texts.new("Export to Tundu")
    t.write(SCRIPT)
    scene.render.fps = 30
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("made", os.path.basename(BLEND))


def pose(clip, f):
    arm = bpy.data.objects["DinoRig"]
    arm.animation_data_create()
    arm.animation_data.action = bpy.data.actions[clip]
    arm.animation_data.action_slot = arm.animation_data.action.slots[0]
    bpy.context.scene.frame_set(f)


def dino_pictures():
    import export
    import look
    look.hide_all()
    ob, arm = export.dino_mesh()
    ob.hide_render = True
    light = look.ball()
    names = []
    pose("Idle", 1)
    for eye in ((0, 1.6, 6.4), (4.4, 2.0, 4.4), (6.4, 1.4, -0.3), (0, 4.0, -6.2)):
        look.dino_shot(ob, light, f"d{len(names)}", eye, (0, 0.92, -0.1), 20, (520, 560))
        names.append(f"d{len(names)}")
    look.sheet(names, "dino", 4)
    names = []
    for clip, f in (("Run", 1), ("Run", 5), ("Run", 9), ("Jump", 1), ("Jump", 6), ("Jump", 10), ("Jump", 17), ("Slide", 6), ("Trip", 5), ("Trip", 10), ("Trip", 16), ("Ready", 4),
                    ("Hit", 6), ("Hit", 30), ("Dizzy", 10), ("Cheer", 5), ("Dance", 11), ("Wave", 14), ("LookAround", 24), ("Idle", 30)):
        pose(clip, f)
        look.dino_shot(ob, light, f"p{len(names)}", (1.2, 3.6, -5.6) if clip in ("Run", "Jump", "Slide", "Trip", "Ready") else (1.6, 1.8, 5.8), (0, 0.85, 0), 22, (300, 320))
        names.append(f"p{len(names)}")
    look.sheet(names, "dino_poses", 10)
    print("Dino", vk.tris(ob.data), "triangles")
    bpy.data.objects.remove(ob, do_unlink=True)


def preview():
    import export
    import look
    os.makedirs(vk.PREVIEWS, exist_ok=True)
    dino_pictures()
    things, _ = export.valley_meshes()
    look.hide_all()
    view(things)


def view(things, order=(0, 2, 4, 1, 3, 5, 0), dino=True):
    """The valley as one runs into it."""
    import look
    for k, i in enumerate(order):
        by = (0, 0, -12 + 24 * k)
        z = by[2]        # (as RunnerWorld.Go chooses them)
        names = [f"Stretch{i}A", f"Stretch{i}B" + ("Far" if z >= 14 else ""), f"Floor{i}"] if z < 26 else [f"Stretch{i}Far", f"Floor{i}Far"] if z < 50 else [f"Stretch{i}Last" if z < 98 else f"Stretch{i}Over"]
        for n in names:
            m = things[n].moved(by)
            look.show(f"{n}{k}", *(look.floor if n.startswith("Floor") else look.daylight)(m), m.F)
    for n, x, z in (("Log", -2.2, 14), ("Boulder", 0, 20), ("Trunk", 0, 32), ("Dolmen", 2.2, 23), ("LongNeck", 0, 48), ("Horned", 2.2, 40), ("Gate", 0, 62), ("Egg", 2.2, 9), ("Egg", 2.2, 11.5), ("Egg", 2.2, 14)):
        m = things[n].moved((x, 1.0 if n == "Egg" else 0, z))
        look.show("t" + n, *look.daylight(m), m.F)
    m = things["Backdrop"]
    look.show("far", *look.daylight(m, curve=False, fixed=m.W[:, None]), m.F)
    look.shot("valley_run", (0, 4.05, -6.6), (0, 0.55, 5.4), 52, (1280, 720), "#BCD8F2")
    look.shot("valley_title", (-1.5, 1.55, -5.4), (-1.05, 1.35, 0), 42, (1280, 720), "#BCD8F2")
    look.shot("valley_top", (0, 60, 20), (0, 0, 24), 40, (1280, 720), "#BCD8F2")


if "--make" in flags:
    if os.path.exists(BLEND) and "--again" not in flags:
        print("vrapo.blend is there already (it may have been changed by hand): --again starts over")
    else:
        make()
if "--export" in flags or "--preview" in flags:
    bpy.ops.wm.open_mainfile(filepath=BLEND)
if "--export" in flags:
    exec(bpy.data.texts["Export to Tundu"].as_string(), {})
if "--preview" in flags:
    preview()
if "--dino" in flags:
    clear()
    import dino, rig
    b_ = dino.body()
    d_, f_, face_ = dino.details(b_)
    rig.animate(rig.rig([b_, d_, f_], face_))
    dino_pictures()
