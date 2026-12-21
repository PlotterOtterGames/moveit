"""Boks!'s art (2026-12-17): blender --background --factory-startup --python art/ring/build.py -- --boxers --arena --preview --export"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
flags = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if "--boxers" in flags:
    import boxers
    boxers.main(flags)
if "--arena" in flags:
    import arena
    arena.main(flags)
