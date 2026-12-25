"""Dueli!'s art: art/blade/run.sh --people | --field | --things  [--preview] [--export]   (README.md)"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
flags = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
for name in ("field", "things", "people"):
    if "--" + name in flags:
        __import__(name).main(flags)
