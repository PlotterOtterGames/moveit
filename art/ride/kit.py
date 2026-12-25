"""Building blocks for Lunapark!'s ride (2026-12-25; inside Blender 5.1, headless). Things are made with Vrapo!'s painted cages (art/vrapo/vk.py) in UNITY's axes: x right, y up,
z the way the ride goes, metres; vk.U() puts them into Blender. The plan of the fair (track.py, world_plan.py) says x right, y toward the sea, z up: that is Unity's (x, z, y)."""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
for f in (HERE, os.path.join(REPO, "art", "vrapo")):
    if f not in sys.path:
        sys.path.insert(0, f)
import vk  # noqa: E402
import plants  # noqa: E402
from vk import Cage, ease, mix, ramp, rgb, spot  # noqa: E402,F401

ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Arcade", "Art")
PREVIEWS = os.path.join(HERE, "previews")
OUT = os.path.join(HERE, "out")
for d in (ART, PREVIEWS, OUT):
    os.makedirs(d, exist_ok=True)
BLEND = os.path.join(HERE, "ride.blend")
V, TAU = Vector, math.tau
CREAM, CORAL, SUN, TEAL, SKY, PLUM = "#FFF6E3", "#F4604F", "#FFC93C", "#2FB5AC", "#4DB2F0", "#5B3A66"
vk.COLOURS.update({"Cream": CREAM, "Coral": CORAL, "Sun": SUN, "Teal": TEAL, "Sky": SKY, "Ink": "#2E2440", "Plum": PLUM, "Steel": "#DCE6EC", "Rubber": "#3B3348", "Wood": "#C68A55", "White": "#FFFFFF", "Lamp Glow": "#FFE9B0",
                   "Star Glow": "#FFE58A", "Pink": "#FF9DB8"})
vk.GLOW.update({"Glow": 1.0})
SEAT = 0.76                     # the two riders stand this far left and right of the middle
BACK = -0.42                    # and this far behind it: the tub's back hides their feet
FLOOR = 0.27                    # their feet over the rails
RIDER = 1.04                    # their size (art/volley's people are 1.50 m)


def tone(c, much=0.16, y0=0.0, y1=1.0):
    """A colour with a little depth: cooler and darker below, lighter on top."""
    lo, hi = mix(c, "#4A2F6B", much), mix(c, "#FFFFFF", much * 0.8)
    return lambda q, n, i, j: mix(lo, hi, ease((q.y - y0) / max(1e-6, y1 - y0)) * 0.75 + 0.25 * (0.5 + 0.5 * n.y))


def white(q, n, i, j):
    """Painted steel."""
    return mix("#CFC4E2", "#FFFFFF", ease(0.40 + 0.35 * n.y - 0.25 * n.x))


def lathe(p, prof, mat="Painted", at=(0, 0, 0), n=32, paint=None, squash=1.0, **k):
    """prof: [(radius, height)] from below."""
    rows = [[(at[0] + math.cos(TAU * j / n) * r, at[1] + y, at[2] + math.sin(TAU * j / n) * r * squash) for j in range(n)] if r > 1e-4 else [(at[0], at[1] + y, at[2])] for r, y in prof]
    return p.rows(rows, mat, paint=paint, **k)


def rounded(p, a, size, r=0.03, mat="Painted", paint=None, turn=0.0, lean=0.0, tilt=0.0, seg=2):
    """A box with round edges."""
    m = Matrix.Rotation(math.radians(turn), 3, "Y") @ Matrix.Rotation(math.radians(tilt), 3, "X") @ Matrix.Rotation(math.radians(lean), 3, "Z")
    x, y, z = (v / 2 for v in size)
    r = min(r, x * 0.98, y * 0.98, z * 0.98)

    def ring(h, inset):
        out = []
        for cx, cz, a0 in ((x - r, z - r, 0), (-x + r, z - r, 90), (-x + r, -z + r, 180), (x - r, -z + r, 270)):
            for k in range(seg + 1):
                t = math.radians(a0 + 90 * k / seg)
                out.append(tuple(V(a) + m @ V((cx + math.cos(t) * (r - inset), h, cz + math.sin(t) * (r - inset)))))
        return out
    rows = []
    for k in range(seg + 1):
        t = math.pi / 2 * k / seg
        rows.append(ring(-y + r - math.cos(t) * r, r - math.sin(t) * r * 0.999))
    for k in range(seg + 1):
        t = math.pi / 2 * k / seg
        rows.append(ring(y - r + math.sin(t) * r, r - math.cos(t) * r * 0.999))
    return p.rows(rows, mat, paint=paint)


def lib(names, file):
    """Objects of another game's file (only read)."""
    with bpy.data.libraries.load(os.path.join(REPO, "art", file)) as (a, b):
        b.objects = [n for n in names if n in a.objects]
    out = {}
    for n, o in zip([n for n in names], b.objects):
        o.parent = None
        bpy.context.scene.collection.objects.link(o)
        o.hide_render = False
        out[o.name] = o
    return out
