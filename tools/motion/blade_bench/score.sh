#!/bin/bash
# How many of the real strikes in recordings Dueli!'s reader (BladeReader) finds, and when: the strikes, drawings back and comings home are
# labelled from the wrist's path smoothed both ways in time (truth.py, score.py), the reader's cuts beside them.
#   tools/motion/blade_bench/score.sh <recording.jsonl>...        [LIST=1 every strike]  [BLADE_SET=CutSpeed=3,...]  [BLADE_FROM=<another Games/Blade>]
R=$(cd "$(dirname "$0")/../../.." && pwd -W 2>/dev/null || pwd); B=${BLADE_FROM:-$R/unity/MoveItGames/Assets/Games/Blade}; M=$R/unity/MoveItGames/Assets/MoveSDK/Runtime
PY=$R/motion-service-py/.venv/Scripts/python; [ -x "$PY" ] || PY=/d/Projects/moveit/motion-service-py/.venv/Scripts/python
export DUMP_OUT=$(mktemp -d); export DUMP_OUT=$(cygpath -m "$DUMP_OUT" 2>/dev/null || echo "$DUMP_OUT")
F=(); for f in "$@"; do F+=("$(cygpath -m "$(realpath "$f")" 2>/dev/null || realpath "$f")"); done
export DUMP_IN=$(IFS=';'; echo "${F[*]}")
"$R/tools/logic-tests/quick/run.sh" SwingDump -- "$B"/Scripts/Blade{Rules,Duel,Reader}.cs "$M"/{Body,Joint,JointTimeline,HandInterpolator,OneEuroFilter}.cs "$R/tools/motion/blade_bench/SwingDump.cs" 2>&1 | grep -E "error|FAIL"
"$PY" "$R/tools/motion/blade_bench/score.py" "$DUMP_OUT" "${F[@]}" ${LIST:+--list}
rm -r "$DUMP_OUT"
