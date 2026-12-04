"""Pikturo!'s brush strokes on a real recording: what would a hand's strokes look like once they are cleaned up?

The camera's hand point wobbles (the pose model's noise: ~0.5 % of a torso length still, 2.5-3 % moving slowly, more
fast, and now and then a jump of 50-80 px while the hand passes in front of the chest), so a line painted where the
hand goes is a wobbly line. Pikturo!'s stroke mode (2026-11-20) paints strokes the way a drawing program cleans a
pen's: the hand's path is cut into strokes (the brush goes down as in the easy way; a pause or lowering the hand ends
a stroke), and each finished stroke is smoothed, its corners kept, its straight parts made straight, and a stroke that
is clearly a line, a circle, an ellipse, an arc or a polygon becomes exactly that (Procreate's QuickShape, Fluid
Sketches). This is the Python reference of `StrokeShaper.cs`: keep the two in step.

    motion-service-py/.venv/Scripts/python tools/motion/stroke_shaper.py <recording.jsonl> [--sheet 5]
    motion-service-py/.venv/Scripts/python tools/motion/stroke_shaper.py --script paint

In the pictures: each stroke's path as the cursor drew it (thin grey) and the stroke as it settles (colour; its kind
written beside it). Lengths are torso lengths (`U` = 480 HUD px on the paper).
"""

import argparse
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import paint_sim as ps  # noqa: E402

U = ps.SCALE   # HUD px per torso length on the paper

# ---------------------------------------------------------------- StrokeShaper.cs's numbers (torso lengths, degrees)
STEP = 0.008              # resampled every 4 px of arc length
SIGMA = 0.045             # the smoothing's Gaussian along the path
CORNER_REACH = 0.07       # a corner's turn: the way the path goes over this much before it and after it...
CORNER_DEG = 55.0         # ...turning more than this...
CORNER_DEG_FAR = 70.0     # ...and still this much measured twice as far
MIN_SIDE_TURN = 30.0      # two sides of a polygon or polyline turning less than this are one side
SIDE_SHARE = 0.11         # sides may bow this much (a share of their length)
SPIKE = 0.07              # a point this far from the robustly smoothed path (in time) is the pose model's jump
STRAIGHT = 0.07           # a piece is straight when no point is farther than this share of its chord from it...
STRAIGHT_MIN = 0.018      # ...or than this (short pieces)
DOT = 0.05                # a stroke smaller than this is a dab
CLOSE_GAP = 0.3           # closed when its ends are within this share of its size
CIRCLE_FIT, CIRCLE_MAX = 0.11, 0.28
ELLIPSE_ASPECT, ELLIPSE_FIT = 1.3, 0.14
ARC_FIT, ARC_MIN_DEG, ARC_MAX_DEG = 0.07, 60.0, 300.0


def resample(pts, step):
    """Points every `step` of arc length along the polyline (first and last kept)."""
    pts = [tuple(p) for p in pts]
    out = [pts[0]]
    carry = 0.0
    for a, b in zip(pts, pts[1:]):
        seg = math.dist(a, b)
        if seg <= 1e-6:
            continue
        d = step - carry
        while d <= seg:
            k = d / seg
            out.append((a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k))
            d += step
        carry = seg - (d - step)
    if math.dist(out[-1], pts[-1]) > step * 0.25:
        out.append(pts[-1])
    return np.array(out, dtype=float)


def kernel(r, sigma_n):
    return np.exp(-0.5 * (np.arange(-r, r + 1) / sigma_n) ** 2)


