"""The boxers as the game takes them (2026-12-25): boxers.blend -> Assets/Games/Ring/Art/Boxers.fbx. Runs inside Blender: the text "Export to Tundu" in the
file, or art/boks/run.sh export from outside. Every person is a collection of their name; a part's name says what it moves with: "<Name> Head",
"<Name> Head hair", "<Name> Glove.L strap" ... (BONES). A person comes out as three meshes: the body, "<name> Gloves" and "<name> Shade" (a rough one, for the
shadow). Each corner carries its stuff's colour, how much it shines (alpha) and its bone; nothing else is needed in Unity. Out here every part is
thinned to what the TV can show (LESS), its shading kept from the full one."""
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(bpy.data.filepath) if bpy.data.filepath and __name__ != "export" else os.path.dirname(os.path.abspath(__file__))
ART = os.path.abspath(os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Ring", "Art"))
BONES = ["Hips", "Body", "Head", "Thigh.L", "Shin.L", "Shoe.L", "Thigh.R", "Shin.R", "Shoe.R", "Glove.L", "Glove.R"]     # (RingFigure.cs has the same order)
CLEAR = (0.0005, 0.0005)        # (an empty corner of the faces' picture)
LESS = 0.52                     # triangles kept of a part of more than 260
SHADE = 0.10


def srgb(v):
    v = max(0.0, min(1.0, v))
    return 12.92 * v if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055


def stuff_of(m):
    """Its colour, how much it shines (0 cloth .. 0.5 leather .. 1 gold), whether it has a picture."""
    n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None) if m and m.use_nodes else None
    if n is None:
        return (*(srgb(v) for v in (m.diffuse_color[:3] if m else (1, 1, 1))), 0.1), False
    base = n.inputs["Base Color"]
    picture = bool(base.links)
    c = base.default_value
    if picture:  # (the skin under the face)
        mix = base.links[0].from_node
        if mix.type == "MIX":
            c = mix.inputs[6].default_value
    rough, metal, coat = n.inputs["Roughness"].default_value, n.inputs["Metallic"].default_value, n.inputs["Coat Weight"].default_value
    shine = 1.0 if metal > 0.5 else min(0.6, max(0.0, (0.75 - rough) * 1.0 + coat * 0.9))
    return (*(srgb(v) for v in c[:3]), shine), picture


def thin(ob, ratio):
    """Fewer triangles, shaded as the full one."""
    d = ob.modifiers.new("less", "DECIMATE")
    d.ratio = ratio
    d.use_collapse_triangulate = True


def corners(ob, ratio):
    """The part as it stands (its modifiers applied): faces of (place, normal, uv, material). Thinned stuff by stuff: a stripe keeps its edge."""
    deps = bpy.context.evaluated_depsgraph_get()
    full = bpy.data.meshes.new_from_object(ob.evaluated_get(deps), preserve_all_data_layers=True, depsgraph=deps)
    count = sum(len(p.vertices) - 2 for p in full.polygons)
    uses = [full]
    if ratio < 1 and (count > 260 or ratio < 0.3 and count > 40):
        uses = []
        stuffs = sorted({p.material_index for p in full.polygons}) if ratio > 0.3 else [None]
        src = bpy.data.objects.new("src", full)
        bpy.context.scene.collection.objects.link(src)
        for k in stuffs:
            me = full.copy()
            if len(stuffs) > 1:
                bm = bmesh.new()
                bm.from_mesh(me)
                bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != k], context="FACES")
                bm.to_mesh(me)
                bm.free()
            tmp = bpy.data.objects.new("tmp", me)
            bpy.context.scene.collection.objects.link(tmp)
            thin(tmp, ratio)
            if ratio > 0.3:
                t = tmp.modifiers.new("n", "DATA_TRANSFER")
                t.object, t.use_loop_data, t.data_types_loops, t.loop_mapping = src, True, {"CUSTOM_NORMAL"}, "POLYINTERP_NEAREST"
            deps = bpy.context.evaluated_depsgraph_get()
            uses.append(bpy.data.meshes.new_from_object(tmp.evaluated_get(deps), preserve_all_data_layers=True, depsgraph=deps))
            bpy.data.objects.remove(tmp)
        bpy.data.objects.remove(src)
    m = ob.matrix_world
    nm = m.to_3x3().inverted().transposed()
    out = []
    for use in uses:
        uv = use.uv_layers.active.data if use.uv_layers else None
        normals = use.corner_normals
        for p in use.polygons:
            out.append((p.material_index, [(m @ use.vertices[use.loops[i].vertex_index].co, (nm @ Vector(normals[i].vector)).normalized(), tuple(uv[i].uv) if uv else CLEAR) for i in p.loop_indices]))
    return out


