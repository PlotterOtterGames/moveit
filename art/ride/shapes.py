"""The shapes one makes at the ride's yellow boards (2026-12-25). The table is here; from it come the holes in the boards (cut round the riders themselves, posed on their bones) and
Scripts/RideShapes.cs, so what one has to do, what is cut out and what the rules want is one thing.

    art/ride/run.sh --shapes                                             the riders' outlines (Blender, seconds)
    motion-service-py/.venv/Scripts/python art/ride/shapes.py           from them shapes.json and RideShapes.cs
    art/ride/run.sh --things                                             the boards, with the other things, into the game"""
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
# an arm: (upper, lower) degrees over straight out to the side; first the one on the left of the picture. In this order they come as the rides go on
SHAPES = [
    ("Up", (52, 52), (52, 52)),
    ("Wide", (0, 0), (0, 0)),
    ("SlashRight", (-42, -42), (48, 48)), ("SlashLeft", (48, 48), (-42, -42)),
    ("Low", (-40, -40), (-40, -40)),
    ("SignRight", (0, 0), (60, 60)), ("SignLeft", (60, 60), (0, 0)),
    ("Strong", (6, 84), (6, 84)),
    ("CactusRight", (6, -78), (6, 84)), ("CactusLeft", (6, 84), (6, -78)),
]
DOTS, WIDE, HIGH = 200, 3.6, 3.6            # the outlines' pictures: dots a metre, metres (the seat's middle, the rails at the lower edge)
SEAT, HALF, LOW, TOP = 0.76, 1.80, 1.00, 2.52           # half a board: where its rider stands, how far out, from where, how high
MARGIN = 0.065


def pictures():
    """In Blender: each shape from behind as a black picture on nothing."""
    import bpy
    import kit
    import people
    from mathutils import Matrix
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "BLENDER_WORKBENCH"
    s.render.film_transparent = True
    s.render.resolution_x, s.render.resolution_y = int(WIDE * DOTS), int(HIGH * DOTS)
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    s.collection.objects.link(cam)
    cam.data.type, cam.data.ortho_scale = "ORTHO", WIDE
    cam.location = (0, -10, HIGH / 2)
    cam.rotation_euler = (math.pi / 2, 0, 0)
    s.camera = cam
    kid = people.Kid("You", 0)
    away = Matrix.Translation((0, 0, kit.FLOOR)) @ Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(kit.RIDER, 4)
    for name, left, right in SHAPES:
        # (from behind, their left arm is on the left; Posed takes directions as seen from in front)
        kid.stand(Matrix.Identity(4))
        for side, x, (a, b) in (("L", 1, left), ("R", -1, right)):
            kid.arm(side, (x * math.cos(math.radians(a)), math.sin(math.radians(a)), 0.02), (x * math.cos(math.radians(b)), math.sin(math.radians(b)), 0.02))
        kid.stand(away)
        s.render.filepath = os.path.join(kit.OUT, f"shape_{name}.png")
        bpy.ops.render.render(write_still=True)
    for o in kid.new:
        o.hide_render = True
    d = people.Dino("Cheer", 12)
    d.aim("UpperArm.L", (0.55, 0.80, 0.25)); d.aim("Hand.L", (0.35, 1.0, 0.25)); d.aim("UpperArm.R", (-0.55, 0.80, 0.25)); d.aim("Hand.R", (-0.35, 1.0, 0.25))
    d.stand(Matrix.Translation((0, 0, kit.FLOOR + 0.10)) @ Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(0.70, 4))
    s.render.filepath = os.path.join(kit.OUT, "shape_Dino.png")
    bpy.ops.render.render(write_still=True)
    print("NOTE outlines in", kit.OUT)


