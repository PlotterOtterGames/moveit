"""Builds Sporte!'s athletes headless:

    blender --background --python art/sports/build.py -- [--ao] [--preview] [--anim] [--export] [--save] [--low]

--ao bakes ambient occlusion (Cycles, a minute or two), --anim keys every clip, --export writes Athlete.fbx and
athlete.json into Assets/Games/Sports/Art, --save keeps art/sports/athletes.blend, --preview renders line-ups.
--low builds every piece at athlete.LOW_DETAIL (about a fifth of the triangles, the same pieces, rig, bone names and
regions): --export then writes Athlete_Low.fbx (no clips: the game plays Athlete.fbx's on the same bones) and
art/sports/athlete_low.json (each piece's triangles), --preview the line-ups as lineup_low_*.png. Run it with --ao
(the game reads the occlusion), and again after changing a piece.
"""

import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "tools"))

import bpy  # noqa: E402

import athlete  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
low = "--low" in args
if low:
    athlete.DETAIL = athlete.LOW_DETAIL
t0 = time.time()
print("[athlete] build", "low" if low else "full", athlete.build())
if ("--anim" in args or "--export" in args) and not low:
    import athlete_anim
    print("[athlete] clips", athlete_anim.animate())
if "--ao" in args:
    print("[athlete] ao", athlete.bake_ao())
if "--preview" in args:
    print("[athlete] preview", athlete.preview("lineup_low.png" if low else "lineup.png"))
if "--clips" in args and not low:
    import athlete_anim
    print("[athlete] clip sheets", athlete_anim.contact_sheets())
if "--crowd" in args and not low:
    import crowd
    if "--anim" not in args and "--export" not in args:
        import athlete_anim
        athlete_anim.animate(only=["Clap", "Cheer"])
    print("[athlete] crowd cells", len(crowd.render_atlas()))
if "--export" in args:
    import tundu_rig as tr
    arm = bpy.data.objects["AthleteRig"]
    for o in athlete.pieces():   # the bake's and the previews' colours are not needed in the game
        for name in ("Col", "AO"):
            attr = o.data.color_attributes.get(name)
            if attr:
                o.data.color_attributes.remove(attr)
    if low:
        # the pieces and the armature only: the previews' pose is no clip of the game's
        arm.animation_data_clear()
        for action in list(bpy.data.actions):
            bpy.data.actions.remove(action)
        path = tr.export_fbx(os.path.join(athlete.UNITY_ART, "Athlete_Low.fbx"), arm, athlete.pieces())
        info = {"detail": athlete.DETAIL,
                "tris": {o.name: sum(len(pl.vertices) - 2 for pl in o.data.polygons) for o in athlete.pieces()},
                "verts": {o.name: len(o.data.vertices) for o in athlete.pieces()}}
        with open(os.path.join(HERE, "athlete_low.json"), "w", encoding="utf-8") as f:
            json.dump(info, f, indent=1)
    else:
        path = tr.export_fbx(os.path.join(athlete.UNITY_ART, "Athlete.fbx"), arm, athlete.pieces())
        athlete.write_manifest()
    print("[athlete] exported", path)
if "--save" in args and "--export" not in args and not low:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "athletes.blend"))
print(f"[athlete] done in {time.time() - t0:.1f} s")