def smooth(p, sigma_n, weights=None):
    """StrokeShaper.Smooth: a Gaussian over evenly spaced points; the path mirrored through each end (they stay)."""
    n = len(p)
    if n < 3 or sigma_n < 0.5:
        return p.copy()
    r = min(int(math.ceil(3 * sigma_n)), n - 1)
    k = kernel(r, sigma_n)
    w = np.ones(n) if weights is None else weights
    idx = np.arange(-r, n + r)
    src = np.where(idx < 0, -idx, np.where(idx >= n, 2 * (n - 1) - idx, idx))
    pts = p[src].copy()
    pts[idx < 0] = 2 * p[0] - pts[idx < 0]
    pts[idx >= n] = 2 * p[-1] - pts[idx >= n]
    ww = w[src]
    out = np.empty_like(p)
    for i in range(n):
        kw = k * ww[i:i + 2 * r + 1]
        out[i] = (pts[i:i + 2 * r + 1] * kw[:, None]).sum(0) / max(kw.sum(), 1e-9)
    out[0], out[-1] = p[0], p[-1]
    return out


def robust_smooth(p, sigma_n, iters=2):
    s = smooth(p, sigma_n)
    if len(p) < 3:
        return s
    for _ in range(iters):
        res = np.linalg.norm(p - s, axis=1)
        mad = np.median(res) + 1e-6
        u = np.clip(res / (4.5 * mad), 0, 1)
        w = (1 - u * u) ** 2 + 0.02
        s = smooth(p, sigma_n, w)
    return s


def despike(raw, unit):
    """StrokeShaper.Despike: the pose model's jumps out of the cursor's points, in time."""
    p = np.array(raw, dtype=float)
    if len(p) < 7:
        return p
    s = robust_smooth(p, 2.5)
    res = np.linalg.norm(p - s, axis=1)
    limit = max(5 * np.median(res), SPIKE * unit)
    out = p.copy()
    bad = res > limit
    bad[0] = bad[-1] = False
    out[bad] = s[bad]
    return out


def heading(p, frm, to, n):
    count = ((to - frm) % n + n) % n + 1
    if count < 2:
        return np.zeros(2)
    q = p[[(frm + k) % n for k in range(count)]]
    c = q - q.mean(0)
    sxx, sxy, syy = (c[:, 0] ** 2).sum(), (c[:, 0] * c[:, 1]).sum(), (c[:, 1] ** 2).sum()
    a = 0.5 * math.atan2(2 * sxy, sxx - syy)
    d = np.array([math.cos(a), math.sin(a)])
    return -d if (q[-1] - q[0]) @ d < 0 else d


def angle(u, v):
    nu, nv = np.linalg.norm(u), np.linalg.norm(v)
    if nu < 1e-9 or nv < 1e-9:
        return 0.0
    return math.degrees(math.acos(float(np.clip(u @ v / (nu * nv), -1, 1))))


def turn_angles(p, reach):
    n = len(p)
    ang = np.zeros(n)
    for i in range(n):
        a, b = max(0, i - reach), min(n - 1, i + reach)
        if i - a < reach // 2 or b - i < reach // 2:
            continue
        ang[i] = angle(heading(p, a, i, n), heading(p, i, b, n))
    return ang


def corners(p, reach, deg=CORNER_DEG):
    ang, far = turn_angles(p, reach), turn_angles(p, 2 * reach)
    out, i, n = [], 0, len(p)
    while i < n:
        if ang[i] <= deg:
            i += 1
            continue
        j = i
        while j < n and ang[j] > deg * 0.8:
            j += 1
        k = i + int(np.argmax(ang[i:j]))
        if far[k] > CORNER_DEG_FAR and (not out or k - out[-1] > reach):
            out.append(k)
        i = j
    return out


def loop_of(p):
    n = len(p)
    half = n // 2
    best = half + int(np.argmin(np.linalg.norm(p[half:] - p[0], axis=1)))
    loop = p[:best + 1]
    if len(loop) > 2 and np.linalg.norm(loop[-1] - loop[0]) < 1e-3:
        loop = loop[:-1]
    return loop


