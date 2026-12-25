#!/bin/bash
# art/boks/run.sh <script> [flags]: a script of this folder in Blender, its own lines only
"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$(cd "$(dirname "$0")" && pwd -W)/$1.py" -- "${@:2}" 2>&1 | grep -v "^Fra\|^Saved\|Time:\|^$\|Blender quit\|^Blender 5\|Read blend\|export finished\|Deprecation\|use_nodes\|^Info\|render  *|\|^FBX\|^\s*$"
