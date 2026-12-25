#!/bin/bash
# tools/motion/runner_bench/bench.sh [recording.jsonl ...]   Vrapo!'s reader against the old rule: recordings, then simulated bodies (seconds)
cd "$(dirname "$0")/../../.."; R=unity/MoveItGames/Assets/Games/Runner; M=unity/MoveItGames/Assets/MoveSDK/Runtime
F=(); for f in "$@"; do F+=("$(cygpath -m "$(realpath "$f")")"); done; export RUNNER_BENCH=$(IFS=';'; echo "${F[*]}")
tools/logic-tests/quick/run.sh RunnerBench -- $R/Scripts/RunnerReader.cs $M/OneEuroFilter.cs tools/motion/runner_bench/RunnerBench.cs 2>&1