def smooth_loop(p, sigma_n):
    n = len(p)
    if n < 3 or sigma_n < 0.5:
        return p.copy()
    r = min(int(math.ceil(3 * sigma_n)), n // 2)
    k = kernel(r, sigma_n)
    out = np.empty_like(p)
    for i in range(n):
        idx = np.arange(i - r, i + r + 1) % n
        out[i] = (p[idx] * k[:, None]).sum(0) / k.sum()
    return out


def loop_turn_angles(p, reach):
    n = len(p)
    reach = min(reach, max(1, n // 3))
    return np.array([angle(heading(p, i - reach + n, i, n), heading(p, i, i + reach, n)) for i in range(n)])


def loop_corners(p, reach, deg=CORNER_DEG):
    n = len(p)
    ang, far = loop_turn_angles(p, reach), loop_turn_angles(p, 2 * reach)
    flat = int(np.argmin(ang))
    out, i = [], 0
    gap = lambda a, b: ((b - a) % n + n) % n
    while i < n:
        at = (flat + i) % n
        if ang[at] <= deg:
            i += 1
            continue
        j, k = i, at
        while j < n and ang[(flat + j) % n] > deg * 0.8:
            if ang[(flat + j) % n] > ang[k]:
                k = (flat + j) % n
            j += 1
        if far[k] > CORNER_DEG_FAR and (not out or gap(out[-1], k) > reach):
            out.append(k)
        i = j
    if len(out) > 1 and gap(out[-1], out[0]) <= reach:
        out.pop()
    return sorted(out)


def straight(seg, unit, looser=1.0, share=STRAIGHT):
    a, b = seg[0], seg[-1]
    d = b - a
    L = np.linalg.norm(d)
    if L < 1e-5:
        dev = np.max(np.linalg.norm(seg - a, axis=1))
    else:
        nrm = np.array([-d[1], d[0]]) / L
        dev = np.max(np.abs((seg - a) @ nrm))
    return dev <= max(STRAIGHT_MIN * unit * looser, share * L)


def fit_line(seg):
    c = seg.mean(0)
    q = seg - c
    sxx, sxy, syy = (q[:, 0] ** 2).sum(), (q[:, 0] * q[:, 1]).sum(), (q[:, 1] ** 2).sum()
    a = 0.5 * math.atan2(2 * sxy, sxx - syy)
    return c, np.array([math.cos(a), math.sin(a)])


def intersect(c1, d1, c2, d2):
    det = -d1[0] * d2[1] + d2[0] * d1[1]
    if abs(det) < 1e-6:
        return None
    e = c2 - c1
    s = (-e[0] * d2[1] + d2[0] * e[1]) / det
    return c1 + d1 * s


def project(c, d, p):
    return c + d * ((p - c) @ d)


def fit_circle(p):
    m = p.mean(0)
    q = p - m
    x, y = q[:, 0], q[:, 1]
    a = np.column_stack([x, y, np.ones(len(p))])
    sol, *_ = np.linalg.lstsq(a, x * x + y * y, rcond=None)
    cx, cy = sol[0] / 2, sol[1] / 2
    return np.array([cx, cy]) + m, math.sqrt(max(sol[2] + cx * cx + cy * cy, 1e-9))


def winding(p, c):
    a = np.unwrap(np.arctan2(p[:, 1] - c[1], p[:, 0] - c[0]))
    return math.degrees(a[-1] - a[0]), a


def radius_spread(q, c, r):
    rr = np.linalg.norm(q - c, axis=1) - r
    return math.sqrt(np.mean(rr ** 2)) / r, np.max(np.abs(rr)) / r


def fit_ellipse(p):
    c, ax = fit_line(p)
    ay = np.array([-ax[1], ax[0]])
    q = p - c
    u, v = q @ ax, q @ ay
    m = np.column_stack([u * u, v * v])
    sol, *_ = np.linalg.lstsq(m, np.ones(len(p)), rcond=None)
    if sol[0] <= 0 or sol[1] <= 0:
        return None
    a, b = 1 / math.sqrt(sol[0]), 1 / math.sqrt(sol[1])
    err = math.sqrt(np.mean((np.sqrt(u * u / (a * a) + v * v / (b * b)) - 1) ** 2))
    return c, ax, ay, a, b, err


def ring(c, ax, ay, a, b, start, sweep_deg, step):
    per = math.pi * (3 * (a + b) - math.sqrt((3 * a + b) * (a + 3 * b)))
    n = max(12, int(per * abs(sweep_deg) / 360 / step))
    t = start + math.radians(sweep_deg) * np.arange(n + 1) / n
    return c + np.outer(a * np.cos(t), ax) + np.outer(b * np.sin(t), ay)


def sides_of(p, cs, unit, closed):
    idx = ([cs[-1]] + cs) if closed else [0] + cs + [len(p) - 1]
    sides = []
    for a, b in zip(idx, idx[1:]):
        seg = np.vstack([p[a:], p[:b + 1]]) if closed and a >= b else p[a:b + 1]
        if len(seg) < 3 or not straight(seg, unit, 1.6, SIDE_SHARE):
            return None, None
        trim = max(1, len(seg) // 6)
        c, d = fit_line(seg[trim:len(seg) - trim] if len(seg) > 2 * trim + 2 else seg)
        if (seg[-1] - seg[0]) @ d < 0:
            d = -d
        sides.append((c, d))
    return idx, sides


def polygon(p, found, unit, closed):
    cs = list(found)
    while True:
        idx, sides = sides_of(p, cs, unit, closed)
        if sides is None:
            return None
        weakest, least = -1, MIN_SIDE_TURN
        for i in range(0 if closed else 1, len(sides)):
            t = angle(sides[i - 1][1], sides[i][1])
            if t < least:
                least, weakest = t, i
        if weakest < 0:
            break
        cs.remove(idx[weakest])
        if closed and len(cs) < 3:
            return None

    def meet(i, drawn):
        (c1, d1), (c2, d2) = sides[i - 1], sides[i]
        x = intersect(c1, d1, c2, d2)
        return x if x is not None and np.linalg.norm(x - drawn) < 0.25 * unit else drawn
    if closed:
        pts = [meet(i, p[idx[i]]) for i in range(len(sides))]
        pts.append(pts[0])
    else:
        pts = [project(*sides[0], p[0])] + [meet(i, p[idx[i]]) for i in range(1, len(sides))] + [project(*sides[-1], p[-1])]
    return np.array(pts)


def start_near(closed, start):
    n = len(closed) - 1
    best = int(np.argmin(np.linalg.norm(closed[:n] - start, axis=1)))
    turned = np.vstack([closed[best:n], closed[:best]])
    return np.vstack([turned, turned[:1]])


def shape(raw, unit=U):
    """StrokeShaper.Shape: a finished stroke (cursor points, HUD px) as it settles: (kind, points)."""
    raw = np.asarray(raw, dtype=float)
    if len(raw) < 2 or np.linalg.norm(raw.max(0) - raw.min(0)) < DOT * unit:
        return "dot", raw.mean(0)[None, :]
    length = float(np.sum(np.linalg.norm(np.diff(raw, axis=0), axis=1)))
    step = STEP * unit
    p = resample(despike(raw, unit), step)
    sigma_n = SIGMA * unit / step
    reach = max(3, int(round(CORNER_REACH * unit / step)))
    light = smooth(p, sigma_n * 0.45)
    cs = corners(light, reach)
    size = float(np.max(p.max(0) - p.min(0)))
    gap = float(np.linalg.norm(p[-1] - p[0]))

    if gap < CLOSE_GAP * size and length > 2.2 * size:
        c, r = fit_circle(p)
        turned, _ = winding(p, c)
        if 280 <= abs(turned) <= 450:
            loop = loop_of(p)
            c, r = fit_circle(loop)
            light_loop = smooth_loop(loop, sigma_n * 0.45)
            lcs = loop_corners(light_loop, reach)
            q = robust_smooth(loop, sigma_n)
            spread, worst = radius_spread(q, c, r)
            start = math.atan2(p[0][1] - c[1], p[0][0] - c[0])
            sign = 1 if turned >= 0 else -1
            if len(lcs) <= 1:
                e = fit_ellipse(q)
                if e is not None and max(e[3], e[4]) / min(e[3], e[4]) > ELLIPSE_ASPECT and e[5] < ELLIPSE_FIT:
                    ec, ax, ay, a, b, _ = e
                    d = p[0] - ec
                    s0 = math.atan2((d @ ay) / b, (d @ ax) / a)
                    return "ellipse", ring(ec, ax, ay, a, b, s0, 360 * sign, step)
                if spread < CIRCLE_FIT and worst < CIRCLE_MAX:
                    return "circle", ring(c, np.array([1.0, 0]), np.array([0, 1.0]), r, r, start, 360 * sign, step)
            if 3 <= len(lcs) <= 6:
                poly = polygon(light_loop, lcs, unit, True)
                if poly is not None:
                    return f"polygon{len(poly) - 1}", start_near(poly, p[0])

    if not cs:
        q = robust_smooth(p, sigma_n)
        if straight(q, unit):
            c0, d0 = fit_line(p)
            return "line", np.array([project(c0, d0, p[0]), project(c0, d0, p[-1])])
        c, r = fit_circle(q)
        turned, ang = winding(q, c)
        spread, _ = radius_spread(q, c, r)
        if ARC_MIN_DEG <= abs(turned) <= ARC_MAX_DEG and spread < ARC_FIT and r < 3 * size:
            return "arc", ring(c, np.array([1.0, 0]), np.array([0, 1.0]), r, r, ang[0], turned, step)
    else:
        cut = [0] + cs + [len(p) - 1]
        if all(straight(robust_smooth(p[a:b + 1], sigma_n), unit, 1.0, SIDE_SHARE) for a, b in zip(cut, cut[1:]) if b - a > 1):
            poly = polygon(light, cs, unit, False)
            if poly is not None:
                return (f"polyline{len(poly) - 2}" if len(poly) > 2 else "line"), poly

    cut = [0] + cs + [len(p) - 1]
    out = []
    for a, b in zip(cut, cut[1:]):
        piece = p[a:b + 1].copy()
        if a > 0:
            piece[0] = light[a]
        if b < len(p) - 1:
            piece[-1] = light[b]
        if len(piece) >= 3:
            sm = robust_smooth(piece, sigma_n)
            piece = np.array([piece[0], piece[-1]]) if straight(sm, unit) else sm
        out.append(piece if not out else piece[1:])
    return ("curve" if not cs else f"curve+{len(cs)}"), np.vstack(out)


# ---------------------------------------------------------------- strokes from a replay

PAUSE_R = 0.05   # torso lengths: a pause is the cursor staying this close...
PAUSE_S = 0.3    # ...for this long: the stroke ends (it settles) and moving on starts the next


def strokes_of(frames, states, unit=U):
    """Cuts the painted frames (paint_sim's easy pen, its wiped tails left out) into strokes at pauses:
    [(t0, t1, points)]."""
    out, cur, anchor, anchor_t, resting = [], [], None, 0.0, False
    for (t, p, b, rest), s in zip(frames, states):
        if s != ps.PAINTING or p is None:
            if len(cur) > 1:
                out.append((cur[0][0], cur[-1][0], [q for _, q in cur]))
            elif len(cur) == 1:
                out.append((cur[0][0], cur[0][0], [cur[0][1]]))
            cur, anchor, resting = [], None, False
            continue
        if anchor is None or math.dist(p, anchor) > PAUSE_R * unit:
            if resting:   # moving on from a pause: the next stroke starts where the hand rested
                cur, resting = [(anchor_t, anchor)], False
            anchor, anchor_t = p, t
        elif t - anchor_t >= PAUSE_S and not resting:
            # a pause: the stroke ends where the pause began
            kept = [(qt, q) for qt, q in cur if qt <= anchor_t] or cur[:1]
            out.append((kept[0][0], kept[-1][0], [q for _, q in kept]))
            cur, resting = [], True
            continue
        if not resting:
            cur.append((t, p))
    if len(cur) > 1:
        out.append((cur[0][0], cur[-1][0], [q for _, q in cur]))
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("recording", nargs="?")
    ap.add_argument("--script")
    ap.add_argument("--glitches", type=float, default=0.0)
    ap.add_argument("--sheet", type=float, default=0.0, help="panels of this many seconds")
    ap.add_argument("--from", dest="t_from", type=float, default=0.0)
    ap.add_argument("--to", dest="t_to", type=float, default=1e9)
    ap.add_argument("--hands", default="rl")
    ap.add_argument("--pen", choices=("easy", "switch"), default="easy",
                    help="switch: the right hand paints while the left is raised (the laptop's paint.jsonl was made so)")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "out"))
    args = ap.parse_args()
    from PIL import Image, ImageDraw

    path = ps.record_script(args.script, args.glitches) if args.script else args.recording
    packets = ps.load(path, args.t_from, args.t_to)
    name = args.script or os.path.splitext(os.path.basename(path))[0]
    mapping, paper, beta = ps.MAPS["easel"]
    all_strokes = []
    for side in ("r" if args.pen == "switch" else args.hands):
        frames, _ = ps.replay(packets, side, mapping, beta)
        if args.pen == "switch":
            states, _ = ps.paint_switch(frames, ps.switch_of(packets), paper)
        else:
            states, _ = ps.paint_easy(frames, paper)
        for t0, t1, pts in strokes_of(frames, states):
            kind, shaped = shape(pts)
            all_strokes.append((side, t0, t1, pts, kind, shaped))
    kinds = {}
    for s in all_strokes:
        k = s[4].rstrip("0123456789+")
        kinds[k] = kinds.get(k, 0) + 1
    print(f"{name}: {len(all_strokes)} strokes {kinds}")

    t_end = max((s[2] for s in all_strokes), default=1.0)
    pw, ph = paper[2] - paper[0], paper[3] - paper[1]
    panel = args.sheet if args.sheet > 0 else t_end + 1
    n = max(1, math.ceil(t_end / panel))
    k = 0.42 if args.sheet > 0 else 0.8
    cw, ch = int(pw * k) + 14, int(ph * k) + 14
    cols = 2   # each window twice: as the brush paints it now, and the strokes as they settle
    img = Image.new("RGB", (cols * cw + 14, n * ch + 40), (20, 25, 56))
    d = ImageDraw.Draw(img)
    d.text((14, 10), f"{name}: left = painted where the cursor went (the easy way), right = the strokes as they settle",
           fill=(255, 255, 255))
    colours = {"r": (47, 107, 255), "l": (255, 90, 78)}
    w = max(3, int(30 * k))
    for i in range(n):
        for col in range(cols):
            ox, oy = 14 + col * cw, 34 + i * ch
            d.rectangle((ox, oy, ox + pw * k, oy + ph * k), fill=(255, 248, 238))
            d.text((ox + 6, oy + 4), f"{i * panel:.0f} s", fill=(120, 120, 140))

            def at(q):
                return (ox + (q[0] - paper[0]) * k, oy + (q[1] - paper[1]) * k)
            for side, t0, t1, pts, kind, shaped in all_strokes:
                if not i * panel <= t0 < (i + 1) * panel:
                    continue
                line = [at(q) for q in (pts if col == 0 else shaped)]
                if len(line) == 1:
                    x, y = line[0]
                    d.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=colours[side])
                    continue
                for a, b in zip(line, line[1:]):
                    d.line([a, b], fill=colours[side], width=w)
                    d.ellipse((b[0] - w / 2 + 0.5, b[1] - w / 2 + 0.5, b[0] + w / 2 - 0.5, b[1] + w / 2 - 0.5),
                              fill=colours[side])
                if col == 1:
                    d.text((line[0][0] + 8, line[0][1] - 18), kind, fill=(30, 30, 50))
    os.makedirs(args.out, exist_ok=True)
    out = os.path.join(args.out, f"strokes_{name}.png")
    img.save(out)
    print("  ", out)


if __name__ == "__main__":
    main()
