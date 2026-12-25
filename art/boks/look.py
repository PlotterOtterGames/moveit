"""A quick look: art/boks/run.sh look [name ...] -> previews/people.png"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy
import kit
import boxers as bx
from kit import U

names = sys.argv[sys.argv.index("--") + 1:] or [p[0] for p in bx.PEOPLE]
kit.clear()
who = [p for p in bx.PEOPLE if p[0] in names]
for i, p in enumerate(who):
    bx.person(p, ((i - (len(who) - 1) / 2) * 0.98, 0, 0))
floor = kit.Piece("floor")
floor.grid([[(-30, 0, -9), (30, 0, -9)], [(-30, 0, 9), (30, 0, 9)]], out=(0, -1, 0))
kit.give(floor.finish(), kit.stuff("floor", "#F2DDBA", rough=0.9))
kit.sky([(-1, "#B9A48E"), (0, "#FFF3DF"), (1, "#CFE6FA")], 0.75)
kit.lamp("AREA", (-4, 6, 6), (0, 0.7, 0), 520, "#FFF2DC", 3)
kit.cycles(48)
n = len(who)
kit.film(os.path.join(kit.PREVIEWS, "people.png"), (0, 1.15, 9.0), look=(0, 0.80, 0), fov=max(11, 0.98 * n / 9 * 57.3 * 1.04 / (1920 / (560 if n > 6 else 760))), size=(1920, 560 if n > 6 else 760))
print({o.name: sum(len(f.vertices) - 2 for f in o.data.polygons) for o in bpy.data.collections[who[0][0]].objects})
