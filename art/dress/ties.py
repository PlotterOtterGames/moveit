"""How the wardrobe follows the body: the bones, which bone moves which part of a garment (weights), and the bones' places for a pose.
`Games/Dress/Scripts/OutfitBody.cs` is the same sum in the game: change both together (tools/dress/check_body.sh compares them).

Everything here is in the template's space (kit.py): x to the viewer's right, y away from the viewer, z up, one unit = a torso length.
"L" is the side on the viewer's left."""
import math

import numpy as np

BONES = ["Chest", "Hips", "Head", "HairHang", "ShoulderL", "UpperL", "ForeL", "HandL", "ShoulderR", "UpperR", "ForeR", "HandR", "ThighL", "ShinL", "ThighR", "ShinR",
         "Waist", "SkirtLow", "TailKnee", "TailAnkle", "CapeLow", "WingL", "WingR", "Held"]
B = {n: i for i, n in enumerate(BONES)}

ARM = math.radians(40)
SHOULDER, HIP, ELBOW, WRIST = 0.40, 0.24, 0.64, 1.21
WAIST_Z, KNEE_Z, ANKLE_Z = -0.80, -1.92, -2.85
HEAD_Z = 0.47
HANG_Z = 0.20                       # below this, hair hangs
WING = (0.05, 0.19, -0.14)          # where a wing turns
ARMHOLE = 1.5                       # how much more a sleeve's top follows the arm than the body


