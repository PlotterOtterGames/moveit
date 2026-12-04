"""Builds Shpata!'s art headless:

    blender --background --factory-startup --python art/sword/build.py -- [--kit] [--arena] [--ao] [--preview] [--export]

--kit: the swords and shields (swords.py: SwordKit.fbx); --arena: the four duelling places (places.py: Places.fbx and
the crowd's seats). --ao bakes ambient occlusion (Cycles), --preview renders into art/sword/previews/ (gitignored),
--export writes the FBX into Assets/Games/Sword/Art. SWORD_STAGES=lake,ship builds only some places (a quick look; don't
export that).
"""

import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "tools"))
sys.path.insert(0, os.path.join(HERE, "..", "chibi"))
sys.path.insert(0, os.path.join(HERE, "..", "runner"))
sys.path.insert(0, os.path.join(HERE, "..", "boxing"))

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
t0 = time.time()
if "--kit" in args or "--arena" not in args:
    import swords as swordkit  # noqa: E402
    print("[sword] kit", swordkit.build())
    if "--ao" in args:
        print("[sword] ao", swordkit.bake_ao())
    if "--preview" in args:
        print("[sword] preview", swordkit.preview())
    if "--export" in args:
        print("[sword] exported", swordkit.export())
if "--arena" in args:
    import places as arena_sword  # noqa: E402
    only = os.environ.get("SWORD_STAGES")
    stages = tuple(only.split(",")) if only else arena_sword.STAGES
    print("[arena] build", arena_sword.build(stages))
    print(f"[arena] built in {time.time() - t0:.1f} s")
    if "--ao" in args:
        print("[arena] ao", arena_sword.bake_ao())
    if "--preview" in args:
        print("[arena] preview", arena_sword.preview(stages))
    if "--export" in args:
        print("[arena] exported", arena_sword.export())
print(f"[sword] done in {time.time() - t0:.1f} s")
