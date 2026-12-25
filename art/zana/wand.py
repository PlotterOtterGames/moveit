"""Zana's wand (2026-12-25): a golden star of five glass points that light up one after another as signs are drawn, two small wings, a violet handle with a white stripe wound round it. In the game it's the player's hand
(wands.py takes pictures of it), on the cover she holds it. Unity coordinates: the star's middle at the origin, the handle going down, looking at z."""
import math
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "vrapo")]
import vk  # noqa: E402
from shapes import TAU, UP, V, catmull, curve, petal, two  # noqa: E402
from vk import Cage, ease, mix  # noqa: E402

vk.COLOURS.update({"Wand Lit": "#FFFFFF", "Wand Dim": "#FFFFFF", "Wand Frame": "#FFF3D2", "Wand Gold": "#FFC93E", "Wand Handle": "#FFFFFF", "Wand Heart": "#FF6FB0", "Wand Glint": "#FFFFFF", "Wand Feather": "#FFFFFF"})


def star_points(r, k=0.50):
    return [V((math.sin(math.pi * i / 5) * r * (1 if i % 2 == 0 else k), math.cos(math.pi * i / 5) * r * (1 if i % 2 == 0 else k), 0)) for i in range(10)]


def star(name, r, lit):
    """lit: how many of its five points shine, from the top one round."""
    p = Cage(name)
    P = star_points(r)
    # the frame, its corners round
    n, line = len(P), []
    for i in range(n):
        a, b, c = P[i - 1], P[i], P[(i + 1) % n]
        q = 0.16 if i % 2 == 0 else 0.10
        line += [b.lerp(a, q), b * (0.955 if i % 2 == 0 else 1.02), b.lerp(c, q)]
    p.tube([tuple(q) for q in line + [line[0], line[1]]], r * 0.085, "Wand Frame", 8, caps=False)
    for i in range(5):
        tip, l, r_ = P[i * 2], P[(i * 2 - 1) % 10], P[(i * 2 + 1) % 10]
        on = i < lit
        stuff = "Wand Lit" if on else "Wand Dim"
        for s, edge in ((0, l), (1, r_)):                    # two facets a point, one lighter
            o = [V((0, 0, 0)), edge * 0.97, tip * 0.94]
            top = [V((0, 0, r * 0.17)), edge * 0.95 + V((0, 0, r * 0.02)), tip * 0.92 + V((0, 0, r * 0.02))]
            c = (("#FFCF2E", "#FFA51A") if on else ("#8B78E0", "#5F4DBE"))[s]
            f = p.rows([[tuple(q - V((0, 0, r * 0.10))) for q in o], [tuple(q) for q in top]], stuff, paint=vk.over(stuff, lambda q, m, a, b, c=c: mix(c, "#FFFFFF", 0.30 * ease(1 - q.length / r))))
            p.sharpen(f, 1.0)
    p.egg((0, 0, r * 0.14), (r * 0.20, r * 0.20, r * 0.13), "Wand Heart", around=14, along=8)
    p.egg((-r * 0.07, r * 0.08, r * 0.255), (r * 0.05, r * 0.045, r * 0.02), "Wand Glint", around=8, along=5)
    return p.finish(1)


def handle(r, long=2.95, bend=0.36):
    p = Cage("Wand handle")
    W = catmull([V((0, -r * 0.45, 0)), V((r * 0.02, -r * (0.45 + long * 0.33), 0)), V((r * bend * 0.4, -r * (0.45 + long * 0.68), 0)), V((r * bend, -r * (0.45 + long), 0))], 12)
    k = len(W) - 1
    th = r * 0.115
    p.tube([tuple(q) for q in W], [th * curve([(0, 1.25), (0.08, 0.90), (0.6, 1.0), (1, 1.05)], i / k) for i in range(k + 1)], "Wand Handle", 16, paint=vk.over("Wand Handle", lambda q, n, i, j: mix(mix("#9A7CF2", "#5B45C6", i / k), "#FFE3F4", ease((math.cos(i / k * 26 - TAU * (j + 0.5) / 16) - 0.55) / 0.25))))
    p.egg(tuple(W[-1] - UP * th * 0.6), (th * 1.55,) * 3, "Wand Gold", around=12, along=8)
    p.egg(tuple(W[0] - UP * th * 0.2), (th * 2.0, th * 0.9, th * 2.0), "Wand Gold", around=14, along=6)
    for s in (-1, 1):                                        # two small wings under the star
        for i, (up, long_) in enumerate(((0.30, 1.42), (-0.02, 1.12), (-0.34, 0.80))):
            d = V((s * 1.0, up, 0)).normalized()
            q = W[0] + V((0, -r * 0.34 - i * r * 0.10, -r * 0.05 + r * 0.02 * i))
            petal(p, [q, q + d * r * long_ * 0.45, q + d * r * long_ * 0.8 + UP * r * 0.03, q + d * r * long_ + UP * r * 0.10], (0, 0, 1), r * 0.17, [(0, 0.5), (0.5, 1.0), (0.85, 0.72), (1, 0.15)], "Wand Feather", two("#DCE8FF", "#FFFFFF", "#FFFFFF"), cup=0.2, thick=r * 0.03, steps=3, half=2)
    return p.finish(1)


def shine():
    for m in bpy.data.materials:
        n = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None) if m.node_tree else None
        if not n or not m.name.startswith("Wand"):
            continue
        I = n.inputs
        I["Roughness"].default_value = 0.30
        if m.name in ("Wand Lit", "Wand Dim", "Wand Glint", "Wand Heart", "Wand Frame"):
            c = {"Wand Lit": ((1.0, 0.72, 0.16, 1), 0.55), "Wand Dim": ((0.35, 0.28, 0.9, 1), 0.14), "Wand Glint": ((1, 1, 1, 1), 1.0), "Wand Heart": ((1.0, 0.25, 0.55, 1), 0.22), "Wand Frame": ((1.0, 0.86, 0.55, 1), 0.18)}[m.name]
            I["Emission Color"].default_value, I["Emission Strength"].default_value = c
        if m.name == "Wand Gold":
            I["Metallic"].default_value = 0.4
