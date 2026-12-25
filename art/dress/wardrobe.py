"""Puts every garment into wardrobe.blend, a collection each, side by side, so they can be changed by hand:
    ./run.sh --make            (refuses if wardrobe.blend exists: it is yours then; --make --again writes it anew, throwing your changes away)
The scripts next door (tops.py, bottoms.py, hair.py, extras.py, doll.py) are only how it was first made."""
import importlib
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kit  # noqa: E402

BLEND = os.path.join(HERE, "wardrobe.blend")
MODULES = ("doll", "tops", "bottoms", "hair", "extras")
EXPORT = '''# Export to Tundu: press the play button above (Alt+P). Saves this file, then remakes the game's files for whatever you changed
# (a few seconds a garment; a black window shows how far it is). README.md next to this file says what may be changed.
import bpy, os, subprocess
bpy.ops.wm.save_mainfile()
here = os.path.dirname(bpy.data.filepath)
subprocess.Popen(["cmd", "/c", "start", "Export to Tundu", "cmd", "/k", os.path.join(here, "export.bat")], cwd=here)
'''


def functions():
    for name in MODULES:
        m = importlib.import_module(name)
        for f in m.ALL:
            yield name, f


def make(only=None):
    kit.clear()
    scene = bpy.context.scene
    body = None
    for i, (mod, f) in enumerate(functions()):
        item = "doll" if mod == "doll" else f.__name__
        if only and item != "doll" and item not in only:
            continue
        before = set(scene.collection.objects)
        f()
        col = bpy.data.collections.new(item)
        scene.collection.children.link(col)
        x, z = (i % 7) * 3.0, -(i // 7) * 4.6
        for ob in [o for o in scene.collection.objects if o not in before]:
            scene.collection.objects.unlink(ob)
            if ob.type != "MESH":
                bpy.data.objects.remove(ob)
                continue
            col.objects.link(ob)
            ob.location = (x, 0, z)
            kit.right_way_out(ob)
            kit.bind(ob)
            if ob.get("shows"):                         # one of the doll's eyes and one mouth to look at
                ob.hide_set(ob.name not in ("doll.eyes open", "doll.mouth smile"))
                ob.hide_render = ob.hide_get()
        if item == "doll":
            body = bpy.data.objects["doll.body"]
        else:                               # the body to fit it on: can't be picked, isn't exported
            g = bpy.data.objects.new("body for " + item, body.data)
            g.location = (x, 0, z)
            g.hide_select = True
            col.objects.link(g)
    t = bpy.data.texts.new("Export to Tundu")
    t.write(EXPORT)
    scene.render.engine = "BLENDER_EEVEE"
    for m in bpy.data.materials:
        m.use_fake_user = True
    bpy.context.preferences.filepaths.save_version = 1
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    print("MADE", len(bpy.data.collections), "collections,", round(os.path.getsize(BLEND) / 1e6, 1), "MB")


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if os.path.exists(BLEND) and "--again" not in a:
        sys.exit("wardrobe.blend is there already: it may hold your own changes. --make --again writes it anew.")
    make()
