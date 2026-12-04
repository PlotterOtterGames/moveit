"""Shpata!'s crowds as code (the console polish of 2026-11-25): the people watching the duels drawn from the chibi kit
(art/chibi: the fighters' own look) in clothes of the place, instead of Sporte!'s athletes in T-shirts:

    lake     the village: tunics and aprons, straw hats and headscarves, a guard or two in helmets
    ship     the pirates' crew: striped shirts, bandanas, tricorns, eye patches, red beards, a few coats
    castle   the castle's folk at night: knights in helmets on the walls, hooded townsfolk, a lady, a lord

    blender --background --factory-startup --python art/sword/crowd.py [-- --preview]

Each place's atlas is Sporte!'s layout (Tundu/Crowd reads it): 8 x 4 cells of 128 x 176, person i at (i % 8, i // 8)
clapping, the same person two rows down cheering (fists pumped beside the head: a chibi's arms are shorter than its head
is tall, straight up they'd hide behind it). The cell shows the quad Fans draws a seat: 1.05 x 1.45 m, its bottom
0.27 m under the seat (the hips). Written to unity/MoveItGames/Assets/Games/Sword/Resources/sword_crowd_<place>.png.
"""

import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "tools"))
sys.path.insert(0, os.path.join(HERE, "..", "chibi"))

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import chibi  # noqa: E402
import kit  # noqa: E402   (the chibi kit: recolour, regions)
import tundu_art as ta  # noqa: E402

REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(REPO, "unity", "MoveItGames", "Assets", "Games", "Sword", "Resources")
CELL_W, CELL_H = 128, 176
QUAD_H, BELOW = 1.45, 0.27
HIPS = 0.47

SKIN = ["#F7D5B8", "#F2C6A0", "#E8B48F", "#C98E66", "#8D5B3E", "#F7D5B8", "#E8B48F", "#F2C6A0"]


def person(style=None, hat_piece=None, top_piece="Robe", ears=None, acc=None, **colours):
    """A person: their hairstyle, hat and top (pieces), a beard (ears) or an eye patch (acc), their colours by region."""
    return {"hair": style, "hat": hat_piece, "top": top_piece, "ears": ears, "acc": acc, "colours": colours}


# the village by the lake: tunics (the robe, short), aprons, straw hats (the bucket hat in straw), headscarves (the
# bandana), long hair and buns, two guards
LAKE = [
    person("Short", "Bucket", "Robe", hair="#6B3D22", hat="#E8C878", hat_accent="#B8863E", top="#7A9A4E", top_accent="#E8D8B0", top_trim="#5A3420"),
    person("Long", None, "Robe", hair="#3A2416", top="#C0504A", top_accent="#F2E6CC", top_trim="#7A3A2A"),
    person("Spiky", None, "Jacket", hair="#2A1A12", top="#5A7AB0", top_accent="#E8D8B0", top_trim="#3A4A6A"),
    person("Buns", None, "Robe", hair="#8A4A26", hair_accent="#E8D8B0", top="#E8C060", top_accent="#FFF6E0", top_trim="#A07A30"),
    person(None, "KnightHelm", "Armor", hair="#2E6FE8", hat="#B9BDCC", hat_accent="#8C98AE", top="#2E6FE8", top_accent="#C9D3E2", top_trim="#FFC93C"),
    person("Short", "Bandana", "Robe", hair="#3A2416", hat="#C0392B", hat_accent="#F4F2F8", top="#9A6A4A", top_accent="#E8D8B0", top_trim="#5A3420"),
    person("Pony", None, "Robe", hair="#E0B060", hair_accent="#C0392B", top="#6A9AC8", top_accent="#F4F2F8", top_trim="#3A5A8A"),
    person("Fluffy", "Bucket", "Jacket", hair="#4A2E1E", hat="#D8B868", hat_accent="#9A6A2A", top="#8A5A3A", top_accent="#E8D8B0", top_trim="#5A3420"),
    person("Shaggy", None, "Robe", ears="Beard", hair="#9A9AA8", ears_inner="#8A8A98", top="#6A5A8A", top_accent="#E8D8B0", top_trim="#4A3A6A"),
    person("Long", None, "Robe", hair="#2A1A12", top="#4E8A5A", top_accent="#F2E6CC", top_trim="#2E5A3A"),
    person("Short", "Bucket", "Robe", hair="#E0B060", hat="#E8C878", hat_accent="#B8863E", top="#C07A3A", top_accent="#F2E6CC", top_trim="#7A4A22"),
    person("Buns", "Bandana", "Robe", hair="#2A1A12", hat="#5A7AB0", hat_accent="#F4F2F8", top="#B05A7A", top_accent="#F2E6CC", top_trim="#6A2A4A"),
    person(None, "KnightHelm", "Armor", hair="#E8403A", hat="#B9BDCC", hat_accent="#FFC93C", top="#E8403A", top_accent="#C9D3E2", top_trim="#FFC93C"),
    person("Spiky", None, "Robe", hair="#8A4A26", top="#5A8A3A", top_accent="#E8D8B0", top_trim="#3A5A22"),
    person("Pony", "Bandana", "Robe", hair="#3A2416", hat="#E8C060", hat_accent="#FFFFFF", top="#7A6AB0", top_accent="#F2E6CC", top_trim="#4A3A7A"),
    person("Fluffy", None, "Jacket", hair="#C07A3A", top="#3A7A8A", top_accent="#E8D8B0", top_trim="#22505A"),
]

