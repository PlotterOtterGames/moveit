"""The home screen's sheet (2026-12-25): the nine names, the logo in pieces, round shapes and every sign, white to be tinted by the game. Flat, round strokes as the logo's; no shine.
    python tools/home/hud.py [--preview]    -> Assets/Shell/Art/home_ui.png, Assets/Shell/Scripts/HomeSheet.cs"""
import math
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import names as nm  # noqa: E402
sys.path.insert(0, os.path.join(nm.REPO, "tools", "branding"))
import logo  # noqa: E402

SHELL = os.path.join(nm.REPO, "unity", "MoveItGames", "Assets", "Shell")
W = H = 2048
S = 6
WHITE = (255, 255, 255, 255)


class Ink:
    """White strokes with round ends on a cell of n units."""
    def __init__(self, w, h=None):
        self.w, self.h = w, h or w
        self.m = Image.new("L", (self.w * S, self.h * S), 0)
        self.d = ImageDraw.Draw(self.m)

    def dot(self, x, y, r, v=255):
        self.d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=v)
        return self

    def line(self, pts, w, v=255):
        for (a, b), (c, e) in zip(pts, pts[1:]):
            n = max(1, int(math.hypot(c - a, e - b) * 2))
            dx, dy = c - a, e - b
            k = math.hypot(dx, dy)
            if k > 0:
                nx, ny = -dy / k * w / 2, dx / k * w / 2
                self.d.polygon([(q * S, r * S) for q, r in ((a + nx, b + ny), (c + nx, e + ny), (c - nx, e - ny), (a - nx, b - ny))], fill=v)
        for x, y in pts:
            self.dot(x, y, w / 2, v)
        return self

    def arc(self, cx, cy, r, a0, a1, w, v=255, ry=None):
        n = max(6, int(abs(a1 - a0) / 4))
        return self.line([(cx + math.cos(math.radians(a0 + (a1 - a0) * i / n)) * r, cy + math.sin(math.radians(a0 + (a1 - a0) * i / n)) * (ry or r)) for i in range(n + 1)], w, v)

    def box(self, x0, y0, x1, y1, r, v=255):
        self.d.rounded_rectangle([x0 * S, y0 * S, x1 * S, y1 * S], r * S, fill=v)
        return self

    def frame(self, x0, y0, x1, y1, r, w):
        return self.box(x0 - w / 2, y0 - w / 2, x1 + w / 2, y1 + w / 2, r + w / 2).box(x0 + w / 2, y0 + w / 2, x1 - w / 2, y1 - w / 2, max(0.5, r - w / 2), 0)

    def shape(self, pts, v=255, r=0):
        self.d.polygon([(x * S, y * S) for x, y in pts], fill=v)
        if r:
            self.line(list(pts) + [pts[0]], r * 2, v)
        return self

    def done(self):
        a = np.asarray(self.m).astype(np.float32).reshape(self.h, S, self.w, S).mean((1, 3))
        o = np.full((self.h, self.w, 4), 255, np.uint8)
        o[..., 3] = a.round()
        return Image.fromarray(o, "RGBA")


T = 9.5      # the signs' stroke


