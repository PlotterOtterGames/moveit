#!/bin/bash
# tools/motion/wand_bench/bench.sh [csv ...]   Zana!'s wand on recorded people (csv files from ../paint_bench/prep.py); WAND_ONLY=<part of a name>
cd "$(dirname "$0")/../../.."; M=unity/MoveItGames/Assets/MoveSDK/Runtime
[ $# = 0 ] && set -- /d/rknn/bench/paint/csv/{spells,close,front}.csv
F=(); for f in "$@"; do F+=("$(cygpath -m "$f")"); done; export WAND_BENCH=$(IFS=';'; echo "${F[*]}")
tools/logic-tests/quick/run.sh WandBench -- $M/{HandInterpolator,OneEuroFilter,Body,Joint,JointTimeline,CursorRope,HandPresence}.cs tools/motion/wand_bench/WandBench.cs 2>&1
