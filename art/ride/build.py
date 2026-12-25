"""art/ride/run.sh: what to do comes after the --."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import kit  # noqa: E402

flags = sys.argv[sys.argv.index("--") + 1:]
if "--make" in flags:
    import things
    if os.path.exists(kit.BLEND) and "--again" not in flags:
        print("NOTE ride.blend is there: changed by hand perhaps. --make --again writes it anew")
    else:
        things.make()
if "--look" in flags:
    import view
    view.sheet(os.path.join(kit.PREVIEWS, "things.png"))
if "--shapes" in flags:
    import shapes
    shapes.pictures()
if "--world" in flags:
    import world
    world.main(flags)
if "--clear" in flags:
    import world
    world.clear()
if "--things" in flags:
    import togame
    togame.things()
