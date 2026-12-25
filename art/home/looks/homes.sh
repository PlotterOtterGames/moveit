#!/bin/bash
# art/home/looks/homes.sh <row|house|hand|rowboot1..3|houseboot1..3|handboot1..3> [--part 0.5] [--samples n]   (homes.py)
"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$(dirname "$0")/homes.py" -- "$@" 2>&1 | grep "SHOT\|NOTE\|rror\|File\|  line"
