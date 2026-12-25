"""Pikturo!'s character (2026-12-24): a fat little paintbrush that came alive. The handle is the body, the ferrule a golden headband, the bristles
hair swept up in one lick, and the lick is dipped in whatever colour one paints with (in the game it changes with every pot).

Made as Dino was (vk.py: clean cages, a live Subdivision, every part closed, plain materials), in UNITY coordinates: x right, y up, z where the
character looks, metres, 1.17 tall, feet at 0. MADE TO BE CHANGED BY HAND: this script makes art/paint/pal.blend once (README.md)."""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.noise import noise

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "vrapo"))
import vk  # noqa: E402
from vk import Cage, U, back  # noqa: E402

vk.COLOURS.update({
    "Pal Blue": "#3F8FE8", "Pal Foot": "#2C6BC4", "Pal Gold": "#FFC94E", "Pal Bristle": "#FBEFD2", "Pal Paint": "#FF5F47",
    "Pal Eye": "#221B33", "Pal Glint": "#FFFFFF", "Pal Blush": "#FF8FA0", "Pal Mouth": "#5A1F36", "Pal Tongue": "#FF7F8E", "Pal Line": "#1E3F7E", "Pal Wood": "#F0CB95",
})
TAU = math.tau


# the handle: height, half its width, half its depth
BODY = [(0.078, 0.060, 0.058), (0.088, 0.128, 0.122), (0.128, 0.186, 0.177), (0.205, 0.226, 0.214), (0.300, 0.238, 0.226), (0.400, 0.229, 0.218), (0.490, 0.207, 0.198), (0.560, 0.183, 0.177), (0.606, 0.170, 0.166)]
BAND = [(0.590, 0.168), (0.598, 0.190), (0.618, 0.195), (0.634, 0.184), (0.652, 0.180), (0.690, 0.179), (0.706, 0.186), (0.722, 0.194), (0.738, 0.188), (0.744, 0.168)]
# the bristles: height, how wide, where the middle has gone to the side and ahead
HAIR = [(0.728, 0.158, 0.000, 0.000), (0.758, 0.181, -0.003, 0.000), (0.815, 0.206, -0.010, 0.002), (0.880, 0.211, -0.020, 0.004), (0.945, 0.190, -0.024, 0.008), (1.005, 0.152, -0.014, 0.014),
        (1.058, 0.110, 0.010, 0.022), (1.102, 0.070, 0.046, 0.030), (1.133, 0.038, 0.088, 0.034), (1.148, 0.012, 0.126, 0.033)]
DIP = 0.940                                                # the paint comes down to here, in tongues
EYE, MOUTH, CHEEK = (0.080, 0.428), (0.0, 0.338), (0.147, 0.352)


def skin(x, y):
    """The handle's front at that place: its point and which way it faces."""
    for (y0, w0, d0), (y1, w1, d1) in zip(BODY, BODY[1:]):
        if y <= y1:
            t = (y - y0) / (y1 - y0)
            w, d, dw = w0 + (w1 - w0) * t, d0 + (d1 - d0) * t, (w1 - w0) / (y1 - y0)
            break
    w *= 0.985; d *= 0.985
    z = d * math.sqrt(max(0.0, 1 - (x / w) ** 2))
    return Vector((x, y, z)), Vector((x / w ** 2, -dw / w, z / d ** 2)).normalized()


