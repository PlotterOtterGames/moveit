#!/bin/bash
# art/home/all.sh "<world|card|loop> <options>" [games ...]: several games, three Blenders at a time
cd "$(dirname "$0")"; W="$1"; shift; G="${*:-vrapo vishu pikturo iks boks tenis dueli volejboll lunapark}"
for g in $G; do while [ "$(jobs -r | wc -l)" -ge 3 ]; do wait -n; done; ./home.sh $g $W & done; wait