# the pirates' crew: striped shirts (the checkered top in stripes), bandanas, tricorns, an eye patch or a red beard
SHIP = [
    person("Shaggy", "Bandana", "Checkered", hair="#2A1A12", hat="#E8403A", hat_accent="#F4F2F8", top="#F4F2F8", top_accent="#2E4A8A", top_trim="#2E4A8A"),
    person("Short", "PirateHat", "Jacket", acc="EyePatch", hair="#3A2416", hat="#1E1A2C", hat_accent="#FFC93C", top="#8A2A2A", top_accent="#FFC93C", top_trim="#F4F2F8", acc_c="#1E1A2C"),
    person("Spiky", "Bandana", "Checkered", ears="Beard", hair="#C0392B", hat="#2E6FE8", hat_accent="#F4F2F8", top="#F4F2F8", top_accent="#C0392B", top_trim="#C0392B"),
    person("Long", None, "Jacket", hair="#2A1A12", hair_accent="#C0392B", top="#2E4A8A", top_accent="#FFC93C", top_trim="#F4F2F8"),
    person("Shaggy", "PirateHat", "Checkered", hair="#6B3D22", hat="#3A2A22", hat_accent="#C0392B", top="#F4F2F8", top_accent="#1E1A2C", top_trim="#1E1A2C"),
    person("Short", "Bandana", "Robe", acc="EyePatch", hair="#1E1410", hat="#FFC93C", hat_accent="#C0392B", top="#5A3A2A", top_accent="#E8D8B0", top_trim="#3A2418", acc_c="#1E1A2C"),
    person("Pony", None, "Checkered", hair="#C07A3A", hair_accent="#2E4A8A", top="#F4F2F8", top_accent="#2E6FE8", top_trim="#2E6FE8"),
    person("Fluffy", "Bandana", "Jacket", ears="Beard", hair="#1E1410", hat="#7A4FB5", hat_accent="#FFC93C", top="#1E1A2C", top_accent="#FFC93C", top_trim="#C0392B"),
    person("Spiky", None, "Checkered", hair="#E0B060", top="#F4F2F8", top_accent="#C0392B", top_trim="#C0392B"),
    person("Short", "PirateHat", "Jacket", hair="#2A1A12", hat="#1E1A2C", hat_accent="#F4F2F8", top="#2A5A3A", top_accent="#FFC93C", top_trim="#F4F2F8"),
    person("Shaggy", "Bandana", "Checkered", acc="EyePatch", hair="#8A4A26", hat="#1E1A2C", hat_accent="#F4F2F8", top="#F4F2F8", top_accent="#2E4A8A", top_trim="#2E4A8A", acc_c="#1E1A2C"),
    person("Buns", None, "Robe", hair="#2A1A12", hair_accent="#E8403A", top="#C0504A", top_accent="#F2E6CC", top_trim="#7A2A2A"),
    person("Fluffy", "Bandana", "Checkered", hair="#3A2416", hat="#3E9A4E", hat_accent="#FFC93C", top="#F4F2F8", top_accent="#3E9A4E", top_trim="#3E9A4E"),
    person("Short", "PirateHat", "Robe", ears="Beard", hair="#C0392B", hat="#1E1A2C", hat_accent="#FFC93C", top="#7A2A2A", top_accent="#E8D8B0", top_trim="#4A1A1A"),
    person("Long", None, "Checkered", hair="#6B3D22", top="#F4F2F8", top_accent="#7A4FB5", top_trim="#7A4FB5"),
    person("Spiky", "Bandana", "Jacket", hair="#1E1410", hat="#C0392B", hat_accent="#1E1A2C", top="#3A2A22", top_accent="#C0392B", top_trim="#E8D8B0"),
]

