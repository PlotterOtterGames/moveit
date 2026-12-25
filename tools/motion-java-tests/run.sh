#!/bin/bash
# The camera service's rules that need no Android, on the PC (a few seconds): tools/motion-java-tests/run.sh
cd "$(dirname "$0")"; J="/d/Unity/6000.3.9f1/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin"; mkdir -p out
L="../../unity/MoveItGames/Assets/Plugins/Android/MoveItMotion.androidlib/src/main/java/al/moveit/motion"
"$J/javac" -Xlint:all -d out "$L/CameraPresence.java" CameraPresenceTest.java && "$J/java" -cp out al.moveit.motion.CameraPresenceTest
