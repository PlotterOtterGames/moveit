"""blender --background --factory-startup [pal.blend] --python build.py -- --make [--again] | --export     (README.md, run.sh)"""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import vk  # noqa: E402

BLEND = os.path.join(HERE, "pal.blend")
ART = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Paint", "Art")
GLOSS = {"Gold": 0.60, "Bristle": 0.0, "Eye": 1.0, "Glint": 0.0, "Blush": 0.0, "Mouth": 0.0, "Line": 0.2, "Tongue": 0.3}      # how much it mirrors the lamp; the rest: lacquer
FINE = ("Handle",)                                       # these keep their Subdivision in the game, the others are fine enough as they are

SCRIPT = '''# Alt+P: writes the character into the game (Assets/Games/Paint/Art/PaintPal.fbx). Then go to Unity: it takes the file in by itself.
import os, runpy, sys, bpy
bpy.ops.wm.save_mainfile()
here = bpy.path.abspath("//")
sys.argv = ["blender", "--", "--export"]
runpy.run_path(os.path.join(here, "build.py"), run_name="__main__")
'''


def make():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    import look
    import pal
    obs = pal.build()
    pal.rig(obs)
    look.shine()
    for o in obs:                                        # one pair of eyes, one mouth to look at; the others behind the little eye in the outliner
        hidden = o.name.startswith(("eyes", "mouth")) and o.name not in ("eyes open", "mouth smile")
        o.hide_set(hidden)
        o.hide_render = hidden
    t = bpy.data.texts.new("Export to Tundu")
    t.write(SCRIPT)
    look.studio()
    look.camera()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("MADE", BLEND)


def export():
    """One mesh a part (its modifiers done), colours and gloss in the corners, on the skeleton."""
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    out, total = [], 0
    rig.data.pose_position = "REST"
    for o in [o for o in bpy.data.objects if o.type == "MESH" and o.parent == rig]:
        for m in o.modifiers:
            if m.type == "SUBSURF" and o.name not in FINE:
                m.show_viewport = False
        me = vk.made(o)
        for m in o.modifiers:
            m.show_viewport = True
        for p in me.polygons:
            p.use_smooth = True
        n = len(me.loops)
        paint = vk.paints(me)
        paint = np.ones((n, 4), np.float32) if paint is None else paint
        col, uv = np.ones((n, 4), np.float32), np.zeros((n, 2), np.float32)
        for p in me.polygons:
            m = me.materials[p.material_index]
            c = np.array(vk.colour_of(m))
            i = list(p.loop_indices)
            col[i, :3] = c * (paint[i, :3] if vk.is_painted(m) else 1.0)
            col[i, 3] = paint[i, 3] if "Bristle" in m.name else 0.0
            uv[i, 0], uv[i, 1] = vk.by_word(GLOSS, m.name, 0.45), 1.0 if "Glint" in m.name else 0.0
        for a in list(me.color_attributes):
            me.color_attributes.remove(a)
        for a in list(me.uv_layers):
            me.uv_layers.remove(a)
        a = me.color_attributes.new("Colour", "FLOAT_COLOR", "CORNER")
        a.data.foreach_set("color", col.ravel())
        u = me.uv_layers.new(name="Shine")
        u.data.foreach_set("uv", uv.ravel())
        me.materials.clear()
        me.name = "Pal_" + o.name.replace(" ", "_")
        q = bpy.data.objects.new(me.name, me)
        bpy.context.scene.collection.objects.link(q)
        for g in o.vertex_groups:
            q.vertex_groups.new(name=g.name)
        q.parent = rig
        q.modifiers.new("Skeleton", "ARMATURE").object = rig
        out.append(q)
        total += vk.tris(me)
        print("PART", q.name, vk.tris(me))
    # the body is one mesh in the game (one draw); eyes and mouths stay apart: the game shows one of each
    body = [q for q in out if not q.name.startswith(("Pal_eyes", "Pal_mouth"))]
    bpy.ops.object.select_all(action="DESELECT")
    for q in body:
        q.select_set(True)
    bpy.context.view_layer.objects.active = body[0]
    bpy.ops.object.join()
    body[0].name = body[0].data.name = "Pal_body"
    out = [q for q in out if q not in body[1:]]
    bpy.ops.object.select_all(action="DESELECT")
    rig.hide_set(False)
    for q in out + [rig]:
        q.select_set(True)
    bpy.context.view_layer.objects.active = rig
    os.makedirs(ART, exist_ok=True)
    path = os.path.abspath(os.path.join(ART, "PaintPal.fbx"))
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=False, mesh_smooth_type="FACE", use_mesh_modifiers=False, path_mode="STRIP", colors_type="LINEAR")
    for q in out:
        bpy.data.objects.remove(q)
    rig.data.pose_position = "POSE"
    print("EXPORTED", path, total, "triangles")


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    if "--make" in a:
        if os.path.exists(BLEND) and "--again" not in a:
            sys.exit("Error: pal.blend is there already (it may hold changes made by hand): --again to throw it away")
        make()
    if "--export" in a:
        export()
