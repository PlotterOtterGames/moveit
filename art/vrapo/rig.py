"""Dino's skeleton, weights and clips (2026-12-23). The bones keep the names Vishu! and Gara! know; the weights are set on the cage by where
along the body, the leg or the arm a point is, so the skin bends like rubber and nothing slides. Clips are keyed as code, 30 a second.

They are made to be seen from behind and above, which is how the game shows him: what reads there is the bob of the head, the tail's swing, the
heels kicking up, the arms leaving the body's outline. A jump's first picture is already stretched off the ground: no wind-up, the player's own
knees did that."""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

import vk
from vk import back

sys.path.insert(0, os.path.join(vk.REPO, "art", "tools"))
import tundu_rig as tr  # noqa: E402
import dino  # noqa: E402

ease, lerp = tr.ease, tr.lerp
S, C, TAU = math.sin, math.cos, 2 * math.pi
TAIL = ("Tail1", "Tail2", "Tail3", "Tail4", "Tail5")
SIDES = ("L", "R")


def bones(face):
    b = lambda x, y, z: (-x, -z, y)     # Unity to Blender
    B = {
        "Root": (b(0, 0, 0), b(0, 0, -0.25), None), "Hips": (b(0, 0.64, -0.11), b(0, 0.85, 0.01), "Root"), "Spine": (b(0, 0.85, 0.01), b(0, 1.04, 0.09), "Hips"),
        "Neck": (b(0, 1.04, 0.09), b(0, 1.18, 0.11), "Spine"), "Head": (b(0, 1.18, 0.11), b(0, 1.36, 0.72), "Neck"),
        "Tail1": (b(0, 0.595, -0.34), b(0, 0.535, -0.56), "Hips"), "Tail2": (b(0, 0.535, -0.56), b(0, 0.515, -0.78), "Tail1"), "Tail3": (b(0, 0.515, -0.78), b(0, 0.530, -1.00), "Tail2"),
        "Tail4": (b(0, 0.530, -1.00), b(0, 0.580, -1.21), "Tail3"), "Tail5": (b(0, 0.580, -1.21), b(0, 0.645, -1.43), "Tail4"),
    }
    m = face["Mouth"]
    B["Mouth"] = (b(*m), b(m[0], m[1], m[2] + 0.06), "Head")
    B["MouthOpen"] = (b(m[0], m[1] + 0.02, m[2]), b(m[0], m[1] + 0.02, m[2] + 0.06), "Head")
    k = face["Knot"]
    for s, L, long_ in ((s, "L" if s < 0 else "R", l) for s, l in dino.TAILS):
        B[f"Scarf1.{L}"] = (b(k[0] + s * 0.035, k[1] + 0.012, k[2]), b(k[0] + s * 0.072, k[1] - 0.010, k[2] - long_ * 0.5), "Spine")
        B[f"Scarf2.{L}"] = (b(k[0] + s * 0.072, k[1] - 0.010, k[2] - long_ * 0.5), b(k[0] + s * 0.110, k[1] - 0.028, k[2] - long_), f"Scarf1.{L}")
    for s, L in ((-1, "L"), (1, "R")):
        e = face[L]
        B.update({
            f"Thigh.{L}": (b(s * 0.28, 0.66, -0.10), b(s * 0.296, 0.375, -0.02), "Hips"), f"Shin.{L}": (b(s * 0.296, 0.375, -0.02), b(s * 0.288, 0.12, -0.08), f"Thigh.{L}"),
            f"Foot.{L}": (b(s * 0.288, 0.12, -0.08), b(s * 0.290, 0.06, 0.25), f"Shin.{L}"), f"UpperArm.{L}": (b(s * 0.255, 1.0, 0.17), b(s * 0.372, 0.91, 0.32), "Spine"),
            f"Hand.{L}": (b(s * 0.372, 0.91, 0.32), b(s * 0.374, 0.85, 0.50), f"UpperArm.{L}"),
            f"Eye.{L}": (b(*e), b(e[0], e[1], e[2] + 0.06), "Head"), f"EyeHappy.{L}": (b(e[0], e[1], e[2] + 0.01), b(e[0], e[1], e[2] + 0.07), "Head"),
        })
    return B