def body():
    p = Cage("Handle")
    n = 16
    blue = vk.over("Pal Blue", lambda q, m, i, j: vk.mix(vk.mix("#2B6BCB", "#3F8FE8", vk.ease((q.y - 0.05) / 0.28)), "#5CAEF7", 0.75 * vk.ease((q.y - 0.36) / 0.26)))
    rows = [[(math.cos(TAU * (j + 0.5) / n) * w, y, math.sin(TAU * (j + 0.5) / n) * d) for j in range(n)] for y, w, d in BODY]
    p.rows(rows, "Pal Blue", tag="Body", paint=blue)
    for s in (-1, 1):
        L = ".L" if s < 0 else ".R"
        # a short leg and a round shoe of the same lacquer, darker
        p.tube([(s * 0.082, 0.150, 0.0), (s * 0.088, 0.095, 0.0), (s * 0.090, 0.050, 0.004)], [0.052, 0.050, 0.050], "Pal Foot", around=10, tag="Leg" + L)
        rows = []
        for z, w, h, y in ((-0.072, 0.026, 0.020, 0.034), (-0.058, 0.052, 0.036, 0.037), (-0.010, 0.066, 0.045, 0.043), (0.050, 0.071, 0.045, 0.043), (0.096, 0.058, 0.036, 0.036), (0.116, 0.028, 0.020, 0.028)):
            rows.append([(s * (0.092 + z * 0.10) + math.cos(TAU * (j + 0.5) / 10) * w, max(0.002, y + math.sin(TAU * (j + 0.5) / 10) * h), z) for j in range(10)])
        p.rows(rows, "Pal Foot", tag="Foot" + L)
        # the arm and a mitten with its thumb
        A = arm(s)
        p.tube([tuple(q) for q in A], [0.050, 0.047, 0.043, 0.040, 0.038, 0.039], "Pal Blue", around=10, tag="Arm" + L)
        h, d = A[-1], (A[-1] - A[-2]).normalized()
        side = Vector((0, 0, 1))
        m = Matrix((side.cross(d), d, side)).transposed()
        p.egg(tuple(h + d * 0.032), (0.050, 0.061, 0.058), "Pal Blue", turn=m, around=10, along=7, tag="Hand" + L)
        p.egg(tuple(h + d * 0.018 + Vector((-s * 0.012, 0.012, 0.046))), (0.022, 0.035, 0.023), "Pal Blue", turn=m, around=8, along=5, tag="Hand" + L)
    return p.finish(subdivide=1)


def arm(s):
    """From the shoulder to the wrist, straight out and a little down: how the arms are modelled (the game and the clips bend them)."""
    a, b = Vector((s * 0.188, 0.330, 0.0)), Vector((s * 0.420, 0.268, 0.0))
    return [a.lerp(b, t) for t in (0.0, 0.22, 0.45, 0.55, 0.78, 1.0)]


def band():
    p = Cage("Ferrule")
    n = 24
    p.rows([[(math.cos(TAU * j / n) * r, y, math.sin(TAU * j / n) * r * 0.97) for j in range(n)] for y, r in BAND], "Pal Gold", tag="Band")
    return p.finish(subdivide=1)


def lick(t):
    """The bristles' middle, width at t 0..1 up the hair."""
    x = t * (len(HAIR) - 1)
    i = min(int(x), len(HAIR) - 2)
    f = x - i
    return [a + (b - a) * f for a, b in zip(HAIR[i], HAIR[i + 1])]


def lock(u):
    """Where in its lock of bristles a place round the hair is, 0 .. 1."""
    return (u * 16 + 0.42 * math.sin(TAU * u * 3 + 1.0)) % 1.0


def dip(q, a):
    """How far a spot of the hair is under the paint's edge, 0 .. 1: long and short tongues round the lick."""
    edge = DIP + 0.034 * math.sin(a * 3 + 0.9) + 0.016 * math.sin(a * 7 + 2.0)
    return vk.ease((q.y + q.x * 0.10 - edge) / 0.020 + 0.5)


def hair():
    p = Cage("Bristles")
    n, m, rows = 64, 26, []
    at = [(i / (m - 1)) ** 0.92 for i in range(m)]
    for t in at:
        y, w, ox, oz = lick(t)
        up, dn = lick(min(1, t + 0.04)), lick(max(0, t - 0.04))
        lean = math.atan2(up[2] - dn[2], max(1e-4, up[0] - dn[0]))
        row = []
        for j in range(n):
            a = TAU * j / n + 0.45 * vk.ease(t)            # the strands wind round a little on their way up
            # bristles: sixteen locks with a sharp valley between them, some wider than others
            k = lock(j / n)
            strand = 1 - 0.085 * (1 - math.sin(math.pi * k) ** 0.45) * vk.ease(t / 0.16) * (1 - 0.35 * t)
            x, z = math.cos(a) * w * strand, math.sin(a) * w * 0.94 * strand
            row.append((ox + x * math.cos(lean), y - x * math.sin(lean), oz + z))
        rows.append(row)

    def colour(q, nn, i, j):
        k = lock(j / n)
        valley = (1 - math.sin(math.pi * k) ** 0.45) * vk.ease(at[i] / 0.16)
        c = vk.mix("#E6C893", "#FFF5DF", vk.ease((q.y - 0.735) / 0.09))
        c = vk.mix(c, "#DDBE88", 0.75 * valley)
        d = dip(q, j / n * TAU)
        return vk.mix(c, vk.mix("#FF5F47", "#D8402F", 0.5 * valley), d)
    p.rows(rows, "Pal Bristle", tag="Hair", paint=vk.over("Pal Bristle", colour), sway=lambda q, nn, i, j: dip(q, j / n * TAU))
    return p.finish(subdivide=1)


