#!/usr/bin/env bash
# The pins on the map: both players place and remove them, with the mouse and with a controller, see each other's at once and in different colors, and find
# them again after leaving and after the host loads the world again. Their button can be one that does something else outside of the map.
# Usage: tests/pins.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
EXPECTED='Refused: ' # the bad packets
tap() { send "$1" "hold $2"; sleep 0.3; send "$1" release; sleep 0.3; } # name, action: press its key
pin() { send "$1" "point $2"; tap "$1" SlimesTogetherMapPin; } # name, place on the screen
all() { ask "$1" pins | sed 's/^$/none/'; } # name: each pin's ID, player and place
pins() { all "$1" | sed -E 's/@[^ ]*//g'; }
shown() { ask "$1" shownpins | sed -E 's/@[^ ]*//g'; }
both() { # what, the pins both must have
  arrived; local n; for n in host guest; do same "$n: $1" "$(pins $n)" "$2"; done
  same 'at the same places' "$(all host)" "$(all guest)"
}
key() { send "$1" controls; await "$1" 'AUTOTEST\] controls done' 10 "$2" >/dev/null; last "$1" "control board $3 = " | cut -d, -f1; } # name, nth time, line of the controls menu

start_both $CODE "$@"; HOST=${pids[-2]}
join
for n in host guest; do send $n tough; done
same 'a world from before the pins' "$(pins host)" none

for n in host guest; do tap $n OpenMap; same "$n: the map is open" "$(shown $n)-" -; done
pin host '40 60'; pin host '60 30'; both 'the host placed two' '1:0 2:0'
pin guest '30 40'; both 'the guest placed one' '1:0 2:0 3:1'
for n in host guest; do same "$n: on the open map" "$(shown $n)" '1 2 3'; done
send guest 'clickpin 1'; both "the guest removed one of the host's" '2:0 3:1'
pin host '60 30'; both 'the key on a pin removes it' '3:1'
at_once 'clickpin 3' 'clickpin 3'; both 'both removed the same one' none
send guest 'pad Action1'; sleep 0.3; send guest pad; sleep 0.3; both 'a controller places one in the middle' '4:1'
tap guest Jump # back to the keyboard
at_once 'hold SlimesTogetherMapPin' 'hold SlimesTogetherMapPin'; for n in host guest; do send $n release; done; settle 0.5
same 'both placed one at the same time' "$(pins host | tr ' ' '\n' | cut -d: -f2 | sort | paste -sd' ')" '0 1 1'

send guest "$(printf 'packet MapPin %s\n' '{"X":-5,"Y":-100}' '{"X":100,"Y":5}' '{"X":"NaN","Y":-100}' '{"X":7000,"Y":-100}')"; send guest 'packet MapPin {"ID":999,"Removed":true}'; settle 0.5
same 'packets refused' "$(grep -c 'Refused: ' "$RUN/host/player.log")" 4
before=$(ask host pins); same 'nothing changed' "$before" "$(ask guest pins)"

# The key is one the vacpack has too. Another choice is kept.
tap host OpenMap; for n in host guest; do same "$n: the map's key" "$(key $n 1 'Map Pin')" MouseRight; same "$n: the vacpack's key" "$(last $n 'control board Vac = ' | cut -d, -f1)" MouseRight; done
send host 'bind SlimesTogetherMapPin P'; await host 'bind done' 5
send host 'choose SlimesTogetherMapPin Action3'; await host 'choose done, still waiting for a key: False' 10
same 'another key' "$(key host 2 'Map Pin')" P
pads() { last host 'control pad Map Pin = '; last host 'control pad Interact = '; }
same "another button, which stays the game's too" "$(pads | paste -sd' ')" 'X X'

send host save; await host 'AUTOTEST\] saved' 20 || exit 1
kill "$HOST"; while kill -0 "$HOST" 2>/dev/null; do sleep 0.1; done; mkdir "$RUN/first"; mv "$RUN/host/player.log" "$RUN/first/player.log"
await guest 'scene .* -> 2 ' 30 2 || exit 1
same 'the guest in the main menu' "$(pins guest)" none
start host -srmp-host "$PORT" -srmp-code $CODE "$@"; await host 'hosting on' 60 || exit 1
same 'after loading the world again' "$(ask host pins | tr ' ' '\n' | sed 's/.*://' | sort)" "$(tr ' ' '\n' <<<"$before" | sed 's/.*://' | sort)"
same 'the key after a restart' "$(key host 1 'Map Pin')" P; same 'the button after a restart' "$(pads | paste -sd' ')" 'X X'
join 2; arrived
same 'the guest came back' "$(ask guest pins)" "$(ask host pins)"
tap guest OpenMap; pin guest '20 20'; arrived
same 'still the same colors' "$(pins host | tr ' ' '\n' | tail -1 | cut -d: -f2)" 1
finish
