#!/bin/bash
# art/ride/run.sh --make [--again] | --look | --shapes | --world | --things : build.py in Blender, its own lines only (README.md)
"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$(dirname "$0")/build.py" -- "$@" 2>&1 | grep "NOTE\|rror\|File \|^  line\|SHOT\|Warning: "