def boards():
    """On the PC: the outline of every half board with its hole, in metres (x from the ride's middle, y over the rails)."""
    import cv2
    import numpy as np
    out = {}
    n = lambda m: int(round(m * DOTS))
    W, H = n(HALF + 0.3), n(HIGH)
    X = lambda x: n(x + 0.1)
    for name in [s[0] for s in SHAPES] + ["Dino"]:
        im = cv2.imread(os.path.join(HERE, "out", f"shape_{name}.png"), cv2.IMREAD_UNCHANGED)[:, :, 3]
        for side in (("R",) if name == "Dino" else ("L", "R")):
            q = im[:, ::-1] if side == "L" else im          # (a left half is made as a right one and turned over)
            body = np.zeros((H, W), np.uint8)
            x0 = X(SEAT) - q.shape[1] // 2
            a, b = max(0, x0), min(W, x0 + q.shape[1])
            body[:, a:b] = q[:, a - x0:b - x0]
            body = cv2.dilate((body > 90).astype(np.uint8) * 255, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * n(MARGIN) + 1,) * 2))
            body = cv2.morphologyEx(body, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * n(0.05) + 1,) * 2))
            cs, _ = cv2.findContours(body, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
            body[:] = 0
            cv2.drawContours(body, [max(cs, key=cv2.contourArea)], -1, 255, -1)
            y1 = H - n(LOW)
            cols = np.nonzero(body[y1 - 3])[0]
            if len(cols):       # (at the lower edge it is open)
                body[y1 - 3:, cols.min():cols.max() + 1] = 255
            board = np.zeros((H, W), np.uint8)
            r = n(0.42)
            top, right = H - n(TOP), X(HALF)
            cv2.rectangle(board, (X(0), top), (right - r, y1), 255, -1)
            cv2.rectangle(board, (X(0), top + r), (right, y1), 255, -1)
            cv2.circle(board, (right - r, top + r), r, 255, -1)
            keep = board.copy()
            board[body > 0] = 0
            board[:, X(0):X(0.06)] = keep[:, X(0):X(0.06)]      # (the two halves meet in a strip that is always there)
            board = cv2.GaussianBlur(board, (0, 0), 3.0)
            board = ((board > 127) * 255).astype(np.uint8)
            board[:, :X(0)] = 0
            cs, _ = cv2.findContours(board, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
            polys = []
            for c in cs:
                if cv2.contourArea(c) < n(0.12) ** 2:
                    continue
                c = cv2.approxPolyDP(c, 1.3, True)[:, 0, :].astype(float)
                polys.append([[round((x - 0.1 * DOTS) / DOTS * (-1 if side == "L" else 1), 4), round((H - y) / DOTS, 4)] for x, y in c])
            out[f"{name}{side}"] = polys
            print(name, side, [len(p) for p in polys])
    json.dump(out, open(os.path.join(HERE, "shapes.json"), "w"))
    rows = "\n".join(f'            new RideShape("{n_}", {l[0]}f, {l[1]}f, {r[0]}f, {r[1]}f),' for n_, l, r in SHAPES)
    cs = f"""// Written by art/ride/shapes.py: don't edit.
namespace MoveIt.Games.Arcade
{{
    /// <summary>A shape one makes at a yellow board: both arms, each its upper and its lower half, in degrees over straight out to the side; L is the one on the left of the screen.</summary>
    public readonly struct RideShape
    {{
        public readonly string Name;
        public readonly float UpperL, LowerL, UpperR, LowerR;
        public RideShape(string name, float upperL, float lowerL, float upperR, float lowerR) {{ Name = name; UpperL = upperL; LowerL = lowerL; UpperR = upperR; LowerR = lowerR; }}
        /// <summary>The arms are straight: only where the hands are counts.</summary>
        public bool Straight => UpperL == LowerL && UpperR == LowerR;

        /// <summary>In the order one meets them as the rides go on.</summary>
        public static readonly RideShape[] All =
        {{
{rows}
        }};
    }}
}}
"""
    p = os.path.join(HERE, "..", "..", "unity", "MoveItGames", "Assets", "Games", "Arcade", "Scripts", "RideShapes.cs")
    open(p, "w", encoding="utf-8", newline="\n").write(cs)
    sheet = np.full((3 * 370, 7 * 300, 3), 40, np.uint8)
    for i, (k, polys) in enumerate(out.items()):
        ox, oy = (i % 7) * 300 + 150 + (110 if k.endswith("L") else -110), (i // 7) * 370 + 340
        for p in polys:
            cv2.fillPoly(sheet, [np.array([[ox + x * 90, oy - y * 90] for x, y in p], np.int32)], (60, 200, 255), cv2.LINE_AA)
        cv2.putText(sheet, k, ((i % 7) * 300 + 10, (i // 7) * 370 + 24), 0, 0.6, (255, 255, 255), 1)
    cv2.imwrite(os.path.join(HERE, "previews", "shapes.png"), sheet)


if __name__ == "__main__":
    boards()
