#!/usr/bin/env bash
# One of the two is gone at the worst moment: the host while the guest is on the loading screen, a new guest right after
# loading, and a guest with an item on its way out of a silo. Nobody may get stuck and nothing may get lost.
# Usage: tests/lost.sh [loading|new|silo]   (see tests/lib.sh for the setup; the parts don't need each other)
. "$(dirname "$0")/lib.sh"
SILO=plot0359741256
EXPECTED='Failed to send packet|Connection refused|ErrorUI'
menu() { tac "$RUN/guest/player.log" | sed '/\] > ui/q'; } # what the guest had on screen at the last "ui"
in_menu() { await guest 'scene .* -> 2 ' 60 "$1" && sleep 3 && send guest ui && sleep 1; } # nth time

loading() {
  mkdir -p "$RUN/guest/saves"; cp -a "$SAVES/." "$RUN/guest/saves/"
  start_both $CODE
  send guest "join 127.0.0.1:$PORT $CODE"
  await guest ' Connected: Connected to' 20 || exit 1
  sleep 0.5; send host stophosting
  await guest 'Lost the host while loading' 60; in_menu 2
  send guest 'tree ErrorUI(Clone) 6'; sleep 1
  grep -q 'AUTOTEST\] tree .*"The host closed the game or stopped hosting' "$RUN/guest/player.log" && echo 'ok   the guest reads why' || fail 'the guest reads no reason'
  send guest 'press OK'; sleep 1; send guest 'press Continue'
  await guest 'scene .* -> 3 ' 30 2 && echo 'ok   the guest can play their own save'
}

new() { # the lag makes the world take seconds to arrive
  start_both $CODE -srmp-lag 700
  send guest "join 127.0.0.1:$PORT $CODE"
  await guest 'Loaded the game in' 60 || exit 1
  sleep 0.9; send guest disconnect # the host knows it has loaded, but not yet where it is
  await host 'Player disconnected' 30; send host save; await host 'AUTOTEST\] saved' 20
  await guest 'scene .* -> 2 ' 20 2; sleep 3
  join 1; sleep 4; send guest pos; await guest '\] pos ' 5
  read -r x y z _ <<<"$(last guest '\] pos ')"; echo "     the guest is at $x $y $z"
  awk -v x="$x" -v y="$y" -v z="$z" 'BEGIN { exit !(y > 5 && x*x + z*z > 100) }' && echo 'ok   the guest starts at the ranch' || fail 'the guest is under the reef'
}

silo() {
  start_both $CODE -srmp-lag 700; local guest=${pids[-1]} before after
  pogos() { send host 'tally POGO_FRUIT'; sleep 1; last host '\] tally POGO_FRUIT ' | grep -oE '(shared|stored)=[0-9]+' | cut -d= -f2 | xargs; } # in the world and storage together, in storage
  join; sleep 4
  before=$(pogos); send guest "take $SILO 4"; await guest '\] take ' 10; sleep 0.9; kill -9 "$guest" # the request has arrived, the item is on its way
  await host 'Player disconnected' 40; sleep 2; after=$(pogos)
  same 'pogo fruit there are' "${before% *}" "${after% *}"
  same 'pogo fruit in storage, one less' "$((${before#* } - 1))" "${after#* }"
}

if [[ ${1:-} ]]; then "$1"; finish; fi
for part in loading new silo; do bash "$0" $part || fails=$((fails + 1)); done
exit $((fails > 0))
