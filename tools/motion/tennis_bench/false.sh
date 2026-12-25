#!/bin/bash
# False strong swings: what the detector tells on a clip as the box's pose model saw it, against the hand's way in the heavy teacher's run of the same pictures.
#   tools/motion/tennis_bench/false.sh <run.jsonl> <teacher.jsonl> [<run> <teacher> ...]      (quick = Tenis!'s detector, slow = the other games')
R=$(cd "$(dirname "$0")/../../.." && pwd -W 2>/dev/null || pwd); T=${TENNIS_FROM:-$R/unity/MoveItGames/Assets/Games/Tennis/Scripts}; H=$R/tools/motion/tennis_bench
export QUICK_OUT=$(mktemp -d) QUICK_FLAGS=-optimize+
"$R/tools/logic-tests/quick/run.sh" NoSuchTest -- "$T"/{SwingDetector,TennisBall,TennisLevel,TennisMatch,TennisScore,TennisTournament}.cs $(ls "$T/HandSide.cs" 2>/dev/null) "$H/TennisBench.cs" 2>&1 | grep -E "error" && exit 1
DN=/d/Unity/6000.3.9f1/Editor/Data/NetCoreRuntime/dotnet.exe; DLL=$(cygpath -m "$QUICK_OUT")/tests.dll; i=0
while [ $# -ge 2 ]; do for q in 0 1; do i=$((i+1)); ( o="$QUICK_OUT/d$i"; mkdir -p "$o"; TENNIS_QUICK=$q DUMP_OUT=$(cygpath -m "$o") DUMP_IN="$1" "$DN" "$DLL" Dump > /dev/null 2>&1
  { echo "$(basename "$1") $([ $q = 1 ] && echo quick || echo slow)"; "$R/motion-service-py/.venv/Scripts/python" "$H/false.py" "$(cygpath -m "$o")" "$1" "$2" ${LIST:+--list}; } > "$QUICK_OUT/f$(printf %02d $i)" 2>&1 ) & done; shift 2; done
wait; cat "$QUICK_OUT"/f*; rm -r "$QUICK_OUT"
