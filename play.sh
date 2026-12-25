#!/usr/bin/env bash
# Builds and starts Macrocraft.
set -euo pipefail
cd "$(dirname "$0")"
dotnet build macrocraft.csproj -v q -nologo
[ -d .godot/imported ] || godot --headless --path . --import
exec godot --path . "$@"
