"""Volejboll!'s art (2026-12-25): art/volley/run.sh --players --beach --preview --export (README.md)"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
flags = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
for name in ("players", "beach"):
    if "--" + name in flags:
        __import__(name).main(flags)
