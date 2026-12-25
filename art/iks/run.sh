#!/bin/bash
# art/iks/run.sh [--samples n] [--part 0.4] [--only booth|lamps] [--out dir]     the photo booth (booth.py)
cd "$(dirname "$0")"; B="/c/Program Files/Blender Foundation/Blender 5.1/blender.exe"
"$B" --background --factory-startup --python booth.py -- "$@" 2>&1 | grep "BOOTH\|rror\|File\|line"
