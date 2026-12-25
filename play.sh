#!/usr/bin/env bash
# Builds and starts Macrocraft.
set -euo pipefail
cd "$(dirname "$0")"
dotnet build macrocraft.csproj -v q -nologo
[ -d .godot/imported ] || godot --headless --path . --import
# With very many programs on the graphics card its driver refuses the next one, often only for a moment. So the game tries again for a while before it gives up.
said=$(mktemp); game=; trap 'rm -f "$said"' EXIT; trap '[ -z "$game" ] || kill "$game" 2>/dev/null; exit 130' INT TERM
for try in 1 2 3 4 5 6; do
  : >"$said"; code=0; from=$SECONDS
  godot --path . "$@" 2> >(tee "$said" >&2) & game=$!
  while kill -0 "$game" 2>/dev/null && (( SECONDS - from < 20 )) && ! grep -q "Couldn't create Vulkan device" "$said"; do sleep .3; done
  if grep -q "Couldn't create Vulkan device" "$said"; then kill "$game" 2>/dev/null || true; wait "$game" 2>/dev/null || true; game=; echo "The graphics card is full right now. Trying again ($try of 6)."; sleep 2; continue; fi
  wait "$game" || code=$?; exit "$code"
done
echo "The graphics card has no room for another program. Close another game, or restart the PC, and start Macrocraft again."; exit 1