# the castle's folk at night: knights on the walls, hooded townsfolk (the hoodie's hood, up), a lady with a tiara, a lord
CASTLE = [
    person(None, "KnightHelm", "Armor", hair="#7B4FB5", hat="#B9BDCC", hat_accent="#FFC93C", top="#5A3E8C", top_accent="#C9D3E2", top_trim="#FFC93C"),
    person("Short", None, "Hoodie", hair="#3A2416", top="#5A4A3A", top_accent="#3A2E24", top_trim="#8A7A5A"),
    person(None, "KnightHelm", "Armor", hair="#B23A3A", hat="#9FAAC0", hat_accent="#56607A", top="#B23A3A", top_accent="#9FAAC0", top_trim="#FFC93C"),
    person("Long", "Tiara", "Robe", hair="#2A1A12", hair_accent="#7B4FB5", hat="#FFC93C", hat_accent="#E8403A", top="#7B4FB5", top_accent="#FFC93C", top_trim="#F4F2F8"),
    person("Shaggy", None, "Robe", ears="Beard", hair="#9A9AA8", ears_inner="#8A8A98", top="#3A4A7A", top_accent="#E8D8B0", top_trim="#2A3A5A"),
    person(None, "KnightHelm", "Armor", hair="#2E6FE8", hat="#B9BDCC", hat_accent="#8C98AE", top="#2E4A8A", top_accent="#C9D3E2", top_trim="#C9D3E2"),
    person("Spiky", "Crown", "Robe", hair="#6B3D22", hat="#FFC93C", hat_accent="#E8403A", top="#B23A3A", top_accent="#FFC93C", top_trim="#F4F2F8"),
    person("Buns", None, "Hoodie", hair="#2A1A12", top="#4A5A3A", top_accent="#2E3A24", top_trim="#8A9A6A"),
    person(None, "KnightHelm", "Armor", hair="#FFC93C", hat="#C9D3E2", hat_accent="#FFC93C", top="#3E7A4E", top_accent="#C9D3E2", top_trim="#FFC93C"),
    person("Fluffy", None, "Robe", hair="#E0B060", top="#8A3A5A", top_accent="#F2E6CC", top_trim="#5A2A3A"),
    person("Short", None, "Hoodie", hair="#1E1410", top="#3A3A5A", top_accent="#24243A", top_trim="#6A6A8A"),
    person("Pony", None, "Robe", hair="#8A4A26", hair_accent="#FFC93C", top="#2E6A8A", top_accent="#F2E6CC", top_trim="#1E4A6A"),
    person(None, "KnightHelm", "Armor", hair="#E8403A", hat="#9FAAC0", hat_accent="#FFC93C", top="#56607A", top_accent="#9FAAC0", top_trim="#3A3E5C"),
    person("Long", None, "Hoodie", hair="#3A2416", top="#6A3A2A", top_accent="#4A2418", top_trim="#9A6A4A"),
    person("Spiky", None, "Jacket", hair="#2A1A12", top="#2A2A3A", top_accent="#FFC93C", top_trim="#B23A3A"),
    person("Buns", "Tiara", "Robe", hair="#C07A3A", hair_accent="#31C6F4", hat="#C9D3E2", hat_accent="#31C6F4", top="#31A6C4", top_accent="#F4F2F8", top_trim="#C9D3E2"),
]

