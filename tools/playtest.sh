#!/usr/bin/env bash
# Plays the game on screen from a script (steps are listed in game/AutoPlay.cs).
# Usage: tools/playtest.sh "fight overrun; key Q; ..." [seconds before giving up]
# Uses its own save file. FRESH=1 starts as a brand new player. Fails on a build error, any game error, or a timeout.
set -uo pipefail
cd "$(dirname "$0")/.."
if [ -z "${NOBUILD:-}" ]; then
  out=$(dotnet build macrocraft.csproj -v q -nologo 2>&1) || { grep -E 'error' <<<"$out" | sort -u | sed 's/\[.*//'; exit 1; }
fi
log=$(mktemp); timeout "${2:-45}" godot --path . --disable-vsync --max-fps 60 --resolution 1600x900 -- --play "$1; quit" ${FRESH:+--fresh} >"$log" 2>&1; code=$?
grep -vE '^\s*$|Vulkan|Godot Engine|macrocraft: boot' "$log" | head -40
[ $code -eq 124 ] && echo "TIMED OUT"
if grep -qE 'ERROR|Exception' "$log"; then rm "$log"; exit 1; fi
rm "$log"; exit $code
