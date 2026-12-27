#!/usr/bin/env bash
# Runs a host and a guest of the modded game on this PC without a display, and checks that they really play together.
# Usage: tests/coop.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; lag and loss need a Debug build)
#   STS_GAME   a copy of the game with SRML and the mod installed
#   STS_SAVES  a folder with a copy of a save to host; it is copied again, never written to
set -uo pipefail
DEV=${STS_DEV:-$HOME/.local/share/slimestogetherstrong-dev}
GAME=${STS_GAME:-$DEV/game}; SAVES=${STS_SAVES:-$DEV/saves}; RUN=$(mktemp -d "$DEV/run-XXXXXX")
pids=(); fails=0
# Batch mode still plays sound, so keep the test games away from the real sound server and give ALSA a silent device.
printf 'pcm.!default { type null }\nctl.!default { type null }\n' >"$RUN/silent.conf"
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done; wait 2>/dev/null; echo "logs: $RUN"; }
trap cleanup EXIT

start() { # name, options...
  local n=$1; shift
  mkdir -p "$RUN/$n/config" "$RUN/$n/saves"
  (cd "$GAME" && XDG_CONFIG_HOME="$RUN/$n/config" PULSE_SERVER=unix:/nonexistent PIPEWIRE_REMOTE=/nonexistent \
    ALSA_CONFIG_PATH="$RUN/silent.conf" exec ./SlimeRancher.x86_64 -batchmode -nographics \
    -logFile "$RUN/$n/player.log" -srmp-savedir "$RUN/$n/saves" -srmp-user "$n" -srmp-cmdfile "$RUN/$n/cmd" "$@") >"$RUN/$n/stdout.log" 2>&1 &
  pids+=($!)
}
await() { # name, regex, seconds: returns as soon as the log has it, or the game dies
  local end=$((SECONDS + $3))
  until grep -qE "$2" "$RUN/$1/player.log" 2>/dev/null; do
    ((SECONDS >= end)) && { echo "FAIL $1: no '$2' within $3s"; fails=$((fails + 1)); return 1; }
    sleep 0.25
  done
  echo "ok   $1: $2 (${SECONDS}s)"
}
send() { printf '%s\n' "$2" >"$RUN/$1/cmd.tmp" && mv "$RUN/$1/cmd.tmp" "$RUN/$1/cmd"; }

mkdir -p "$RUN/host/saves"; cp -a "$SAVES/." "$RUN/host/saves/"
start host -srmp-host auto "$@"
start guest "$@" # boots at the same time, joins once the host is up
await host 'hosting on' 60 || exit 1
await guest 'scene .* -> 2 ' 30 || exit 1
send guest 'join 127.0.0.1'
await guest 'scene .* -> 3 ' 40 || exit 1
sleep 6 # let the guest's world load and sync
send host $'currency\nstats\nnetstats\ncount 60'; send guest $'currency\nstats\nnetstats\ncount 60'
await host 'AUTOTEST.*count' 10; await guest 'AUTOTEST.*count' 10
sleep 1
for n in host guest; do
  echo "--- $n"; grep AUTOTEST "$RUN/$n/player.log" | tail -n +3 | cut -c1-240 | tail -40
  echo "--- $n errors"; grep -E '(Exception|Error)' "$RUN/$n/player.log" | cut -c1-200 | sort | uniq -c | sort -rn | head -15
done
exit $((fails > 0))
