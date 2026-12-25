#!/bin/bash
# art/zana/run.sh --look <out> [...] | --make [--folk] [--again] | --export [--folk] | --pictures [names] [--samples n] [--part 0.5]     (README.md)
cd "$(dirname "$0")"; B="/c/Program Files/Blender Foundation/Blender 5.1/blender.exe"; what=$1; shift
case "$what" in
  --look) "$B" --background --factory-startup --python look.py -- "$@" 2>&1 | grep "SHOTS\|rror\|line " ;;
  --make) "$B" --background --factory-startup --python build.py -- --make "$@" 2>&1 | grep "MADE\|rror\|line " ;;
  --export) f=zana.blend; [ "$1" = --folk ] && f=folk.blend; "$B" --background --factory-startup $f --python build.py -- --export "$@" 2>&1 | grep "PART\|EXPORTED\|rror\|line " ;;
  --pictures) "$B" --background --factory-startup --python pictures.py -- "$@" 2>&1 | grep "PICTURE\|rror\|line " ;;
  --who) "$B" --background --factory-startup --python folk.py -- "$@" 2>&1 | grep "SHOTS\|TRIS\|rror\|line " ;;
  --wands) "$B" --background --factory-startup --python wands.py -- "$1" 2>&1 | grep "SHOTS\|rror\|line " ;;
  --garden) "$B" --background --factory-startup --python garden.py -- "$@" 2>&1 | grep "GARDEN\|rror\|line " ;;
  *) sed -n 2p run.sh ;;
esac
