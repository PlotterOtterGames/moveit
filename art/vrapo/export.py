"""From vrapo.blend to the game (2026-12-23): Dino with his skeleton and clips (Dino.fbx), the valley's stretches, the obstacles and what's far away
with the light painted into their corners (Vrapo.fbx), and every obstacle's measured size (Scripts/RunnerSizes.cs), so the game's rules are what one
sees. Run by the text "Export to Tundu" in the file, or art/vrapo/run.sh --export."""
import importlib
import json
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import vk  # noqa: E402
import bake  # noqa: E402
import plants  # noqa: E402
import valley  # noqa: E402
import rig  # noqa: E402
for m in (vk, bake, plants, valley, rig):
    importlib.reload(m)

SCENERY = tuple(plants.SCENERY) + ("Nest",)
OBSTACLES = ("Log", "Trunk", "Dolmen", "LongNeck", "Boulder", "Horned", "Egg", "Gate")


def fewer(name, share, **how):
    """A thing with only this share of its triangles, for where it's small on the screen (made from the model as it is now: nothing to keep in step)."""
    src = bpy.data.objects[name]
    ob = src.copy()
    bpy.context.scene.collection.objects.link(ob)
    m = ob.modifiers.new("Fewer", "DECIMATE")
    m.ratio = share
    pc = bake.Piece(ob, **how)
    bpy.data.objects.remove(ob, do_unlink=True)
    return pc


# what's all fine points and petals: thinned like a bush it's in tatters
FINE = {"FlowersA": 1.0, "FlowersB": 1.0, "FlowerBed": 0.75, "FlowerBedSun": 0.75, "BushFlower": 0.70, "Fern": 0.75, "FernBig": 0.70, "GiantLeaf": 0.8, "GiantLeafBig": 0.8}


def enough(triangles, most):
    """The share of its triangles a plant keeps: small ones all, big ones no more than one sees at that distance."""
    return max(0.25, min(1.0, most / triangles))


def pieces():
    """Every plant as it's drawn beside the path, in the second row, as its plainer twin, that with half its triangles, and where the haze takes over. The
    box's processor waits for its memory most of the time, and every corner the GPU reads makes it wait longer: so no more of them than there are dots of
    the picture to show them. The model in the file is as fine
    as one wants to work on it; what the game gets of it is decided here: the box can draw a hundred thousand triangles sixty times a second, and a
    jungle has them all within twenty metres."""
    has = lambda n: n + " Far" in bpy.data.objects
    size, radius = {}, {}
    for n in SCENERY:
        me = vk.made(bpy.data.objects[n])
        size[n], radius[n] = vk.tris(me), max((v.co.x ** 2 + v.co.y ** 2) ** 0.5 for v in me.vertices)
    of = lambda n, most: fewer(n, most) if most < 0.95 else bake.Piece(bpy.data.objects[n])
    near = {n: of(n, FINE.get(n, max(0.5, enough(size[n], 420)))) for n in SCENERY}
    mid = {n: of(n, enough(size[n], 440)) for n in SCENERY}
    twin = lambda n, share: (fewer(n + " Far", share) if share < 1 else bake.Piece(bpy.data.objects[n + " Far"])) if has(n) else fewer(n, 0.3 * share)
    far = {n: twin(n, 1.0) for n in SCENERY}
    half = {n: twin(n, 0.5) for n in SCENERY}
    last = {n: twin(n, 0.3) for n in SCENERY if n not in valley.SMALL}
    return near, mid, far, half, last, radius      # (the model's own: where things stand mustn't depend on how fine they're drawn)


def valley_meshes():
    """Everything the game draws but Dino: name -> (what stands, the floor or the shade under it). Made once: --export and --preview together share it."""
    global _made
    if _made is None:
        _made = _valley_meshes()
    return _made


_made = None


