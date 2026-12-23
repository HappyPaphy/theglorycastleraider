#!/bin/bash
# cloud.sh : builds the rigs, then draws the 14 missing sides (3 looks each). B = the Blender 5.2 program.
cd "$(dirname "$0")"; export B=${B:-blender} PYTHONDONTWRITEBYTECODE=1; mkdir -p log done
one() { k=$1; shift; [ -e done/$k ] && return; "$B" -b --factory-startup --python-exit-code 1 "$@" > log/$k 2>&1 && touch done/$k && echo "$(date +%T) $k" || echo "FAILED $k"; }
rig() { one $(basename $1 .json).build -P ../animate.py -- build $1 none; }
side() { one $1@$2 -P fast.py -- job/$1/$1.json job/$1/$1_67HP.json job/$1/$1_34HP.json view=$2; }
export -f one rig side
ls job/*/[A-Z]*.json | xargs -P $(nproc) -I{} bash -c 'rig {}'
{ echo ShieldGuard 135; echo ShieldGuard 180; for n in BellMonk Crossbowman TorchPeasant; do for v in 45 90 135 180; do echo $n $v; done; done; } | xargs -P $(nproc) -L 1 bash -c 'side $0 $1'
echo finished; grep -l "cell edge" log/* || true
