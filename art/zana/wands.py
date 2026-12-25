"""Zana's wand as the game shows it in the player's hand: pictures of it, from a dark star to one all lit (tools/zana/hud.py puts them on the sheet).
blender --background --factory-startup --python wands.py -- <dir>      (run.sh --wands)"""
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import look  # noqa: E402
import wand  # noqa: E402

STAGES = 6
W, H, R = 300, 520, 104          # a picture, the star's radius in it (px); its heart is at (150, 130)

if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1]
    look.clear()
    r = 0.10
    wand.handle(r)
    clocks = [wand.star(f"Star{i}", r, i) for i in range(STAGES)]
    wand.shine()
    for o in bpy.data.objects:
        for m in o.modifiers:
            m.levels = m.render_levels = 2
    look.studio(64, "#E9E4FF", True)
    s = bpy.context.scene
    c = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    s.collection.objects.link(c)
    s.camera = c
    unit = r / R                       # metres a pixel
    c.data.type, c.data.sensor_fit, c.data.ortho_scale = "ORTHO", "VERTICAL", H * unit
    c.location = (0, -2, (130 - H / 2) * unit)
    c.rotation_euler = (Vector((0, 0, c.location.z)) - Vector(c.location)).to_track_quat("-Z", "Y").to_euler()
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = W, H, 100
    s.render.image_settings.color_mode = "RGBA"
    for i, o in enumerate(clocks):
        for q in clocks:
            q.hide_render = q != o
        look.shoot(os.path.abspath(os.path.join(out, f"wand{i}.png")))
    print("SHOTS", STAGES)
