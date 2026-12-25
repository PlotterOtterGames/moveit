"""boxers.blend made once from boxers.py: art/boks/run.sh make [--again]. From then on the .blend is the original: this never writes over it without --again."""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy
import kit
import boxers as bx

SCRIPT = '''# Writes everybody into the game: Assets/Games/Ring/Art/Boxers.fbx (art/boks/README.md). Press play above (Alt+P).
import bpy
path = bpy.path.abspath("//export.py")
exec(compile(open(path, encoding="utf-8").read(), path, "exec"), {"__name__": "export_to_tundu", "__file__": path})
'''


def main():
    if os.path.exists(bx.BLEND) and "--again" not in sys.argv:
        raise SystemExit("boxers.blend is there and is the original: change it by hand, or --again to lose what was changed")
    kit.clear()
    for i, p in enumerate(bx.PEOPLE):
        # the two players in front, the ladder behind them, four in a row
        at = ((i - 0.5) * 1.1, 0, 0) if i < 2 else (((i - 2) % 4 - 1.5) * 1.1, 0, -1.4 * (1 + (i - 2) // 4))
        bx.person(p, at)
    s = bpy.context.scene
    for o in bpy.data.objects:
        o.select_set(False)
    kit.sky([(-1, "#B9A48E"), (0, "#FFF3DF"), (1, "#CFE6FA")], 0.8)
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    cam.data.lens, cam.location, cam.rotation_euler = 50, kit.U((0, 2.6, 8.5)), (math.radians(80), 0, 0)
    s.collection.objects.link(cam)
    s.camera = cam
    bpy.data.texts.new("Export to Tundu").write(SCRIPT)
    for im in bpy.data.images:
        if im.filepath:
            im.filepath = bpy.path.relpath(im.filepath, start=HERE)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                area.spaces[0].shading.type = "MATERIAL"
    bpy.ops.wm.save_as_mainfile(filepath=bx.BLEND)
    print("made", bx.BLEND)


main()
