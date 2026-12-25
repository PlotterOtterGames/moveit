"""Zana in a pose, for pictures: her bones pointed where they should go (Unity directions: x right as she is seen from in front ... see `to`)."""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]


def to(x, y, z):
    """A direction as the viewer sees her from in front: x to the viewer's right, y up, z toward the viewer."""
    return Vector((x, -z, y)).normalized()


class Zana:
    """Her left side (.L) is on the viewer's right."""

    def __init__(self, fine=2):
        self.rig = bpy.data.objects["Zana"]
        self.parts = [o for o in bpy.data.objects if o.type == "MESH" and o.parent == self.rig]
        for o in self.parts:
            o.hide_set(False)
            for m in o.modifiers:
                if m.type == "SUBSURF":
                    m.levels = m.render_levels = fine
        self.face("open,smile,calm")

    def on(self, o, bone):
        """o (made where it lies on her at rest) hangs on that bone from now on."""
        o.vertex_groups.new(name=bone).add(range(len(o.data.vertices)), 1.0, "REPLACE")
        o.modifiers.new("Skeleton", "ARMATURE").object = self.rig
        o.parent = self.rig
        self.parts.append(o)

    def face(self, what):
        for o in self.parts:
            if o.name.startswith(("eyes", "mouth", "brows")):
                o.hide_render = o.name.split()[1] not in what.split(",")

    def reset(self):
        for p in self.rig.pose.bones:
            p.matrix_basis = Matrix.Identity(4)
        bpy.context.view_layer.update()

    def aim(self, bone, d, twist=0.0):
        """The bone points along d (her parents posed before her children); twist: degrees round itself."""
        p = self.rig.pose.bones[bone]
        rest = p.bone.matrix_local.to_3x3()
        a = rest @ Vector((0, 1, 0))
        # from how it would lie if it only followed its parent
        up = p.parent
        follow = (up.matrix.to_3x3() @ up.bone.matrix_local.to_3x3().inverted()) if up else Matrix.Identity(3)
        q = (follow @ a).rotation_difference(d).to_matrix()
        m = Matrix.Rotation(math.radians(twist), 3, d) @ q @ follow @ rest
        p.matrix = Matrix.Translation(p.head) @ m.to_4x4()
        bpy.context.view_layer.update()

    def turn(self, bone, axis, degrees):
        """The bone turned round one of the viewer's axes ("x" right, "y" up, "z" toward the viewer) from how it lies."""
        p = self.rig.pose.bones[bone]
        v = {"x": Vector((1, 0, 0)), "y": Vector((0, 0, 1)), "z": Vector((0, -1, 0))}[axis]
        p.matrix = Matrix.Translation(p.head) @ Matrix.Rotation(math.radians(degrees), 4, v) @ Matrix.Translation(-p.head) @ p.matrix
        bpy.context.view_layer.update()

    def stand(self, at=(0, 0, 0), turn=0.0, lean=0.0, nod=0.0, size=1.0):
        self.rig.rotation_mode = "XYZ"
        self.rig.rotation_euler = (math.radians(nod), math.radians(lean), math.radians(turn))
        self.rig.location, self.rig.scale = at, (size,) * 3
        bpy.context.view_layer.update()

    def world(self, bone, tail=True):
        b = self.rig.pose.bones[bone]
        return self.rig.matrix_world @ (b.tail if tail else b.head)