def signs():
    o = {}
    # gear: a ring with eight round teeth
    i = Ink(96)
    for k in range(8):
        a = math.radians(45 * k + 22.5)
        i.line([(48 + math.cos(a) * 24, 48 + math.sin(a) * 24), (48 + math.cos(a) * 34, 48 + math.sin(a) * 34)], 14)
    i.dot(48, 48, 28).dot(48, 48, 12, 0)
    o["Gear"] = i
    # the grown-ups' shelf: a key
    i = Ink(96).dot(33, 35, 21).dot(33, 35, 9.5, 0)
    i.line([(47, 49), (76, 78)], T + 1).line([(64, 66), (73, 57)], T).line([(75, 77), (83, 69)], T)
    o["Key"] = i

    def wifi(i):
        for r in (54, 36, 18):
            i.arc(48, 74, r, -134, -46, T)
        return i.dot(48, 74, 7.5)
    o["Wifi"] = wifi(Ink(96))
    o["WifiOff"] = wifi(Ink(96)).line([(20, 14), (80, 82)], 21, 0).line([(20, 14), (80, 82)], T)
    # Game Pass: a ticket with a star
    star = lambda cx, cy, r, k=0.50: [(cx + math.sin(math.pi * j / 5) * (r if j % 2 == 0 else r * k), cy - math.cos(math.pi * j / 5) * (r if j % 2 == 0 else r * k)) for j in range(10)]
    i = Ink(96).box(8, 24, 88, 74, 11).dot(8, 49, 8.5, 0).dot(88, 49, 8.5, 0).shape(star(48, 50, 14), 0, 2.4)
    o["Ticket"] = i
    o["Star"] = Ink(96).shape(star(48, 50, 34, 0.52), 255, 6)
    i = Ink(96).shape([(14, 38), (28, 38), (46, 22), (46, 74), (28, 58), (14, 58)], 255, 4).arc(46, 48, 17, -48, 48, T).arc(46, 48, 34, -48, 48, T)
    o["Volume"] = i
    # language: a speech bubble with an ë in it
    i = Ink(96).box(10, 14, 86, 70, 18).shape([(26, 62), (26, 88), (50, 66)], 255, 2)
    i.dot(39, 28, 4.6, 0).dot(57, 28, 4.6, 0).arc(48, 49, 11.5, -5, -325, 7.5, 0).line([(37, 49), (58.5, 49)], 7, 0)
    o["Language"] = i
    i = Ink(96).box(20, 18, 76, 66, 24).dot(48, 42, 14.5, 0).dot(48, 42, 7.5).line([(48, 66), (48, 80)], T).line([(30, 82), (66, 82)], T)
    o["Camera"] = i
    i = Ink(96).line([(48, 14), (48, 56)], T + 1).line([(30, 40), (48, 58), (66, 40)], T + 1).line([(18, 62), (18, 80), (78, 80), (78, 62)], T)
    o["Version"] = i
    i = Ink(96).frame(13, 20, 83, 66, 9, T).line([(34, 82), (62, 82)], T)
    o["Device"] = i
    i = Ink(96).line([(20, 28), (76, 28)], T).line([(20, 48), (76, 48)], T).line([(20, 68), (76, 68)], T)
    for x, y in ((34, 28), (62, 48), (42, 68)):
        i.dot(x, y, 16, 0).dot(x, y, 11)
    o["Android"] = i
    i = Ink(96).arc(48, 40, 17, -180, 0, T + 1).line([(31, 40), (31, 52)], T + 1).line([(65, 40), (65, 52)], T + 1).box(20, 44, 76, 84, 12).dot(48, 60, 6.5, 0).line([(48, 60), (48, 70)], 6, 0)
    o["Lock"] = i
    o["Check"] = Ink(96).line([(20, 50), (40, 70), (76, 28)], 13)
    o["Cross"] = Ink(96).line([(26, 26), (70, 70)], 13).line([(70, 26), (26, 70)], 13)
    o["Left"] = Ink(96).line([(58, 24), (34, 48), (58, 72)], 13)
    o["Right"] = Ink(96).line([(38, 24), (62, 48), (38, 72)], 13)
    o["Erase"] = Ink(96).shape([(34, 24), (82, 24), (82, 72), (34, 72), (12, 48)], 255, 5).line([(46, 38), (66, 58)], T - 1, 0).line([(66, 38), (46, 58)], T - 1, 0)

    def one(i, x, k=1.0, v=255, g=0):
        i.dot(x, 48 - 20 * k, 14 * k + g, v)
        i.box(x - 21 * k - g, 48 - 1 * k - g, x + 21 * k + g, 48 + 44 * k + g, 20 * k, v)
        return i
    i = one(Ink(96), 48, 0.92)
    i.box(0, 80, 96, 96, 0, 0)
    o["Person"] = i
    i = one(Ink(120, 96), 40, 0.92)
    one(i, 78, 0.92, 0, 6)
    one(i, 78, 0.92)
    i.box(0, 80, 120, 96, 0, 0)
    o["Persons"] = i
    # the remote's middle button
    i = Ink(120, 96)
    i.d.ellipse([12 * S, 0, 108 * S, 96 * S], fill=255)
    f = ImageFont.truetype(nm.rh.FONT, 44 * S)
    f.set_variation_by_axes([32, 800])
    i.d.text((60 * S, 48 * S), "OK", font=f, fill=0, anchor="mm")
    o["Ok"] = i
    # a plug: the camera isn't in
    i = Ink(96).box(26, 34, 70, 62, 10).line([(38, 18), (38, 36)], T).line([(58, 18), (58, 36)], T).line([(48, 60), (48, 82)], T)
    o["Plug"] = i
    # the pause card, the photos
    o["Play"] = Ink(96).shape([(34, 24), (74, 48), (34, 72)], 255, 7)
    i = Ink(96).arc(48, 49, 27, -8, 282, T + 1.5)                     # round clockwise, the arrow's head where it began
    c, s = math.cos(math.radians(-72)), math.sin(math.radians(-72))
    x, y = 48 + 27 * c, 49 + 27 * s
    i.shape([(x - s * 21, y + c * 21), (x + c * 16, y + s * 16), (x - c * 16, y - s * 16)], 255, 2.5)
    o["Again"] = i
    i = Ink(96).shape([(48, 18), (82, 48), (14, 48)], 255, 5).box(23, 44, 73, 82, 7).box(40, 58, 56, 84, 5, 0)
    o["House"] = i
    i = Ink(96).frame(13, 21, 83, 75, 9, T).dot(33, 40, 6.5).shape([(24, 66), (43, 48), (52, 57), (61, 44), (74, 66)], 255, 2)
    o["Photo"] = i
    i = Ink(96).line([(20, 28), (76, 28)], T).line([(39, 18), (57, 18)], T).shape([(28, 38), (68, 38), (64, 82), (32, 82)], 255, 4)
    i.line([(41, 48), (42, 72)], 6, 0).line([(55, 48), (54, 72)], 6, 0)
    o["Trash"] = i
    return {k: v.done() for k, v in o.items()}


