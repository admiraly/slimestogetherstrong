#!/usr/bin/env bash
# Joining, being refused, seeing the same world, hosting again and coming back.
# Usage: tests/coop.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"

# A wrong code is refused, the right one lets the guest in.
start_both HGFEDCBA "$@"
send guest "join 127.0.0.1:$PORT"
await guest "Disconnected: That join code isn't right" 15 || exit 1
join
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
join 2
sleep 3
send guest vac
await guest 'vac DEFAULT' 10
same "the guest's first slot" "$(last guest 'vac DEFAULT ' | cut -d' ' -f1)" PINK_SLIMEx7
finish
