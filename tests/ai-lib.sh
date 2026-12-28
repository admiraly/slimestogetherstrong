# Shared by the tests of the AI player (see lib.sh, which this sources): its game logs to $RUN/ai and takes test commands there too
. "$(dirname "$0")/lib.sh"
DATA="$GAME/SlimesTogetherStrong/AiPlayer"
helper() { ask "${2:-host}" "helper ${1:-}"; } # [order [name]]: asks it for this, as that player; what is known of it
place() { ask "$1" pos | cut -d' ' -f1-3; } # name
apart() { awk -v a="$(place "$1")" -v b="$(place "$2")" 'BEGIN { split(a, p, " "); split(b, q, " "); printf "%.1f", sqrt((p[1]-q[1])^2 + (p[2]-q[2])^2 + (p[3]-q[3])^2) }'; } # two names: metres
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
stored() { local all n; all=$(ask host "collector $1"); for n in "${@:2}"; do echo "$n:$(grep -oE "[=,]${n}x[0-9]+" <<<"$all" | grep -oE '[0-9]+$' || echo 0)"; done | xargs; } # plot, type...: how many of each
there() { ask host "count ${2:-300}" | grep -oE "(^| )$1=[0-9]+" | cut -d= -f2; } # type, [metres]: how many lie or walk around
job() { # what, order, seconds, its last words, [name]: asks for it and waits until it's done
  local log="$RUN/ai/player.log" n end=$((SECONDS + $3)) now; n=$(wc -l <"$log"); helper "$2" "${5:-host}" >/dev/null
  until now=$(tail -n +$((n + 1)) "$log" | grep -oE "${2%% *} ended: .*"); [[ -n $now ]]; do ((SECONDS >= end)) && { fail "$1: '$(helper)' after $3s"; return; }; sleep 0.3; done
  sleep 0.5; same "$1 (${SECONDS}s)" "${now%% }" "${2%% *} ended: $4"
}
ai_games() { pgrep -f "$DATA/player.log" | wc -l; } # how many of its games run
comes() { rm -f "$DATA/player.log"; helper Call >/dev/null; until_ai 'the AI player is coming' '^Coming' 5; until_ai 'the AI player is here' '^Here' 90 && await ai 'Come ended: done' 30 && until_ai 'it came to who called it' '^Here Wait -' 5 || exit 1; }
start_alone() { # options...: a single-player game that hosts nothing
  mkdir -p "$RUN/host/saves" "$RUN/ai"; cp -a "$SAVES/." "$RUN/host/saves/"
  find "$GAME/SlimesTogetherStrong" \( -name '51e7e5a1-0000-4000-8000-000000000a11.json*' -o -name "$GUEST_ID.json*" \) -delete 2>/dev/null # it and the guest as an earlier run left them
  rm -f "$DATA/player.log"; ln -s "$DATA/player.log" "$RUN/ai/player.log"
  start host -srmp-host none -srmp-code $CODE "$@"
  await host 'scene .* -> 3 ' 60 || exit 1
  sleep 4
}
