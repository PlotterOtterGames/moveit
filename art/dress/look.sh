#!/bin/bash
# art/dress/look.sh <out.png, a whole path> <module[.function] | @item of wardrobe.blend>... [--poses rest,stand,up,hips,reach] [--turns 0,45,180] [--doll] [--face open|shut|happy,smile|grin|oh] [--zoom x,z,height] [--colour item=#hex]
here="$(cd "$(dirname "$0")" && pwd -W)"
log=$("/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" --background --factory-startup --python "$here/look.py" -- "$@" 2>&1)
shots=$(echo "$log" | grep "^SHOTS" | cut -c7- | tr -d '\r')
[ -z "$shots" ] && { echo "$log" | grep -v "^Fra\|^$" | tail -25; exit 1; }
echo "$log" | grep -i "error\|warn\|traceback" | head -5
D:/Projects/moveit/motion-service-py/.venv/Scripts/python - "$1" $shots <<'P'
import os, sys
from PIL import Image
out, *p = sys.argv[1:]
i = [Image.open(q).convert("RGB") for q in p]
n = len(i)
c = n if n <= 6 else 6
r = (n + c - 1) // c
s = Image.new("RGB", (i[0].width * c, i[0].height * r))
for k, m in enumerate(i):
    s.paste(m, ((k % c) * m.width, (k // c) * m.height))
s.save(out)
for q in p:
    os.remove(q)
P
