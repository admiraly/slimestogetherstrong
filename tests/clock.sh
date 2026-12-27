#!/usr/bin/env bash
# Sleeping and dying skip time ahead for everyone. When both do it at once, both clocks must end at the later time, nobody may stay
# frozen, and time may never run back.
# Usage: tests/clock.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"

clocks() { # sets H and G to the hour in each game, HOST and GUEST to the rest
  send host clock; send guest clock; sleep 1
  read -r H HOST <<<"$(last host '\] clock ')"; read -r G GUEST <<<"$(last guest '\] clock ')"
}
both_at() { # what, hours after START both must have reached at least and at most
  clocks
  awk -v h="$H" -v g="$G" -v s="$START" -v a="$2" -v b="$3" 'BEGIN { d = h - g; exit !(d < 0.1 && d > -0.1 && h >= s + a && h <= s + b) }' &&
    echo "ok   $1: $START, then $H and $G" || fail "$1: $START, then $H and $G"
  same 'awake and quiet (host, guest)' "$HOST | $GUEST" 'skipping=False waiting=False sound=False | skipping=False waiting=False sound=False'
}

start_both $CODE "$@"
join; sleep 3
clocks; START=$H
send guest 'die 2'; sleep 0.3; send host 'sky 10'; sleep 12
both_at 'the guest died just before the host slept longer' 10 11.5
clocks; START=$H
send host 'die 2'; sleep 0.3; send guest 'sky 10'; sleep 12
both_at 'the host died just before the guest slept longer' 10 11.5
clocks; START=$H
send host 'sky 4'; sleep 0.3; send guest 'sky 12'; sleep 12
both_at 'the guest slept longer than the host' 12 17.5
clocks; START=$H
send guest 'sky 4'; sleep 0.3; send host 'sky 12'; sleep 12
both_at 'the host slept longer than the guest' 12 17.5
finish
