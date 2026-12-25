#!/bin/bash
# Tenis! from a hand to the ball with the game's own detector and rules, on simulated arms, on recordings of real ones, and the line calls (about half a minute).
#   tools/motion/tennis_bench/bench.sh [loop|real|calls]     [TENNIS_FROM=<another Games/Tennis/Scripts>]  [TENNIS_SET=Field=value,...]  [TENNIS_REAL=<folder of .jsonl>]  [TENNIS_SEEDS=14]  [TENNIS_QUICK=0: the other games' slower detector]  [LIST=1, MISSED=1: every real strike, why it was missed]
R=$(cd "$(dirname "$0")/../../.." && pwd -W 2>/dev/null || pwd); T=${TENNIS_FROM:-$R/unity/MoveItGames/Assets/Games/Tennis/Scripts}; H=$R/tools/motion/tennis_bench
REAL=${TENNIS_REAL:-/d/Projects/moveit-dueli/unity/captures/sword/real}; PY=$R/motion-service-py/.venv/Scripts/python; WHAT=${1:-all}
export QUICK_OUT=$(mktemp -d) QUICK_FLAGS=-optimize+
"$R/tools/logic-tests/quick/run.sh" NoSuchTest -- "$T"/{SwingDetector,TennisBall,TennisLevel,TennisMatch,TennisScore,TennisTournament}.cs $(ls "$T/HandSide.cs" 2>/dev/null) "$H/TennisBench.cs" 2>&1 | grep -E "error" && exit 1
DN=/d/Unity/6000.3.9f1/Editor/Data/NetCoreRuntime/dotnet.exe; DLL=$(cygpath -m "$QUICK_OUT")/tests.dll; O=$QUICK_OUT
if [ "$WHAT" = all ] || [ "$WHAT" = loop ]; then
  i=0; for two in 0 1; do for k in "<;>" "drawn <;drawn >" "wound <;wound >" "flick <;flick >"; do i=$((i+1)); TENNIS_TWO=$two TENNIS_KINDS="$k" "$DN" "$DLL" Loop > "$O/loop$i.txt" 2>&1 & done; done
fi
if [ "$WHAT" = all ] || [ "$WHAT" = calls ]; then "$DN" "$DLL" Calls > "$O/calls.txt" 2>&1 & fi
if [ "$WHAT" = all ] || [ "$WHAT" = real ]; then
  ( mkdir -p "$O/dump"; F=(); for f in "$REAL"/*.jsonl; do F+=("$(cygpath -m "$f")"); done
    for f in "${F[@]}"; do DUMP_OUT=$(cygpath -m "$O/dump") DUMP_IN="$f" "$DN" "$DLL" Dump > /dev/null 2>&1 & done; wait
    [ -n "$MISSED" ] && "$PY" "$H/missed.py" "$(cygpath -m "$O/dump")" "${F[@]}" > "$O/missed.txt" 2>&1
    "$PY" "$H/score.py" "$(cygpath -m "$O/dump")" "${F[@]}" ${LIST:+--list} > "$O/real.txt" 2>&1 ) &
fi
wait; cat "$O"/loop*.txt "$O/real.txt" "$O/calls.txt" "$O/missed.txt" 2>/dev/null | grep -vE "^PASS|passed, 0 failed" | awk '!seen[$0]++ || !/^--/'
rm -r "$O"
