#!/usr/bin/env bash
# Plays every fight, the lab, the package screen and the tuning panel in the real game, on screen, and fails on any error.
# Screenshots go to the folder given as the first argument.
set -uo pipefail
cd "$(dirname "$0")/.."; out=${1:-/tmp/macrocraft-pass}; mkdir -p "$out"
dotnet build macrocraft.csproj -v q -nologo >"$out/build.log" 2>&1 || { grep error "$out/build.log" | sort -u; exit 1; }
one() { NOBUILD=1 tools/playtest.sh "$2" 70 >"$out/$1.log" 2>&1; echo $? >"$out/$1.code"; }
play() { local s=""; for f in "$@"; do s+="fight $f;wait 0.3;shot $out/$f-1.png;key Space;key F2;key Q;attackall;wait 5;shot $out/$f-2.png;speed 6;until;say;shot $out/$f-3.png;wait 0.2;press replay|turned;wait 0.8;shot $out/$f-4.png;"; done; echo "$s"; }
one a "$(play overrun ring)" &
one b "$(play two-fronts change-of-plan)" &
one c "$(play short-leash pick-your-target)" &
one e "$(play the-bet stop-running)" &
one f "$(play false-face habits)" &
one h "$(play three-fronts)" &
one g "$(play home-fire)" &
one d "wait 2;shot $out/menu.png;press Lab;wait 1;shot $out/lab.png;press Step back;wait 2;shot $out/drill.png;menu;press Packages;wait 1;shot $out/packages.png;key Escape;key F10;wait 1;shot $out/tuning.png;key Escape;key F1;wait 0.5;shot $out/controls.png;key Escape;press Settings;wait 0.5;shot $out/settings.png" &
wait; bad=0
for l in a b c e f h g d; do grep -h '^auto:' "$out/$l.log"; if [ "$(cat "$out/$l.code")" != 0 ]; then bad=1; echo "FAILED part $l"; grep -vE '^auto:' "$out/$l.log" | cut -c1-200 | head -6; fi; done
[ $bad = 0 ] && echo "Full pass: no errors"; exit $bad
