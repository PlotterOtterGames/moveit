"""The few signs on the three pictures, in Vrapo!'s hand (its digits, its white figure, its dark edge). python signs.py <folder of the renders> <where to>"""
import math
import os
import re
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "vrapo"))
import hud  # noqa: E402
from hud import CORAL, CREAM, SKY, SUN, WHITE, Ink, person  # noqa: E402

RUN = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Runner")
sheet = Image.open(os.path.join(RUN, "Art", "vrapo_ui.png")).convert("RGBA")
rects = {m[0]: tuple(int(v) for v in m[1:]) for m in re.findall(r"RunnerPicture (\w+) = new RunnerPicture\((\d+), (\d+), (\d+), (\d+)\)", open(os.path.join(RUN, "Scripts", "RunnerSheet.cs"), encoding="utf-8").read())}
GREEN, GREY, BLUE, WOOD = (123, 208, 106), (176, 184, 206), (62, 156, 235), (214, 158, 100)


def number(n, k=0.92):
    parts = []
    for c in str(n):
        x, y, w, h = rects["Digit" + c]
        parts.append(sheet.crop((x, y, x + w, y + h)))
    gap = -14
    im = Image.new("RGBA", (sum(p.width for p in parts) + gap * (len(parts) - 1), max(p.height for p in parts)), (0, 0, 0, 0))
    x = 0
    for p in parts:
        im.alpha_composite(p, (x, 0))
        x += p.width + gap
    return im.resize((int(im.width * k), int(im.height * k)), Image.LANCZOS)


def balloon(c, k=1.0, gone=False):
    i = Ink(int(96 * k), int(132 * k))
    f = lambda x, y: (x * k, y * k)
    pts = []
    for q in range(60):
        a = 2 * math.pi * q / 60
        r = 34 * (1 - 0.10 * max(0, math.sin(a)))
        pts.append(f(48 + math.cos(a) * r, 52 + math.sin(a) * (42 if math.sin(a) > 0 else 38)))
    i.line([f(48, 100), f(44, 112), f(50, 122)], 5 * k, WHITE if not gone else GREY)
    i.shape(pts, c)
    i.shape([f(48, 88), f(39, 102), f(57, 102)], c)
    if not gone:
        i.dot(36 * k, 36 * k, 7 * k, WHITE, 10 * k)
    return i.done(cut=True)


def mallet():
    i = Ink(130, 130)
    i.line([(30, 112), (74, 56)], 13, WOOD)
    a = math.radians(-38)
    f = lambda u, v: (80 + u * math.cos(a) - v * math.sin(a), 46 + u * math.sin(a) + v * math.cos(a))
    f = lambda u, v: (80 + u * 0.79 - v * -0.62, 48 + u * 0.62 + v * -0.79)
    i.shape([f(-40, -24), f(40, -24), f(40, 24), f(-40, 24)], CREAM)
    i.shape([f(-42, -26), f(-22, -26), f(-22, 26), f(-42, 26)], CORAL)
    i.shape([f(42, -26), f(22, -26), f(22, 26), f(42, 26)], CORAL)
    return i.done(cut=True)


def clock(left):
    """How much of the time is left, as a slice."""
    i = Ink(116, 116)
    i.dot(58, 58, 44, WHITE)
    n = 60
    i.shape([(58, 58)] + [(58 + math.sin(2 * math.pi * left * q / n) * 34, 58 - math.cos(2 * math.pi * left * q / n) * 34) for q in range(n + 1)], CORAL)
    return i.done(cut=True)


def balance():
    """Lean over against it."""
    i = Ink(290, 226, 26)
    t = math.radians(-13)
    x0, y0 = 112, 176
    r = lambda x, y: (x0 + 40 + (x - x0) * math.cos(t) - (y - y0) * math.sin(t), y0 + (x - x0) * math.sin(t) + (y - y0) * math.cos(t))
    i.line([r(112, 112), r(112, 72)], 30, WHITE)
    i.dot(*r(112, 38), 21, WHITE)
    i.line([r(100, 72), r(58, 76), r(24, 60)], 16, WHITE)
    i.line([r(124, 72), r(166, 76), r(200, 60)], 16, WHITE)
    i.line([r(104, 112), r(92, 176)], 19, WHITE)
    i.line([r(120, 112), r(132, 176)], 19, WHITE)
    return i.done(cut=True)


def way(done, w=760):
    """The time as the ride's car on its rail, on its way to the flag."""
    i = Ink(w, 110)
    y = lambda x: 78 - 11 * math.sin((x - 40) / (w - 80) * math.pi * 3)
    pts = [(x, y(x)) for x in range(36, w - 35, 6)]
    for x in range(52, w - 40, 34):
        i.line([(x, y(x)), (x, y(x) + 13)], 7, CORAL)
    i.line(pts, 9, WHITE)
    i.line([(w - 40, y(w - 40)), (w - 40, 18)], 7, WHITE)
    i.shape([(w - 40, 14), (w - 6, 27), (w - 40, 42)], SUN)
    x = 60 + (w - 150) * done
    a = math.atan2(y(x + 12) - y(x - 12), 24)
    f = lambda u, v: (x + u * math.cos(a) - v * math.sin(a), y(x) + u * math.sin(a) + v * math.cos(a))
    i.shape([f(-38, -44), f(-27, -44), f(-22, -30), f(22, -30), f(30, -40), f(40, -36), f(40, -16), f(30, -8), f(-30, -8), f(-38, -16)], BLUE)
    for u in (-20, 20):
        i.dot(*f(u, -6), 9, (59, 38, 71))
    return i.done(cut=True)


def put(im, s, x, y, right=False, middle=False):
    im.alpha_composite(s, (int(x - (s.width if right else s.width / 2 if middle else 0)), int(y - s.height / 2)))
    return x + s.width


def main(src, dst):
    os.makedirs(dst, exist_ok=True)
    ride = Image.open(os.path.join(src, "full_ride.png")).convert("RGBA")
    x = put(ride, balloon(CORAL, 0.95), 52, 92)
    put(ride, number(24), x + 6, 90)
    patch = Image.open(os.path.join(src, "full_patch.png")).convert("RGBA")
    x = put(patch, mallet(), 48, 92)
    put(patch, number(17), x + 6, 90)
    put(patch, clock(0.62), 1872, 92, right=True)
    quick = Image.open(os.path.join(src, "full_quick.png")).convert("RGBA")
    x = 48
    for c, gone in ((CORAL, False), (SUN, False), (GREY, True)):
        x = put(quick, balloon(c, 0.82, gone), x, 88) - 4
    put(quick, number(12), 1872, 88, right=True)
    put(quick, balance(), 200, 300, middle=True)
    put(quick, way(0.46), 960, 1022, middle=True)
    for n, im in (("1_ride", ride), ("2_stalls", patch), ("3_quick", quick)):
        im.convert("RGB").save(os.path.join(dst, n + ".jpg"), quality=93)
        print(n, im.size)


main(*sys.argv[1:3])