PLACES = {"lake": LAKE, "ship": SHIP, "castle": CASTLE}
SIT_ON_HAT = ("Crown", "Tiara", "Headband")


def pieces_of(p, cheer):
    names = ["Head", "Body", "EyesHappy" if cheer else "Eyes", "MouthOpen" if cheer else "Mouth", "Pants", "HighTops"]
    hair, hat = p["hair"], p["hat"]
    if hair:
        h = f"Hair_{hair}"
        if hat and hat not in SIT_ON_HAT and hair not in ("Long", "Pony"):
            h += "_Hat"
        names.append(h)
    for k in ("hat", "top", "ears", "acc"):
        if p[k]:
            names.append(p[k])
    return names


def colours_of(p, i):
    c = dict(p["colours"])
    c.setdefault("skin", SKIN[i % len(SKIN)])
    if "acc_c" in c:
        c["acc"] = c.pop("acc_c")
    c.setdefault("bottom", "#4A3A2A")
    c.setdefault("bottom_accent", "#4A3A2A")
    c.setdefault("shoes", "#5A3420")
    c.setdefault("shoes_accent", "#3A2418")
    if p["ears"] == "Beard":
        # a beard in the hair's colour (its inside a shade darker)
        c.setdefault("ears", c.get("hair", "#6B3D22"))
        c.setdefault("ears_inner", c["ears"])
    if p["top"] == "Robe":
        # the robe is the wizard's: its stars in the robe's own colour make it a plain tunic
        c["top_accent"] = c.get("top", "#8A6A4A")
    return c


def aim(arm, name, direction):
    """Points pose bone `name` along `direction` (armature space), keeping its roll near its rest's."""
    pb = arm.pose.bones[name]
    bpy.context.view_layer.update()
    head = (arm.matrix_world.inverted() @ (arm.matrix_world @ pb.head)) if False else pb.head.copy()
    y = Vector(direction).normalized()
    x = pb.bone.matrix_local.to_3x3() @ Vector((1, 0, 0))
    z = x.cross(y)
    if z.length < 1e-4:
        z = Vector((0, -1, 0)).cross(y)
    z.normalize()
    x = y.cross(z).normalized()
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = head
    pb.matrix = m
    bpy.context.view_layer.update()


def pose(arm, cheer, i):
    """Clapping (the hands together before the chest) or cheering (the fists pumped beside the head, out and forward);
    a little difference person to person."""
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    lean = ((i * 37) % 7 - 3) * 0.04
    for side, n in ((1, "L"), (-1, "R")):
        if cheer:
            up = 0.55 + 0.25 * (((i + (1 if side > 0 else 0)) * 13) % 5) / 4.0
            aim(arm, f"UpperArm.{n}", (side * 0.92, -0.35, up))
            aim(arm, f"Forearm.{n}", (side * 0.25, -0.4, 1.0))
        else:
            aim(arm, f"UpperArm.{n}", (side * 0.38, -0.75, -0.5 + lean))
            aim(arm, f"Forearm.{n}", (-side * 0.9, -0.45, 0.25))
    head = arm.pose.bones.get("Head")
    if head is not None:
        head.rotation_mode = "XYZ"
        head.rotation_euler = (math.radians(-6 if cheer else 4), 0.0, math.radians(((i * 29) % 9 - 4) * 2.5))
    bpy.context.view_layer.update()


