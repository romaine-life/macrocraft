#!/usr/bin/env bash
# The quick tests: builds them, then runs everything except the classes that take nearly all of the time.
#   tools/quicktest.sh                  before every push
#   tools/quicktest.sh Captain Rival    the same, and every test with Captain or Rival in its class or name, slow ones too
# "dotnet test tests" runs everything. TRX=/full/path.trx also writes down how long each test took.
set -uo pipefail
cd "$(dirname "$0")/.."
# Thinking rivals, drills and lab scores, stories of whole fights, captains, random fights, searches and the simulated player: over nine tenths of the time.
slow=(RivalTests RivalRoundTests LabTests StoryTests RandomPlayTests LastChanceTests FairnessTests WhatIfTests AbilityTests BotTests HonestCardTests HonestWinTests OwnLineWinTests CaptainTests HandTests LastTryTests AimingInABigFight HomeFireTests AFirstDrillIsSolved)
# Single tests that take several seconds each, in classes that are quick otherwise.
long=(PickTargetTests.TheCardNamesTheRunners WhileAwayTests.WhatItSaysIsTrue ChallengeAllRoundTests.NoSinglePackage RaceTests.TheSameLosses RaceTests.TheWordsNeverFlash RaceTests.TheSameOrdersTwice BaseRandomTests.NoMineralIsLost
  GuideTests.A_package_played_on_the_spot OrderMarkTests.TheRightMoment OrderMarkTests.WithNothingMoved ChallengeTests.HasAWorkedAnswer FightMakerTests.TheJudge ShortLeashTests.EverythingYouKnow ShortLeashTests.TheCardPoints
  ShortLeashTests.AnyShorterLeash ShortLeashTests.SendingThemHome EndingTests.EveryFightLost LabNumbersTests.AValueThatIsJustAsGood LabShelfTests.FailedRuns EveryFightTests.KitesNumbers EveryFightTests.WhatIsKnown EveryFightTests.TheLabShows
  OverrunTests.KiteWins StopRunningTests.OnePackage StopRunningTests.StandingFirst LeftAloneTests.OneEditIsEnough EndlessTests.EveryRoundIsSound WatcherTests.TheLossStory BetTests.OnePackageForEverybody BetTests.TheRightPackage BetTests.ChangingBoth
  LineTests.TheLineOnTheCard LineTests.NothingIsShown RivalPromiseTests.TheNextRound BaseTests.TheSameGameTwice BaseTests.ARushIsAtTheDoor WhyNumbersTests.ADistanceNever LastWinTests.AWinComesOut OwnRuleTests.ItFindsWhatANewcomerFound)
t0=$SECONDS
out=$(env SharedCompilationId=macrocraft-low dotnet build tests -m:2 -v q -nologo 2>&1) || { grep -E 'error' <<<"$out" | sort -u | sed 's/\[.*//'; echo "The tests do not build"; exit 1; }
grep ': warning ' <<<"$out" | sed 's/ \[.*//' | sort -u | sed 's/^/PLEASE REPAIR: /' # Main has none, so these are new.
quick=; more=; left=()
shopt -s nocasematch # as the filter does
one=0
for s in "${slow[@]}" "${long[@]}"; do
  quick+="${quick:+&}FullyQualifiedName!~$s"; in=; for n in "$@"; do [[ $s == *"$n"* ]] && in=1; done; [ -n "$in" ] || { [[ $s == *.* ]] && one=$((one + 1)) || left+=("$s"); }
done
for n in "$@"; do more+="|FullyQualifiedName~$n"; done
echo "Left out because they are slow: ${left[*]:-nothing}, and $one single tests of other classes. To include those of your area, add its name."
dotnet test tests --no-build --nologo -v q --filter "($quick)$more" ${TRX:+--logger "trx;LogFileName=$TRX"}; code=$?
echo "Quick tests: $([ $code = 0 ] && echo good || echo FAILED), $((SECONDS - t0)) s with the build"
exit $code