def patch(name, outline, at, stuff, lift=0.004, dome=0.010, rings=4, size=1.0):
    """A thin round-edged shape lying on the handle: outline [(x, y) ...] round its middle, in metres."""
    p = Cage(name)
    patch_on(p, outline, at, stuff, lift, dome, rings, size)
    return p


def patch_on(p, outline, at, stuff, lift=0.004, dome=0.010, rings=4, size=1.0, tag="Body"):
    rows = []
    for k in range(rings + 1):
        r = [1.0, 0.97, 0.80, 0.45, 0.0][k] if rings == 4 else 1 - k / rings
        up = [-0.006, lift, lift + dome * 0.55, lift + dome * 0.92, lift + dome][k] if rings == 4 else lift + dome * (k / rings)
        row = []
        for x, y in (outline if k < rings else [(0, 0)]):
            q, n = skin(at[0] + x * r * size, at[1] + y * r * size)
            row.append(tuple(q + n * up))
        rows.append(row)
    p.rows(rows, stuff, tag=tag, cap0=False, cap1=False, out=lambda c: c - U((0, at[1], 0)))


def oval(w, h, n=24, turn=0.0):
    c, s = math.cos(turn), math.sin(turn)
    return [(math.cos(TAU * i / n) * w * c - math.sin(TAU * i / n) * h * s, math.cos(TAU * i / n) * w * s + math.sin(TAU * i / n) * h * c) for i in range(n)]


def stroke(p, pts, width, stuff, lift=0.004, tag="Body"):
    """A round line lying on the handle, thinner at its ends."""
    line = []
    for x, y in pts:
        q, n = skin(x, y)
        line.append(tuple(q + n * lift))
    k = len(line) - 1
    p.tube(line, [width * (0.55 + 0.45 * math.sin(math.pi * i / k) ** 0.6) for i in range(k + 1)], stuff, around=8, tag=tag)


def curve_pts(x0, x1, y0, sag, n=10):
    return [(x0 + (x1 - x0) * i / n, y0 - sag * (1 - (2 * i / n - 1) ** 2)) for i in range(n + 1)]


def faces():
    """The eyes and the mouths, an object each: the game shows one of each at a time."""
    out = []
    ex, ey = EYE
    p = Cage("eyes open")
    for s in (-1, 1):
        patch_on(p, oval(0.043, 0.060), (s * ex, ey), "Pal Eye", 0.002, 0.012)
        patch_on(p, oval(0.0145, 0.017), (s * ex + 0.012, ey + 0.022), "Pal Glint", 0.013, 0.003, size=1.0)
        patch_on(p, oval(0.007, 0.008), (s * ex - 0.014, ey - 0.020), "Pal Glint", 0.013, 0.002)
        stroke(p, [(s * (ex + 0.030 * k), ey + 0.082 + 0.010 * (1 - k * k) - 0.004 * k) for k in (-1, -0.5, 0, 0.5, 1)], 0.0062, "Pal Line")
    out.append(p.finish(subdivide=1))
    p = Cage("eyes shut")
    for s in (-1, 1):
        stroke(p, curve_pts(s * ex - 0.038, s * ex + 0.038, ey - 0.004, 0.012), 0.0085, "Pal Eye")
        stroke(p, [(s * (ex + 0.030 * k), ey + 0.074 + 0.008 * (1 - k * k)) for k in (-1, -0.5, 0, 0.5, 1)], 0.0062, "Pal Line")
    out.append(p.finish(subdivide=1))
    p = Cage("eyes happy")
    for s in (-1, 1):
        stroke(p, curve_pts(s * ex - 0.041, s * ex + 0.041, ey - 0.018, -0.044, 12), 0.0105, "Pal Eye")
        stroke(p, [(s * (ex + 0.030 * k), ey + 0.092 + 0.012 * (1 - k * k)) for k in (-1, -0.5, 0, 0.5, 1)], 0.0062, "Pal Line")
    out.append(p.finish(subdivide=1))
    mx, my = MOUTH
    p = Cage("mouth smile")
    stroke(p, curve_pts(-0.042, 0.042, my + 0.012, 0.024, 12), 0.0082, "Pal Eye")
    out.append(p.finish(subdivide=1))
    p = Cage("mouth grin")                                  # open and laughing, the tongue in it
    top = [(0.056 * math.cos(math.pi * i / 10), 0.010 - 0.005 * math.sin(math.pi * i / 10)) for i in range(11)]
    low = [(-0.056 * math.cos(math.pi * i / 14), 0.010 - 0.066 * math.sin(math.pi * i / 14) ** 0.85) for i in range(1, 14)]
    patch_on(p, [(x, y + 0.022) for x, y in top + low], (mx, my - 0.012), "Pal Mouth", 0.003, 0.004)
    patch_on(p, oval(0.028, 0.0155), (mx, my - 0.030), "Pal Tongue", 0.0075, 0.004)
    out.append(p.finish(subdivide=1))
    p = Cage("mouth oh")
    patch_on(p, oval(0.022, 0.027), (mx, my), "Pal Mouth", 0.003, 0.004)
    out.append(p.finish(subdivide=1))
    p = Cage("Cheeks")
    for s in (-1, 1):
        patch_on(p, oval(0.030, 0.021), (s * CHEEK[0], CHEEK[1]), "Pal Blush", 0.0005, 0.0035)
    out.append(p.finish(subdivide=1))
    return out


