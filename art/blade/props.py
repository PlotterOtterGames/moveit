"""Things Dueli!'s places share (2026-12-22): people who watch, white stone houses under red tiles, cypresses, olives, palms,
umbrellas, boats, flags, the wordmark laid on something. All painted (kit.paint); kit.sunlit puts the day on them."""
import math
import os
import random
import sys
import types

from mathutils import Matrix, Vector

import kit
from kit import box, k, lamp, mix, paint, sheet, step, times

sys.path.insert(0, os.path.join(k.REPO, "tools", "branding"))
if "PIL" not in sys.modules:
    pil = sys.modules["PIL"] = types.ModuleType("PIL")
    pil.Image = pil.ImageDraw = None
import boxers  # noqa: E402  (art/ring: the heads)

SKINS = ["#F0BE9A", "#E3A680", "#D8976E", "#F3C8A8", "#C98A62", "#8C5A3A"]
CLOTHES = ["#E23B34", "#F6C42C", "#2FA65A", "#2F74DC", "#8A4CC8", "#FAFAF6", "#F08A2C", "#F58AB4", "#34B9CC", "#8FD03E", "#2C3350"]
HAIRS = ["#2A201E", "#3A2A22", "#4A3022", "#7A4A28", "#C79A52", "#D8D4CE", "#A0522A"]


def frame(at, turn):
    """A thing's own frame: x its right, z the way it looks (turn degrees from +z toward +x) -> the world."""
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    return lambda x, y, z: (at[0] + x * c + z * s, at[1] + y, at[2] - x * s + z * c)


def egg(p, w, at, rad, colour, around=8, along=5, uv2=None, rows_=None):
    rows = []
    for i in range(along + 1):
        v = math.pi * i / along
        rows.append([w(at[0] + math.sin(a) * math.sin(v) * rad[0], at[1] + math.cos(v) * rad[1], at[2] + math.cos(a) * math.sin(v) * rad[2]) for a in (2 * math.pi * j / around for j in range(around))])
    return p.grid(rows, colour, around=True, out=w(*at), uv2=uv2)


def round_(p, w, prof, colour, around=8, uv2=None, at=(0, 0), inside=False):
    """Turned round its upright middle: (height, radius) pairs."""
    rows = [[w(at[0] + r * math.sin(2 * math.pi * j / around), y, at[1] + r * math.cos(2 * math.pi * j / around)) for j in range(around)] for y, r in prof]
    mid = w(at[0], 0, at[1])
    way = (lambda q: k.U(mid) - Vector((q.x, q.y, 0)) - Vector((0, 0, k.U(mid).z))) if inside else (lambda q: Vector((q.x - k.U(mid).x, q.y - k.U(mid).y, 0.05)))
    return p.grid(rows, colour, around=True, out=way, uv2=uv2)


