#!/usr/bin/env bash
# The overview of everything in storage: the same for host and guest, from every part of the ranch, up to date while it is open, by key and by controller.
# And that the keys for playing do nothing behind an open screen, as in single player, although the world goes on behind it.
# Usage: tests/storage.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
SILO=plot0359741256
KEY=SlimesTogetherStorage

tap() { send "$1" "hold $2"; sleep 0.3; send "$1" release; sleep 0.3; } # name, action: press its key
pad() { send "$1" "pad $2"; sleep 0.3; send "$1" pad; sleep 0.3; } # name, button: press it on a controller
shown() { ask "$1" ui >/dev/null; sleep 0.3; tac "$RUN/$1/player.log" | sed '/AUTOTEST\] ui selected/q' | grep -c "path=$2"; } # name, start of a path: how many buttons and the like it shows there
map() { shown "$1" 'HUD Root/Map/MapUI/.*/ZoomIn'; } # name: 1 if the map is open

start_both $CODE "$@"
join; sleep 1

echo '--- what is stored, and where'
same 'before its key' "$(ask host storage)" closed
expected='Pogofruit 27: The Ranch 27 | Carrot 121: The Ranch 121 | Heart Beet 14: The Ranch 14'
for n in host guest; do tap $n $KEY; same "$n" "$(ask $n storage)" "$expected"; done
turn=(host guest); i=0
for cell in Ranch_Home Ranch_Overgrowth Ranch_Grotto Ranch_Docks Ranch_Lab Wilds_OgdensOutpost VALLEY_MochiEstate VIKTOR_ViktorLab; do
  plot=$(ask host "build SILO cell$cell" | cut -d' ' -f1); settle 0
  send ${turn[i++ % 2]} "stock $plot TABBY_PLORT"
done
send guest "put PHOSPHOR_PLORT $SILO 2"; send host 'refine TABBY_PLORT 20'; send guest 'refine DEEP_BRINE_CRAFT 1200'; settle 1
expected="Phosphor Plort 1: The Ranch 1 | Tabby Plort 28: The Ranch 1, The Overgrowth 1, The Grotto 1, The Docks 1, The Lab 1, Ogden's Retreat 1, Mochi's Manor 1, Viktor's Workshop 1, Refinery 20 | $expected | Deep Brine 999: Refinery 999"
for n in host guest; do same "$n, still open" "$(ask $n storage)" "$expected"; done

echo '--- behind an open screen'
for n in host guest; do
  tap $n OpenMap; tap $n Slot3
  same "$n: the map stays closed" "$(map $n)" 0; same "$n: the slot in use" "$(ask $n hud | grep -o 'at=[0-9]')" at=0
  same "$n: a hit still hurts" "$(ask $n 'hurt 3')" 3
  tap $n $KEY; same "$n: closed by its key" "$(ask $n storage)" closed
  tap $n Slot3; same "$n: the slot's key works again" "$(ask $n hud | grep -o 'at=[0-9]')" at=2
  tap $n OpenMap; same "$n: and the map's" "$(map $n)" 1
  tap $n $KEY; same "$n: not on top of the map" "$(ask $n storage)" closed
  tap $n CloseMap; same "$n: the map is closed" "$(map $n)" 0
done

echo '--- with a controller'
for n in host guest; do
  pad $n Back; same "$n: open" "$(ask $n storage)" "$expected"
  pad $n Action2; same "$n: closed with the button to go back" "$(ask $n storage)" closed
  pad $n Select; same "$n: another controller's name for the same button" "$(ask $n storage)" "$expected"
  pad $n Select; same "$n: closed" "$(ask $n storage)" closed
  pad $n Start; same "$n: the pause menu" "$(($(shown $n '.*[Pp]ause') > 0))" 1
  pad $n Back; same "$n: not on top of it" "$(ask $n storage)" closed
  pad $n Start; same "$n: closed with the same button" "$(shown $n '.*[Pp]ause')" 0
done

echo '--- dying with it open'
tap guest $KEY; send guest kill; sleep 12
tap guest $KEY; same 'closed' "$(ask guest storage)" closed
tap guest Slot2; same 'the keys work again' "$(ask guest hud | grep -o 'at=[0-9]')" at=1
finish
