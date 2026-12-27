#!/usr/bin/env bash
# A guest on a bad connection (tests/badnet.py): both players change things during and right after dropouts of 2, 5 and 10
# seconds. Both sides must end up equal, and nobody may be disconnected. Then the guest leaves during a dropout, so the host
# never hears of it, and must still be let in again right away.
# Usage: tests/badnet.sh [options for tests/badnet.py]   (see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
JOIN_PORT=$((PORT + 1))
mkfifo "$RUN/dropouts"
python3 "$(dirname "$0")/badnet.py" "$JOIN_PORT" "$PORT" "$@" <"$RUN/dropouts" >"$RUN/badnet.log" 2>&1 9>&- &
pids+=($!); exec 8>"$RUN/dropouts"

asked=0
ask_both() { # test commands: returns once both games have answered them
  local game; asked=$((asked + 1))
  for game in host guest; do send $game "$1"$'\ncurrency'; done
  for game in host guest; do await $game 'AUTOTEST\] currency' 15 $asked >/dev/null; done
}
actors() { # game, type: the ids of the actors of that type in the last answer
  tac "$RUN/$1/player.log" | sed "/\] > where $2 /q" | grep -oE "where $2#-?[0-9]+" | cut -d'#' -f2 | sort | xargs
}
dropout() { echo "$1" >&8; dropouts=$((dropouts + 1)); sleep 0.3; } # seconds
dropout_over() { until (($(grep -c 'dropout over' "$RUN/badnet.log") == dropouts)); do sleep 0.05; done; }
dropouts=0

start_both $CODE
join; sleep 3
ask_both $'pos\nplots'
read -r x y z _ < <(last host 'AUTOTEST\] pos ')
send guest "tp $x $y $z"; sleep 1
at="$x $((${y%.*} + 3)) $z"
missing=() # "PLOT UPGRADE" for the upgrades that can still be bought
while IFS=: read -r plot what; do
  case $what in CORRAL*) could=(WALLS MUSIC_BOX AIR_NET SOLAR_SHIELD) ;; GARDEN*) could=(SPRINKLER SCARESLIME MIRACLE_MIX) ;; *) continue ;; esac
  for upgrade in "${could[@]}"; do [[ $what == *$upgrade* ]] || missing+=("$plot $upgrade"); done
done < <(last host 'AUTOTEST\] plots ' | tr -d ' ' | tr '|' '\n')
((${#missing[@]} >= 9)) || { fail "the save has only ${#missing[@]} plot upgrades left to buy"; exit 1; }

n=0
for seconds in 2 5 10; do
  echo "--- a dropout of $seconds s"
  buy=("${missing[@]:n*3:3}") n=$((n + 1))
  dropout $seconds
  send host $'money 1000\n'"spawn BIG_ROCK_TOY 2 $at"$'\n'"plotupgrade ${buy[0]}"
  send guest $'money 100\n'"spawn CRYSTAL_BALL_TOY 2 $at"$'\n'"vacset 0 PINK_SLIME $((10 + n))"$'\n'"plotupgrade ${buy[1]}"
  dropout_over
  send host $'money -10\nspawn BIG_ROCK_TOY 1'
  send guest $'money -1\nspawn CRYSTAL_BALL_TOY 1\n'"plotupgrade ${buy[2]}"
  sleep 3
  ask_both $'where BIG_ROCK_TOY 200\nwhere CRYSTAL_BALL_TOY 200\nplots\nnetstats'
  same money "$(last host 'AUTOTEST\] currency ')" "$(last guest 'AUTOTEST\] currency ')"
  for type in BIG_ROCK_TOY CRYSTAL_BALL_TOY; do
    same $type "$(actors host $type)" "$(actors guest $type)"
    same "how many" "$(actors host $type | wc -w)" $((n * 3))
  done
  plots=$(last host 'AUTOTEST\] plots ')
  [[ $plots == "$(last guest 'AUTOTEST\] plots ')" ]] && echo 'ok   plots' || fail "plots: host '$plots' and guest '$(last guest 'AUTOTEST\] plots ')'"
  for upgrade in "${buy[@]}"; do grep -qE "${upgrade% *}:[A-Z]+\[[A-Z0-9_,]*${upgrade#* }" <<<"$plots" || fail "$upgrade was never built"; done
  send host save; await host 'AUTOTEST\] saved' 20 $n >/dev/null
  same "the guest's vacpack at the host" "$(grep -ohE '"Id":3,"Count":[0-9]+' "$GAME/SlimesTogetherStrong"/*/$GUEST_ID.json)" "\"Id\":3,\"Count\":$((10 + n))"
  same 'times anyone was disconnected' "$(cat "$RUN"/{host,guest}/player.log | grep -cE 'Disconnected|Player disconnected')" 0
done

echo '--- how soon the other player is up to date again after a short dropout'
send host "spin 60 0 4"; sleep 3
usual=$(ask guest 'behind host')
dropout 0.9; dropout_over; sleep 6
late=$(ask guest 'behind host')
((late <= 45)) && echo "ok   the host is drawn 0.$(printf %02d "$late") s behind, 0.$(printf %02d "$usual") s before the dropout" || fail "the host is drawn $late hundredths of a second behind, $usual before the dropout"
send host "spin 0"; send host "tp $x $y $z"; sleep 1

echo '--- the guest leaves without the host hearing of it'
dropout 2
send guest disconnect; await guest 'scene .* -> 2 ' 10 2
dropout_over
join 2; sleep 2
send guest vac; await guest 'vac DEFAULT' 10 >/dev/null
same "the guest's vacpack after coming back" "$(last guest 'vac DEFAULT ' | cut -d' ' -f1)" PINK_SLIMEx$((10 + n))
echo '--- the relay'; cat "$RUN/badnet.log"
finish