def person(p, at, turn, rnd, fine=False, size=1.5, worn=None, cloth=None):
    """Somebody who watches: a cone of a body, a head with a small painted face (uv: the tile), two hands. uv2: (their own time, what
    part: 0.5 the body, 1 the head, 2 a hand): the game lets them sway and hop."""
    w0 = frame(at, turn + rnd.uniform(-9, 9))
    size *= rnd.uniform(0.93, 1.06)
    w = lambda x, y, z: w0(x * size, y * size, z * size)
    skin, hair = rnd.choice(SKINS), rnd.choice(HAIRS)
    worn = worn if worn is not None else []
    cloth = cloth or rnd.choice([c for c in CLOTHES if c not in worn[-4:]])
    worn.append(cloth)
    tile = rnd.randrange(16)
    girl = tile % 2 == 1
    if tile > 11 and not girl:
        hair = "#D8D4CE"
    phase = rnd.random()
    n = 9 if fine else 6
    prof = [(0.0, 0.17), (0.34, 0.15), (0.62, 0.11), (0.78, 0.045)] if fine else [(0.0, 0.17), (0.55, 0.12), (0.78, 0.04)]
    round_(p, w, prof, paint(cloth), n, (phase, 0.5))
    hy = 1.0
    cols, lines = (14, 9) if fine else (8, 5)
    grid, look = [], []
    for i in range(lines + 1):
        row, rl = [], []
        for j in range(cols + 1):
            a = 2 * math.pi * j / cols + math.pi
            x, yy, z = boxers.head_point(a, i / lines)
            row.append(w(-x, hy + yy, z))
            deg = 360 * j / cols - 180
            rl.append((max(0.0, min(1.0, 0.5 + deg / 200)), (yy - boxers.HEAD_LOW) / (boxers.HEAD_HIGH - boxers.HEAD_LOW)))
        grid.append(row)
        look.append(rl)

    def uv(i, j):
        a, b_ = look[i][j]
        a, b_ = 0.02 + a * 0.96, 0.02 + b_ * 0.96
        return (tile % 4 + a) / 4, 1 - (tile // 4 + 1 - b_) / 4
    p.grid(grid, paint(skin), uv=uv, out=w(0, hy, 0), uv2=(phase, 1.0))
    if tile != 6:
        m = 14 if fine else 8
        long_ = girl and tile % 4 == 1
        strands = []
        for j in range(m):
            a = 2 * math.pi * j / m + math.pi
            s = abs(math.atan2(math.sin(a), math.cos(a)))
            ve = boxers.v_at(0.12 - 0.17 * step(0.8, 1.5, s))
            pts = [boxers.head_point(a, ve * i / 3, 0.030 + 0.012 * (i == 2)) for i in range(4)]
            if long_ and s > 1.0:
                x, yy, z = pts[-1]
                pts[-1] = (x * 1.08, yy - 0.16, z * 1.08)
                pts.append((x * 0.86, yy - 0.14, z * 0.86))
            else:
                pts.append(boxers.head_point(a, ve, -0.005))
            strands.append(pts)
        p.grid([[w(-q[i][0], hy + q[i][1], q[i][2]) for q in strands] for i in range(5)], paint(hair), around=True, out=w(0, hy, 0), uv2=(phase, 1.0))
    if fine or rnd.random() < 0.4:
        up = rnd.uniform(0.0, 0.22)
        for s in (-1, 1):
            egg(p, w, (s * rnd.uniform(0.24, 0.31), 0.56 + up, 0.17), (0.070, 0.066, 0.070), paint(skin if fine else cloth), 7 if fine else 4, 4 if fine else 2, (phase, 2.0))


# ---- buildings and trees

STONE, STONE2, TILES, TILES2, WOOD, GLASS = "#F4EDDD", "#E2D3B8", "#D9643C", "#B94A2A", "#7A4E30", "#3E5F78"


def roof(p, w, x0, x1, z0, z1, y, high, over, colour, hip=0.35):
    """A hipped roof of tiles over a rectangle."""
    x0, x1, z0, z1 = x0 - over, x1 + over, z0 - over, z1 + over
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    along_x = (x1 - x0) >= (z1 - z0)
    if along_x:
        h = (x1 - x0) / 2 - (z1 - z0) / 2 * (1 - hip)
        a, b_ = (cx - h, y + high, cz), (cx + h, y + high, cz)
        sides = [[(x0, y, z0), (x1, y, z0), b_, a], [(x1, y, z1), (x0, y, z1), a, b_], [(x1, y, z0), (x1, y, z1), b_, b_], [(x0, y, z1), (x0, y, z0), a, a]]
    else:
        h = (z1 - z0) / 2 - (x1 - x0) / 2 * (1 - hip)
        a, b_ = (cx, y + high, cz - h), (cx, y + high, cz + h)
        sides = [[(x1, y, z0), (x1, y, z1), b_, a], [(x0, y, z1), (x0, y, z0), a, b_], [(x0, y, z0), (x1, y, z0), a, a], [(x1, y, z1), (x0, y, z1), b_, b_]]
    for i, (q0, q1, q2, q3) in enumerate(sides):
        c = times(colour, (1.0, 0.94, 0.90, 0.97)[i])
        p.grid([[w(*q0), w(*q1)], [w(*q3), w(*q2)]], lambda a_, b__: paint(times(c, 0.88 if a_ == 0 else 1.06)), out=w(cx, y - 2, cz))
    p.grid([[w(x0, y, z0), w(x1, y, z0)], [w(x0, y, z1), w(x1, y, z1)]], paint(times(WOOD, 0.8)), out=w(cx, y + 5, cz))


def house(p, at, turn, wide=6.0, deep=5.0, floors=2, wall=STONE, tiles=TILES, rnd=None, windows=True, door=True, base=0.6, ottoman=False, floor=2.7, sides="f"):
    """A white house under red tiles; ottoman: its upper floor leans out over the lower on wood (Berat's thousand windows)."""
    rnd = rnd or random.Random(1)
    w = frame(at, turn)
    high = floors * floor
    out_ = 0.55 if ottoman else 0.0
    for f in range(floors):
        o = out_ if f == floors - 1 and floors > 1 else 0
        y0, y1 = f * floor, (f + 1) * floor
        x, z = wide / 2 + o, deep / 2 + o
        ys = ([-base, 0.06, 0.5] if f == 0 else [y0]) + [y1 - 1.0 if f == floors - 1 else y1 - 0.6, y1]
        c = wall if f == 0 or not ottoman else "#FBF8F0"
        cs = [(-x, -z), (-x, z), (x, z), (x, -z)]
        for i in range(4):
            (xa, za), (xb, zb) = cs[i], cs[(i + 1) % 4]
            p.grid([[w(xa + (xb - xa) * t, y, za + (zb - za) * t) for t in (0, 0.33, 0.67, 1)] for y in ys], lambda a, b_, c=c, f=f: paint(times(c, 0.90 if a < 2 and f == 0 else 1.0)), out=w(0, (y0 + y1) / 2, 0))
        if o:
            p.grid([[w(-x, y0, -z), w(x, y0, -z)], [w(-x, y0, z), w(x, y0, z)]], paint(WOOD), out=w(0, y0 + 5, 0))
            for q in range(int(wide / 0.9) + 1):
                xx = -wide / 2 + q * wide / int(wide / 0.9)
                p.grid([[w(xx - 0.07, y0 - 0.55, deep / 2 + 0.01), w(xx + 0.07, y0 - 0.55, deep / 2 + 0.01)], [w(xx - 0.07, y0 - 0.02, z - 0.02), w(xx + 0.07, y0 - 0.02, z - 0.02)]], paint(WOOD), out=w(xx, y0 + 0.3, 0))
        if windows:
            for side in sides:
                span, face = (wide, z) if side in "fb" else (deep, x)
                count = max(1, int(span / (1.35 if ottoman and f == floors - 1 else 2.1)))
                for q in range(count):
                    u = (q - (count - 1) / 2) * span / count
                    if door and f == 0 and side == "f" and q == count // 2:
                        continue
                    ww, hh = (0.40, 0.72) if ottoman and f == floors - 1 else (0.36, 0.55)
                    yc = y0 + floor * 0.55
                    pane(p, w, side, u, yc, face, ww, hh, GLASS if not ottoman else "#2E3E4C", rnd.choice(["#3F8F7A", "#2F6FA8", WOOD]) if not ottoman else WOOD)
    if door:
        pane(p, w, "f", 0 if max(1, int(wide / 2.1)) % 2 else wide / max(1, int(wide / 2.1)) / 2, 0.98, deep / 2, 0.52, 1.0, WOOD, times(WOOD, 0.7), arch=True)
    roof(p, w, -wide / 2 - out_, wide / 2 + out_, -deep / 2 - out_, deep / 2 + out_, high, min(wide, deep) * 0.27, 0.45, tiles)
    if rnd.random() < 0.6:
        x = wide * 0.22
        for a in range(4):
            c, s = [(-1, -1), (1, -1), (1, 1), (-1, 1)][a], [(1, -1), (1, 1), (-1, 1), (-1, -1)][a]
            p.grid([[w(x + c[0] * 0.3, y, c[1] * 0.3), w(x + s[0] * 0.3, y, s[1] * 0.3)] for y in (high, high + min(wide, deep) * 0.27 + 0.55)], paint("#F2E9DA"), out=w(x, high + 1, 0))
        p.grid([[w(x - 0.36, high + min(wide, deep) * 0.27 + 0.55, -0.36), w(x + 0.36, high + min(wide, deep) * 0.27 + 0.55, -0.36)], [w(x - 0.36, high + min(wide, deep) * 0.27 + 0.55, 0.36), w(x + 0.36, high + min(wide, deep) * 0.27 + 0.55, 0.36)]], paint(tiles), out=w(x, 0, 0))


def pane(p, w, side, u, y, face, ww, hh, glass, shutter, arch=False):
    """A window or a door on a wall: `side` f, b, l, r; u along it, from its middle."""
    e = face + 0.03

    def q(a, b_, d=0.0):
        return {"f": w(a, b_, e + d), "b": w(-a, b_, -e - d), "l": w(-e - d, b_, a), "r": w(e + d, b_, -a)}[side]
    inner = {"f": w(u, y, 0), "b": w(-u, y, 0), "l": w(0, y, u), "r": w(0, y, -u)}[side]
    p.grid([[q(u - ww - 0.09, y - hh - 0.10, -0.01), q(u + ww + 0.09, y - hh - 0.10, -0.01)], [q(u - ww - 0.09, y + hh + 0.09, -0.01), q(u + ww + 0.09, y + hh + 0.09, -0.01)]], paint("#FFFDF6"), out=inner)
    if arch:
        n = 8
        top = [(u + ww * math.cos(math.pi * i / n), y + hh - ww * 0.5 + ww * 0.8 * math.sin(math.pi * i / n)) for i in range(n + 1)]
        p.grid([[q(a, b_) for a, b_ in top], [q(u + ww - 2 * ww * i / n, y - hh) for i in range(n + 1)]], lambda i, j: paint(times(glass, 1.0 if i else 0.75)), out=inner)
        return
    p.grid([[q(u - ww, y - hh), q(u + ww, y - hh)], [q(u - ww, y + hh), q(u + ww, y + hh)]], lambda i, j: paint(times(glass, 1.25 if i else 0.85)), out=inner)
    for s in (-1, 1):
        a, b_ = u + s * (ww + 0.05), u + s * (ww + 0.40)
        p.grid([[q(a, y - hh, 0.03), q(b_, y - hh, 0.03)], [q(a, y + hh, 0.03), q(b_, y + hh, 0.03)]], paint(shutter), out=inner)


def cypress(p, at, high=6.0, colour="#2F7A45", around=7):
    w = frame(at, at[0] * 40)
    round_(p, w, [(-0.3, 0.16), (0.6, 0.14)], paint("#6B4A30"), 5)
    prof = [(0.35, 0.05), (0.55, 0.42), (0.28 * high, 0.62), (0.6 * high, 0.48), (0.85 * high, 0.22), (high, 0.01)]
    s = high / 6.0
    round_(p, w, [(y, r * s * 1.15) for y, r in prof], lambda i, j: paint(times(colour, 0.70 + 0.10 * i + 0.05 * (j % 2))), around)


def olive(p, at, size=1.0, colour="#8FAE6A", rnd=None):
    rnd = rnd or random.Random(int(at[0] * 7 + at[2] * 13))
    w = frame(at, rnd.uniform(0, 360))
    p.tube([w(0, -0.3, 0), w(0.15 * size, 0.8 * size, 0), w(-0.05 * size, 1.6 * size, 0.1 * size)], [0.24 * size, 0.17 * size, 0.12 * size], paint("#7D6650"), around=5, caps=False)
    for x, y, z, r in ((0, 2.35, 0, 1.12), (0.75, 2.0, 0.25, 0.78), (-0.70, 2.05, -0.15, 0.82), (0.1, 2.05, 0.75, 0.70), (-0.1, 2.75, -0.35, 0.72)):
        c = times(colour, rnd.uniform(0.92, 1.08))
        egg(p, w, (x * size, y * size, z * size), (r * size, r * size * 0.78, r * size), lambda i, j, c=c: paint(times(c, 1.12 - 0.12 * i)), 7, 4)


def tree(p, at, size=1.0, colour="#5FB648"):
    olive(p, at, size * 1.15, colour)


def palm(p, at, high=5.0, lean=0.6, turn=0.0):
    w = frame(at, turn)
    pts = [w(lean * (t ** 1.8), high * t, 0) for t in (0, 0.25, 0.5, 0.75, 1)]
    p.tube([w(0, -0.4, 0)] + pts[1:], [0.22, 0.19, 0.16, 0.14, 0.13], lambda i, j: paint("#A8804F" if i % 2 else "#8E6A40"), around=6, caps=False)
    for i in range(9):
        a = 2 * math.pi * i / 9 + 0.3
        dx, dz = math.cos(a), math.sin(a)
        rows = []
        for q in range(5):
            t = q / 4
            r = 2.0 * t
            y = high + 0.35 * math.sin(t * 2.2) * 1.1 - 1.25 * t * t
            wd = 0.30 * math.sin(math.pi * min(1, t * 0.86 + 0.12))
            rows.append([w(lean + dx * r - dz * wd, y - 0.10, dz * r + dx * wd), w(lean + dx * r, y, dz * r), w(lean + dx * r + dz * wd, y - 0.10, dz * r - dx * wd)])
        p.grid(rows, lambda b_, j: paint(times("#4FAE4A", 1.1 if j == 1 else 0.82)), out=w(lean + dx, high - 5, dz))
        p.grid([[(x, y - 0.02, z) for x, y, z in r] for r in rows], paint("#2F7A3A"), out=w(lean + dx, high + 6, dz))


def umbrella(p, at, colours, size=1.3, high=2.1):
    w = frame(at, at[0] * 31)
    round_(p, w, [(0, 0.05), (high, 0.05)], paint("#F4F2EA"), 5)
    n = 12
    rows = [[w(r * math.sin(2 * math.pi * j / n), y, r * math.cos(2 * math.pi * j / n)) for j in range(n)] for y, r in ((high + 0.45, 0.01), (high + 0.30, size * 0.55), (high - 0.05, size))]
    # stripes: each gore its own quads
    for j in range(n):
        q = (j + 1) % n
        p.grid([[r[j], r[q]] for r in rows], paint(colours[j // 1 % 2]), out=w(0, high - 3, 0))
        p.grid([[(r[g][0], r[g][1] - 0.02, r[g][2]) for g in (j, q)] for r in rows], paint(times(colours[j % 2], 0.6)), out=w(0, high + 6, 0))


def pole(p, a, b_, r, colour, around=6):
    p.tube([a, b_], r, paint(colour), around=around)


def boat(name, sail, hull="#FFFFFF", stripe="#E8443A", length=5.5):
    """A little sailing boat, its water line at 0; +z ahead."""
    p = k.Piece(name)
    rows = []
    for t in (0.0, 0.08, 0.3, 0.6, 0.85, 1.0):
        z = (t - 0.45) * length
        wide = 0.95 * math.sin(math.pi * min(1, t * 0.72 + 0.28)) ** 0.8 if t < 1 else 0.02
        up = 0.62 + 0.30 * t * t
        rows.append([(-wide, up, z), (-wide * 0.94, up * 0.55, z), (-wide * 0.6, -0.30, z), (0, -0.45, z), (wide * 0.6, -0.30, z), (wide * 0.94, up * 0.55, z), (wide, up, z)])
    p.grid(rows, lambda i, j: paint(stripe if j in (0, 6) else hull), out=(0, 0.6, 0), cap0=True)
    p.grid([[r[0], (0, r[0][1] - 0.12, r[0][2]), r[-1]] for r in rows], paint("#C99A62"), out=(0, -9, 0))
    p.tube([(0, 0.4, 0.4), (0, 7.2, 0.3)], [0.07, 0.04], paint("#F0E6D2"), around=5)
    n = 6   # the main sail, the jib
    main, jib = [], []
    for i in range(n + 1):
        t = i / n
        y = 1.25 + 5.6 * t
        b_ = 0.50 * math.sin(math.pi * min(1, t + 0.15)) * 0.8
        main.append([(b_ * f * 1.0, y, 0.28 - 2.7 * (1.02 - t) ** 0.8 * f) for f in (0, 0.35, 0.7, 1.0)])
        y = 1.0 + 4.9 * t
        jib.append([(b_ * f * 0.7, y, 2.65 * (1 - t) + 0.42 * t - 1.75 * (1.02 - t) * f) for f in (0, 0.5, 1.0)])
    sheet(p, main, lambda i, j: paint(sail if i in (2, 3) else "#FFFFFF"))
    sheet(p, jib, paint("#FDFBF4"))
    return p


def flag_row(p, a, b_, n, colours, sag=0.5, size=0.42):
    """Little pointed flags on a line."""
    A, B = Vector(a), Vector(b_)
    pts = []
    for i in range(n * 2 + 1):
        t = i / (n * 2)
        q = A.lerp(B, t)
        q.y -= sag * 4 * t * (1 - t)
        pts.append(q)
    for i in range(0, n * 2, 2):
        q0, q1, q2 = pts[i], pts[i + 1], pts[i + 2]
        tip = q1 - Vector((0, size, 0))
        c = colours[(i // 2) % len(colours)]
        sheet(p, [[tuple(q0.lerp(q1, 0.2)), tuple(q2.lerp(q1, 0.2))], [tuple(tip), tuple(tip)]], paint(c))


def wordmark(p, place, ink, wide, facing, step_deg=12.0, longest=None, both=False):
    """Our name laid on something: place(x, y) with x, y metres from its middle."""
    import logo as brand
    from arena_ring import flat_strokes
    els, (x0, y0, x1, y1) = brand.wordmark()
    size = wide / (x1 - x0)
    mx, my = (x0 + x1) / 2, (y0 + y1) / 2
    flat_strokes(p, els, lambda x, y: place((x - mx) * size, (y - my) * size), ink if callable(ink) else (lambda q: ink), facing, step_deg, longest)


def _ring_arena():
    """art/ring/arena.py under another name (this folder has an arena.py of its own)."""
    import importlib.util
    spec = importlib.util.spec_from_file_location("arena_ring", os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ring", "arena.py"))
    m = importlib.util.module_from_spec(spec)
    sys.modules["arena_ring"] = m
    spec.loader.exec_module(m)


_ring_arena()
