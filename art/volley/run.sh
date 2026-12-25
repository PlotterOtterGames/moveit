#!/bin/bash
# art/volley/run.sh --players --beach --preview --export : build.py in Blender, its own lines only
"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$(dirname "$0")/build.py" -- "$@" 2>&1 | grep -v "^Fra\|^Saved\|Time:\|^$\|Blender quit\|^Blender 5\|Read blend\|export finished\|Deprecation\|use_nodes\|^Info\|render  *|\|^FBX\|^\s*$"
