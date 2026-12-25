#!/usr/bin/env bash
# Plays every fight of the campaign and every harder one, the lab, the package screen and the tuning panel in the real game, on screen, and fails on any error.
# Screenshots go to the folder given as the first argument. PARTS=2 plays only two at a time, so that other scripted games get their turn. BLIND=1 PARTS=6 plays all of it without pictures, in a few minutes instead of a quarter of an hour. NOBUILD=1 uses the build that is there.
set -uo pipefail
cd "$(dirname "$0")/.."; out=${1:-/tmp/macrocraft-pass}; mkdir -p "$out"
[ -n "${NOBUILD:-}" ] || nice -n 10 env SharedCompilationId=macrocraft-low dotnet build macrocraft.csproj -v q -nologo >"$out/build.log" 2>&1 || { grep error "$out/build.log" | sort -u; exit 1; }
# However busy the PC is: a part that takes seven minutes hangs.
one() { NOBUILD=1 tools/playtest.sh "$2" 420 >"$out/$1.log" 2>&1; echo $? >"$out/$1.code"; }
play() { local s="" k; for f in "$@"; do k=Q; [ "$f" = ring ] && k=E; s+="speed 1;fight $f;wait 0.6;shot $out/$f-1.png;covered;cut;key Space;key F2;key $k;attackall;wait 5;shot $out/$f-2.png;speed 6;until;say;shot $out/$f-3.png;until replay|turned;wait 1;cut;press replay|turned;wait 0.8;shot $out/$f-4.png;cut;"; done; echo "$s"; }
parts=(); part() { while (( $(jobs -rp | wc -l) >= ${PARTS:-4} )); do wait -n; done; parts+=("$1"); one "$@" & }
# Every page, in the default window and in a small one, and at the end the menu of a new player, before and after the first four fights. "cut" fails on words that are cut off, end in dots or stand over other words.
look() { echo "wait ${2:-1};shot $out/$1$small.png;cut;"; }
pages() { echo "wait 1;$(look menu)press Lab;$(look lab)press Step back;$(look drill 2)menu;press Packages;$(look packages)key Escape;key F10;$(look tuning)key Escape;key F1;$(look controls)key Escape;press Settings;$(look settings)key Escape;key F9;$(look guide)key Escape;press Skirmish;$(look skirmish)menu;press Harder fights;$(look harder)menu;press Endless;$(look endless)menu;press Rival;$(look rival)doors new;$(look menu-first-start 1.5)won 4;$(look menu-after-4 2)wait 5"; }
# What lies one step further in: every sound, every key, the player's own fights, the other pages of the guide, the paused game, the build plans, and the card and the packages of a lost fight.
deeper() { echo "wait 1;press Settings;wait .5;press Listen;$(look listen)key Escape;wait .3;press Change keys;$(look keys)key Escape;wait .3;key Escape;wait .3;own;$(look own)own from overrun;$(look own-fight)menu;press Lab;wait .6;press Your own matchup;$(look matchup)key Escape;menu;guide Table;$(look guide-table)key Escape;guide Captains;$(look guide-captains)key Escape;guide Ground;$(look guide-ground)key Escape;skirmish Recruit Steady;key Space;wait .5;key Escape;$(look paused)press Build plans;$(look plans)key Escape;wait .3;menu;won 4;speed 6;fight short-leash;key Space;wait .2;key 1;key Q;attackall;until;wait 1;$(look lost)key F4;until Your last try again;expect Your last try again;$(look this-fight 2)speed 1;menu;wait .3"; }
# The lab, opened on one fight after the other and closed again. A page that is built anew has to find its height every time.
bench() { local s="won 4;" f; for f in "Short leash" Overrun "Two fronts" "Pick your target" "Dodge or hold"; do for _ in 1 2; do s+="lab;wait .3;press $f;wait .1;cut;wait 1;cut;key Escape;wait .3;"; done; done; echo "$s"; }
# Shells fall on a squad far behind the camera. Its signs are tens of thousands of pixels outside the picture, and the engine can't draw anything small there.
far() { local s="fight the-bet;key Space;key F2;key Q;attackall;wheel 800,400 9;wait 4;" y; for _ in 1 2 3; do for y in $(LC_ALL=C seq 1 .5 11); do s+="centre 24,$y;wait .01;"; done; done; echo "$s"; }
small=; part far "$(far)"; part bench "$(bench)"; WINDOW=1280x720 part bench-small "$(bench)"; part screens "$(pages)"; part screens-deeper "$(deeper)"; small=-small; WINDOW=1280x720 part screens-small "$(pages)"; WINDOW=1280x720 part screens-deeper-small "$(deeper)"; small=
# What once went wrong between two keys, two clicks or two pages. "expect" fails unless those words are on screen or in what "say" prints, "expect not" if they are.
once=(
  # Every way out of a running endless round says what it costs, and asks once.
  "endless 3;key Enter;wait .8;key Space;wait .5;key Escape;wait .4;press Leave;wait .4;expect costs the try;key Escape;wait .3;expect not costs the try"
  "key F9;wait .8;press Try it in the lab;wait .4;expect costs the try;key Enter;wait .6;expect LabScreen"
  # Enter pressed twice goes on once: somebody still has to be picked, and the page about a finished match stays.
  "endless 3;key Enter;wait .8;key Space;wait .4;decide 0;until;wait .3;key Enter;key Enter;wait .8;expect Take them"
  "rival fen 8;wait .5;key Enter;wait .8;key Space;wait .4;decide 0;until;wait .3;key Enter;key Enter;wait .8;expect The match is over"
  # A drill by hand is still one after its packages were changed.
  "lab step-back;press By hand;wait .8;key F4;wait .8;press + New package;wait .4;slide 1 .8;wait .4;key F4;wait .9;expect ByHand"
  # The page of buildings starts no fight, and training somebody does.
  "skirmish Recruit Steady;key J;key 5;wait .3;click 1376,1033;wait .3;key V;wait .1;expect placing=Tower;expect briefing;key Escape;wait .2;click 1376,948;wait .4;expect not briefing"
  # The hand holds a building or an order, never both.
  "speed 8;clock 40;speed 1;key N;key X;wait .1;expect placing=Barracks;key A;wait .1;expect aim=Attack;expect not placing;key N;key X;wait .1;expect placing=Barracks;expect not aim="
)
later=(
  # A package key held down while the clock stands still counts for good.
  "fight overrun;key Space;speed 6;until;speed 1;until Take over there;press Take over there;wait .5;keydown Q;wait .8;keyup Q;wait .2;expect packaged=10"
  # A key with Ctrl goes before the base's own on the same key, and Enter takes no order.
  "bind hold Ctrl+Z;fight home-fire;wait .5;key Space;key F2;key Ctrl+Z;wait .2;expect orders=Hold;bind hold H"
  "menu;key F1;wait .5;press Change keys;wait .5;press H;wait .2;key Enter;wait .2;expect Press another key;key Escape;key Escape;wait .3;key Escape;wait .3;expect MenuScreen"
  # The keys of the other panels work on the Packages page, and the build plans leave a replay where it is.
  "key F4;wait .8;key F10;wait .5;expect TuningPanel;key F10;wait .4;expect PackagesScreen;key F9;wait .8;expect GuideScreen;key Escape;wait .3"
  "skirmish Recruit Steady;key Space;speed 8;clock 24;speed 1;decide 0;until;wait .5;press Watch replay;wait .3;seek .3;key Space;wait .3;key Escape;wait .4;press Build plans;wait .6;key Escape;wait .4;key Escape;wait .4;expect given=1"
  # Every page shows the keys as they are now, and names none that does something else there.
  "skirmish Recruit Steady;key Space;key F3;wait .3;expect Hide (F3);bind orders L;bind plan1 F6;wait .3;expect Hide (L);expect F6  Steady;bind menu2 F10;key Escape;key Escape;wait .3;expect Paused;expect not Tuning (F10);bind orders F3;bind plan1 Y;bind menu2 None;wait .2;expect Tuning (F10)"
  # The wheel beside a card doesn't close it. A click does.
  "press Settings;wait .5;wheel 20,500 1;wait .3;expect SettingsPage;click 20,500;wait .4;expect not SettingsPage"
  # The lab tests again when a package of its fight changes on the Packages page, also one that isn't on show, and "Change the matchup" goes on from there.
  "won 4;lab;press matchup;wait .6;press Run it;wait 4;slide 1 .3;wait 3;expect versions=2;expect package=My kite;press brawlers: Chaser|harpooners: Hook and haul;wait .3;key F4;wait .8;press My kite;wait .3;slide 1 .8;wait .4;key F4;wait 3;press rifles: My kite;wait .3;expect versions=3;press Change the matchup;wait .6;expect My kite;key Escape;wait .3"
  # Whoever changes an enemy's package in the lab keeps what is on their keys.
  "lab catch-kiter;wait 1;press More;wait 1;press rifles: Kite;wait .4;slide 1 .1;wait 1;expect for the enemy"
  # A fight the campaign has not opened is locked in the lab too, and the question about it is the menu's. Before the first start there is no fight that was played.
  "doors new;lab;wait .5;press False face;wait .5;expect This fight is still locked;key Escape;wait .3;expect LabHome;press Dead air;wait .5;expect Open them now;key Enter;wait .8;expect not They open after;menu"
  "fight false-face;wait .5;key Escape;wait .3;press Open in lab;wait 1;expect This try hasn't started;expect not The fight you played;menu"
  # A package that changed since the fight stands beside the version that was played, and Ctrl+Z takes back whatever was done last, also a moved order.
  "speed 4;fight short-leash;key Space;wait .2;key 1;key Q;attackall;until;wait 1.5;key F4;wait .8;press My kite;wait .3;slide 1 .5;wait .4;key F4;wait .6;press Open in lab;wait 5;expect since this fight;expect versions=2;mark 0 5;wait 2.5;expect versions=3;expect now=3;key Ctrl+Z;wait 2.5;expect My kite, 1.;expect now=2;speed 1"
)
hands=(
  # A pause takes no orders, whatever is pressed, and the fight goes on as it was.
  "won 11;fight three-fronts;key Space;wait .3;key 3;key P;wait .2;expect given=;expect  paused;key Q;rclick 900,500;wait .2;expect orders=Idle;expect not on=Kite;key P;wait .2;expect not  paused"
  # The mouse reaches the ground through the squads that lie over it: a right-click, one more with Shift, and a click after A. A plain click still picks the squad.
  "rclick 700,840;wait .3;expect selected=10;expect orders=Move;keydown Shift;rclick 640,850;keyup Shift;wait .2;expect selected=10;key A;click 520,840;wait .3;expect selected=10;expect orders=Attack;click 700,840;wait .2;expect selected=12;key 3;wait .2;expect selected=10"
  # Two packages on one key: another press gives the other one, a held key lends it, and whoever hammers the key has pressed it once.
  "key T;wait .4;key R;wait .5;expect on=Guard;key R;wait .5;expect on=Headhunter;key R;key R;key R;wait .5;expect on=Guard;keydown R;wait .8;expect on=Headhunter;keyup R;wait .3;expect on=Guard"
  # With one squad the view stays with the fight, and with a number pressed slowly it comes back to it.
  "fight overrun;key Space;key Q;attack 40,14;speed 2;until;speed 1;expect out of sight=0.;fight stop-running;key Space;key Q;attack 50,18;speed 2;until;speed 1;expect out of sight=0."
)
part once "$(printf '%s;' "${once[@]}")"; part hands "$(printf '%s;' "${hands[@]}")"; part later "$(printf '%s;' "${later[@]}")" # Three games, because together they take longer than any four fights.
# The names come from the lists themselves, so a new fight is in the pass from the day it is made.
mapfile -t fights < <(grep -ohP '\bId = "\K[a-z0-9-]+' sim/Campaign.cs sim/Challenges.cs)
# Four in a row, because on a busy PC the wait for a place takes longer than the fights.
for ((i = 0; i < ${#fights[@]}; i += 4)); do part "${fights[i]}" "$(play "${fights[@]:i:4}")"; done
wait; bad=0
for l in "${parts[@]}"; do grep -h '^auto:' "$out/$l.log"; if [ "$(cat "$out/$l.code")" != 0 ]; then bad=1; echo "FAILED part $l"; grep -vE '^auto:' "$out/$l.log" | cut -c1-200 | head -6; fi; done
[ $bad = 0 ] && echo "Full pass: no errors in ${#fights[@]} fights and the other screens"; exit $bad
