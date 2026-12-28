#!/usr/bin/env bash
# Viktor's Slimulation is the same for everyone inside: exits, Tarr nodes, slimes in disguise and spray stations. A new one is only made up
# when nobody is inside. Players come and go in turn, take things at the same time, and one loses the connection inside.
# Usage: tests/slimulation.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"

enter() { send "$1" lab; sleep 2; send "$1" terminal; is_inside "$1" True; } # name: through the terminal in the lab
leave() { send "$1" wayout; is_inside "$1" False; } # name
is_inside() { # name, True|False: once the way there is over
  local i
  for i in {1..20}; do [[ $(ask "$1" inside) == "$2 "* ]] && { sleep 3; settle 0.5; echo "ok   $1: inside=$2"; return; }; sleep 0.5; done
  fail "$1: inside=$2"
}
made() { ask "$1" made; } # name
part() { grep -o "$2=[^ ]*" <<<"$1" | cut -d= -f2; } # made, exits|nodes|used|disguises
differs() { [[ -n $2 && $2 != "$3" ]] && echo "ok   $1" || fail "$1: '$2' and '$3'"; } # what, one value, the other

start_both $CODE "$@"
join

echo '--- the guest is inside alone'
enter guest
first=$(made guest); echo "     $first"
same 'the host holds what the guest got' "$(made host)" "$first"
[[ $(part "$first" exits) == *@* && $(part "$first" exits) != *,* && $(part "$first" disguises) != 0of* ]] && echo 'ok   one exit opens and there are disguises' || fail 'one exit opens and there are disguises'
ask guest usestation >/dev/null; send guest spray; settle 0; send guest toolate; settle 3
after=$(made guest); echo "     $after"
same 'the host has what the guest used' "$(made host)" "$after"
[[ -n $(part "$after" used) ]] && echo 'ok   a station is empty' || fail 'a station is empty'
same 'two disguises less' "$(($(part "$first" disguises | sed 's/of.*//') - 2))" "$(part "$after" disguises | sed 's/of.*//')"

echo '--- the host follows, through the exit that is open'
send host lab; sleep 2; send host exithere; slime=$(ask guest ditto)
send host terminal; is_inside host True
second=$(made host); echo "     $second"
same 'the guest has the same' "$(made guest)" "$second"
same 'the stations stayed' "$(part "$second" used)" "$(part "$after" used)"
same 'the Tarr nodes stayed' "$(part "$second" nodes)" "$(part "$(made guest)" nodes)"
here=$(ask host inside | grep -o 'exit=[^ ]*'); here=${here#exit=}
[[ $here != none && -n $(part "$second" exits) && $(part "$second" exits) != "$here@"* ]] && echo "ok   the host arrived at $here, which is no exit any more" || fail "the host arrived at $here"
same 'the slime next to the guest is still there' "$(ask guest "isditto $slime")" True
same 'and the host sees it' "$(ask host "isditto $slime")" True

echo '--- both at once'
at_once spray spray; settle 2
same 'both sprayed the same disguise' "$(made host)" "$(made guest)"
at_once usestation usestation; settle 1
same 'both used the same station' "$(made host)" "$(made guest)"
read -r x y z _ <<<"$(ask guest pos)"; send host "tp $x $y $z"; settle 1
slime=$(ask host ditto); settle 0.5
same 'the guest knows that slime is a disguise' "$(ask guest "isditto $slime")" True
send guest "grab $slime"; await guest "grab $slime #" 15; settle 0
same 'it is gone for both once the guest vacuumed it' "$(ask host "isditto $slime") $(ask guest "isditto $slime")" 'gone gone'

echo '--- the host leaves the guest'
send host 'vacset 0 GLITCH_SLIME 7'; settle 0
before=$(made guest)
leave host
same 'the way out for the guest is the same' "$(part "$(made guest)" exits)" "$(part "$before" exits)"
same 'the host still holds it' "$(made host)" "$(made guest)"
send host vac; await host 'vac DEFAULT' 10
same "the host's glitch slimes became bug reports" "$(last host 'vac DEFAULT ' | cut -d' ' -f1)" GLITCH_BUG_REPORTx7

echo '--- the guest loses the connection inside, while the host is there'
enter host
before=$(made host)
send guest disconnect; await guest 'scene .* -> 2 ' 20 2; await host 'Player disconnected' 40
sleep 4 # the menu has to settle before it can join again
marks=1000; join 2; settle 2
is_inside guest True
same 'the guest came back into the same' "$(part "$(made guest)" nodes)" "$(part "$before" nodes)"
same 'and has all of it' "$(made guest)" "$(made host)"

echo '--- nobody is inside, then both come in at once'
leave guest; leave host
send host lab; send guest lab; sleep 2
at_once terminal terminal
is_inside host True; is_inside guest True
new=$(made host); echo "     $new"
differs 'it was made up anew' "$(part "$new" nodes)" "$(part "$before" nodes)"
same 'the same for both' "$new" "$(made guest)"
same 'all stations are full' "$(part "$new" used)$(part "$(made guest)" used)x" x
finish
