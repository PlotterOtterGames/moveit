"""blender --background --factory-startup [zana.blend | folk.blend] --python build.py -- [--folk] --make [--again] | --export     (README.md, run.sh)
--folk: the kids, the animals and the mischief (folk.blend, Folk.fbx) instead of Zana."""
import math
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import vk  # noqa: E402

BLEND = os.path.join(HERE, "zana.blend")
FOLK = os.path.join(HERE, "folk.blend")
ART = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Fairy", "Art")
# how much a stuff mirrors the light (the rest: 0.16)
GLOSS = {"Skin": 0.10, "Hair": 0.34, "Dress": 0.22, "Boot": 0.34, "Leaf": 0.16, "Eye": 0.75, "Pupil": 0.6, "Glint": 0.0, "Iris": 0.30, "Rim": 0.2, "White": 0.2, "Shadow": 0.05, "Lips": 0.4, "Mouth": 0.0, "Tongue": 0.3, "Teeth": 0.2, "Line": 0.05, "Brow": 0.05,
         "Gold": 0.6, "Horn": 0.5, "Claw": 0.4, "Shell": 0.5, "Bell": 0.7, "Fur": 0.06, "Hide": 0.20, "Stone": 0.12, "Moss": 0.05, "Bloom": 0.18}
# what the game colours itself, by the sign its owner wears: 2 the hide, 3 what stands out from it (the crest, the eyes)
TINT = {"Hide": 2.0, "Accent": 3.0}

SCRIPT = '''# Alt+P: writes WHO into the game (Assets/Games/Fairy/Art/FILE.fbx). Then go to Unity: it takes the file in by itself.
import os, runpy, sys, bpy
bpy.ops.wm.save_mainfile()
here = bpy.path.abspath("//")
sys.argv = ["blender", "--", "--export"MORE]
runpy.run_path(os.path.join(here, "build.py"), run_name="__main__")
'''
SHOWN = ("eyes open", "mouth smile", "brows calm")
FACES = ("eyes", "mouth", "brows")


def make():
    import look
    import zana
    look.clear()
    obs = zana.build()
    zana.rig(obs)
    look.shine()
    for o in obs:                                        # one look of her face to see; the others behind the little eye in the outliner
        hidden = o.name.startswith(FACES) and o.name not in SHOWN
        o.hide_set(hidden)
        o.hide_render = hidden
    t = bpy.data.texts.new("Export to Tundu")
    t.write(SCRIPT.replace("WHO", "Zana").replace("FILE", "Zana").replace("MORE", ""))
    look.studio()
    look.camera()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("MADE", BLEND)


