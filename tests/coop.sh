#!/usr/bin/env bash
# Runs a host and a guest of the modded game on this PC without a display, and checks that they really play together.
# Usage: tests/coop.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; lag and loss need a Debug build)
#   STS_GAME   a copy of the game with SRML and the mod installed
#   STS_SAVES  a folder with a copy of a save to host; it is copied again, never written to
#   STS_PORT   the UDP port to play on; give runs that overlap different ports and different copies of the game
set -uo pipefail
DEV=${STS_DEV:-$HOME/.local/share/slimestogetherstrong-dev}
GAME=${STS_GAME:-$DEV/game}; PORT=${STS_PORT:-16500}; SAVES=${STS_SAVES:-$DEV/saves}; RUN=$(mktemp -d "$DEV/run-XXXXXX")
pids=(); fails=0
# Batch mode still plays sound, so keep the test games away from the real sound server and give ALSA a silent device.
printf 'pcm.!default { type null }\nctl.!default { type null }\n' >"$RUN/silent.conf"
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done; wait 2>/dev/null; echo "logs: $RUN"; }
trap cleanup EXIT
# One run at a time: more would slow the games down until the tests time out.
exec 9>"$DEV/running"; flock 9
SECONDS=0

start() { # name, options...
  local n=$1; shift
  mkdir -p "$RUN/$n/config" "$RUN/$n/saves"
  (cd "$GAME" && XDG_CONFIG_HOME="$RUN/$n/config" PULSE_SERVER=unix:/nonexistent PIPEWIRE_REMOTE=/nonexistent \
    ALSA_CONFIG_PATH="$RUN/silent.conf" exec nice -n 5 ./SlimeRancher.x86_64 -batchmode -nographics \
    -logFile "$RUN/$n/player.log" -srmp-savedir "$RUN/$n/saves" -srmp-user "$n" -srmp-cmdfile "$RUN/$n/cmd" "$@") >"$RUN/$n/stdout.log" 2>&1 9>&- &
  pids+=($!)
}
await() { # name, regex, seconds, [nth match]: returns as soon as the log has it
  local end=$((SECONDS + $3)) n
  until n=$(grep -cE "$2" "$RUN/$1/player.log" 2>/dev/null); ((n >= ${4:-1})); do
    ((SECONDS >= end)) && { echo "FAIL $1: no '$2' (${4:-1}x) within $3s"; fails=$((fails + 1)); return 1; }
    sleep 0.25
  done
  echo "ok   $1: $2 (${SECONDS}s)"
}
last() { grep -E "$2" "$RUN/$1/player.log" | tail -1 | sed -E "s/.*$2//; s/ +$//"; } # name, regex: what follows the last match
same() { [[ -n $2 && $2 == "$3" ]] && echo "ok   $1: $2" || { echo "FAIL $1: '$2' and '$3'"; fails=$((fails + 1)); }; }
send() { printf '%s\n' "$2" >"$RUN/$1/cmd.tmp" && mv "$RUN/$1/cmd.tmp" "$RUN/$1/cmd"; }

CODE=ABCDEFGH WRONG=HGFEDCBA GUEST_ID=5757ac1e-0000-4000-8000-000000000001
mkdir -p "$RUN/host/saves"; cp -a "$SAVES/." "$RUN/host/saves/"
find "$GAME/SlimesTogetherStrong" -name "$GUEST_ID.json*" -delete 2>/dev/null # this test's own guest, from an earlier run
start host -srmp-host $PORT -srmp-code $CODE "$@"
start guest -srmp-code $WRONG -srmp-uuid $GUEST_ID "$@" # boots at the same time, joins once the host is up
await host 'hosting on' 60 || exit 1
await guest 'scene .* -> 2 ' 30 || exit 1

# A wrong code is refused, the right one lets the guest in.
send guest "join 127.0.0.1:$PORT"
await guest "Disconnected: That join code isn't right" 15 || exit 1
send guest "join 127.0.0.1:$PORT $CODE"
await guest 'scene .* -> 3 ' 40 || exit 1
await guest 'multiplayer fully loaded' 40 || exit 1
sleep 4 # let the guest's world sync
send host $'currency\nnetstats\ncount 60'; send guest $'currency\nnetstats\ncount 60\nvacset 0 PINK_SLIME 7'
await host 'AUTOTEST.*count' 10; await guest 'vacset done' 10
same 'both see the same money' "$(last host 'AUTOTEST\] currency ')" "$(last guest 'AUTOTEST\] currency ')"
sleep 1

# The host stops hosting and starts again. The guest is sent to the menu, comes back and still has its vacpack.
send host stophosting
await host 'stopped hosting' 10
same 'actors still shared after hosting stopped' "$(last host 'actors with a network part: ')" 0
await guest 'scene .* -> 2 ' 30 2 || exit 1
send host "host $PORT"
await host 'doubled actors' 15
same 'actors shared twice after hosting again' "$(last host 'doubled actors: ')" 0
sleep 4 # the menu has to settle before it can join again
send guest "join 127.0.0.1:$PORT $CODE"
await guest 'scene .* -> 3 ' 40 2 || exit 1
await guest 'multiplayer fully loaded' 40 2 || exit 1
sleep 3
send guest vac
await guest 'vac DEFAULT' 10
same "the guest's first slot" "$(last guest 'vac DEFAULT ' | cut -d' ' -f1)" PINK_SLIMEx7
for n in host guest; do
  echo "--- $n"; grep AUTOTEST "$RUN/$n/player.log" | tail -n +3 | cut -c1-240 | tail -40
  errors=$(grep -E '(Exception|Error)' "$RUN/$n/player.log" | cut -c1-200 | sort | uniq -c | sort -rn | head -15)
  [[ -z $errors ]] && echo "ok   $n: no errors in its log" || { echo "FAIL $n: errors in its log"; echo "$errors"; fails=$((fails + 1)); }
done
((fails)) && echo "FAILED: $fails" || echo PASSED
exit $((fails > 0))
