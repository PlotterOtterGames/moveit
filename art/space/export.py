"""From yjet.blend to the game (2026-12-24): Yjet.fbx, every model one mesh (and once more in each of its other planets' colours: kit.COATS) with what the shaders read in its corners: the colour's square root (alpha: the
wind's hold), uv: how open to the sky, how much it glows; uv2: its gloss. Run by the text
"Export to Tundu" in the file, or art/space/run.sh --export."""
import importlib
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import kit  # noqa: E402
importlib.reload(kit)
import vk  # noqa: E402
import bake  # noqa: E402

FLOATS = ("Star",)      # (hangs in the air: no ground shades it from below)


class Made:
    def __init__(self, names, coat=None, glow=0.0):
        """coat: the gradient the parts of the material "Main" take instead of their own, as light and dark as they are (kit.COATS)."""
        P, N, C, W, U, V, F, o = [], [], [], [], [], [], [], 0
        for n in names:
            ob = bpy.data.objects[n]
            pc = bake.Piece(ob, reach=0.4 if n == "Star" else 1.1, ground=n not in FLOATS)
            me = vk.made(ob)
            me.calc_loop_triangles()
            mats = np.empty(len(me.loop_triangles), np.int32)
            me.loop_triangles.foreach_get("material_index", mats)
            names_ = [m.name for m in me.materials]
            lies = np.array([q.split(".")[0] in kit.SHUT for q in names_], bool)
            if lies.any():
                tree = bake.BVHTree.FromPolygons(pc.P.tolist(), pc.F[~lies[mats]].tolist(), epsilon=0.0)
                on = np.unique(pc.F[~lies[mats]])
                pc.open[on] = [bake.openness(tree, bake.Vector(pc.P[i]), bake.Vector(pc.N[i]).normalized(), 1.1, n not in FLOATS) for i in on]
            gloss = np.array([vk.by_word(vk.GLOSS, m) for m in names_], np.float32)
            whose = np.zeros(len(names_), np.float32)
            # (a corner belongs to the material of a triangle it's in: corners aren't shared between colours; between equal colours the last one wins)
            g, w = np.zeros(len(pc.P), np.float32), np.zeros(len(pc.P), np.float32)
            tri = pc.F[:, ::-1]
            # corners shared by two materials of one colour are doubled first
            key = tri * 64 + mats[:, None]
            u, inv = np.unique(key.reshape(-1), return_inverse=True)
            at, m = u // 64, u % 64
            c, shine = pc.C[at], pc.glow[at].copy()
            if coat:
                on = np.array([q.split(".")[0] == "Main" for q in names_])[m]
                light = np.array([vk.srgb(float(v)) for v in c[on] @ np.array((0.2126, 0.7152, 0.0722))])
                lo, hi = np.percentile(light, 2), np.percentile(light, 98)
                c = c.copy()
                c[on] = [[vk.lin(w) for w in vk.ramp(coat, 0.5 if hi - lo < 0.02 else (v - lo) / (hi - lo))] for v in light]
                shine[on] = glow
            P.append(pc.P[at]); N.append(pc.N[at]); C.append(c); W.append(pc.W[at])
            U.append(np.stack([pc.open[at], shine], 1)); V.append(np.stack([gloss[m], whose[m] * 0.5], 1))
            F.append(inv.reshape(-1, 3)[:, ::-1] + o)
            o += len(u)
        self.P, self.N, self.C, self.W, self.U, self.V, self.F = (np.concatenate(q) for q in (P, N, C, W, U, V, F))

    def object(self, name):
        me = bpy.data.meshes.new(name)
        B = np.stack([-self.P[:, 0], -self.P[:, 2], self.P[:, 1]], 1)
        F = self.F[:, ::-1]
        me.from_pydata(B.tolist(), [], F.tolist())
        idx = F.reshape(-1)
        c = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        c.data.foreach_set("color", np.concatenate([np.sqrt(np.clip(self.C[idx], 0, 1)), self.W[idx][:, None]], 1).astype(np.float32).ravel())
        for n, u in (("Sky", self.U), ("Kind", self.V)):
            me.uv_layers.new(name=n).data.foreach_set("uv", u[idx].astype(np.float32).ravel())
        nb = np.stack([-self.N[:, 0], -self.N[:, 2], self.N[:, 1]], 1)
        me.normals_split_custom_set(nb[idx].tolist())
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def everything():
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    names = {o.name: (o.name, None, 0.0) for o in bpy.data.collections["Things"].objects if o.type == "MESH"}
    names.update({n: q for n, q in kit.COATS.items() if q[0] in names})
    made, lines = [], []
    for n, (model, coat, glow) in names.items():
        m = Made((model,), coat, glow)
        made.append(m.object("v_" + n.replace(" ", "")))
        lines.append((n, len(m.F), len(m.P)))
    bpy.ops.object.select_all(action="DESELECT")
    for o in made:
        o.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(kit.ART, "Yjet.fbx"), use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             bake_anim=False, mesh_smooth_type="FACE", use_mesh_modifiers=False, path_mode="STRIP", colors_type="LINEAR", use_custom_props=False)
    for o in made:
        bpy.data.objects.remove(o, do_unlink=True)
    print("  ".join("%s %d/%d" % q for q in lines))
