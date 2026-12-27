#!/usr/bin/env bash
# The two extra vacpack slots: they take the same as the normal ones, have keys that can be changed, are saved with the world, for the host
# and for a guest, and are where the game without the mod ignores them.
# Usage: tests/vacpack.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
ITEMS=(CARROT_VEGGIE OCAOCA_VEGGIE POGO_FRUIT HEN PINK_PLORT ROCK_PLORT)
FULL='CARROT_VEGGIEx14 OCAOCA_VEGGIEx15 POGO_FRUITx16 HENx17 PINK_PLORTx18 ROCK_PLORTx19'
EXTRA=(Slot5 SlimesTogetherSlot6 SlimesTogetherSlot7)

hud() { grep -o "$2=[^ ]*" <<<"$(ask "$1" hud)"; } # name, at|usable|max
tap() { send "$1" "hold $2"; sleep 0.3; send "$1" release; sleep 0.3; } # name, action: press its key
slots() { send "$1" vac; sleep 0.6; last "$1" 'vac DEFAULT '; } # name: the vacpack's normal mode, slot by slot
key() { grep -F "control $2 = " "$RUN/$1/player.log" | tail -1 | sed -E 's/.* = //; s/ +$//'; } # name, board|pad and the line's name: its keys, from the last "controls"

start_both $CODE "$@"; HOST=${pids[-2]}
join; sleep 1

for n in host guest; do
  echo "--- $n: six slots from the start, and water in a seventh"
  same 'slots' "$(hud $n usable)" usable=6
  send $n 'emptyvac'
  for i in "${!ITEMS[@]}"; do same "${ITEMS[i]}s that went in, of $((14 + i))" "$(ask $n "stow ${ITEMS[i]} $((14 + i))")" "${ITEMS[i]} $((14 + i))"; done
  same 'of a seventh thing' "$(ask $n 'stow BOOM_PLORT 1')" 'BOOM_PLORT 0'
  same 'water without its slot' "$(ask $n 'stow WATER_LIQUID 1')" 'WATER_LIQUID 0'
  same 'more than the slot holds' "$(ask $n 'stow ROCK_PLORT 9')" 'ROCK_PLORT 1'
  same 'the vacpack' "$(slots $n)" "${FULL/x19/x20} -"
  tap $n ${EXTRA[2]}; same "the water slot's key without that slot" "$(hud $n at)" at=0
done
send host 'upgrade LIQUID_SLOT'; send host 'upgrade AMMO_1'; settle 0.5
for n in host guest; do
  echo "--- $n: with the water slot and a bigger tank"
  same 'slots' "$(hud $n usable)" usable=7
  same 'what the last slot holds now, with 20 in it' "$(ask $n 'stow ROCK_PLORT 15')" 'ROCK_PLORT 10'
  same 'water' "$(ask $n 'stow WATER_LIQUID 2' | cut -d' ' -f1)" WATER_LIQUID
  for i in 0 1 2; do tap $n ${EXTRA[i]}; same "after the key for ${EXTRA[i]}" "$(hud $n at)" at=$((4 + i)); done
done

echo '--- keys'
send host 'bind SlimesTogetherSlot6 P'; send host controls; await host 'controls done' 10
same 'the changed key' "$(key host 'board Slot 6')" 'P, None'
same 'the keys of slot 5 and 7' "$(key host 'board Slot 5'); $(key host 'board Slot 7')" '5, None; 7, None'
same 'controllers can have one too' "$(key host 'pad Slot 6')" None
send guest 'bind Slot1 Key6'; send guest firstkeys; sleep 0.5; send guest controls; await guest 'controls done' 10
same "a key that was already taken isn't used twice" "$(key guest 'board Slot 1'); $(key guest 'board Slot 6'); $(key guest 'board Slot 7')" '6, None; None, None; 7, None'

echo '--- saved'
WATER=WATER_LIQUIDx10
settle 1; send host save; await host 'AUTOTEST\] saved' 20 || exit 1
same 'in the file, water comes fifth as without the mod' "$(ask host savedslots)" "$(cut -d' ' -f1-4 <<<"$FULL") $WATER $(cut -d' ' -f5- <<<"${FULL/x19/x30}")"
kill "$HOST"; while kill -0 "$HOST" 2>/dev/null; do sleep 0.2; done; mv "$RUN/host/player.log" "$RUN/host/player-1.log"
await guest 'scene .* -> 2 ' 30 2 || exit 1
start host -srmp-host "$PORT" -srmp-code $CODE "$@"; await host 'hosting on' 60 || exit 1
join 2; sleep 1
for n in host guest; do same "the $n's vacpack is back" "$(slots $n)" "${FULL/x19/x30} $WATER"; done
send host controls; await host 'controls done' 10
same 'the changed key is back' "$(key host 'board Slot 6')" 'P, None'

echo "--- the terminal of Viktor's Slimulation only lets an empty vacpack in"
send host lab; sleep 2
same 'nothing but water' "$(ask host labstate)" ACTIVE
send host 'vacset 5 HEN 1'; sleep 0.3
same 'a hen in the sixth slot' "$(ask host labstate)" INACTIVE_AMMO
finish
