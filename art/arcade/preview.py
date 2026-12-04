"""Lunapark!'s art: the occlusion bake, the previews (art/arcade/previews/, gitignored) and the export."""

import json
import math
import os

import bpy

from common import C, FastBuild, U, UNITY_ART, ball, box, egg, finish, kit, objects, ta

PREVIEWS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "previews")


def all_objects():
    return objects("ArcadeFair") + objects("ArcadeItems")


def bake():
    """Each piece's occlusion on its own: the stalls and props on the ground, the things in the air (the wheel's rim,
    cabins, items) without one."""
    objs = [o for o in all_objects() if not o.get("sky") and o.name != "Muri_Pool"]
    floating = [o for o in objs if o.get("floating")]
    grounded = [o for o in objs if o not in floating]
    return kit.bake_ao(grounded, samples=16) + kit.bake_ao(floating, samples=16, ground=False)


def export():
    # merged into the manifest: a build of only the fair (or only the items) keeps the other's entry
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "arcade.json")
    try:
        with open(path, encoding="utf-8") as f:
            manifest = json.load(f)
    except (OSError, ValueError):
        manifest = {}
    out = {}
    for coll, file in (("ArcadeFair", "Lunapark.fbx"), ("ArcadeItems", "LunaparkItems.fbx")):
        objs = objects(coll)
        if not objs:
            continue
        for o in objs:
            o.location = (0, 0, 0)
            o.hide_render = False
            o.hide_set(False)
        kit.export_fbx(objs, os.path.join(UNITY_ART, file))
        out[file] = {o.name: {"tris": ta.tri_count(o), "verts": len(o.data.vertices)} for o in objs}
    manifest.update(out)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=1)
    return {k: sum(v["tris"] for v in d.values()) for k, d in out.items()}


# ------------------------------------------------------------------------------------------------- previews

def stand_in(coll, name, at, facing=-1, colour="coral"):
    """A chibi-sized figure to judge the scale (1.52 m, a big head): at = its feet (Unity), facing -1 = the camera."""
    x, y, z = at
    B = FastBuild(name)
    B.add(egg((x, y + 0.25, z), (0.16, 0.25, 0.12)), C["navy"])
    B.add(egg((x, y + 0.62, z), (0.2, 0.2, 0.15)), C[colour])
    B.add(egg((x, y + 1.15, z), (0.37, 0.36, 0.34), segs=18, rings=12), "#FFD9C2")
    B.add(egg((x, y + 1.32, z), (0.38, 0.18, 0.35), segs=18, rings=8), C[colour])
    for s in (-1, 1):
        B.add(ball((x + s * 0.13, y + 1.15, z + facing * 0.32), 0.05), C["black"])
        B.add(ball((x + s * 0.32, y + 0.55, z + facing * 0.05), 0.07), "#FFD9C2")
    return finish(B, coll)


def shots():
    import fair
    b = dict(fair.BOOTHS)
    d = fair.DECK_H
    out = {
        "hub": ((-3.0, 2.7, -10.5), (-3.0, 2.8, 2.0), 52.0),
        "hub_wide": ((3.0, 8.0, -28.0), (3.0, 4.5, 8.0), 50.0),
        "hub_right": ((15.0, 2.7, -10.5), (16.0, 2.8, 2.0), 52.0),
    }
    for name in ("Godit", "Fruta", "Kap", "Zogu", "Prizes"):
        cx = b[name]
        out[name.lower()] = ((cx, 1.75, -4.2), (cx, 1.15, 1.0), 42.0)
    out["muri"] = ((b["Muri"], 2.5, -6.2), (b["Muri"], 1.25, 2.0), 46.0)
    out["koshi"] = ((b["Koshi"], 2.15, -3.4), (b["Koshi"], 1.55, 2.6), 46.0)
    return out


def render_all(only=None):
    import fair
    coll = bpy.data.collections.get("ArcadePreview") or ta.collection("ArcadePreview")
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    b = dict(fair.BOOTHS)
    figures = []
    for name in ("Godit", "Fruta", "Kap", "Zogu", "Prizes"):
        figures.append(stand_in(coll, f"Stand_{name}", (b[name], fair.DECK_H, 0.6)))
    figures.append(stand_in(coll, "Stand_Muri", (b["Muri"], fair.DECK_H, 0.45)))
    figures.append(stand_in(coll, "Stand_Koshi", (b["Koshi"], 0.0, -0.4), facing=1))
    kit.sun(rotation_deg=(55, 0, 200), energy=2.2, colour=(0.85, 0.8, 1.0))
    kit.world_colour(C["night"])
    # the wheel's rim and the carousel where the game puts them (their pivots are at the origin)
    placed = {}
    items = set(objects("ArcadeItems"))
    for o in all_objects():
        if o.name == "Wheel_Rim":
            placed[o] = o.location.copy()
            o.location = U(*fair.WHEEL_HUB)
        elif o.name == "Carousel_Ride":
            placed[o] = o.location.copy()
            o.location = U(*fair.CAROUSEL)
        elif o.name == "Wheel_Cabin" or o in items:
            # (the games' things sit at the origin: the fair's shots leave them out)
            placed[o] = o.location.copy()
            o.hide_render = True
    paths = []
    for name, (cam, look, fov) in shots().items():
        if only and name not in only:
            continue
        kit.camera("ArcadeCam", U(*cam), U(*look), fov_v_deg=fov, clip=900.0)
        paths.append(kit.render(os.path.join(PREVIEWS, f"fair_{name}.png"), res=(1280, 720)))
    for o, loc in placed.items():
        o.location = loc
        o.hide_render = False
    if (not only or "items" in only) and bpy.data.collections.get("ArcadeItems"):
        import items
        paths += items.preview()
    for f in figures:
        bpy.data.objects.remove(f, do_unlink=True)
    return paths