def step(a, b, x):
    return ease((x - a) / (b - a))


def weights(tag, p):
    """What a point of the cage follows. p in Unity's places."""
    x, y, z = p
    if tag == "scarf":
        return {"Spine": 0.72, "Neck": 0.28}
    if tag.startswith("tails."):
        L = tag[-1]
        k = step(-0.42, -0.70, z)
        top = step(-0.34, -0.24, z)
        w = {"Spine": top, f"Scarf1.{L}": (1 - k) * (1 - top), f"Scarf2.{L}": k}
        return {n: v for n, v in w.items() if v > 0.01}
    if tag == "body":
        # how far along the middle line: the rings' own numbers
        r = min(range(len(dino.BODY)), key=lambda i: (dino.BODY[i][0] - z + 0) ** 2 * 0 + min((Vector(q) - p).length for q in dino.body_ring(dino.BODY[i])))
        per = [{"Tail5": 1}, {"Tail5": 1}, {"Tail4": 0.85, "Tail5": 0.15}, {"Tail3": 0.75, "Tail4": 0.25}, {"Tail2": 0.7, "Tail3": 0.3}, {"Tail1": 0.7, "Tail2": 0.3}, {"Hips": 0.65, "Tail1": 0.35},
               {"Hips": 1}, {"Hips": 0.55, "Spine": 0.45}, {"Spine": 0.85, "Hips": 0.15}, {"Spine": 0.65, "Neck": 0.35}, {"Neck": 0.8, "Spine": 0.2}]
        return per[r]
    if tag.startswith("leg."):
        L = tag[-1]
        up, knee, ankle = step(0.60, 0.78, y), step(0.29, 0.47, y), step(0.08, 0.18, y)
        w = {"Hips": 0.55 * up, f"Thigh.{L}": knee * (1 - 0.55 * up), f"Shin.{L}": (1 - knee) * ankle, f"Foot.{L}": (1 - knee) * (1 - ankle)}
        return {k: v for k, v in w.items() if v > 0.01}
    if tag.startswith("arm."):
        L = tag[-1]
        k, top = step(0.26, 0.36, z), step(0.215, 0.17, z)
        w = {"Spine": 0.4 * top, f"UpperArm.{L}": (1 - k) * (1 - 0.4 * top), f"Hand.{L}": k}
        return {n: v for n, v in w.items() if v > 0.01}
    return {tag: 1.0}