def build():
    return [body(), band(), hair()] + faces()


# ---------------------------------------------------------------------------------------------------- the skeleton

# bone: where it turns, where it points, whose child it is
BONES = {
    "Root": ((0, 0, 0), (0, 0.10, 0), None), "Body": ((0, 0.10, 0), (0, 0.60, 0), "Root"),
    "Hair1": ((0, 0.735, 0), (-0.02, 0.88, 0.004), "Body"), "Hair2": ((-0.02, 0.88, 0.004), (-0.012, 1.01, 0.015), "Hair1"), "Hair3": ((-0.012, 1.01, 0.015), (0.10, 1.14, 0.033), "Hair2"),
}
for _s, _l in ((-1, ".L"), (1, ".R")):
    _a = arm(_s)
    BONES.update({"Arm" + _l: (tuple(_a[0]), tuple(_a[0].lerp(_a[-1], 0.5)), "Body"), "Fore" + _l: (tuple(_a[0].lerp(_a[-1], 0.5)), tuple(_a[-1]), "Arm" + _l),
                  "Hand" + _l: (tuple(_a[-1]), tuple(_a[-1] + (_a[-1] - _a[0]).normalized() * 0.08), "Fore" + _l),
                  "Leg" + _l: ((_s * 0.082, 0.140, 0), (_s * 0.090, 0.050, 0), "Root"), "Foot" + _l: ((_s * 0.090, 0.050, 0), (_s * 0.10, 0.030, 0.09), "Leg" + _l)})


def hangs(tag, q):
    """What a vertex hangs on: {bone: how much}."""
    if tag == "Hair":
        a, b = vk.ease((q.y - 0.80) / 0.14), vk.ease((q.y + 0.25 * max(0.0, q.x) - 0.94) / 0.14)
        k = vk.ease((q.y - 0.735) / 0.07)
        return {"Body": 1 - k, "Hair1": k * (1 - a), "Hair2": k * a * (1 - b), "Hair3": k * a * b}
    if tag.startswith("Arm"):
        L = tag[-2:]
        s = -1 if L == ".L" else 1
        A = arm(s)
        t = (q - A[0]).dot(A[-1] - A[0]) / (A[-1] - A[0]).length_squared
        k = vk.ease((t - 0.36) / 0.28)
        return {"Arm" + L: 1 - k, "Fore" + L: k}
    if tag.startswith("Leg"):
        k = vk.ease((0.105 - q.y) / 0.05)
        return {tag: 1 - k, "Foot" + tag[-2:]: k}
    return {tag if tag in BONES else "Body": 1.0}


def rig(obs):
    arm_ = bpy.data.armatures.new("Pal")
    ob = bpy.data.objects.new("Pal", arm_)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (a, b, up) in BONES.items():
        e = arm_.edit_bones.new(n)
        e.head, e.tail = U(a), U(b)
        if up:
            e.parent = arm_.edit_bones[up]
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.show_in_front = True
    for o in obs:
        tags = o["tags"]
        part = o.data.attributes["part"].data
        for v in o.data.vertices:
            for bone, w in hangs(tags[part[v.index].value - 1], back(v.co)).items():
                if w > 0.001:
                    (o.vertex_groups.get(bone) or o.vertex_groups.new(name=bone)).add([v.index], w, "REPLACE")
        m = o.modifiers.new("Skeleton", "ARMATURE")
        m.object = ob
        o.parent = ob
    return ob