def shapes():
    o = {"Disc": Ink(128).dot(64, 64, 62).done()}
    i = Ink(128).dot(64, 64, 61).dot(64, 64, 52, 0)
    o["Ring"] = i.done()
    o["Round"] = Ink(96).box(2, 2, 94, 94, 46).done()             # a pill's or a panel's corner, stretched in nine
    o["Corner"] = Ink(96).box(2, 2, 94, 94, 30).done()
    i = Ink(96).box(2, 2, 94, 94, 46).box(9, 9, 87, 87, 39, 0)
    o["RoundLine"] = i.done()
    n = 160                                                         # a soft shade round a panel, in nine too
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) + 0.5
    m = np.zeros((n, n), np.float32)
    cv2.rectangle(m, (46, 46), (n - 47, n - 47), 1.0, -1)
    m = cv2.GaussianBlur(m, (0, 0), 14)
    a = np.full((n, n, 4), 255, np.uint8)
    a[..., 3] = (m * 255).round()
    o["Shade"] = Image.fromarray(a, "RGBA")
    d = np.hypot(x - n / 2, y - n / 2) / (n / 2)
    a = a.copy()
    a[..., 3] = (np.clip(1 - d, 0, 1) ** 2 * (3 - 2 * np.clip(1 - d, 0, 1)) * 255).round()
    o["Glow"] = Image.fromarray(a, "RGBA")
    a = np.full((16, 16, 4), 255, np.uint8)
    o["White"] = Image.fromarray(a, "RGBA")
    return o


LOGO = 228        # how high the whole logo is drawn


def logo_parts():
    """Each letter white by itself, and where it stands (in parts of the logo's height, from its left top)."""
    els, box = logo.wordmark()
    k = LOGO / (box[3] - box[1])
    white = {"letters": "#FFFFFF", "figure": "#FFFFFF", "head": "#FFFFFF"}
    out, at = {}, {}
    names_ = {"t": "LogoT", "u": "LogoU", "n": "LogoN", "d": "LogoD"}
    pick = [(v, [e for e in els if e.group == g]) for g, v in names_.items()]
    pick += [("LogoFigure", [e for e in els if e.role == "figure"])]
    for n, e in pick:
        b = logo.bbox(e)
        im = logo.render(e, b, white, (b[3] - b[1]) * k, pad=2 / k)
        out[n] = im
        at[n] = ((b[0] - box[0]) * k / LOGO, (box[3] - b[3]) * k / LOGO, (b[2] - b[0]) * k / LOGO, (b[3] - b[1]) * k / LOGO)
    h = next(e for e in els if e.role == "head")
    at["LogoHead"] = ((h.cx - h.r - box[0]) * k / LOGO, (box[3] - h.cy - h.r) * k / LOGO, 2 * h.r * k / LOGO, 2 * h.r * k / LOGO)
    return out, at, (box[2] - box[0]) / (box[3] - box[1])


