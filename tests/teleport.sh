#!/usr/bin/env bash
# The teleports on the map, home and to the other player: with the mouse, the keyboard and a controller. One arrives next to the other player, on safe
# ground also when that one is in the air. Not out of or into Nimble Valley and the Slimulation, and not if something comes between.
# Usage: tests/teleport.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
EXPECTED='Refused: ' # the bad packets
DESERT='DESERT 119.9 1077 917.5' TRACK='VALLEY -768.5 7 -841.3' MOCHI='VALLEY 234.2 14 -959.4' POND='HOME -444.5 2 583.4'
tap() { send "$1" "hold $2"; sleep 0.3; send "$1" release; sleep 0.3; } # name, action: press its key
open() { tap "$1" OpenMap; } # name
place() { ask "$1" pos | sed -E 's/ localId.*//; s/region=//'; } # name: x y z region
count() { grep -c '\] Teleported ' "$RUN/$1/player.log"; }
apart() { awk -v a="$1" -v b="$2" 'BEGIN { split(a, p, " "); split(b, q, " "); d = sqrt((p[1]-q[1])^2 + (p[2]-q[2])^2 + (p[3]-q[3])^2); printf "%s", p[4] == q[4] ? d : 9999 }'; } # two places: metres
between() { awk -v d="$2" -v a="$3" -v b="$4" 'BEGIN { exit !(d >= a && d <= b) }' && echo "ok   $1: $2 m" || fail "$1: $2 m"; } # what, value, least, most
gone() { await "$1" '\] Teleported ' 12 $((before + 1)); sleep 0.5; } # name: has arrived, since 'before' was counted
goes() { before=$(count "$1"); open "$1"; tap "$1" "$2"; gone "$1"; } # name, action: opens the map, presses the key and arrives
stays() { # what, name, message: a teleport that must not happen, and what the player is told
  same "$1" "$(ask "$2" teleport)" "None $3"; same "$1, still there" "$(count "$2")" "$before"
}

start_both $CODE "$@"
join
for n in host guest; do send $n tough; done
for n in host guest; do open $n; done
same "host's buttons" "$(ask host mapbuttons)" 'F   Teleport to guest | H   Teleport home'
same "guest's buttons" "$(ask guest mapbuttons)" 'F   Teleport to host | H   Teleport home'

before=$(count host); same 'a click on a button' "$(ask host 'clickteleport 1')" 'done'; same 'the map has closed' "$(ask host mapbuttons)" closed
sleep 1.5; same 'after a second or two' "$(ask host teleport | sed 's/[12]$/N/')" 'Counting Teleporting home in N'; gone host
between 'the host is home, next to the new guest' "$(apart "$(place host)" "$(place guest)")" 0.8 2.5

send host "goto $DESERT"; settle 2; before=$(count guest); tap guest SlimesTogetherTeleportToFriend; gone guest
between 'the guest is next to the host in the desert' "$(apart "$(place host)" "$(place guest)")" 0.8 2.5
goes guest SlimesTogetherTeleportHome; between 'the guest is home again' "$(apart "$(place guest)" '89.3 14.7 -144.5 HOME')" 0 2

send guest 'tp 107 14 -108'; settle 1.5; stood=$(place guest); before=$(count host); open host; send host 'pad Action4'; sleep 0.3; send host pad
sleep 2; for _ in {1..5}; do send guest 'tp 107 60 -108'; sleep 0.3; done; gone host
between 'with a controller, to where the guest stood before it flew' "$(apart "$stood" "$(place host)")" 0.8 2.5
tap host Jump # back to the keyboard

send guest "goto $POND"; settle 2.5; same 'the guest is under water' "$(ask guest liquid)" 'water=1 sea=0 under=True'
goes host SlimesTogetherTeleportToFriend; between 'the host visits it' "$(apart "$(place host)" "$(place guest)")" 0.8 3
for n in host guest; do goes $n SlimesTogetherTeleportHome; same "$n is not under water at home" "$(ask $n liquid)" 'water=0 sea=0 under=False'; done

send host "goto $MOCHI"; settle 2; goes guest SlimesTogetherTeleportToFriend
between "at Mochi's ranch" "$(apart "$(place host)" "$(place guest)")" 0.8 2.5
goes guest SlimesTogetherTeleportHome
send host "goto $TRACK"; settle 2; for n in host guest; do open $n; done
same 'in Nimble Valley' "$(ask host mapbuttons)" 'off: No teleporting from Nimble Valley | off: No teleporting from Nimble Valley'
same 'the friend is in Nimble Valley' "$(ask guest mapbuttons)" 'off: host is in Nimble Valley | H   Teleport home'
before=$(count guest); tap guest SlimesTogetherTeleportToFriend; same 'the key does nothing' "$(ask guest teleport)" 'None -'
tap guest SlimesTogetherTeleportHome; gone guest
send host "goto $DESERT"; settle 2; before=$(count guest); open guest; tap guest SlimesTogetherTeleportToFriend; send host "goto $TRACK"; settle 1.5
stays 'the friend went to Nimble Valley' guest 'host is in Nimble Valley'

send host 'goto HOME 107 14 -108'; settle 2; before=$(count guest); open guest; tap guest SlimesTogetherTeleportToFriend; send guest kill; sleep 0.5
stays 'the guest died' guest 'Teleport cancelled'
sleep 14; before=$(count host); was=$(place host)
send guest "$(printf 'packet TeleportAnswer %s\n' '{"Visitor":1,"Place":9}' '{"Visitor":1,"RegionSet":200}' '{"Visitor":1,"Rotation":"NaN"}' '{"Visitor":1,"Position":{"x":50,"y":50,"z":50}}')"; settle 0.5
same 'packets refused' "$(grep -c 'Refused: ' "$RUN/host/player.log")" 3
same 'an answer nobody asked for' "$(count host) $(place host)" "$before $was"

inside() { local i; for i in {1..24}; do [[ $(ask guest inside) == "$1 "* ]] && break; sleep 0.5; done; settle 3; } # True|False: once the way there is over
send guest lab; sleep 2; send guest terminal; inside True; for n in host guest; do open $n; done
same 'in the Slimulation' "$(ask guest mapbuttons)" 'off: No teleporting from the Slimulation | off: No teleporting from the Slimulation'
same 'the friend is in the Slimulation' "$(ask host mapbuttons)" 'off: guest is in the Slimulation | H   Teleport home'
tap host OpenMap; send host 'hold Cancel'; send host release
send guest wayout; inside False
before=$(count host); open host; tap host SlimesTogetherTeleportToFriend; send guest disconnect; sleep 1
stays 'the friend left' host 'guest has left'
finish
