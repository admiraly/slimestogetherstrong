#!/usr/bin/env bash
# The ping: both players mark things for each other, with the keyboard and a controller. A mark has the thing's name and distance, follows it, is heard
# by the other player and ends after ten seconds. It isn't shown to a player in another part of the world.
# Usage: tests/ping.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
EXPECTED='Refused: ' # the bad packet
tap() { send "$1" "hold $2"; sleep 0.3; send "$1" release; sleep 0.3; } # name, action: press its key
names() { ask "$1" pings | sed -E 's/ [0-9]+ m//g; s/^$/none/'; } # name: the marks without the distance
metres() { ask "$1" pings | grep -oE '[0-9]+ m' | head -1 | cut -d' ' -f1; }
about() { awk -v a="$2" -v b="$3" 'BEGIN { exit !(a != "" && a - b <= 3 && b - a <= 3) }' && echo "ok   $1: $2 m" || fail "$1: $2 m and not $3 m"; } # what, metres, expected
heard() { grep -c 'Ping heard: True' "$RUN/$1/player.log"; }

start_both $CODE "$@"
join
for n in host guest; do send $n tough; done
send host 'tp 107 14 -128'; send guest 'tp 107 14 -108'; settle 1
send host 'spawn BOOM_SLIME 1 107 13 -122'; settle 1.5; send host 'aim BOOM_SLIME'; sleep 0.5
tap host SlimesTogetherPing; arrived; for n in host guest; do same "$n: the slime is marked" "$(names $n)" '1 Boom Slime'; done
same 'only the guest heard it' "$(heard host)$(heard guest)" 01
slime=$(ask host 'where BOOM_SLIME 60' | sed 's/.*#//; s/ .*//')
send host 'aim off'; send host "carry $slime 107 13 -98"; settle 1
for n in host guest; do same "$n: it is still marked" "$(names $n)" '1 Boom Slime'; done
about 'far from the host' "$(metres host)" 30; about 'and less from the guest' "$(metres guest)" 10

send guest 'aim BOOM_SLIME'; sleep 0.5; send guest 'pad DPadLeft'; sleep 0.3; send guest pad; arrived
for n in host guest; do same "$n: both marked it" "$(names $n)" '1 Boom Slime | 2 Boom Slime'; done
same 'and now the host heard it' "$(heard host)$(heard guest)" 11
tap guest Jump; send guest 'aim off'; sleep 10; for n in host guest; do same "$n: after ten seconds" "$(names $n)" none; done

send host 'goto DESERT 119.9 1077 917.5'; settle 2; send host 'aim off'; tap host SlimesTogetherPing; arrived
same 'the ground has no name' "$(names host)" '1 host'; same 'nothing to see in another part of the world' "$(names guest)" '1 host hidden'
same 'or to hear' "$(heard host)$(heard guest)" 11
long=$(printf 'x%.0s' {1..90}); send guest "packet Ping {\"Player\":1,\"RegionSet\":1,\"Name\":\"$long\"}"; send guest 'packet Ping {"RegionSet":200,"Name":"x"}'; arrived
same 'a name is cut short, and nobody pings as another' "$(names host)" "1 host | 2 ${long:0:60}"
same 'refused' "$(grep -c 'Refused: ' "$RUN/host/player.log")" 1

send guest disconnect; sleep 1; same "a player's mark goes with them" "$(names host)" '1 host'
finish
