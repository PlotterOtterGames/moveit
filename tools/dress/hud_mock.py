"""A mock-up of Vishu!'s mirror screen (2026-11-23): the boutique, the frame, the jewels and cameos, the charms, the logo
and the doll in a look, laid out with the game's own numbers (DressGame.Layout at the usual framing: 327 px a torso, the
shoulders at (960, 427)): to judge the composition before Unity.

    motion-service-py/.venv/Scripts/python tools/dress/hud_mock.py [--look fairy] [--category 5] [--worn 1]
"""
import argparse
import json
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hud_art  # noqa: E402
import preview  # noqa: E402
import ui_art  # noqa: E402
from draw import hexc  # noqa: E402
from dress_catalog import ITEMS_BY_SLOT  # noqa: E402
from outfits import load_manifest  # noqa: E402

W, H = 1920, 1080
U, AX, AY = 327.27, 960.0, 427.0
R = 0.142 * U
SLOT_COLORS = [(1, 0.49, 0.78), (0.69, 0.55, 1), (1, 0.79, 0.24), (1, 0.62, 0.11), (0.43, 0.76, 1), (0.39, 0.84, 0.65),
               (1, 0.42, 0.35)]
SLOT_ICONS = ["cat_top", "cat_bottom", "cat_hair", "cat_head", "cat_face", "cat_back", "cat_hand"]
SLOT_NAMES = ["Bluza", "Funde", "Flokë", "Kurora", "Syze", "Krahë", "Në dorë"]


class Canvas:
    def __init__(self, rgb):
        self.rgb = rgb.astype(np.float32)

    def over(self, img, x, y, w=None, h=None, tint=(1, 1, 1), alpha=1.0):
        """Pastes an RGBA uint8 image with its top left at (x, y), scaled to w x h, multiplied by tint."""
        im = img.astype(np.float32) / 255
        if w is not None:
            im = cv2.resize(im, (max(1, int(round(w))), max(1, int(round(h)))), interpolation=cv2.INTER_AREA)
        im[..., :3] *= np.asarray(tint, np.float32)
        a = im[..., 3:4] * alpha
        x0, y0 = int(round(x)), int(round(y))
        hh, ww = im.shape[:2]
        cx0, cy0, cx1, cy1 = max(0, x0), max(0, y0), min(W, x0 + ww), min(H, y0 + hh)
        if cx1 <= cx0 or cy1 <= cy0:
            return
        sub = im[cy0 - y0:cy1 - y0, cx0 - x0:cx1 - x0]
        sa = a[cy0 - y0:cy1 - y0, cx0 - x0:cx1 - x0]
        self.rgb[cy0:cy1, cx0:cx1] = sub[..., :3] * sa + self.rgb[cy0:cy1, cx0:cx1] * (1 - sa)

    def centered(self, img, cx, cy, size, tint=(1, 1, 1), alpha=1.0, h=None):
        hh = h if h is not None else size * img.shape[0] / img.shape[1]
        self.over(img, cx - size / 2, cy - hh / 2, size, hh, tint, alpha)

    def nine(self, img, x0, y0, w, h, b):
        """A nine-piece picture (border b px of the image) stretched over the rectangle."""
        ih, iw = img.shape[:2]
        xs, ws = [x0, x0 + b, x0 + w - b], [b, w - 2 * b, b]
        ys, hs = [y0, y0 + b, y0 + h - b], [b, h - 2 * b, b]
        us, uw = [0, b, iw - b], [b, iw - 2 * b, b]
        vs, vh = [0, b, ih - b], [b, ih - 2 * b, b]
        for j in range(3):
            for i in range(3):
                if ws[i] > 0 and hs[j] > 0:
                    self.over(img[vs[j]:vs[j] + vh[j], us[i]:us[i] + uw[i]], xs[i], ys[j], ws[i], hs[j])


def doll_look(look):
    manifest = load_manifest(os.path.join(hud_art.ART, "outfit_atlas.json"))
    atlas = np.asarray(Image.open(os.path.join(hud_art.ART, "outfit_atlas.png")).convert("RGBA"))
    mask_half = np.asarray(Image.open(os.path.join(hud_art.ART, "outfit_mask.png")).convert("L"))
    mask = cv2.resize(mask_half, (atlas.shape[1], atlas.shape[0]), interpolation=cv2.INTER_LINEAR)
    images = {}
    for name, info in manifest["pieces"].items():
        x, y, w, h = info["rect"]
        images[name] = (atlas[y:y + h, x:x + w], mask[y:y + h, x:x + w])
    items = [i for i, _ in preview.LOOKS[look]]
    parts = preview.doll_parts(manifest, items)
    for item, color in preview.LOOKS[look]:
        parts += [(p, hexc(color)) for p in manifest["items"][item]]
    scale = 248
    return preview.render_look(images, manifest, parts, size=(1000, 1080), scale=scale, top=281 / scale)


