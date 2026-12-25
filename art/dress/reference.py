"""Where ties.py puts a few points of the garments for a few poses, for the game's own test (OutfitBodyTests): python reference.py"""
import json
import math
import os

import numpy as np

import ties

POSES = [
    dict(name="standing"),
    dict(name="arms up", lu=2.6, lf=2.75, ru=1.6, rf=2.4),
    dict(name="hands on hips, turned", lu=0.75, lf=-1.2, ru=0.75, rf=-1.2, yaw=0.7),
    dict(name="turned away, head aside", lu=0.2, lf=0.4, ru=1.2, rf=1.9, yaw=2.6, head_yaw=2.2, head_roll=0.2, flap=0.3),
    dict(name="the doll", doll=True, lu=0.4, lf=0.2, ru=1.0, rf=0.4, yaw=-0.5, legs=0.12, flap=-0.2),
]
POINTS = [("torso", (0.35, -0.1, -0.2)), ("torso", (-0.2, 0.15, -0.9)), ("arm", (-0.55, 0.0, -0.20)), ("arm", (0.85, -0.05, -0.62)), ("arm", (1.18, 0.03, -0.95)), ("skirt", (0.5, -0.3, -1.7)),
          ("skirt", (-0.7, 0.4, -2.8)), ("tail", (0.2, -0.1, -1.5)), ("tail", (-0.3, 0.0, -2.7)), ("head", (0.1, -0.15, 0.6)), ("hair", (0.2, 0.05, 0.05)), ("cape", (0.3, 0.3, -1.9)),
          ("wing", (-0.8, 0.3, 0.4)), ("wing", (0.6, 0.25, -0.4)), ("leg", (0.27, -0.05, -1.92)), ("leg", (-0.24, 0.05, -2.6))]

out = []
for p in POSES:
    p = dict(p)
    name = p.pop("name")
    k = {q: p.pop(q) for q in ("yaw", "head_yaw", "head_roll", "flap") if q in p}
    doll = p.get("doll", False)
    j = ties.turned(ties.person(**p), k.get("yaw", 0.0))
    ws, wh, hs = (0.335, 0.215, ties.DOLL_HEAD) if doll else (0.40, 0.24, 1.0)
    M = ties.bones(j, wide_s=ws, wide_h=wh, head_scale=hs, **k)
    # x, y (away), z (up) -> the game's x, y (up), z (away)
    pts = []
    for tie, q in POINTS:
        a = sum(w * (M[b] @ np.array([*q, 1.0]))[:3] for b, w in ties.TIES[tie](q).items())
        pts += [a[0], a[2], a[1]]
    J = {n: ([v[0], v[1], 0.0] if len(v) == 2 else [v[0], v[2], v[1]]) for n, v in j.items()}
    order = ["ShoulderL", "ShoulderR", "ElbowL", "ElbowR", "WristL", "WristR", "HipL", "HipR", "KneeL", "KneeR", "AnkleL", "AnkleR", "Head"]
    out.append(dict(name=name, joints=[round(float(x), 6) for n in order for x in J[n]], yaw=k.get("yaw", 0.0), headYaw=k.get("head_yaw", k.get("yaw", 0.0)), headRoll=k.get("head_roll", 0.0),
                    flap=k.get("flap", 0.0), halfShoulders=ws, halfHips=wh, headScale=hs, expected=[round(float(x), 6) for x in pts]))
weights = []
for tie, q in POINTS:
    w = [[ties.B[b], round(float(v), 6)] for b, v in ties.TIES[tie](q).items() if abs(v) > 1e-9]
    weights.append(dict(point=[q[0], q[2], q[1]], bones=[b for b, _ in w], shares=[v for _, v in w]))
here = os.path.dirname(os.path.abspath(__file__))
path = os.path.join(here, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Dress", "Tests", "Editor", "outfit_body_reference.json")
with open(path, "w", newline="\n") as f:
    json.dump(dict(points=weights, poses=out), f, indent=0)
print("written", len(out), "poses,", len(POINTS), "points")
