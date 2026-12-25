"""The small pictures of the developer's shelf: cut out of the games' own test pictures (unity/captures) -> Assets/Shell/Art/home_shelf.png (4 x 2 places, the last two free). Its corners are round."""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
C = os.path.join(REPO, "unity", "captures")
W, H, S = 440, 272, 4
# in HomeGames.Shelf's order: the picture, and the middle and width of what is shown (in parts of it)
FROM = [("zana/5_great_Night.png", 0.5, 0.52, 0.9), ("voyage_run.png", 0.5, 0.52, 0.8), ("kart_racing.png", 0.5, 0.50, 0.50), ("sports_sprint_running.png", 0.56, 0.46, 0.50),
        ("home/bowling.png", 0.5, 0.47, 0.36), ("boxing_stage0_fight.png", 0.5, 0.52, 0.62), ("sword_duel.png", 0.5, 0.60, 0.56)]


def main():
    o = Image.new("RGBA", (W * 4, H * 2), (255, 255, 255, 0))
    m = Image.new("L", (W * S, H * S), 0)
    ImageDraw.Draw(m).rounded_rectangle([3 * S, 3 * S, (W - 3) * S, (H - 3) * S], 27 * S, fill=255)
    m = m.resize((W, H), Image.LANCZOS)
    for i, (f, x, y, k) in enumerate(FROM):
        p = os.path.join(C, f)
        if not os.path.exists(p):
            print("missing", f)
            im = Image.new("RGB", (W, H), (60, 90, 170))
        else:
            a = Image.open(p).convert("RGB")
            w = a.width * k
            h = w * H / W
            if h > a.height:
                w, h = a.height * W / H, a.height
            x0, y0 = min(max(0, a.width * x - w / 2), a.width - w), min(max(0, a.height * y - h / 2), a.height - h)
            im = a.crop((round(x0), round(y0), round(x0 + w), round(y0 + h))).resize((W, H), Image.LANCZOS)
        cell = im.convert("RGBA")
        cell.putalpha(m)
        q = np.asarray(cell).copy()
        q[..., :3] = np.asarray(im)
        o.paste(Image.fromarray(q, "RGBA"), (i % 4 * W, i // 4 * H))
    o.save(os.path.join(REPO, "unity", "MoveItGames", "Assets", "Shell", "Art", "home_shelf.png"))
    if "--preview" in sys.argv:
        b = Image.new("RGB", o.size, (255, 253, 247)); b.paste(o, (0, 0), o); b.save(os.path.join(HERE, "out", "shelf.png"))


main()