def frame(c, cells):
    S = 168
    for name, x, y in (("frame_tl", 0, 0), ("frame_tr", W - S, 0), ("frame_bl", 0, H - S), ("frame_br", W - S, H - S)):
        c.over(cells[name], x, y)
    t, b, l, r = cells["frame_t"], cells["frame_b"], cells["frame_l"], cells["frame_r"]
    for x in range(S, W - S, 64):
        c.over(t[:, :min(64, W - S - x)], x, 0)
        c.over(b[:, :min(64, W - S - x)], x, H - b.shape[0])
    for y in range(S, H - S, 64):
        c.over(l[:min(64, H - S - y)], 0, y)
        c.over(r[:min(64, H - S - y)], W - r.shape[1], y)
    for k in range(6):
        y = 205 + k * 134
        for x in (24, W - 24):
            c.centered(cells["bulb_glow"], x, y, 130, alpha=0.75)
            c.centered(cells["bulb"], x, y, 46)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--look", default="fairy")
    ap.add_argument("--category", type=int, default=5)
    ap.add_argument("--worn", type=int, default=0)
    ap.add_argument("--out", default=os.path.join(hud_art.OUT, "mock_mirror.png"))
    args = ap.parse_args()
    cells = {c.name: c.image()[0] for c in hud_art.hud_cells()}
    icons = {}
    for name, f in ui_art.ICONS.items():
        cc = ui_art.cell(name, 128)
        f(cc)
        icons[name] = cc.image()[0]
    c = Canvas(hud_art.boutique())
    doll = doll_look(args.look)
    a = doll[..., 3:]
    c.rgb[:, 460:1460] = doll[..., :3] + c.rgb[:, 460:1460] * (1 - a)
    frame(c, cells)

    cat_x, item_x = AX - 1.36 * U, AX + 1.36 * U
    ys = [AY - (0.86 - k * 0.303) * U for k in range(7)]
    for x in (cat_x, item_x):
        w = 2 * R + 34
        c.nine(cells["strip"], x - w / 2, ys[0] - R - 16, w, ys[-1] - ys[0] + 2 * R + 32, 40)
    for k, y in enumerate(ys):
        sel = k == args.category
        rr = R * (1.1 if sel else 1.0)
        if sel:
            c.centered(cells["gem_halo"], cat_x, y, rr * 2.6, tint=(1, 0.9, 0.6))
        c.centered(cells["gem_dome"], cat_x, y, rr * 2, tint=SLOT_COLORS[k])
        c.centered(cells["gem_bezel"], cat_x, y, rr * 2)
        c.centered(icons[SLOT_ICONS[k]], cat_x, y, rr * 1.05)
        c.centered(cells["gem_shine"], cat_x, y, rr * 2)
    thumbs = np.asarray(Image.open(os.path.join(hud_art.ART, "outfit_thumbs.png")).convert("RGBA"))
    tmask = np.asarray(Image.open(os.path.join(hud_art.ART, "outfit_thumbs_mask.png")))
    with open(os.path.join(hud_art.ART, "dress_ui.json"), encoding="utf-8") as f:
        thumb_rects = {t["name"]: t["rect"] for t in json.load(f)["thumbs"]}
    for k, y in enumerate(ys):
        index = k - 1
        worn = index == args.worn
        rr = R * (1.06 if worn else 1.0)
        if worn:
            c.centered(cells["cameo_worn"], item_x, y, rr * 2.4)
        c.centered(cells["cameo"], item_x, y, rr * 2)
        if index < 0:
            c.centered(icons["none"], item_x, y, rr * 1.0, tint=(0.55, 0.45, 0.62))
            continue
        item = ITEMS_BY_SLOT[args.category][index]
        tx, ty, tw, th = thumb_rects[item]
        t = preview.tint(thumbs[ty:ty + th, tx:tx + tw], tmask[ty:ty + th, tx:tx + tw], hexc("#63D6A6") if worn else hexc("#FF7EC8"))
        c.centered((np.clip(t, 0, 1) * 255).astype(np.uint8), item_x, y, rr * 1.62)
        if worn:
            c.centered(cells["star_sticker"], item_x + rr * 0.72, y - rr * 0.72, rr * 0.8)
            for j, col in enumerate(("#63D6A6", "#FF7EC8", "#B08CFF", "#6EC3FF", "#FFD23F", "#FFFFFF")):
                c.centered(cells["swatch"], item_x - 40 + j * 16, y + rr + 4, 24 if j == 0 else 18, tint=hexc(col))
    rib_y = ys[-1] + R + 52
    rw = 230
    c.over(cells["ribbon_l"], item_x - rw / 2 - 70, rib_y - 56)
    c.over(cells["ribbon_mid"], item_x - rw / 2 + 26, rib_y - 56, rw - 52, 112)
    c.over(cells["ribbon_r"], item_x + rw / 2 - 26, rib_y - 56)
    charm_names = ["charm_magic", "charm_gift", "charm_show", "charm_photo", "charm_clear"]
    for k, name in enumerate(charm_names):
        cx, cy = AX + (k - 2) * 0.42 * U, AY - 1.14 * U
        rr = R * 0.92
        for yy in range(0, int(cy - rr * 0.9), 26):
            c.over(cells["chain"], cx - 9, yy, 18, 26)
        c.centered(cells[name], cx, cy + 4, rr * 2.3)
    c.centered(cells["logo"], 196, 72, 300)
    c.centered(cells["cursor_star"], 1240, 560, 60)

    out = Image.fromarray((np.clip(c.rgb, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(out)
    f_tag = hud_art.font(22)
    for k, label in enumerate(["Magji", "Surprizë", "Sfilatë", "Foto", "Hiq"]):
        cx, cy = AX + (k - 2) * 0.42 * U, AY - 1.14 * U + R * 0.92 + 16
        tw_ = d.textlength(label, font=f_tag) + 26
        d.rounded_rectangle((cx - tw_ / 2, cy, cx + tw_ / 2, cy + 32), 12, fill=(255, 246, 234), outline=(59, 38, 71), width=2)
        d.text((cx, cy + 16), label, font=f_tag, fill=(59, 38, 71), anchor="mm")
    d.text((item_x, rib_y), SLOT_NAMES[args.category], font=hud_art.font(30), fill=(255, 255, 255), anchor="mm", stroke_width=3,
           stroke_fill=(120, 20, 70))
    out.save(args.out)
    print(args.out)


if __name__ == "__main__":
    main()
