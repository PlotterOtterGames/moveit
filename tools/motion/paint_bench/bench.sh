#!/bin/bash
# tools/motion/paint_bench/bench.sh [csv ...]   Pikturo!'s brush on recorded people (prep.py makes the csv files); PAINT_ONLY=<name> one way only ("=gloves": the game's own); PAINT_ENDS=1 where every stroke began and where it settled, PAINT_ODD=1 those read as neither circle nor line, PAINT_SAMPLES=<file> their samples
cd "$(dirname "$0")/../../.."; P=unity/MoveItGames/Assets/Games/Paint/Scripts; M=unity/MoveItGames/Assets/MoveSDK/Runtime
[ $# = 0 ] && set -- /d/rknn/bench/paint/csv/{close,front,spells}.csv
F=(); for f in "$@"; do F+=("$(cygpath -m "$f")"); done; export PAINT_BENCH=$(IFS=';'; echo "${F[*]}")
tools/logic-tests/quick/run.sh PaintBench -- $P/{PaintPen,StrokeRecorder,StrokeShaper}.cs $M/{HandInterpolator,OneEuroFilter,Body,Joint,JointTimeline,CursorRope,HandPresence}.cs tools/motion/paint_bench/PaintBench.cs 2>&1