def rig(objects, face):
    data = bpy.data.armatures.new("DinoRig")
    arm = bpy.data.objects.new("DinoRig", data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    B = bones(face)
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (h, t, parent) in B.items():
        e = data.edit_bones.new(n)
        e.head, e.tail = h, t
        way = (Vector(t) - Vector(h)).normalized()
        e.align_roll(Vector((0, 0, 1)) if abs(way.z) < 0.9 else Vector((0, -1, 0)))
        if parent:
            e.parent = data.edit_bones[parent]
        e.use_deform = n != "Root"
    bpy.ops.object.mode_set(mode="OBJECT")
    data.display_type = "STICK"
    arm.show_in_front = True
    for ob in objects:
        tags = list(ob["tags"])
        part = ob.data.attributes["part"].data
        for v in ob.data.vertices:
            for n, w in weights(tags[part[v.index].value - 1], back(v.co)).items():
                (ob.vertex_groups.get(n) or ob.vertex_groups.new(name=n)).add([v.index], w, "REPLACE")
        ob.parent = arm
        m = ob.modifiers.new("Skeleton", "ARMATURE")
        m.object = arm
        # the skeleton moves the cage, the subdivision rounds it after: smooth joints
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_move_to_index(modifier="Skeleton", index=0)
    return arm


# ---- clips

def face(p, eyes=1.0, happy=0.0, mouth=1.0, open_=0.0):
    for L in SIDES:
        p.squash(f"Eye.{L}", max(0.001, eyes))
        p.squash(f"EyeHappy.{L}", max(0.001, happy))
    p.squash("Mouth", max(0.001, mouth))
    p.squash("MouthOpen", max(0.001, open_))


def glad(p):
    face(p, eyes=0, happy=1, mouth=0, open_=1)


def arm(p, L, pitch, splay=0.0, hand=-25.0):
    """An arm swung about its shoulder: - = forward and up; splay: out to its side."""
    s = 1 if L == "L" else -1
    p.rot_m(f"UpperArm.{L}", Matrix.Rotation(math.radians(splay * s), 3, "Y") @ Matrix.Rotation(math.radians(pitch), 3, "X"))
    p.rot(f"Hand.{L}", pitch=hand)


def tail(p, a, yaw=8.0, grow=3.0, lag=0.55, pitch=0.0, bob=0.0):
    for i, b in enumerate(TAIL):
        p.rot(b, yaw=(yaw + grow * i) * S(a - lag * (i + 1)), pitch=pitch + bob * C(2 * a - 0.5 * i))


def scarf(p, a, hang=0.0, wave_=10.0, spread=0.0):
    """The scarf's tails: streaming straight back, or hanging down his back so far (degrees); waving by so much."""
    for L, s, off in (("L", 1, 0.0), ("R", -1, 1.7)):
        p.rot(f"Scarf1.{L}", pitch=-hang + wave_ * S(a + off), yaw=-s * spread + 0.5 * wave_ * C(a + off))
        p.rot(f"Scarf2.{L}", pitch=-hang * 0.25 + 1.5 * wave_ * S(a + off - 1.1), yaw=0.6 * wave_ * C(a + off - 1.1))


def leg(p, L, thigh, shin, foot, roll=0.0):
    p.rot(f"Thigh.{L}", pitch=thigh, roll=roll)
    p.rot(f"Shin.{L}", pitch=shin)
    p.rot(f"Foot.{L}", pitch=foot)


def idle(t, p):
    a = TAU * t
    face(p)
    p.move("Hips", z=0.010 * S(2 * a))
    p.rot("Hips", roll=2.0 * S(a))
    p.rot("Spine", pitch=-1 + 2 * S(2 * a + 0.5), roll=-1.5 * S(a))
    p.rot("Head", pitch=1 + 2 * S(2 * a + 1.0), roll=4 * S(a + 0.4))
    for L in SIDES:
        arm(p, L, 8 + 6 * S(2 * a + 1.2), -4)
        leg(p, L, -1 * S(2 * a), 2 * S(2 * a), -1 * S(2 * a))
    tail(p, a, 9, 4, 0.6)


def look_around(t, p):
    a = TAU * t
    face(p)
    turn = 32 * S(a) * (0.6 + 0.4 * abs(S(a)))
    p.move("Hips", z=0.01 * S(2 * a))
    p.rot("Spine", yaw=turn * 0.25)
    p.rot("Neck", yaw=turn * 0.3)
    p.rot("Head", yaw=turn * 0.5, pitch=3 * S(2 * a), roll=-turn * 0.10)
    for L in SIDES:
        arm(p, L, 8, -4)
    tail(p, a + 1, 12, 4, 0.6)


def wave(t, p):
    """Hello: his right arm up, waving, the head tilted to it."""
    a = TAU * t
    up = ease(min(1, t / 0.15)) * ease(min(1, (1 - t) / 0.15))
    face(p, mouth=1 - up, open_=up)
    p.move("Hips", z=0.02 * abs(S(2 * a)) * up)
    p.rot("Hips", roll=-3 * up)
    p.rot("Spine", roll=4 * up, pitch=-3)
    p.rot("Head", roll=-10 * up + 3 * S(2 * a), pitch=-4 * up)
    arm(p, "R", lerp(8, -115, up), (24 + 28 * S(3 * a)) * up, hand=-15 - 20 * S(3 * a + 0.7) * up)
    arm(p, "L", 8, -4)
    tail(p, 2 * a, 14, 4, 0.6, pitch=3 * up)


def ready(t, p):
    """On the line: low, leaning ahead, on his toes."""
    a = TAU * t
    face(p)
    p.move("Hips", z=-0.095 + 0.014 * S(2 * a), y=0.02)
    p.rot("Hips", pitch=20)
    p.rot("Spine", pitch=5)
    p.rot("Neck", pitch=-14)
    p.rot("Head", pitch=-10 + 2 * S(2 * a))
    for L, off in (("L", 0.0), ("R", 0.6)):
        leg(p, L, -44 - 6 * off, 62, -38 + 6 * off)
        arm(p, L, 34, 6, hand=-30)
    tail(p, a, 6, 2, 0.6, pitch=9)


def run(t, p):
    """Sixteen pictures a stride pair: each foot lands ahead, drives back, kicks its heel up behind (the part one sees), the body bobbing twice."""
    a = TAU * t
    face(p)
    for L, off in (("L", 0.0), ("R", 0.5)):
        s = (t + off) % 1.0
        swing = max(0.0, S(TAU * (s - 0.5))) if s > 0.5 else 0.0
        thigh = -46 * C(TAU * s) - 20 * swing
        shin = 14 + 112 * swing ** 0.85 + 12 * max(0.0, S(TAU * s)) * (1 if s < 0.5 else 0)
        leg(p, L, thigh, shin, -thigh * 0.55 - shin * 0.55 + 18 + 25 * swing)
        arm(p, L, -10 + 52 * C(TAU * s), 10, hand=-42)
    bob = 0.5 - 0.5 * C(2 * TAU * (t - 0.10))
    p.move("Hips", z=-0.050 + 0.095 * bob)
    p.rot("Hips", pitch=15 + 2 * C(2 * a), yaw=8 * S(a), roll=4 * S(a))
    p.rot("Spine", yaw=-12 * S(a), pitch=3, roll=-3 * S(a))
    p.rot("Neck", pitch=-9 - 3 * C(2 * a), yaw=4 * S(a))
    p.rot("Head", pitch=-7 + 5 * C(2 * a + 0.6), roll=-3 * S(a))
    for i, b in enumerate(TAIL):
        p.rot(b, yaw=(9 + 4 * i) * S(a - 0.6 * (i + 1)), pitch=-2 + 6 * C(2 * a - 0.6 * (i + 1)))


def jump(t, p):
    """Off the ground from the first picture: legs trailing, arms thrown up and out; knees up over the top; legs reaching for the ground."""
    top = ease((t - 0.05) / 0.30) * (1 - ease((t - 0.62) / 0.28))
    end = ease((t - 0.66) / 0.30)
    face(p, mouth=0, open_=1)
    p.rot("Hips", pitch=lerp(6, 12, top) - 10 * end)
    p.rot("Spine", pitch=-8 + 6 * end)
    p.rot("Neck", pitch=-8)
    p.rot("Head", pitch=-12 + 12 * end)
    for L, off in (("L", -5), ("R", 7)):
        leg(p, L, lerp(lerp(34, -82, top), -14, end) + off * top, lerp(lerp(22, 112, top), 18, end), lerp(lerp(44, -20, top), -4, end))
        arm(p, L, lerp(-105, -60, end), lerp(48, 30, end), hand=-12)
    for i, b in enumerate(TAIL):
        p.rot(b, pitch=lerp(-9, 8, top) + (12 - 2 * i) * end, yaw=5 * S(TAU * t * 1.5 - i))


def flip(t, p):
    jump(t, p)
    spin = 0.0 if t < 0.10 else 1.0 if t > 0.74 else ease((t - 0.10) / 0.64)
    k = ease((t - 0.08) / 0.15) * (1 - ease((t - 0.66) / 0.2))
    p.rot("Hips", pitch=6 + 360 * spin)
    for L in SIDES:
        leg(p, L, lerp(20, -98, k), lerp(14, 125, k), 0)
        arm(p, L, lerp(-90, -50, k), 25 * k)


def slide(t, p):
    """On his belly, the legs out behind, looking where he goes."""
    a = TAU * t
    face(p, mouth=0, open_=1)
    p.move("Hips", z=-0.23, y=-0.05)
    p.rot("Hips", pitch=82, roll=4 * S(a))
    p.rot("Spine", pitch=4)
    p.rot("Neck", pitch=-26)
    p.rot("Head", pitch=-46, yaw=4 * S(a))
    for L, off, s in (("L", 0.0, 1), ("R", math.pi, -1)):
        leg(p, L, 6 + 5 * S(a + off), 4, 62, roll=9 * s)
        arm(p, L, -96 + 6 * S(2 * a + off), 34, hand=8)
    for i, b in enumerate(TAIL):
        p.rot(b, pitch=-64 if i == 0 else -4, yaw=(7 + 3 * i) * S(a - 0.5 * i))


def trip(t, p):
    """Caught a foot: thrown ahead, the arms windmilling, three quick steps to get his legs under him again. He never stops running."""
    a = TAU * t
    k = ease(t / 0.10) * (1 - ease((t - 0.55) / 0.45))
    face(p, eyes=1 - k, happy=0, mouth=1 - k, open_=k)
    for L in SIDES:
        p.squash(f"EyeHappy.{L}", 0.001)
    for L, off in (("L", 0.0), ("R", 0.5)):
        s = (t * 2.0 + off) % 1.0
        swing = max(0.0, S(TAU * (s - 0.5))) if s > 0.5 else 0.0
        leg(p, L, -40 * C(TAU * s) - 14 * swing - 10 * k, 16 + 80 * swing + 20 * k, 10)
        arm(p, L, -90 * k + (150 * k + 40) * S(TAU * (1.6 * t + off)), 46 * k + 6, hand=-15)
    p.move("Hips", z=-0.17 * k)
    p.rot("Hips", pitch=15 + 34 * k, roll=12 * S(a * 1.5) * k)
    p.rot("Spine", pitch=3 + 8 * k, roll=-10 * S(a * 1.5) * k)
    p.rot("Neck", pitch=-9 - 14 * k)
    p.rot("Head", pitch=-7 - 16 * k, roll=14 * S(a * 1.5 + 0.8) * k)
    for i, b in enumerate(TAIL):
        p.rot(b, pitch=(-20 + 3 * i) * k, yaw=(8 + 12 * k + 3 * i) * S(a * 2 - 0.6 * i))


def sit(p, k, lean=-26.0):
    p.move("Hips", z=-0.36 * k, y=0.08 * k)
    p.rot("Hips", pitch=lean * k)
    for L, s in (("L", 1), ("R", -1)):
        leg(p, L, -80 * k, 40 * k, -8 * k, roll=10 * s * k)


def hit(t, p):
    """Bonk: knocked back, down on his bottom, swaying."""
    k1, k2 = ease(t / 0.10), ease((t - 0.08) / 0.28)
    sway = S(TAU * 2 * t) * ease((t - 0.35) / 0.3)
    face(p, mouth=0, open_=1)
    sit(p, k2)
    p.rot("Hips", pitch=-26 * k2 - 20 * k1 * (1 - k2))
    p.rot("Spine", pitch=-10 * k1 * (1 - k2) + 6 * k2, roll=5 * sway)
    p.rot("Neck", pitch=-20 * k1 * (1 - k2) + 12 * k2, roll=8 * sway)
    p.rot("Head", pitch=-16 * k1 * (1 - k2) + 4 * k2, roll=14 * sway)
    for L in SIDES:
        up = k1 * (1 - k2 * 0.85)
        arm(p, L, -100 * up + 18 * k2, 34 * up + 12 * k2)
    for i, b in enumerate(TAIL):
        p.rot(b, pitch=10 * k1 * (1 - k2) + (24 if i == 0 else 2) * k2, yaw=8 * sway)


def dizzy(t, p):
    a = TAU * t
    face(p)
    sit(p, 1)
    p.rot("Hips", pitch=-26 + 3 * S(a))
    p.rot("Spine", pitch=6, roll=5 * S(a))
    p.rot("Neck", pitch=12 + 5 * C(a), roll=8 * S(a))
    p.rot("Head", pitch=4 + 6 * C(a), roll=14 * S(a))
    for L, off in (("L", 0.0), ("R", 1.5)):
        arm(p, L, 18, 12 + 4 * S(a + off))
    for i, b in enumerate(TAIL):
        p.rot(b, pitch=24 if i == 0 else 2, yaw=6 * S(a - 0.5 * i))


def cheer(t, p):
    a = TAU * t
    hop = max(0.0, S(2 * a))
    glad(p)
    p.move("Hips", z=0.14 * hop - 0.03)
    p.rot("Hips", pitch=-3)
    p.rot("Head", pitch=-9, roll=6 * S(a))
    for L in SIDES:
        arm(p, L, -108 + 12 * S(2 * a), 26 + 10 * S(2 * a), hand=-15)
        leg(p, L, -6 - 18 * hop, 12 + 30 * hop, -8 * hop)
    tail(p, 2 * a, 14, 5, 0.6, pitch=5)


def dance(t, p):
    a = TAU * t
    glad(p)
    p.move("Hips", x=0.06 * S(a), z=-0.04 + 0.05 * abs(S(2 * a)))
    p.rot("Hips", roll=8 * S(a), yaw=12 * S(a))
    p.rot("Spine", roll=-10 * S(a), yaw=-8 * S(a))
    p.rot("Head", roll=8 * S(a + 0.5), pitch=-4 + 6 * abs(S(2 * a)))
    for L, off in (("L", 0.0), ("R", math.pi)):
        k = max(0.0, S(a + off))
        arm(p, L, -40 - 60 * S(a + off), 20 + 8 * S(2 * a), hand=-30)
        leg(p, L, -20 * k, 35 * k, -10 * k)
    tail(p, 2 * a, 16, 5, 0.6, pitch=4)


SOLES = [vk.U((s * 0.29 + x, 0.0, z)) for s in (-1, 1) for x in (-0.12, 0.12) for z in (-0.20, 0.06, 0.27)]


# how the scarf goes in each clip: how fast it waves (a clip's whole turns), how far it hangs, how much it waves
WIND = {"Idle": (1, 50, 4), "LookAround": (2, 50, 4), "Wave": (2, 48, 5), "Ready": (2, 62, 6), "Run": (1, 34, 13), "Jump": (2, -4, 12), "Flip": (2, 20, 14), "Slide": (2, 94, 9), "Trip": (2, 58, 18), "Hit": (1, 34, 8), "Dizzy": (1, 44, 5),
        "Cheer": (2, 30, 14), "Dance": (2, 32, 14)}


def windy(name, fn):
    n, hang, much = WIND[name]

    def pose(t, p):
        fn(t, p)
        scarf(p, TAU * n * t, hang, much, 13.0)
    return pose


def planted(fn):
    """The same pose, lifted until no foot is in the ground (a pose sets joints; where the soles end up is worked out)."""
    def pose(t, p):
        fn(t, p)
        bpy.context.view_layer.update()
        low = 0.0
        for i, q in enumerate(SOLES):
            pb = p.arm.pose.bones["Foot.L" if i < len(SOLES) // 2 else "Foot.R"]
            low = min(low, (pb.matrix @ pb.bone.matrix_local.inverted() @ q).z)
        if low < 0:
            h = p.arm.pose.bones["Hips"]
            h.location = h.location + p.rest["Hips"].inverted() @ Vector((0, 0, -low))
    return pose


CLIPS = [("Idle", 60, idle, True), ("LookAround", 90, look_around, True), ("Wave", 48, wave, True), ("Ready", 30, ready, True), ("Run", 16, run, True), ("Jump", 20, jump, False), ("Flip", 20, flip, False),
         ("Slide", 24, slide, True), ("Trip", 24, trip, False), ("Hit", 36, hit, False), ("Dizzy", 40, dizzy, True), ("Cheer", 30, cheer, True), ("Dance", 40, dance, True)]


def animate(arm_):
    bpy.context.scene.render.fps = tr.FPS
    for name, frames, fn, loop in CLIPS:
        fn = windy(name, fn)
        tr.sample(arm_, name, frames, planted(fn) if name not in ("Jump", "Flip", "Slide") else fn, loop)
    tr.rest_pose(arm_)
