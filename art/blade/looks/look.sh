#!/bin/bash
# art/blade/looks/look.sh <look> <out.png> [--part 0.5] [--samples n] [--wide] [--empty]
n=$1; o=$2; shift 2
"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$(dirname "$0")/$n.py" -- "$o" "$@" 2>&1 | grep "SHOT\|CORNERS\|rror\|File\|line"