def person(col):
    name = col.name
    obs = [o for o in col.all_objects if o.type == "MESH" and o.name.startswith(name + " ")]
    made = {"": ([], []), " Gloves": ([], []), " Shade": ([], [])}
    main = {}
    for ob in obs:
        word = ob.name[len(name) + 1:].split(" ")[0]
        if ob.name == f"{name} {word}":
            main[word] = ob.matrix_world.translation.copy()
    for ob in obs:
        word = ob.name[len(name) + 1:].split(" ")[0]
        if word not in BONES or word not in main:
            print(f"!! {ob.name}: '{word}' is none of {BONES} (or its main part is missing): left out")
            continue
        bone, joint = BONES.index(word), main[word]
        mats = [stuff_of(s.material) for s in ob.material_slots] or [((0.8, 0.8, 0.8, 0.1), False)]
        for key, ratio in ((" Gloves" if word.startswith("Glove") else "", LESS), (" Shade", SHADE)):
            verts, faces = made[key]
            for mi, cs in corners(ob, ratio):
                colour, picture = mats[min(mi, len(mats) - 1)]
                f = []
                for at, n, uv in cs:
                    f.append(len(verts))
                    # (the shirt's end sits in the shorts and stays there when the body is knocked back)
                    low = word == "Body" and (at - joint).z < 0.005
                    verts.append((at - joint, n, colour, uv if picture else CLEAR, BONES.index("Hips") if low else bone))
                faces.append(f)
    out = []
    for key, (verts, faces) in made.items():
        if not faces:
            continue
        # one corner once
        index, keep, where = {}, [], []
        for at, n, c, uv, b in verts:
            q = (round(at.x, 5), round(at.y, 5), round(at.z, 5), round(n.x, 2), round(n.y, 2), round(n.z, 2), c, round(uv[0], 5), round(uv[1], 5), b)
            if key == " Shade":
                q = (*q[:3], b)
            i = index.setdefault(q, len(keep))
            if i == len(keep):
                keep.append((at, n, c, uv, b))
            where.append(i)
        me = bpy.data.meshes.new(name + key)
        fs = [f2 for f2 in ([where[i] for i in f] for f in faces) if len(set(f2)) == len(f2)]
        me.from_pydata([v[0] for v in keep], [], fs)
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        col_, uv1, uv2 = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER"), me.uv_layers.new(name="UVMap"), me.uv_layers.new(name="UV2")
        for li, loop in enumerate(me.loops):
            _, _, c, uv, b = keep[loop.vertex_index]
            col_.data[li].color, uv1.data[li].uv, uv2.data[li].uv = c, uv, (b, 0.0)
        me.normals_split_custom_set([keep[l.vertex_index][1] for l in me.loops])
        ob = bpy.data.objects.new(name + key, me)
        out.append(ob)
    return out


def main_colour(name):
    """The colour most of a glove has: its trail and its health bar have it too."""
    ob = bpy.data.objects.get(name + " Glove.R") or bpy.data.objects.get(name + " Glove.L")
    if not ob:
        return "#D8322E"
    much = {}
    for p in ob.data.polygons:
        much[p.material_index] = much.get(p.material_index, 0) + p.area
    c = stuff_of(ob.material_slots[max(much, key=much.get)].material)[0]
    return "#" + "".join(f"{round(255 * v):02X}" for v in c[:3])


def run():
    scene = bpy.data.scenes.new("for the game")
    window = bpy.context.window
    was = window.scene if window else None
    done, names = [], []
    for col in bpy.data.collections:
        if any(o.name == col.name + " Body" for o in col.all_objects):
            done += person(col)
            names.append(f"{col.name} {main_colour(col.name)}")
    if window:
        window.scene = scene
    for ob in done:
        scene.collection.objects.link(ob)
    with bpy.context.temp_override(scene=scene, view_layer=scene.view_layers[0]):
        for ob in done:
            ob.select_set(True)
        os.makedirs(ART, exist_ok=True)
        path = os.path.join(ART, "Boxers.fbx")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True, bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                                 mesh_smooth_type="OFF", use_mesh_modifiers=False, colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    with open(os.path.join(ART, "boks_people.txt"), "w", newline="\n") as f:    # (who there is, and the colour of their gloves)
        f.write("\n".join(names) + "\n")
    print("exported", path)
    print("  ".join(f"{o.name} {sum(len(p.vertices) - 2 for p in o.data.polygons)}/{len(o.data.vertices)}" for o in done))
    if was:
        window.scene = was
    for ob in done:
        me = ob.data
        bpy.data.objects.remove(ob), bpy.data.meshes.remove(me)
    bpy.data.scenes.remove(scene)


if __name__ in ("__main__", "export_to_tundu"):
    if not bpy.data.filepath:
        bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "boxers.blend"))
        HERE = os.path.dirname(bpy.data.filepath)
    run()
