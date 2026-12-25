"""Dueli!'s faces (2026-12-23): plain and friendly, all alike: two dark oval eyes with a light in them, short brows of the hair's colour, one line of
a mouth, a little colour on the cheeks. Drawn with Boks!'s strokes (tools/ring/faces.py). A row a person (art/blade/people.py PEOPLE),
the columns: looking, blinking, hurt, glad; two rows are left free for new ones. The picture can be painted over by hand.

python tools/blade/faces.py [--preview]   ->  Assets/Games/Blade/Art/blade_faces.png
"""
import importlib.util
import os
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("ring_faces", os.path.join(HERE, "..", "ring", "faces.py"))
rf = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rf)
ART = os.path.join(rf.REPO, "unity", "MoveItGames", "Assets", "Games", "Blade", "Art")

BLACK, BROWN, LIGHT, BLOND, RED = (42, 32, 32), (84, 52, 36), (140, 92, 48), (190, 142, 70), (146, 66, 34)
BASE = dict(white=False, eye_x=0.070, eye_y=0.004, eye_w=0.030, eye_h=0.036, lash=0.0105, lid=2.0, brow=0.013, brow_l=0.058, brow_y=0.078, brow_tilt=-0.006, brow_drop=0.004, mouth_y=-0.112, mouth_w=0.034, mouth_bend=0.013,
            mouth_t=0.0095, mouth_c=(120, 58, 50), blush=(242, 124, 112))
GIRL = dict(eye_h=0.038, brow=0.010, brow_y=0.082)
PEOPLE = [("You", dict(brow_c=BROWN)), ("You2", dict(brow_c=BROWN, **GIRL)), ("Ari", dict(brow_c=BLOND)), ("Bora", dict(brow_c=BROWN, **GIRL)), ("Niko", dict(brow_c=BLACK, brow=0.016)), ("Lea", dict(brow_c=RED, **GIRL)),
          ("Tomi", dict(brow_c=BLACK, brow=0.015)), ("Dea", dict(brow_c=BLACK, **GIRL)), ("Maks", dict(brow_c=LIGHT, brow=0.017, brow_tilt=0.008)), ("Judge", dict(brow_c=BROWN))]
TILE, ROWS = 256, 12


def face(who, look):
    f = dict(BASE)
    f.update(who)
    if look == rf.LOOK:         # (no lash line over a plain eye)
        f["lash"] = 0.0
    return rf.face(f, look)


def main():
    os.makedirs(ART, exist_ok=True)
    sheet = Image.new("RGBA", (TILE * 4, TILE * ROWS))
    for r, (_, who) in enumerate(PEOPLE):
        for c in range(4):
            sheet.paste(face(who, c), (c * TILE, r * TILE))
    sheet.save(os.path.join(ART, "blade_faces.png"))
    if "--preview" in sys.argv:
        out = os.path.join(HERE, "out")
        os.makedirs(out, exist_ok=True)
        back = Image.new("RGBA", (TILE * 4, TILE * 4), (240, 190, 156, 255))
        back.alpha_composite(sheet.crop((0, 0, TILE * 4, TILE * 4)))
        back.convert("RGB").save(os.path.join(out, "faces.png"))


if __name__ == "__main__":
    main()
