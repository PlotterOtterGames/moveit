"""Makes some garments anew in wardrobe.blend from the scripts (tops.py, bottoms.py, hair.py, extras.py) and leaves everything else in it as it is:
    blender --background wardrobe.blend --python remake.py -- top_hero back_cape --again       (run.sh --remake top_hero back_cape)
It throws away what was changed by hand on THOSE garments, nothing else. (The doll and her hair: redoll.py.)"""
import importlib
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kit  # noqa: E402


def state(names, but):
    return {o.name: (len(o.data.vertices), sum(v.co.length for v in o.data.vertices)) for c in bpy.data.collections if c.name not in but
            for o in c.objects if o.type == "MESH" and not o.name.startswith("body for ")}


def remake(items):
    scene = bpy.context.scene
    makers = {f.__name__: f for m in ("tops", "bottoms", "hair", "extras") for f in importlib.import_module(m).ALL}
    unknown = [i for i in items if i not in makers or i not in bpy.data.collections]
    assert not unknown, f"no such garment: {unknown}"
    before = state(items, items)
    for item in items:
        col = bpy.data.collections[item]
        old = [o for o in col.objects if o.type == "MESH" and not o.name.startswith("body for ")]
        place = tuple(old[0].location)
        mine = {s.material for o in old for s in o.material_slots if s.material}
        meshes = {o.data for o in old}
        for o in old:
            bpy.data.objects.remove(o)
        for m in meshes:
            bpy.data.meshes.remove(m)
        used = {s.material for o in bpy.data.objects for s in o.material_slots}
        for m in mine - used:                       # a stuff only this garment is made of is made anew with it
            bpy.data.materials.remove(m)
        kit.MATS.clear()
        for m in bpy.data.materials:                # one it shares with others stays theirs
            kit.MATS[m.name] = m
        there = set(scene.collection.objects)
        makers[item]()
        for ob in [o for o in scene.collection.objects if o not in there]:
            scene.collection.objects.unlink(ob)
            if ob.type != "MESH":
                bpy.data.objects.remove(ob)
                continue
            col.objects.link(ob)
            ob.location = place
            kit.right_way_out(ob)
            kit.bind(ob)
        print("REMADE", item, [(o.name, sum(len(p.vertices) - 2 for p in o.data.polygons)) for o in col.objects if o.type == "MESH" and not o.name.startswith("body for ")])
    for m in bpy.data.materials:
        m.use_fake_user = True
    assert state(items, items) == before, "another garment changed"


a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if "--again" not in a:
    sys.exit("This throws away what was changed by hand on these garments: add --again if you mean it.")
remake([i for i in a if not i.startswith("--")])
bpy.context.preferences.filepaths.save_version = 1
bpy.ops.wm.save_mainfile(compress=True)
