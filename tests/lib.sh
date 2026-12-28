# Shared by the two-player tests: runs a host and a guest of the modded game on this PC, silent and without a display.
# A test sources this, starts the games, checks things with await and same, and ends with finish.
#   STS_GAME   a copy of the game with SRML and a Debug build of the mod installed
#   STS_SAVES  a folder with a copy of a save to host; it is copied again, never written to
#   STS_PORT   the UDP port to play on; runs at the same time each need their own port and their own copy of the game
#   STS_RUNS   how many runs may go on at once (about 3 processor cores and 4 GB of memory each)
set -uo pipefail
DEV=${STS_DEV:-$HOME/.local/share/slimestogetherstrong-dev}
GAME=${STS_GAME:-$DEV/game}; PORT=${STS_PORT:-16500}; RUNS=${STS_RUNS:-3}; SAVES=${STS_SAVES:-$DEV/saves}; RUN=$(mktemp -d "$DEV/run-XXXXXX")
CODE=ABCDEFGH GUEST_ID=5757ac1e-0000-4000-8000-000000000001
HOST_VIA=() # a command to start the host through
pids=(); fails=0
cleanup() { for p in "${pids[@]}"; do kill "$p" 2>/dev/null; done; wait 2>/dev/null; echo "logs: $RUN"; }
trap cleanup EXIT
# A few runs at a time: more would slow the games down until the tests time out.
until for i in $(seq "$RUNS"); do exec 9>"$DEV/running-$i"; flock -n 9 && break; done; do sleep 1; done
SECONDS=0

