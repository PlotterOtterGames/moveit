"""Makes the doll and her hair anew in wardrobe.blend from doll.py and hair.py, and leaves every garment in it as it is:
    blender --background wardrobe.blend --python redoll.py -- --again
It throws away what was changed by hand on HER (the collections "doll" and "dollhair"), nothing else."""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kit  # noqa: E402
import doll  # noqa: E402
import hair  # noqa: E402


def remake():
    scene = bpy.context.scene
    old, garments = set(), {}
    for c in bpy.data.collections:
        for o in c.objects:
            if c.name in ("doll", "dollhair"):
                if not o.name.startswith("body for "):
                    old.add(o)
            elif o.type == "MESH" and not o.name.startswith("body for "):
                garments[o.name] = (len(o.data.vertices), sum(v.co.length for v in o.data.vertices))
    places = {n: tuple(next(o for o in bpy.data.collections[n].objects if o in old).location) for n in ("doll", "dollhair")}
    ghosts = [o for o in bpy.data.objects if o.name.startswith("body for ")]
    others = {s.material for o in bpy.data.objects if o not in old and o not in ghosts for s in o.material_slots}
    hers = {s.material for o in old for s in o.material_slots if s.material} - others
    meshes = {o.data for o in old}
    for g in ghosts:                                # (they show her mesh: a place to put on until the new one is there)
        g.data = bpy.data.meshes.new("none")
    for o in old:
        bpy.data.objects.remove(o)
    for m in meshes:
        bpy.data.meshes.remove(m)
    for m in hers:
        bpy.data.materials.remove(m)
    for m in bpy.data.materials:                    # a stuff she shares with a garment is that garment's
        kit.MATS[m.name] = m
    for item, make in (("doll", doll.doll), ("dollhair", hair.dollhair)):
        before = set(scene.collection.objects)
        make()
        col = bpy.data.collections[item]
        for ob in [o for o in scene.collection.objects if o not in before]:
            scene.collection.objects.unlink(ob)
            col.objects.link(ob)
            ob.location = places[item]
            kit.right_way_out(ob)
            kit.bind(ob)
            if ob.get("shows"):                     # one pair of eyes and one mouth to look at, the others a click away
                ob.hide_set(ob.name not in ("doll.eyes open", "doll.mouth smile"))
                ob.hide_render = ob.hide_get()
    body = bpy.data.objects["doll.body"].data
    for g in ghosts:
        none, g.data = g.data, body
        bpy.data.meshes.remove(none)
    for m in bpy.data.materials:
        m.use_fake_user = True
    now = {o.name: (len(o.data.vertices), sum(v.co.length for v in o.data.vertices)) for c in bpy.data.collections if c.name not in ("doll", "dollhair")
           for o in c.objects if o.type == "MESH" and not o.name.startswith("body for ")}
    assert now == garments, "a garment changed"
    print("DOLL", len(now), "garment pieces as they were;", [(o.name, sum(len(p.vertices) - 2 for p in o.data.polygons)) for n in ("doll", "dollhair") for o in bpy.data.collections[n].objects if not o.name.startswith("body for ")])


if "--again" not in sys.argv:
    sys.exit("This throws away what was changed by hand on the doll and her hair: add -- --again if you mean it.")
remake()
bpy.context.preferences.filepaths.save_version = 1
bpy.ops.wm.save_mainfile(compress=True)