def make_folk():
    """Everybody else, one object each, in rows; the kids and their mother on their bones."""
    import foes
    import folk
    import look
    look.clear()
    for i, n in enumerate(folk.MAKERS):
        o = folk.build([n])[0]
        o.name = n
        o.location = ((i % 6) * 1.6, 2.6 * (i // 6), 0) if i < 12 else ((i - 12) * 2.6, 6.0, 0) if i < 18 else ((i - 18) * 2.6, 9.0, 0)
        if n.startswith("Kid"):
            folk.skeleton(o, n, folk.KID_BONES, folk.kid_hangs)
        elif n == "Mother":
            folk.skeleton(o, n, folk.MOTHER_BONES, folk.mother_hangs)
        elif n in foes.MAKERS:
            _, bones, hangs = foes.MAKERS[n]
            folk.skeleton(o, n, bones(), hangs)
    look.shine()
    t = bpy.data.texts.new("Export to Tundu")
    t.write(SCRIPT.replace("WHO", "the kids, the animals and the mischief").replace("FILE", "Folk").replace("MORE", ', "--folk"'))
    look.studio()
    look.camera()
    bpy.ops.wm.save_as_mainfile(filepath=FOLK)
    print("MADE", FOLK)


def bare(o, rig):
    """An object as the game takes it: its cage without the Subdivision, colours (alpha: 1) and gloss in the corners, on the skeleton."""
    for m in o.modifiers:
        if m.type == "SUBSURF":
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
        i = list(p.loop_indices)
        col[i, :3] = np.array(vk.colour_of(m)) * (paint[i, :3] if vk.is_painted(m) else 1.0)
        col[i, 3] = paint[i, 3] if o.get("tags") and vk.is_painted(m) else 0.0        # (what flaps: wings, ears; Zana has bones for that)
        tint = vk.by_word(TINT, m.name)
        if tint:                                             # (its own colour comes from the game: only its paint goes along)
            col[i, :3] = paint[i, :3] if vk.is_painted(m) else 1.0
        uv[i, 0], uv[i, 1] = vk.by_word(GLOSS, m.name, 0.16), tint or (1.0 if "Glint" in m.name else 0.0)
    for a in list(me.color_attributes):
        me.color_attributes.remove(a)
    for a in list(me.uv_layers):
        me.uv_layers.remove(a)
    a = me.color_attributes.new("Colour", "FLOAT_COLOR", "CORNER")
    a.data.foreach_set("color", col.ravel())
    u = me.uv_layers.new(name="Shine")
    u.data.foreach_set("uv", uv.ravel())
    me.materials.clear()
    q = bpy.data.objects.new("part", me)
    bpy.context.scene.collection.objects.link(q)
    for g in o.vertex_groups:
        q.vertex_groups.new(name=g.name)
    if rig is not None:
        q.parent = rig
        q.modifiers.new("Skeleton", "ARMATURE").object = rig
    return q


def pane(o, rig):
    """A wing as it is: its picture's places, its bone."""
    me = vk.made(o)
    me.materials.clear()
    q = bpy.data.objects.new("part", me)
    bpy.context.scene.collection.objects.link(q)
    for g in o.vertex_groups:
        q.vertex_groups.new(name=g.name)
    q.parent = rig
    q.modifiers.new("Skeleton", "ARMATURE").object = rig
    return q


def join(parts, name):
    bpy.ops.object.select_all(action="DESELECT")
    for q in parts:
        q.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    parts[0].name = parts[0].data.name = name
    return parts[0]


def save(obs, path):
    bpy.ops.object.select_all(action="DESELECT")
    for q in obs:
        q.hide_set(False)
        q.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.abspath(path), use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=False, mesh_smooth_type="FACE", use_mesh_modifiers=False, path_mode="STRIP", colors_type="LINEAR")


def export():
    """Her body one mesh (one draw), her wings one, every eyes, mouth and brows one of its own: the game shows one of each."""
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    rig.data.pose_position = "REST"
    body, wings, out, total = [], [], [], 0
    for o in [o for o in bpy.data.objects if o.type == "MESH" and o.parent == rig]:
        q = pane(o, rig) if o.name.startswith("Wing") else bare(o, rig)
        n = vk.tris(q.data)
        total += n
        print("PART", o.name, n)
        if o.name.startswith(FACES):
            out.append(join([q], "Zana_" + o.name.replace(" ", "_")))
        else:
            (wings if o.name.startswith("Wing") else body).append(q)
    out += [join(body, "Zana_body"), join(wings, "Zana_wings")]
    save(out + [rig], os.path.join(ART, "Zana.fbx"))
    for q in out:
        bpy.data.objects.remove(q)
    rig.data.pose_position = "POSE"
    print("EXPORTED Zana.fbx", total, "triangles")


def export_folk():
    """Each one mesh by its name, standing at the middle; the kids and their mother with their bones."""
    from mathutils import Vector
    import folk
    out, total, moved = [], 0, []
    for n in folk.MAKERS:
        o = bpy.data.objects[n]
        rig = o.parent if o.parent and o.parent.type == "ARMATURE" else None
        top = rig or o
        moved.append((top, top.location.copy()))
        top.location = Vector((0, 0, 0))
        if rig:
            rig.data.pose_position = "REST"
        bpy.context.view_layer.update()
        o.name = n + " cage"
        q = bare(o, rig)
        q.name = q.data.name = n
        t = vk.tris(q.data)
        total += t
        print("PART", n, t)
        out += [q] + ([rig] if rig else [])
    save(out, os.path.join(ART, "Folk.fbx"))
    for n, (top, at) in zip(folk.MAKERS, moved):
        bpy.data.objects.remove(bpy.data.objects[n])
        bpy.data.objects[n + " cage"].name = n
        top.location = at
    print("EXPORTED Folk.fbx", total, "triangles")


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    people = "--folk" in a
    if "--make" in a:
        if os.path.exists(FOLK if people else BLEND) and "--again" not in a:
            sys.exit(f"Error: {'folk' if people else 'zana'}.blend is there already (it may hold changes made by hand): --again to throw it away")
        make_folk() if people else make()
    if "--export" in a:
        export_folk() if people else export()
