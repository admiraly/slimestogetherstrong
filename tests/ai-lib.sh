# Shared by the tests of the AI player (see lib.sh, which this sources): its game logs to $RUN/ai and takes test commands there too
. "$(dirname "$0")/lib.sh"
DATA="$GAME/SlimesTogetherStrong/AiPlayer"
trap 'cleanup; pkill -9 -f "$DATA/player.log"; cp --remove-destination "$DATA/player.log" "$RUN/ai/player.log" 2>/dev/null' EXIT # it should have ended with the host's game. The next run writes over its log
helper() { ask "${2:-host}" "helper ${1:-}"; } # [order [name]]: asks it for this, as that player; what is known of it
place() { ask "$1" pos | cut -d' ' -f1-3; } # name
metres() { awk -v a="$1" -v b="$2" 'BEGIN { if (a == "" || b == "") { print 999999; exit } split(a, p, " "); split(b, q, " "); printf "%.1f", sqrt((p[1]-q[1])^2 + (p[2]-q[2])^2 + (p[3]-q[3])^2) }'; } # between two places
apart() { metres "$(place "$1")" "$(place "$2")"; } # two names: metres
tap() { send "$1" "hold $2"; sleep 0.3; send "$1" release; sleep 0.3; } # name, action: press its key
until_ai() { # what, regex, seconds, [name]: until this player sees the AI player like this
  local end=$((SECONDS + $3)) now
  until now=$(helper '' "${4:-host}"); grep -qE "$2" <<<"$now"; do ((SECONDS >= end)) && { fail "$1: '$now' after $3s"; return 1; }; sleep 0.3; done
  echo "ok   $1: $now (${SECONDS}s)"
}
is_near() { # what, name, name, metres, seconds: they get this close
  local end=$((SECONDS + $5)) d
  until d=$(apart "$2" "$3"); awk -v d="$d" -v m="$4" 'BEGIN { exit !(d <= m) }'; do ((SECONDS >= end)) && { fail "$1: $d m"; return 1; }; sleep 0.3; done
  echo "ok   $1: $d m (${SECONDS}s)"
}
stored() { local all n; all=$(ask "${FROM:-host}" "collector $1"); [[ $all == *storage=* ]] || { echo 'no answer'; return; }; for n in "${@:2}"; do echo "$n:$(grep -oE "[=,]${n}x[0-9]+" <<<"$all" | grep -oE '[0-9]+$' || echo 0)"; done | xargs; } # plot, type...: how many of each
holds() { # what, plot, "type:count ...": what a silo should hold now
  local end=$((SECONDS + 5)) now types; types=$(sed -E 's/:[0-9]+//g' <<<"$3")
  until now=$(stored "$2" $types); [[ $now == "$3" ]]; do ((SECONDS >= end)) && { fail "$1: '$now' and '$3' (the AI player's game: $(FROM=ai stored "$2" $types))"; return; }; sleep 0.3; done
  echo "ok   $1: $now"
}
there() { local all; all=$(ask host "count ${2:-300}"); [[ $all == r=* ]] && { grep -oE " $1=[0-9]+" <<<"$all" || echo =0; } | cut -d= -f2 || echo 'no answer'; } # type, [metres]: how many lie or walk around
lines() { wc -l <"$RUN/ai/player.log"; } # how many its log has
since() { tail -n +$(($1 + 1)) "$RUN/ai/player.log" | grep -cE "$2"; } # lines, regex: how often its log has had this since then
job() { # what, order, seconds, its last words ("one|other": either), [name]: asks for it and waits until it's done. TRIES=n: up to n times, for what is up to chance
  local log="$RUN/ai/player.log" n end now tries=${TRIES:-1}
  while :; do
    n=$(wc -l <"$log") end=$((SECONDS + $3)); helper "$2" "${5:-host}" >/dev/null
    until now=$(tail -n +$((n + 1)) "$log" | grep -oE "${2%% *} ended: .*"); [[ -n $now ]]; do ((SECONDS >= end)) && { fail "$1: '$(helper)' after $3s"; return; }; sleep 0.3; done
    sleep 0.5; now=${now#* ended: } now=${now%% }
    [[ "|$4|" == *"|$now|"* ]] && { echo "ok   $1 (${SECONDS}s): $now"; return; }
    ((--tries > 0)) || { fail "$1 (${SECONDS}s): '$now' and '$4'"; return; }
    echo "     once more: $now"
  done
}
ai_games() { pgrep -f "$DATA/player.log" | wc -l; } # how many of its games run
checked() { [[ -s $DATA/player.log ]] || return 0; local errors; errors=$(errors_in "$DATA/player.log" | cut -c1-200 | sort | uniq -c | head -5); [[ -z $errors ]] || { fail 'ai: errors in the log of its last game'; echo "$errors"; }; rm -f "$DATA/player.log"; }
comes() { checked; helper Call >/dev/null; until_ai 'the AI player is coming' '^Coming' 5; same 'its game runs' "$(ai_games)" 1; until_ai 'the AI player is here' '^Here' 90 && await ai 'Come ended: done' 30 && until_ai 'it came to who called it' '^Here Wait -' 5 || exit 1; }
walked() { same 'it got nowhere in another way than a player' "$(grep -c 'through space .* BY NOTHING' "$RUN/ai/player.log")" 0; } # it walks, takes teleporters, goes home or to a player
start_alone() { # options...: a single-player game that hosts nothing
  mkdir -p "$RUN/host/saves" "$RUN/ai"; cp -a "$SAVES/." "$RUN/host/saves/"
  find "$GAME/SlimesTogetherStrong" \( -name '51e7e5a1-0000-4000-8000-000000000a11.json*' -o -name "$GUEST_ID.json*" \) -delete 2>/dev/null # it and the guest as an earlier run left them
  rm -f "$DATA/player.log"; ln -s "$DATA/player.log" "$RUN/ai/player.log"
  start host -srmp-host none -srmp-code $CODE "$@"
  await host 'scene .* -> 3 ' 60 || exit 1
  sleep 4; send host tough # knocked out, they would sleep until the next morning
}
