#!/bin/bash
# art/home/home.sh <game> world|card|loop [--part 1.0] [--samples 48] [--frames 0-7]: one game's pictures for the home screen (home.py)
"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$(dirname "$0")/home.py" -- "$@" 2>&1 | grep "NOTE\|rror\|File \|  line" | sed "s/^/$1 $2: /"
