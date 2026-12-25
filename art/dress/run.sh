#!/bin/bash
# art/dress/run.sh --make [--again] | --remake <items> --again (only these from the scripts) | --export [items] | --pack | --rooms [boutique|stage]   (README.md)
here="$(cd "$(dirname "$0")" && pwd -W)"
B="/c/Program Files/Blender Foundation/Blender 5.1/blender.exe"
PY=/d/Projects/moveit/motion-service-py/.venv/Scripts/python
[ -x "$here/../../motion-service-py/.venv/Scripts/python" ] && PY="$here/../../motion-service-py/.venv/Scripts/python"
what=$1; shift
case "$what" in
  --make) "$B" --background --factory-startup --python "$here/wardrobe.py" -- "$@" 2>&1 | grep "MADE\|Error\|rror:\|wardrobe.blend\|  File" ;;
  --remake) "$B" --background --factory-startup "$here/wardrobe.blend" --python "$here/remake.py" -- "$@" 2>&1 | grep "REMADE\|Error\|rror:\|throws\|  File" ;;
  --export)
    items=("$@"); [ $# = 0 ] && items=(top_{princess,fairy,mermaid,hero,winter,party} bottom_{ballgown,petals,tail,hero,tutu,winter} dollhair hair_{long,buns,braid,curly,ponytail,mermaid} head_{crown,tiara,flowers,catears,unicorn,sunhat} face_{hearts,stars,sunglasses,mask,hero,cheeks} back_{fairy,butterfly,angel,cape,cloak,dragon} hand_{wand,bag,bouquet,mic,icecream,balloon})
    one() { "$B" --background --factory-startup "$here/wardrobe.blend" --python "$here/export.py" -- "$1" 2>&1 | grep "BAKED\|PIECE\|Error\|rror:\|  File"; }
    [ -z "$SKIP_DOLL" ] && one doll
    k=0; for i in "${items[@]}"; do [ "$i" = doll ] && continue; one $i & k=$((k+1)); [ $((k % 3)) = 0 ] && wait; done; wait
    "$PY" "$here/pack.py" ;;
  --pack) "$PY" "$here/pack.py" ;;
  --rooms) "$B" --background --factory-startup --python "$here/room.py" -- "$@" 2>&1 | grep "ROOM\|Error\|rror:\|  File" ;;
  *) sed -n 2p "$0" ;;
esac
