#!/usr/bin/env bash
# The quick tests: builds them, then runs everything except the classes that take nearly all of the time.
#   tools/quicktest.sh                  before every push
#   tools/quicktest.sh Captain Rival    the same, and every test with Captain or Rival in its class or name, slow ones too
# "dotnet test tests" runs everything. TRX=/full/path.trx also writes down how long each test took.
set -uo pipefail
cd "$(dirname "$0")/.."
# Thinking rivals, drills and lab scores, stories of whole fights, captains, random fights, searches and the simulated player: over nine tenths of the time.
slow=(RivalTests RivalRoundTests LabTests StoryTests RandomPlayTests LastChanceTests FairnessTests WhatIfTests AbilityTests BotTests HonestCardTests CaptainTests HandTests SameFightTests LastTryTests AimingInABigFight HomeFireTests AFirstDrillIsSolved)
t0=$SECONDS
out=$(dotnet build tests -m:2 -v q -nologo 2>&1) || { grep -E 'error' <<<"$out" | sort -u | sed 's/\[.*//'; echo "The tests do not build"; exit 1; }
quick=; more=; left=()
shopt -s nocasematch # as the filter does
for s in "${slow[@]}"; do
  quick+="${quick:+&}FullyQualifiedName!~$s"; in=; for n in "$@"; do [[ $s == *"$n"* ]] && in=1; done; [ -n "$in" ] || left+=("$s")
done
for n in "$@"; do more+="|FullyQualifiedName~$n"; done
echo "Left out because they are slow: ${left[*]:-nothing}. To include one, add its name."
dotnet test tests --no-build --nologo -v q --filter "($quick)$more" ${TRX:+--logger "trx;LogFileName=$TRX"}; code=$?
echo "Quick tests: $([ $code = 0 ] && echo good || echo FAILED), $((SECONDS - t0)) s with the build"
exit $code