def _valley_meshes():
    near, mid, far, half, last, radius = pieces()
    out = {}
    for i in range(len(valley.HEROES)):
        # (beside the path, behind that, back in the forest)
        for level, rows in enumerate(((near, mid, far), (far, half, half), (half, half, half), (last, last, last))):
            out.update(valley.compose(i, rows, radius, level))
    for n in OBSTACLES:
        pc = bake.Piece(bpy.data.objects[n], ground=n != "Egg")
        m = pc.alone()
        lane = 2.2 if n in ("Log", "Dolmen", "Boulder", "Horned") else 0.0
        out[n] = m.weld() if n == "Egg" else bake.seen(m, -9, 160 if n == "Gate" else 36, lane, pc.tree).weld()      # (an egg turns over)
        out[n].alone = m.P
        # (further off than Dino can jump they are small: a third of it will do)
        if n != "Gate":
            f = fewer(n, 0.22 if len(m.P) > 2500 else 0.34, ground=n != "Egg")
            out[n + "Far"] = f.alone().weld() if n == "Egg" else bake.seen(f.alone(), 36, 160, lane, f.tree).weld()
        if n != "Egg":
            P = m.P
            far_x, far_z = bake.SUN.x / -bake.SUN.y, bake.SUN.z / -bake.SUN.y
            y = np.maximum(0, P[:, 1])
            sx, sz = P[:, 0] + far_x * y, P[:, 2] + far_z * y
            m0, m1 = float(min(P[:, 0].min(), sx.min())) - 0.5, float(max(P[:, 0].max(), sx.max())) + 0.5
            z0, z1 = float(min(P[:, 2].min(), sz.min())) - 0.5, float(max(P[:, 2].max(), sz.max())) + 0.5
            out[n + "Shade"] = bake.shade(pc.tree, m0, m1, z0, z1, valley.height, 0.17 if m1 - m0 < 8 else 0.24)
    out["Backdrop"] = valley.backdrop([fewer(f"Cloud{i}", 0.6, ground=False, reach=6.0).alone() for i in range(3)])
    return out, radius


def to_object(name, m):
    """A baked mesh as Blender's, for the FBX: the colour with it as its square root (eight bits are too few for the dark of a jungle; the shaders
    square it), alpha how much the wind moves it; uv = sky, sun."""
    me = bpy.data.meshes.new(name)
    B = np.stack([-m.P[:, 0], -m.P[:, 2], m.P[:, 1]], 1)
    me.from_pydata(B.tolist(), [], m.F[:, ::-1].tolist())
    c = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    idx = m.F[:, ::-1].reshape(-1)
    c.data.foreach_set("color", np.concatenate([np.sqrt(np.clip(m.C[idx], 0, 1)), m.W[idx][:, None]], 1).astype(np.float32).ravel())
    u = me.uv_layers.new(name="Light")
    u.data.foreach_set("uv", m.L[idx].ravel())
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def fbx(path, objects, animated=False):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=animated, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0, mesh_smooth_type="FACE", use_mesh_modifiers=False, path_mode="STRIP", colors_type="LINEAR", use_custom_props=False)


def sizes(things, radius):
    """What the rules know of each thing: how far it reaches to each side, how high it is, how much is free under it, from where to where along the
    path. Measured on the part that stands over the path."""
    lines = []
    for n in OBSTACLES:
        P = things[n].alone
        on = P[np.abs(P[:, 0]) < valley.HALF_PATH]
        half = float(np.abs(P[:, 0]).max())
        z0, z1 = float(on[:, 2].min()), float(on[:, 2].max())
        top = float(on[:, 1].max())
        under = 0.0
        if n in ("Dolmen", "LongNeck"):
            mid = on[np.abs(on[:, 0]) < 0.6] if n == "Dolmen" else on
            under = float(mid[:, 1].min())
        if n == "Trunk" or n == "Log":     # the round wood itself, not its stubs
            top = {"Trunk": 0.61, "Log": 0.60}[n]
        lines.append((n, min(half, 9.9), top, under, z0, z1))
    path = os.path.join(vk.REPO, "unity", "MoveItGames", "Assets", "Games", "Runner", "Scripts", "RunnerSizes.cs")
    s = "// Written by art/vrapo/export.py: every obstacle's size, measured on its model. Don't edit by hand.\nnamespace MoveIt.Games.Runner\n{\n    /// <summary>A thing on the path as its model is (m): to each side of its middle, its top, what's free under it, from where to where along the path.</summary>\n    public readonly struct RunnerSize\n    {\n        public readonly float Half, Top, Under, From, To;\n        public RunnerSize(float half, float top, float under, float from, float to) { Half = half; Top = top; Under = under; From = from; To = to; }\n    }\n\n    public static class RunnerSizes\n    {\n"
    for n, h, t, u, a, b in lines:
        s += f"        public static readonly RunnerSize {n} = new RunnerSize({h:.2f}f, {t:.2f}f, {u:.2f}f, {a:.2f}f, {b:.2f}f);\n"
    s += f"\n        /// <summary>How many different stretches of valley there are (Vrapo.fbx Stretch0 ...).</summary>\n        public const int Stretches = {len(valley.HEROES)};\n"
    s += "        /// <summary>Where a long-neck has room beside the path: in which stretch, on which side, from where to where in it (m).</summary>\n"
    s += "        public static readonly (int stretch, int side, float from, float to)[] NeckRoom =\n        {\n"
    room = valley.neck_room(radius)
    for i in range(len(valley.HEROES)):
        row = [r for r in room if r[0] == i]
        if not row:
            print("  NO ROOM for a long-neck in", valley.HEROES[i][0])
        s += "            " + " ".join(f"({a}, {b}, {c:.1f}f, {d:.1f}f)," for a, b, c, d in row) + "\n"
    s += "        };\n    }\n}\n"
    old = open(path, encoding="utf-8").read() if os.path.exists(path) else ""
    if old != s:
        open(path, "w", encoding="utf-8", newline="\n").write(s)
    return lines