def ease(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def _arm(p, s):
    dx, dz = s * math.sin(ARM), -math.cos(ARM)
    return (p[0] - s * SHOULDER) * dx + p[2] * dz


def torso(p):
    t = max(0.0, min(1.0, -p[2]))
    return {"Chest": 1 - t, "Hips": t}


def arm(p):
    s = -1 if p[0] < 0 else 1
    k = "L" if s < 0 else "R"
    a = _arm(p, s)
    up = ease(-0.02, 0.30, a)                       # round the armhole a sleeve turns less far than the arm, and gets there little by little: no kink when raised
    fore = ease(ELBOW - 0.09, ELBOW + 0.09, a)
    hand = ease(WRIST - 0.04, WRIST + 0.04, a)
    return {"Shoulder" + k: 1 - up, "Upper" + k: up * (1 - fore), "Fore" + k: fore * (1 - hand), "Hand" + k: hand}


def frill(p):
    """A loose frill at the armhole: it lies on the shoulder, and goes with a raised arm only part of the way (all the way, it stood up beside the cheeks)."""
    k = "L" if p[0] < 0 else "R"
    up = 0.30 * ease(0.02, 0.24, _arm(p, -1 if p[0] < 0 else 1))
    lie = 0.35                                      # the body's share: the shoulder bone itself turns half as far as the arm
    return {"Chest": lie, "Shoulder" + k: 1 - lie - up, "Upper" + k: up}


def leg(p):
    k = "L" if p[0] < 0 else "R"
    hip = ease(-1.24, -1.04, p[2])
    shin = 1 - ease(KNEE_Z - 0.09, KNEE_Z + 0.09, p[2])
    return {"Hips": hip, "Thigh" + k: (1 - hip) * (1 - shin), "Shin" + k: shin}


def skirt(p):
    t = max(0.0, (WAIST_Z - p[2]) / (WAIST_Z - KNEE_Z))     # past 1 below the knees: the line through both rows goes on
    if p[2] > WAIST_Z:
        t = (WAIST_Z - p[2]) / (WAIST_Z - KNEE_Z)
    return {"Waist": 1 - t, "SkirtLow": t}


def tail(p):
    z = p[2]
    if z > KNEE_Z:
        t = (WAIST_Z - z) / (WAIST_Z - KNEE_Z)
        return {"Waist": 1 - t, "TailKnee": t}
    t = (KNEE_Z - z) / (KNEE_Z - ANKLE_Z)
    return {"TailKnee": 1 - t, "TailAnkle": t}


def head(p):
    return {"Head": 1.0}


def hair(p):
    w = 1 - ease(HANG_Z - 0.32, HANG_Z + 0.02, p[2])
    return {"Head": 1 - w, "HairHang": w}


def cape(p):
    w = max(0.0, min(1.6, -p[2] / 1.6))
    return {"Chest": 1 - w, "CapeLow": w}


def wing(p):
    return {"WingL" if p[0] < 0 else "WingR": 1.0}


def held(p):
    return {"Held": 1.0}


TIES = {f.__name__: f for f in (torso, arm, leg, skirt, tail, head, hair, cape, wing, held, frill)}


def sway(tie, p):
    """How much a corner takes of the garment's swing (0 at the waist, 1 at the knees, more at the floor)."""
    if tie == "skirt":
        t = max(0.0, (WAIST_Z - p[2]) / (WAIST_Z - KNEE_Z))
        return min(t * t, 2.2)
    if tie == "tail":
        t = max(0.0, (KNEE_Z - p[2]) / (KNEE_Z - ANKLE_Z))
        return min(t * t, 1.4) * 0.6
    if tie == "cape":
        t = max(0.0, -p[2] / 2.4)
        return min(t * t, 1.4)
    if tie == "hair":
        t = 1 - ease(HANG_Z - 0.32, HANG_Z + 0.02, p[2])
        return t * t
    return 0.0


# ------------------------------------------------------------------------------------------------ the bones for a pose

def frame(o, x, y, z):
    """A bone's place: rest axes x, y (away), z (up) become these three vectors, its rest origin lands on o."""
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = x, y, z, o
    return m


def rest(o, x=(1, 0, 0), y=(0, 1, 0), z=(0, 0, 1)):
    return frame(o, x, y, z)


def _arm_rest(s, along):
    d = np.array([s * math.sin(ARM), 0, -math.cos(ARM)])
    return rest(np.array([s * SHOULDER, 0, 0]) + d * along, *_limb_axes(d))


def _limb_axes(d):
    """A limb's own axes: along it (kept as -z: a limb hangs), y away from the viewer, x across."""
    z = -np.asarray(d, float)
    y = np.array([0.0, 1.0, 0.0])
    x = np.cross(y, z)
    return x / np.linalg.norm(x), y, z


REST = {
    "Chest": rest((0, 0, 0)), "Hips": rest((0, 0, -1)), "Head": rest((0, 0, HEAD_Z)), "HairHang": rest((0, 0, HANG_Z)),
    "ShoulderL": _arm_rest(-1, 0), "ShoulderR": _arm_rest(1, 0),
    "UpperL": _arm_rest(-1, 0), "ForeL": _arm_rest(-1, ELBOW), "HandL": _arm_rest(-1, WRIST),
    "UpperR": _arm_rest(1, 0), "ForeR": _arm_rest(1, ELBOW), "HandR": _arm_rest(1, WRIST),
    "ThighL": rest((-HIP, 0, -1)), "ShinL": rest((-0.25, 0, KNEE_Z)), "ThighR": rest((HIP, 0, -1)), "ShinR": rest((0.25, 0, KNEE_Z)),
    "Waist": rest((0, 0, WAIST_Z)), "SkirtLow": rest((0, 0, KNEE_Z)), "TailKnee": rest((0, 0, KNEE_Z)), "TailAnkle": rest((0, 0, ANKLE_Z)),
    "CapeLow": rest((0, 0, -1.6)), "WingL": rest((-WING[0], WING[1], WING[2])), "WingR": rest(WING), "Held": rest((0, 0, 0)),
}


def unit(v):
    v = np.asarray(v, float)
    return v / (np.linalg.norm(v) + 1e-9)


def limb(a, b, length, wide, front):
    """A limb from a to b: along it stretched to fit, across it `wide`, its front side as near to `front` as it goes."""
    d = np.asarray(b, float) - np.asarray(a, float)
    along = np.linalg.norm(d)
    z = -d / (along + 1e-9)
    back = -front
    y = back - z * back.dot(z)
    y = unit(y)
    x = np.cross(y, z)
    return frame(a, x * wide, y * wide, z * (along / length))


def bones(j, yaw=0.0, head_yaw=None, head_roll=0.0, head_scale=1.0, flap=0.0, wide_s=None, wide_h=None, held=None):
    """The bones for joints j (names as below -> (x, z) or (x, depth, z)), in torso lengths. Returns {bone: 4 x 4 from rest to posed}."""
    P = {k: (np.array([v[0], 0.0, v[1]]) if len(v) == 2 else np.array(v, float)) for k, v in j.items()}
    sc, hc = (P["ShoulderL"] + P["ShoulderR"]) / 2, (P["HipL"] + P["HipR"]) / 2
    T = np.linalg.norm(hc - sc)
    up = unit(sc - hc)
    across = np.array([up[2], 0, -up[0]])
    away = np.array([0.0, 1.0, 0.0])
    c, s = math.cos(yaw), math.sin(yaw)
    X, Y = across * c + away * s, -across * s + away * c
    ws = (wide_s if wide_s is not None else np.linalg.norm(P["ShoulderR"] - P["ShoulderL"]) / 2) / SHOULDER
    wh = (wide_h if wide_h is not None else np.linalg.norm(P["HipR"] - P["HipL"]) / 2) / HIP
    ds, dh = (T + ws) / 2, (T + wh) / 2
    front = -Y
    M = {"Chest": frame(sc, X * ws, Y * ds, up * T), "Hips": frame(hc, X * wh, Y * dh, up * T)}
    ref = unit(front - up * 0.25)
    for k, sg in (("L", -1), ("R", 1)):
        # the joints are places on the picture; how deep they sit comes from the body's turn (an arm's own reach is on top of that)
        for q, row, w_, o in (("Shoulder", "Chest", SHOULDER, sc), ("Hip", "Hips", HIP, hc)):
            P[q + k] = np.array([P[q + k][0], o[1] + (X * (ws if q == "Shoulder" else wh) * w_ * sg)[1], P[q + k][2]])
        a, b, w = P["Shoulder" + k], P["Elbow" + k], P["Wrist" + k]
        # the armhole: between hanging as the body hangs and the arm, nearer the arm (its share of the turn, not of the length)
        d0 = X * (sg * math.sin(ARM)) - up * math.cos(ARM)
        d1 = unit(b - a) * ARMHOLE
        half = d0 + d1
        if np.linalg.norm(half) < 0.3:
            half = half + X * sg * 0.5
        M["Shoulder" + k] = limb(a, a + unit(half) * T * ELBOW, ELBOW, T, ref)
        M["Upper" + k] = limb(a, b, ELBOW, T, ref)
        M["Fore" + k] = limb(b, w, WRIST - ELBOW, T, ref)
        h = M["Fore" + k].copy()
        h[:3, 2] = unit(h[:3, 2]) * T
        h[:3, 3] = w
        M["Hand" + k] = h
        M["Thigh" + k] = limb(P["Hip" + k], P["Knee" + k], 0.92, T, front)
        M["Shin" + k] = limb(P["Knee" + k], P["Ankle" + k], 0.93, T, front)
    ww, dw = 0.2 * ws + 0.8 * wh, 0.2 * ds + 0.8 * dh
    wc = sc + (hc - sc) * 0.8
    M["Waist"] = frame(wc, X * ww, Y * dw, up * T)
    kc = (P["KneeL"] + P["KneeR"]) / 2
    leg_ = kc - wc
    n = min(max(np.linalg.norm(leg_), 0.8 * T), 1.45 * T)
    down = unit(-up * 0.3 + unit(leg_) * 0.7)
    knees = abs(P["KneeR"][0] - P["KneeL"][0]) / (0.5 * T)
    wide = max(1.0, 0.55 + 0.45 * knees)
    M["SkirtLow"] = frame(wc + down * n, X * ww * wide, Y * dw, up * T)
    M["TailKnee"] = frame(wc + down * n, X * T * max(1.0, knees), Y * T, -down * T)
    ac = (P["AnkleL"] + P["AnkleR"]) / 2
    shin = ac - (wc + down * n)
    m = min(max(np.linalg.norm(shin), 0.6 * T), 1.3 * T)
    M["TailAnkle"] = frame(wc + down * n + unit(shin) * m, X * T * max(1.0, knees), Y * T, -unit(shin) * T)
    hang = np.array([0, 0, 1.0])
    M["CapeLow"] = frame(sc - unit(up * 0.4 + hang * 0.6) * 1.6 * T, X * ws, Y * ds, hang * T)
    hy = yaw if head_yaw is None else head_yaw
    hs = head_scale * T
    r, q = math.cos(head_roll), math.sin(head_roll)
    hx2, hu = np.array([r, 0, q]), np.array([-q, 0, r])
    c, s = math.cos(hy), math.sin(hy)
    HX, HY = hx2 * c + away * s, -hx2 * s + away * c
    M["Head"] = frame(P["Head"], HX * hs, HY * hs, hu * hs)
    at = P["Head"] + hu * hs * (HANG_Z - HEAD_Z)
    M["HairHang"] = frame(at, HX * hs, HY * hs, hang * hs)
    for k, sg in (("L", -1), ("R", 1)):
        a = flap * sg
        c, s = math.cos(a), math.sin(a)
        wx, wy = X * c + Y * s, -X * s + Y * c
        o = M["Chest"] @ np.array([sg * WING[0], WING[1], WING[2], 1])
        M["Wing" + k] = frame(o[:3], wx * T, wy * T, up * T)
    M["Held"] = held if held is not None else M["HandR"] @ np.linalg.inv(REST["HandR"]) @ REST["HandR"]
    return {k: M[k] @ np.linalg.inv(REST[k]) for k in BONES}


def arm_joints(side, upper, fore, sx=SHOULDER, z=0.0, up=ELBOW, lo=WRIST - ELBOW, forward=(0.0, 0.0)):
    """Elbow and wrist for angles from hanging straight down, outward + (DollPoses' angles)."""
    def d(a, f):
        return np.array([side * math.sin(a) * math.cos(f), -math.sin(f), -math.cos(a) * math.cos(f)])
    s = np.array([side * sx, 0, z])
    e = s + d(upper, forward[0]) * up
    return tuple(s), tuple(e), tuple(e + d(fore, forward[1]) * lo)


def person(lu=0.14, lf=0.1, ru=0.14, rf=0.1, doll=False, lfwd=(0, 0), rfwd=(0, 0), lean=0.0, legs=0.0):
    """Joints of someone standing: the template's own proportions, or the doll's (a child's: a bigger head, shorter legs)."""
    sh, hp, head = (0.335, 0.215, 0.565) if doll else (SHOULDER, HIP, HEAD_Z)
    knee, ankle = (1.80, 2.58) if doll else (1.92, 2.85)
    up, lo = (0.58, 0.50) if doll else (ELBOW, WRIST - ELBOW)
    j = {}
    j["ShoulderL"], j["ElbowL"], j["WristL"] = arm_joints(-1, lu, lf, sh, 0, up, lo, lfwd)
    j["ShoulderR"], j["ElbowR"], j["WristR"] = arm_joints(1, ru, rf, sh, 0, up, lo, rfwd)
    j["HipL"], j["HipR"] = (-hp, -1.0), (hp, -1.0)
    foot = 0.180 if doll else hp                            # the doll stands with her feet a little closer together
    bend = 0.200 if doll else hp
    j["KneeL"], j["KneeR"] = (-bend - legs * 0.5, -knee), (bend + legs * 0.5, -knee)
    j["AnkleL"], j["AnkleR"] = (-foot - legs, -ankle), (foot + legs, -ankle)
    j["Head"] = (lean, head)
    return j


def turned(j, yaw):
    """The joints of someone who turned: the chest toward the picture's right for yaw > 0."""
    c, s = math.cos(yaw), math.sin(yaw)
    out = {}
    for k, v in j.items():
        x, d, z = (v[0], 0.0, v[1]) if len(v) == 2 else v
        out[k] = (x * c - d * s, x * s + d * c, z)
    return out


DOLL_HEAD = 1.72                    # how much bigger the doll's head is than a real one
