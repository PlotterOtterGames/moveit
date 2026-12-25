#!/bin/bash
# art/home/looks/cards.sh <game> [--part 0.5] [--samples n] [--wide] [--fig | --bg]: one game's layers for its card (cards.py)
"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$(dirname "$0")/cards.py" -- "$@" 2>&1 | grep "SHOT\|NOTE\|rror\|File\|  line"
