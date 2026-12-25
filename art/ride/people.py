"""The riders in Blender (2026-12-25): Volejboll!'s people (art/volley/players.blend) and Dino (art/vrapo/vrapo.blend) taken as they are and posed by their bones; only read."""
import math
import os

import bpy
from mathutils import Matrix, Vector

import kit
import vk

ART = os.path.join(kit.REPO, "art")
V = Vector


def lin(c):
    return tuple(vk.lin(v) for v in (vk.rgb(c) if isinstance(c, str) else c))


class Posed:
    """Somebody on their bones. Directions are as the viewer would see them from in front (x to the viewer's right, y up, z toward the viewer); stand() turns them afterwards."""

    def __init__(self, file, coll=None, rig=None, names=None):
        before = set(bpy.data.objects)
        with bpy.data.libraries.load(os.path.join(ART, file)) as (a, b):
            if coll:
                b.collections = [coll]
            else:
                b.objects = [n for n in a.objects if n in names]
        for c in (b.collections if coll else []):
            bpy.context.scene.collection.children.link(c)
        self.new = [o for o in bpy.data.objects if o not in before]
        if not coll:
            for o in self.new:
                bpy.context.scene.collection.objects.link(o)
        self.rig = next(o for o in self.new if o.type == "ARMATURE")
        self.skin = [o for o in self.new if o.type == "MESH"]
        for o in self.new:
            o.hide_render = False
        self.rig.parent = None
        self.rig.matrix_world = Matrix.Identity(4)
        for o in self.skin:
            if o.parent != self.rig:
                o.matrix_world = Matrix.Identity(4)
            for m in o.modifiers:
                if m.type == "SUBSURF":
                    m.levels = m.render_levels = 2
        bpy.context.view_layer.update()

    def bone(self, n):
        return self.rig.pose.bones[n]

    def aim(self, bone, d, twist=0.0):
        d = V((d[0], -d[2], d[1])).normalized()
        p = self.bone(bone)
        rest = p.bone.matrix_local.to_3x3()
        a = rest @ V((0, 1, 0))
        up = p.parent
        follow = (up.matrix.to_3x3() @ up.bone.matrix_local.to_3x3().inverted()) if up else Matrix.Identity(3)
        q = (follow @ a).rotation_difference(d).to_matrix()
        p.matrix = Matrix.Translation(p.head) @ (Matrix.Rotation(math.radians(twist), 3, d) @ q @ follow @ rest).to_4x4()
        bpy.context.view_layer.update()

    def turn(self, bone, axis, degrees):
        p = self.bone(bone)
        v = {"x": V((1, 0, 0)), "y": V((0, 0, 1)), "z": V((0, -1, 0))}[axis]
        p.matrix = Matrix.Translation(p.head) @ Matrix.Rotation(math.radians(degrees), 4, v) @ Matrix.Translation(-p.head) @ p.matrix
        bpy.context.view_layer.update()

    def stand(self, m):
        self.rig.matrix_world = m
        bpy.context.view_layer.update()
        return self

    def where(self, bone, tail=True):
        b = self.bone(bone)
        return self.rig.matrix_world @ (b.tail if tail else b.head)


class Kid(Posed):
    """One of Volejboll!'s people. look: 0 looking, 1 blinking, 2 straining, 3 glad, 4 sorry."""

    def __init__(self, name="You", look=0, shirt=None, shorts=None):
        super().__init__("volley/players.blend", coll=name)
        o = self.skin[0]
        for i, m in enumerate(o.data.materials):
            n = next(q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED")
            n.inputs["Roughness"].default_value = 0.62 if "Skin" in m.name or "Face" in m.name else 0.8
            if "Skin" in m.name or "Face" in m.name:
                n.inputs["Subsurface Weight"].default_value = 0.10
                n.inputs["Subsurface Radius"].default_value = (0.05, 0.02, 0.012)
            for q in m.node_tree.nodes:
                if q.type == "TEX_IMAGE":
                    q.image = bpy.data.images.load(os.path.join(ART, "..", "unity/MoveItGames/Assets/Games/Volley/Art/volley_faces.png"), check_existing=True)
            word = m.name.split(" ", 1)[1]
            if shirt and word.startswith("Team"):
                self.dye(m, shirt)
            if shorts and word.startswith("Shorts"):
                self.dye(m, shorts)
            if "Face" in m.name and look:
                L = o.data.uv_layers[0]
                for p in o.data.polygons:
                    if p.material_index == i:
                        for k in p.loop_indices:
                            L.data[k].uv.x += look / 8

    @staticmethod
    def dye(m, c):
        for n in m.node_tree.nodes:
            if n.type == "MIX":
                n.inputs[6].default_value = (*lin(c), 1)
            if n.type == "BSDF_PRINCIPLED" and not n.inputs["Base Color"].is_linked:
                n.inputs["Base Color"].default_value = (*lin(c), 1)

    def arm(self, side, up, fore=None):
        """side: "L" is on the viewer's right when they face us."""
        self.aim("UpperArm." + side, up)
        self.aim("LowerArm." + side, fore or up)
        self.aim("Hand." + side, fore or up)

    def leg(self, side, up, low=None):
        self.aim("UpperLeg." + side, up)
        self.aim("LowerLeg." + side, low or up)


class Dino(Posed):
    def __init__(self, action="Idle", frame=0):
        super().__init__("vrapo/vrapo.blend", coll="Dino")
        with bpy.data.libraries.load(os.path.join(ART, "vrapo/vrapo.blend")) as (a, b):
            b.actions = [action]
        self.rig.animation_data_create()
        self.rig.animation_data.action = b.actions[0]
        if b.actions[0].slots:
            self.rig.animation_data.action_slot = b.actions[0].slots[0]
        bpy.context.scene.frame_set(frame)
        # the pose kept, the action let go: the bones can be moved on
        keep = {p.name: p.matrix_basis.copy() for p in self.rig.pose.bones}
        self.rig.animation_data_clear()
        for p in self.rig.pose.bones:
            p.matrix_basis = keep[p.name]
        for m in bpy.data.materials:
            n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None) if m.node_tree and m.name.startswith("Dino") else None
            if n:
                n.inputs["Roughness"].default_value = 0.25 if "Eye" in m.name else 0.5
        bpy.context.view_layer.update()
