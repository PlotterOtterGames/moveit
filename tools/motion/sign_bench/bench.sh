#!/bin/bash
# tools/motion/sign_bench/bench.sh <out.txt> [csv ...]   the signs read in recorded hands (csv files from ../paint_bench/prep.py), then draw.py <out.txt> <out.png>
cd "$(dirname "$0")/../../.."; OUT=$1; shift
[ $# = 0 ] && set -- /d/rknn/bench/paint/csv/{spells,close,front}.csv
F=(); for f in "$@"; do F+=("$(cygpath -m "$f")"); done; export SIGN_BENCH=$(IFS=';'; echo "${F[*]}") SIGN_OUT=$(cygpath -m "$OUT")
tools/logic-tests/quick/run.sh SignBench -- unity/MoveItGames/Assets/Games/Fairy/Scripts/SignReader.cs tools/motion/sign_bench/SignBench.cs 2>&1
