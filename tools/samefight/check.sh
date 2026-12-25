#!/usr/bin/env bash
# tools/samefight/check.sh [git ref] [share]
# Plays about two thousand fights with sim/ as it was at a git ref (origin/main if not given) and as it is in this folder,
# and says whether every unit was in the same state, bit for bit, at every tick. Run it before pushing anything that is only meant to be faster.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); root=$(cd "$here/../.." && pwd); ref=${1:-origin/main}; share=${2:-1}
sha=$(git -C "$root" rev-parse --short "$ref"); work=${SAMEFIGHT_DIR:-${TMPDIR:-/tmp}/samefight-$USER}; old=$work/$sha; mkdir -p "$old/tools"
git -C "$root" archive "$ref" sim | tar x -C "$old"; rm -rf "$old/tools/samefight"; cp -r "$here" "$old/tools/samefight"; rm -rf "$old/tools/samefight/"{bin,obj}
build() { dotnet build -c Release "$1" -v q -nologo -clp:ErrorsOnly >"$work/build.txt" || { cat "$work/build.txt"; exit 2; }; }
build "$old/tools/samefight"; build "$here"
key=$(cat "$here"/*.cs | sha1sum | cut -c1-10); was=$work/$sha-$key-$share.bin; now=$work/now-$$.bin; trap 'rm -f "$now"' EXIT
[ -s "$was" ] || { dotnet "$old/tools/samefight/bin/Release/net10.0/samefight.dll" record "$was.part" "$share" && mv "$was.part" "$was"; }
dotnet "$here/bin/Release/net10.0/samefight.dll" record "$now" "$share"
dotnet "$here/bin/Release/net10.0/samefight.dll" compare "$was" "$now"
