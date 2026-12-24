#!/bin/bash
# render_all.sh [names]: draws and renders the four sides of every enemy in all his health looks to out/<Name>, at most 7 at once.
# Only the sides; the fronts are rendered with ../animate.py as always. All twelve take several hours at 60 fps. Afterwards in Unity: Tools > Enemies > Import Eight Sides (all enemies).
export B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.2/blender.exe}"
cd "$(dirname "$0")" || exit 1
names=${*:-Megaphone BigKnight ShieldGuard Crossbowman BellMonk PlagueDoctor TorchPeasant Soldier Thief Archer Brute StrayDog}
mkdir -p out/log; echo '*' > out/.gitignore
blender() { log=$1; shift; "$B" -b --factory-startup --python-exit-code 1 "$@" > "out/log/$log" 2>&1 || echo "FAILED: out/log/$log"; }
rig() { n=$1; blender "$n.draw" -P "$(echo "$n" | tr A-Z a-z).py" -- out; for j in out/"$n"/"$n"*.json; do blender "$(basename "$j").build" -P ../animate.py -- build "$j" none; done; }
one() { blender "$2.$3" -P ../animate.py -- render "out/$1/$2.json" view="$3"; echo "$2 $3"; }
export -f blender rig one
printf '%s\n' $names | xargs -P 6 -I{} bash -c 'rig {}'
jobs_() { for n in $names; do for v in 45 90 135 180; do for j in out/"$n"/"$n"*.json; do echo "$n $(basename "$j" .json) $v"; done; done; done; }
jobs_ | grep -v "_[0-9]" | xargs -r -P 7 -L 1 bash -c 'one $0 $1 $2'   # the clean look first: the Archer's blood layers are measured against it
jobs_ | grep "_[0-9]" | xargs -r -P 7 -L 1 bash -c 'one $0 $1 $2'
