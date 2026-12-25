"""Building blocks for Volejboll!'s art (2026-12-25; inside Blender 5.1, headless). Two hands' work meets here: the people are made as Dueli!'s are
(art/ring/common.py's pieces: geometry in UNITY coordinates, plain materials, one skeleton), the beach as Vrapo!'s valley is (art/vrapo/vk.py's
cages: a soft gradient painted over every part, the light worked out once by art/vrapo/bake.py and kept in the corners).

Metres as DRAWN (VolleyStage.cs: the rules' court is 8 x 16 m, drawn a little smaller so that the people on it are big)."""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
for folder in ("ring", "vrapo"):
    p = os.path.join(REPO, "art", folder)
    if p not in sys.path:
        sys.path.append(p)
import common as k  # noqa: E402
from common import Piece, WHITE, U, mat, own, rgb  # noqa: E402,F401

ART = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Volley", "Art")
PREVIEWS = os.path.join(HERE, "previews")
k.ART, k.PREVIEWS, k.LIGHT = ART, PREVIEWS, "volley_light.png"
os.makedirs(ART, exist_ok=True)
os.makedirs(PREVIEWS, exist_ok=True)

# the court as drawn (VolleyStage.Wide, .Long): half its width, half its length, the net's top
WIDE, LONG = 0.86, 0.74
COURT_X, COURT_Z, NET = 4.0 * WIDE, 8.0 * LONG, 1.5


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def back(v):
    """A Blender place or way in Unity's axes."""
    from mathutils import Vector
    return Vector((-v.x, v.z, -v.y))