start() { # name, options...: without any sound device, as batch mode still plays sound (with ALSA's null device its sound thread never sleeps)
  local n=$1 via=(); shift
  [[ $n == host ]] && via=("${HOST_VIA[@]}")
  mkdir -p "$RUN/$n/config" "$RUN/$n/saves"
  (cd "$GAME" && XDG_CONFIG_HOME="$RUN/$n/config" PULSE_SERVER=unix:/nonexistent PIPEWIRE_REMOTE=/nonexistent \
    ALSA_CONFIG_PATH=/dev/null exec "${via[@]}" env -C "$GAME" nice -n 5 ./SlimeRancher.x86_64 -batchmode -nographics \
    -logFile "$RUN/$n/player.log" -srmp-savedir "$RUN/$n/saves" -srmp-user "$n" -srmp-cmdfile "$RUN/$n/cmd" "$@") >"$RUN/$n/stdout.log" 2>&1 9>&- &
  pids+=($!)
}
start_both() { # guest's join code, options for both games...: returns once the host hosts and the guest is in the menu
  local guest_code=$1; shift
  mkdir -p "$RUN/host/saves"; cp -a "$SAVES/." "$RUN/host/saves/"
  find "$GAME/SlimesTogetherStrong" -name "$GUEST_ID.json*" -delete 2>/dev/null # this guest as an earlier run left it
  start host -srmp-host "$PORT" -srmp-code $CODE "$@"
  start guest -srmp-code "$guest_code" -srmp-uuid $GUEST_ID "$@"
  await host 'hosting on' 60 || exit 1
  await guest 'scene .* -> 2 ' 30 || exit 1
}
join() { # [nth time]: the guest joins and has received the whole world
  send guest "join 127.0.0.1:${JOIN_PORT:-$PORT} $CODE"
  await guest 'multiplayer fully loaded' 60 "${1:-1}" || exit 1
}
send() { # name, test commands (see AutoTest.cs), one per line: after the game has read the ones before
  local i; for i in {1..100}; do [[ -e $RUN/$1/cmd ]] || break; sleep 0.05; done
  printf '%s\n' "$2" >"$RUN/$1/cmd.tmp" && mv "$RUN/$1/cmd.tmp" "$RUN/$1/cmd"
}
await() { # name, regex, seconds, [nth match]: returns as soon as the log has it
  local end=$((SECONDS + $3)) n
  until n=$(grep -cE "$2" "$RUN/$1/player.log" 2>/dev/null); ((n >= ${4:-1})); do
    ((SECONDS >= end)) && { fail "$1: no '$2' (${4:-1}x) within $3s"; return 1; }
    sleep 0.25
  done
  echo "ok   $1: $2 (${SECONDS}s)"
}
last() { grep -E "$2" "$RUN/$1/player.log" | tail -1 | sed -E "s/.*$2//; s/ +$//"; } # name, regex: what follows the last match
ask() { # name, command: its result, without the command's name
  local log="$RUN/$1/player.log" n line i
  n=$(wc -l <"$log"); send "$1" "$2"
  for i in {1..40}; do
    line=$(tail -n +$((n + 1)) "$log" | grep -F "[AUTOTEST] ${2%% *} " | tail -1)
    [[ -n $line ]] && { sed -E "s/.*AUTOTEST\] ${2%% *} //; s/ +$//" <<<"$line"; return; }
    sleep 0.1
  done
}
marks=0
arrived() { # returns once each side has handled all the other sent before
  while [[ -e $RUN/host/cmd || -e $RUN/guest/cmd ]]; do sleep 0.05; done
  send guest "mark $((++marks))"
  await guest "mark $marks is back" 60 >/dev/null || { echo "FAIL guest: a message to the host didn't come back"; exit 1; }
}
settle() { arrived; sleep "$1"; arrived; } # seconds the game itself needs for what it's doing
at_once() { # host's command, guest's command: both run in the same moment
  local t=$(($(date +%s%3N) + 1200)); t=${t:0:-3}.${t: -3} # in seconds
  send host "at $t $1"; send guest "at $t $2"
  sleep 1.4
}
same() { [[ -n $2 && $2 == "$3" ]] && echo "ok   $1: $2" || fail "$1: '$2' and '$3'"; } # what, one value, the other
places() { # name, type: actor ID, place and owner of every actor of the type, as that game draws them now
  local log="$RUN/$1/player.log" n i
  n=$(wc -l <"$log"); send "$1" "speed places $2"
  for i in {1..50}; do tail -n +$((n + 1)) "$log" | grep -q "places $2 done" && break; sleep 0.1; done
  tail -n +$((n + 1)) "$log" | grep -oE "place $2#.*" | sed -E 's/[^#]*#(\S+) (\S+) (\S+) (\S+) owner=(\S+).*/\1 \2 \3 \4 \5/'
}
in_place() { # what, type, how many: every actor of the type is at the same place in both games within 5 seconds
  local start=$SECONDS shared off worst disputed
  # When the games disagree on an actor's owner, one ignores the other's positions. That is a fault in the ownership, so those are counted apart.
  while read -r shared off worst disputed <<<"$(LC_ALL=C command join <(places host "$2" | LC_ALL=C sort) <(places guest "$2" | LC_ALL=C sort) |
    awk '($5 "/" $9) !~ /^(L\/R[1-9]|R[1-9]\/L|R0\/R0)$/ { disputed++; next }
      { shared++; d = sqrt(($2-$6)^2 + ($3-$7)^2 + ($4-$8)^2); if (d > 0.05) off++; if (d > worst) worst = d }
      END { print shared + 0, off + 0, worst + 0, disputed + 0 }')"; ((shared < $3 || off > 0)) && ((SECONDS < start + 5)); do sleep 0.5; done
  echo "     $1: $shared shared, $off more than 5 cm off, the worst $worst m, after $((SECONDS - start)) s; $disputed with a disputed owner"
  ((shared >= $3 && off == 0)) && echo "ok   $1" || fail "$1"
}
fail() { echo "FAIL $1"; fails=$((fails + 1)); }
errors_in() { grep -E '(Exception|Error)' "$1" | grep -vE "FMOD failed to initialize the output device|${EXPECTED:-^$}"; } # log file: there is no sound device, see start
finish() { # [names]: shows each side's test output, counts errors in their logs as failures (but not those matching EXPECTED) and ends the test
  local n errors
  for n in ${*:-host guest}; do
    echo "--- $n"; grep AUTOTEST "$RUN/$n/player.log" | tail -n +3 | cut -c1-240 | tail -40
    errors=$(errors_in "$RUN/$n/player.log" | cut -c1-200 | sort | uniq -c | sort -rn | head -15)
    [[ -z $errors ]] && echo "ok   $n: no errors in its log" || { fail "$n: errors in its log"; echo "$errors"; }
  done
  ((fails)) && echo "FAILED: $fails" || echo PASSED
  exit $((fails > 0))
}