def setup_render():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = CELL_W * 2, CELL_H * 2
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    cam = bpy.data.objects.get("CrowdCam") or bpy.data.objects.new("CrowdCam", bpy.data.cameras.new("CrowdCam"))
    if cam.name not in scene.collection.objects:
        scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = QUAD_H
    cam.data.sensor_fit = "VERTICAL"
    cam.location = Vector((0, -6, HIPS - BELOW + QUAD_H / 2))
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.camera = cam
    for name, rot, energy, colour in (("CrowdKey", (55, 0, -25), 3.0, (1.0, 0.97, 0.92)), ("CrowdFill", (70, 0, 160), 1.1, (0.85, 0.9, 1.0)),
                                      ("CrowdRim", (60, 0, 175), 1.4, (1.0, 1.0, 1.0))):
        light = bpy.data.objects.get(name) or bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
        if light.name not in scene.collection.objects:
            scene.collection.objects.link(light)
        light.rotation_euler = [math.radians(a) for a in rot]
        light.data.energy = energy
        light.data.color = colour
    world = scene.world or bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.62, 0.68, 0.85, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.8


def render_place(place, people, arm, tmp):
    from PIL import Image  # noqa: F401  (Blender's Python may not have PIL: compose with bpy's images instead)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    print("[crowd] chibis", chibi.build())
    arm = bpy.data.objects["ChibiRig"]
    pieces = {o.name: o for o in chibi.pieces()}
    setup_render()
    os.makedirs(OUT, exist_ok=True)
    tmp = os.path.join(HERE, "previews", "crowd")
    os.makedirs(tmp, exist_ok=True)
    for place, people in PLACES.items():
        atlas = bpy.data.images.new(f"atlas_{place}", CELL_W * 8, CELL_H * 4, alpha=True)
        buf = [0.0] * (CELL_W * 8 * CELL_H * 4 * 4)
        for cheer in (False, True):
            for i, p in enumerate(people):
                want = set(pieces_of(p, cheer))
                missing = [n for n in want if n not in pieces]
                if missing:
                    print("[crowd] missing pieces", place, i, missing)
                colours = colours_of(p, i)
                for name, o in pieces.items():
                    show = name in want
                    o.hide_render = not show
                    if show:
                        kit.recolour(o, colours)
                pose(arm, cheer, i)
                path = os.path.join(tmp, f"{place}_{'cheer' if cheer else 'clap'}_{i:02d}.png")
                bpy.context.scene.render.filepath = path
                bpy.ops.render.render(write_still=True)
                img = bpy.data.images.load(path)
                img.scale(CELL_W, CELL_H)
                px = list(img.pixels)
                bpy.data.images.remove(img)
                col, row = i % 8, i // 8 + (2 if cheer else 0)
                # Blender's pixels run from the bottom row up; the atlas's row 0 is its top
                for y in range(CELL_H):
                    dst_y = (CELL_H * 4 - 1) - (row * CELL_H + (CELL_H - 1 - y))
                    src = y * CELL_W * 4
                    dst = (dst_y * CELL_W * 8 + col * CELL_W) * 4
                    buf[dst:dst + CELL_W * 4] = px[src:src + CELL_W * 4]
        atlas.pixels = buf
        out = os.path.join(OUT, f"sword_crowd_{place}.png")
        atlas.filepath_raw = out
        atlas.file_format = "PNG"
        atlas.save()
        print("[crowd] wrote", out)
    for o in pieces.values():
        o.hide_render = False


if __name__ == "__main__":
    main()
