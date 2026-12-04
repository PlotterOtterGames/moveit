"""Builds Lunapark!'s art headless (the rework of 2026-11-22):

    blender --background --factory-startup --python art/arcade/build.py -- [--fair] [--items] [--ao] [--preview] [--export]

--fair: the midway, the stalls, the wheel, the carousel, the sky (fair.py: Lunapark.fbx); --items: the machines, the
games' things, the plush prizes, the bird (items.py: LunaparkItems.fbx). --ao bakes ambient occlusion (Cycles),
--preview renders into art/arcade/previews/ (gitignored), --export writes the FBX into Assets/Games/Arcade/Art.
ARCADE_SHOTS=hub,godit renders only some previews.
"""

import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
t0 = time.time()
import common  # noqa: E402

if "--fair" in args:
    import fair  # noqa: E402
    print("[arcade] fair", fair.build())
    print(f"[arcade] fair built in {time.time() - t0:.1f} s")
if "--items" in args:
    import items  # noqa: E402
    print("[arcade] items", items.build())
    print(f"[arcade] items built by {time.time() - t0:.1f} s")
if "--ao" in args:
    import preview  # noqa: E402
    print("[arcade] ao", preview.bake())
    print(f"[arcade] baked by {time.time() - t0:.1f} s")
if "--preview" in args:
    import preview  # noqa: E402
    only = os.environ.get("ARCADE_SHOTS")
    print("[arcade] preview", preview.render_all(only.split(",") if only else None))
if "--export" in args:
    import preview  # noqa: E402
    print("[arcade] exported", preview.export())
print(f"[arcade] done in {time.time() - t0:.1f} s")
