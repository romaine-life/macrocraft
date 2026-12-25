#!/usr/bin/env bash
# Plays the game from a script (steps are listed in game/AutoPlay.cs) on an invisible display, silently and at low priority.
# Usage: tools/playtest.sh "fight overrun; key Q; ..." [seconds before giving up]
# Its save and its log are its own, and go when it ends. Fails on a build error, any game error, or a timeout.
#   FRESH=1    start as a brand new player. Every door on the main menu is open in a script; the step "doors new" shows the menu a new player sees
#   SAVE=name  keep the save, so the next run with the same name starts where this one stopped ("forget" deletes it). It is .play/name.json in this clone, so two clones never share one
#   NOBUILD=1  skip the build
#   SHOW=1     use a normal window with sound
#   WINDOW=1920x1008  how big the game's window is, instead of 1600x900
#   SCREEN=3440x1440  how big the invisible screen is, for the steps "window max" and "window full"
#   AT_ONCE=7  how many scripted games may run at the same time on this PC (9 with LOW=1); the rest wait their turn, and nobody starts while the graphics card is nearly full or busy
#   LOW=1      low picture quality: half the graphics memory and less work. Use it whenever you check what happens, not how it looks
#   BLIND=1    draw nothing at all, for every check that needs no picture. Such a game takes nothing from the graphics card and waits for nobody there, so use it whenever you can. Keys, mouse,
#              pages, words and fights are the same as ever. Only "shot" saves nothing, portraits stay empty, and it says nothing about looks or smoothness. Six at a time
#   WAIT=540   how many seconds to wait at most for room on the graphics card
#   SAY=200    print up to that many lines instead of 40
#   FPS=60     frames a second. The default is 30, which is plenty for pictures and half the work; measure smoothness with 60 or more
set -uo pipefail
cd "$(dirname "$0")/.."
if [ -z "${NOBUILD:-}" ]; then
  # A compiler server of its own: the one for everybody on this PC keeps the priority of whoever built first.
  out=$(nice -n 10 env SharedCompilationId=macrocraft-low dotnet build macrocraft.csproj -m:2 -v q -nologo 2>&1) || { grep -E 'error' <<<"$out" | sort -u | sed 's/\[.*//'; exit 1; }
  grep ': warning ' <<<"$out" | sed 's/ \[.*//' | sort -u | sed 's/^/PLEASE REPAIR: /' # Main has none, so these are new.
fi
tmp=$(mktemp -d) || exit 1; trap 'rm -rf "${tmp:?}"' EXIT; log=$tmp/log
game=(timeout "${2:-45}" env TMPDIR="$tmp" godot --path . --log-file "$tmp/godot.log" --disable-vsync --max-fps "${FPS:-30}" --resolution "${WINDOW:=1600x900}"); screen=${SCREEN:-$((${WINDOW%x*} + 160))x$((${WINDOW#*x} + 140))}
play=(--play "${BLIND:+size ${WINDOW/x/,}; }${LOW:+set detail low; }$1; quit" ${FRESH:+--fresh} ${SAVE:+--save "$SAVE"})
if [ -n "${BLIND:-}" ]; then
  until for i in 1 2 3 4 5 6; do exec 9>"${XDG_RUNTIME_DIR:-/tmp}/macrocraft-blind.$i"; flock -n 9 && break; done; do sleep 0.4; done
  nice -n 10 "${game[@]}" --headless -- "${play[@]}" >"$log" 2>&1 9>&-; code=$?
elif [ -n "${SHOW:-}" ]; then
  "${game[@]}" -- "${play[@]}" >"$log" 2>&1; code=$?
else
  t0=$SECONDS
  until for i in $(seq 1 "${AT_ONCE:-${LOW:+9}}" 2>/dev/null || seq 1 7); do exec 9>"${XDG_RUNTIME_DIR:-/tmp}/macrocraft-play.$i"; flock -n 9 && break; done; do sleep 0.4; done
  # The player's own programs need the graphics card too, and the driver refuses to start a game when its memory is full. So a game starts only if, once it has taken its own share, 2200 MiB
  # are still free, which is what the game takes at 3840x2160 (1700) and some room. Small cards keep a quarter. Beside two others one starts only while the card is less than 80 % busy:
  # unlike the processor it knows no low priority. The first two need a little less room, or nothing would get done while the player has a big game open. One starts at a time, so that the
  # next one sees what this one has taken.
  own=$((380 + ${WINDOW%x*} * ${WINDOW#*x} / 6250))
  room() { { timeout 1.5 nvidia-smi --query-gpu=memory.free,memory.total,utilization.gpu --format=csv,noheader,nounits -lms 300 2>/dev/null; true; } | awk -F', *' -v own="$own" -v games="$(pgrep -xa godot | grep -c -- ' --play ')" '$1 ~ /^[0-9]/ { left = $1 - own; total = $2; busy += $3; n++ } END { exit n && ((left < (games > 1 ? 2200 : 1800) && left * 4 < total) || (games > 1 && busy >= 80 * n)) }'; }
  exec 8>"${XDG_RUNTIME_DIR:-/tmp}/macrocraft-play.door"; flock 8
  until room; do (( SECONDS - t0 > ${WAIT:-540} )) && { echo "Nothing was started: for $((SECONDS - t0)) seconds the graphics card had no room for one more game"; exit 1; }; sleep 2; done
  sleep 6 9>&- >/dev/null 2>&1 & exec 8>&-
  (( SECONDS - t0 > 5 )) && echo "waited $((SECONDS - t0))s for other scripted games"
  game+=(--audio-driver Dummy)
  if command -v kwin_wayland >/dev/null && command -v dbus-run-session >/dev/null; then
    # A private desktop of its own: no window on the player's screen, no stolen keyboard, no slowing down when hidden.
    { echo '#!/usr/bin/env bash'; printf '%q ' nice -n 5 "${game[@]}" --display-driver x11 -- "${play[@]}"; printf '>%q 2>&1\necho $? >%q\n' "$log" "$tmp/code"; } >"$tmp/go"; chmod +x "$tmp/go"
    nice -n 5 dbus-run-session --config-file="$PWD/tools/playtest-bus.conf" -- kwin_wayland --virtual --xwayland --no-lockscreen --no-global-shortcuts --width "${screen%x*}" --height "${screen#*x}" --socket "macrocraft-$$" --exit-with-session "$tmp/go" >/dev/null 2>&1 9>&-
    code=$(cat "$tmp/code" 2>/dev/null || echo 1)
  else
    nice -n 5 "${game[@]}" -- "${play[@]}" >"$log" 2>&1 9>&-; code=$?
  fi
fi
[ -s "$log" ] || { echo "The game did not start"; exit 1; }
# Where nothing is drawn there is no clipboard, and the engine says so whenever somebody pastes into a text field. That is no mistake of the game, and every other error still counts.
[ -n "${BLIND:-}" ] && sed -i '/^ERROR: Clipboard is not supported by this display server/,+1d' "$log"
grep -vE '^\s*$|Vulkan|Godot Engine|macrocraft: boot|dbind-WARNING' "$log" | head -"${SAY:-40}"
[ "$code" -eq 124 ] && echo "TIMED OUT"
grep -qE 'ERROR|Exception' "$log" && exit 1
exit "$code"
