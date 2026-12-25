#!/bin/bash
# art/paint/run.sh --make [--again] | --export | --room [--samples n] | --things [names] | --pictures [names]     (README.md)
cd "$(dirname "$0")"; B="/c/Program Files/Blender Foundation/Blender 5.1/blender.exe"; what=$1; shift
case "$what" in
  --make) "$B" --background --factory-startup --python build.py -- --make "$@" 2>&1 | grep "MADE\|rror\|File" ;;
  --export) "$B" --background --factory-startup pal.blend --python build.py -- --export 2>&1 | grep "PART\|EXPORTED\|rror\|File" ;;
  --room) "$B" --background --factory-startup --python studio.py -- "$@" 2>&1 | grep "ROOM\|rror\|File" ;;
  --things) "$B" --background --factory-startup --python things.py -- "$@" 2>&1 | grep "THING\|rror\|File" ;;
  --pictures) "$B" --background --factory-startup --python pictures.py -- "$@" 2>&1 | grep "PICTURE\|BROUGHT\|rror\|line" ;;
  *) sed -n 2p run.sh ;;
esac