def solid(im):
    """Colours under the see-through parts as beside them (else a pale or dark line shows round every picture)."""
    a = np.asarray(im).astype(np.float32)
    al = a[..., 3:] / 255
    rgb, w = a[..., :3] * al, al.copy()
    for r in (1, 2, 4, 8):
        q = cv2.GaussianBlur(np.concatenate([rgb, w], -1), (0, 0), r)
        fill = q[..., :3] / np.maximum(q[..., 3:], 1e-5)
        hole = (w < 1e-3) & (q[..., 3:] > 1e-4)
        rgb = np.where(hole, fill * 0.01, rgb)
        w = np.where(hole, 0.01, w)
    out = np.where(al > 0.004, a[..., :3], rgb / np.maximum(w, 1e-5))
    return Image.fromarray(np.dstack([out, a[..., 3]]).clip(0, 255).astype(np.uint8), "RGBA")


def main():
    pics = {}
    for k, im in nm.names().items():
        # all nine take about as much room: a third wider than high ones a little lower
        s = min(1.0, (560 * 158 / (im.width * im.height)) ** 0.5 * 1.10, 610 / im.width)
        pics["Name" + k.capitalize()] = im.resize((round(im.width * s), round(im.height * s)), Image.LANCZOS)
    pics.update(signs())
    pics.update(shapes())
    parts, at, wide = logo_parts()
    pics.update(parts)
    gap, x, y, row = 8, 8, 8, 0
    sheet = Image.new("RGBA", (W, H), (255, 255, 255, 0))
    where = {}
    for n in sorted(pics, key=lambda q: (-pics[q].height, q)):
        im = pics[n]
        if x + im.width + gap > W:
            x, y, row = 8, y + row + gap, 0
        sheet.paste(im, (x, y))
        where[n] = (x, y, im.width, im.height)
        x, row = x + im.width + gap, max(row, im.height)
    used = y + row + gap
    assert used <= H, used
    h = next(q for q in (512, 1024, 1536, 2048) if q >= used)
    sheet = solid(sheet.crop((0, 0, W, h)))
    os.makedirs(os.path.join(SHELL, "Art"), exist_ok=True)
    sheet.save(os.path.join(SHELL, "Art", "home_ui.png"))
    pic = lambda n: "new HomePicture(%d, %d, %d, %d)" % where[n]
    L = ["using UnityEngine;", "", "// Written by tools/home/hud.py: don't change it here.", "namespace MoveIt.Shell", "{",
         "    /// <summary>A picture on the home screen's sheet (home_ui.png): its place there and its size on a 1080 screen.</summary>",
         "    public readonly struct HomePicture", "    {", "        public readonly Rect Uv;", "        public readonly float W, H;", "        public HomePicture(int x, int y, int w, int h)", "        {",
         f"            Uv = new Rect(x / {W}f, 1f - (y + h) / {h}f, w / {W}f, h / {h}f);", "            W = w;", "            H = h;", "        }", "    }", "",
         "    public static class HomeSheet", "    {"]
    for n in sorted(where):
        L.append(f"        public static readonly HomePicture {n} = {pic(n)};")
    L.append("        /// <summary>The logo's pieces: where each stands, in parts of the logo's height from its left top corner (the head is the plain disc).</summary>")
    L.append(f"        public const float LogoWide = {wide:.4f}f;")
    L.append("        public static readonly Rect[] LogoAt =\n        {\n" + "".join("            new Rect(%.4ff, %.4ff, %.4ff, %.4ff),   // %s\n" % (*at[n], n) for n in ("LogoT", "LogoU", "LogoN", "LogoD", "LogoFigure", "LogoHead")) + "        };")
    L += ["        public static readonly HomePicture[] LogoPieces = { LogoT, LogoU, LogoN, LogoD, LogoFigure };", "    }", "}", ""]
    open(os.path.join(SHELL, "Scripts", "HomeSheet.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(L))
    print("sheet", W, h, "used", used, len(where), "pictures")
    if "--preview" in sys.argv:
        os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
        bg = Image.new("RGB", sheet.size, (60, 80, 130))
        bg.paste(sheet, (0, 0), sheet)
        bg.save(os.path.join(HERE, "out", "sheet.png"))


if __name__ == "__main__":
    main()