def lighter(me, like, share):
    """This mesh with a share of its triangles, its bones' weights, paint and materials kept."""
    ob = bpy.data.objects.new("Lighter", me)
    bpy.context.scene.collection.objects.link(ob)
    for g in like.vertex_groups:
        ob.vertex_groups.new(name=g.name)
    ob.modifiers.new("Fewer", "DECIMATE").ratio = share
    out = vk.made(ob)
    bpy.data.objects.remove(ob, do_unlink=True)
    return out


def dino_mesh():
    """Dino as the game wants him: his finished surface in one mesh, a corner's colour (alpha: how open it is), its gloss and glow."""
    parts = [bpy.data.objects["Dino"], bpy.data.objects["Dino Details"], bpy.data.objects["Dino Face"]]
    arm = bpy.data.objects["DinoRig"]
    rig.tr.rest_pose(arm)
    made = []
    whole = vk.tree_of([vk.made(parts[0])])
    for src in parts:
        me = vk.made(src)
        # he is drawn twice (his shadow is himself) and bent by his bones sixty times a second: what's small on him needs no more than this
        me = lighter(me, src, 0.80 if src is parts[0] else 0.52)
        ob = bpy.data.objects.new("DinoMesh" + str(len(made)), me)
        bpy.context.scene.collection.objects.link(ob)
        for g in src.vertex_groups:
            ob.vertex_groups.new(name=g.name)
        # how open
        openness = []
        for v in me.vertices:
            if src is not parts[0]:
                openness.append(1.0)
                continue
            q, hit = v.normal.to_track_quat("Z", "Y"), 0.0
            for d in bake.DIRS:
                h = whole.ray_cast(v.co + v.normal * 0.012, q @ d, 0.5)
                if h[0] is not None:
                    hit += 1 - 0.6 * h[3] / 0.5
            openness.append(max(0.62, 1 - 0.62 * hit / len(bake.DIRS)))
        c = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        u = me.uv_layers.new(name="Shine")
        paint = vk.paints(me)
        for p in me.polygons:
            m = me.materials[p.material_index]
            col, gl, gw = vk.colour_of(m), vk.by_word(vk.GLOSS, m.name), vk.by_word(vk.GLOW, m.name)
            mine = vk.is_painted(m) and paint is not None
            for i in p.loop_indices:
                q = tuple(float(a * b) for a, b in zip(col, paint[i, :3])) if mine else col
                c.data[i].color = (*q, openness[me.loops[i].vertex_index])
                u.data[i].uv = (gl, gw)
        made.append(ob)
    for n in ("part", "crease_edge", "Paint"):
        for ob in made:
            if n in ob.data.attributes:
                ob.data.attributes.remove(ob.data.attributes[n])
    bpy.ops.object.select_all(action="DESELECT")
    for ob in made:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.object.join()
    ob = made[0]
    for g in list(ob.vertex_groups):
        pass
    ob.data.materials.clear()
    ob.name = "Dino Skin"
    mod = ob.modifiers.new("Skeleton", "ARMATURE")
    mod.object = arm
    ob.parent = arm
    return ob, arm


def everything(art=None):
    art = art or vk.ART
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    ob, arm = dino_mesh()
    # nobody has more than four bones
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    n = vk.tris(ob.data)
    fbx(os.path.join(art, "Dino.fbx"), [arm, ob], animated=True)
    bpy.data.objects.remove(ob, do_unlink=True)
    things, radius = valley_meshes()
    made = [to_object("v_" + k, m) for k, m in things.items()]     # (the originals have the bare names)
    fbx(os.path.join(art, "Vrapo.fbx"), made)
    for o in made:
        bpy.data.objects.remove(o, do_unlink=True)
    print("Dino", n, "triangles")
    for line in sizes(things, radius):
        print("  %-9s half %.2f top %.2f under %.2f z %.2f..%.2f" % line)
    for end in ("A", "B", "BFar", "Far", "Last", "Over"):
        print("  stretches %-4s" % end, [len(things[f"Stretch{i}{end}"].P) for i in range(6)], "corners")
    print("  far things", {n: len(things[n + "Far"].P) for n in OBSTACLES if n + "Far" in things})
