"""Everybody's head from the front, clear round it, for the screen and the club's posters: art/boks/run.sh portraits [--samples 48] -> portraits/<name>.png (384), and a glove"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy
import kit
import boxers as bx
from kit import U

OUT = os.path.join(HERE, "portraits")
a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
samples = int(a[a.index("--samples") + 1]) if "--samples" in a else 48
if os.path.exists(bx.BLEND) and "--scripts" not in a:
    bpy.ops.wm.open_mainfile(filepath=bx.BLEND)
else:
    kit.clear()
    for i, p in enumerate(bx.PEOPLE):
        bx.person(p, (i * 3.0, 0, 0))
for o in list(bpy.data.objects):
    if o.type != "MESH":
        bpy.data.objects.remove(o)
names = [c.name for c in bpy.data.collections if any(o.name.startswith(c.name + " Head") for o in c.objects)]
kit.sky([(-1, "#B9A9A0"), (0, "#F2EAE4"), (1, "#FFFFFF")], 0.80)
key = kit.lamp("AREA", (-2.2, 3.2, 3.0), (0, bx.HEAD, 0), 170, "#FFF4E4", 2.0)
kit.cycles(samples)
for o in bpy.data.objects:
    o.hide_render = o.type == "MESH"
for n in names:
    show = [o for o in bpy.data.collections[n].objects if o.name[len(n) + 1:].startswith("Head")]
    x = kit.back(next(o for o in show if o.name == n + " Head").matrix_world.translation).x
    for o in show:
        o.hide_render = False
    key.location = U((x - 2.2, 3.2, 3.0))
    kit.film(os.path.join(OUT, n.lower() + ".png"), (x, bx.HEAD + 0.035, 7), look=(x, bx.HEAD + 0.035, 0), fov=5.9, size=(384, 384), clear_back=True)
    for o in show:
        o.hide_render = True
print("portraits", len(names))
