#!/bin/bash
# art/space/run.sh --make --export --preview ... : build.py in Blender, its own lines only (README.md)
"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$(dirname "$0")/build.py" -- "$@" 2>&1 | grep -v "Read blend\|export finished\|Deprecation\|use_nodes\|^Info\|Saved:\|^Fra\|^Saved\|render  *| Saved\|Time:\|^$\|Blender quit\|^Blender 5\|^FBX\|^\s*$"
