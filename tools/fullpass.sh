#!/usr/bin/env bash
# Plays every fight of the campaign and every harder one, the lab, the package screen and the tuning panel in the real game, on screen, and fails on any error.
# Screenshots go to the folder given as the first argument. PARTS=2 plays only two at a time, so that other scripted games get their turn. NOBUILD=1 uses the build that is there.
set -uo pipefail
cd "$(dirname "$0")/.."; out=${1:-/tmp/macrocraft-pass}; mkdir -p "$out"
[ -n "${NOBUILD:-}" ] || dotnet build macrocraft.csproj -v q -nologo >"$out/build.log" 2>&1 || { grep error "$out/build.log" | sort -u; exit 1; }
# However busy the PC is: a part that takes seven minutes hangs.
one() { NOBUILD=1 tools/playtest.sh "$2" 420 >"$out/$1.log" 2>&1; echo $? >"$out/$1.code"; }
play() { local s="" k; for f in "$@"; do k=Q; [ "$f" = ring ] && k=E; s+="speed 1;fight $f;wait 0.6;shot $out/$f-1.png;covered;key Space;key F2;key $k;attackall;wait 5;shot $out/$f-2.png;speed 6;until;say;shot $out/$f-3.png;until replay|turned;press replay|turned;wait 0.8;shot $out/$f-4.png;"; done; echo "$s"; }
parts=(); part() { while (( $(jobs -rp | wc -l) >= ${PARTS:-4} )); do wait -n; done; parts+=("$1"); one "$@" & }
# Every page, in the default window and in a small one, and at the end the menu of a new player, before and after the first four fights. "cut" fails on words that are cut off or stand over other words.
look() { echo "wait ${2:-1};shot $out/$1$small.png;cut;"; }
pages() { echo "wait 1;$(look menu)press Lab;$(look lab)press Step back;$(look drill 2)menu;press Packages;$(look packages)key Escape;key F10;$(look tuning)key Escape;key F1;$(look controls)key Escape;press Settings;$(look settings)key Escape;key F9;$(look guide)key Escape;press Skirmish;$(look skirmish)menu;press Harder fights;$(look harder)menu;press Endless;$(look endless)menu;press Rival;$(look rival)doors new;$(look menu-first-start 1.5)won 4;$(look menu-after-4 2)wait 5"; }
small=; part screens "$(pages)"; small=-small; WINDOW=1280x720 part screens-small "$(pages)"; small=
# The names come from the lists themselves, so a new fight is in the pass from the day it is made.
mapfile -t fights < <(grep -ohP '\bId = "\K[a-z0-9-]+' sim/Campaign.cs sim/Challenges.cs)
# Four in a row, because on a busy PC the wait for a place takes longer than the fights.
for ((i = 0; i < ${#fights[@]}; i += 4)); do part "${fights[i]}" "$(play "${fights[@]:i:4}")"; done
wait; bad=0
for l in "${parts[@]}"; do grep -h '^auto:' "$out/$l.log"; if [ "$(cat "$out/$l.code")" != 0 ]; then bad=1; echo "FAILED part $l"; grep -vE '^auto:' "$out/$l.log" | cut -c1-200 | head -6; fi; done
[ $bad = 0 ] && echo "Full pass: no errors in ${#fights[@]} fights and the other screens"; exit $bad
