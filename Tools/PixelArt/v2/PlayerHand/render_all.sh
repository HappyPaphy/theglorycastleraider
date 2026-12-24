#!/bin/bash
# Renders every grip: rigs first, then all moves, at most 10 at a time. Run it from Tools/PixelArt/v2. Optional: names of the sets.
B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.2/blender.exe}"; export B
sets="${*:-Sword1H Sword2H Dagger Spear1H Spear2H Shield1H Shield2H Fire1H Fire2H Kick}"
run() { "$B" -b --factory-startup --python-exit-code 1 -P animate.py -- "$@" </dev/null 2>&1 | grep -E "Error|line [0-9]|misses|saved"; }; export -f run
for s in $sets; do echo "build PlayerHand/$s.json none"; done | xargs -P 5 -L 1 bash -c 'run "$@"' _
for s in $sets; do grep -oE '"[a-z0-9]+":\{"frames"' PlayerHand/${s}_motions.json | grep -oE '[a-z0-9]+":' | tr -d '":' | while read a; do echo "render PlayerHand/$s.json $a"; done; done | xargs -P 10 -L 1 bash -c 'run "$@"' _
