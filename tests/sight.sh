#!/usr/bin/env bash
# What the game says about the slime a player looks at: its favourite food, its plorts and how hungry it is, also for the other player's slimes and while that changes.
# Usage: tests/sight.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
AT='90 14 -140' THERE='90 15 -134'

start_both $CODE "$@"
join
for n in host guest; do send $n tough; send $n "tp $AT"; done; settle 1

look() { # who owns it, type, what the game says about it apart from the hunger
  local id n
  send "$1" "spawn $2 1 $THERE"; settle 1.5; send "$1" still
  for n in host guest; do send $n "aim $2"; done; sleep 1
  id=$(grep -oE "place $2#.* owner=L" <<<"$(send "$1" "speed places $2"; await "$1" "places $2 done" 5 >/dev/null; tail -n 40 "$RUN/$1/player.log")" | tail -1 | sed -E 's/.*#(\S+) .*/\1/') # the one it owns, not those in the wild
  for n in host guest; do same "$n: the $1's $2" "$(ask $n target | sed -E 's/ [|] Hunger.*//')" "$3"; done
  [[ $4 == eats ]] || return
  for mood in on off on; do
    send "$1" "mood $id hungry $mood"; settle 1.2
    for n in host guest; do same "$n: hungry $mood" "$(ask $n target | grep -oE 'Hunger: .*')" "Hunger: $([[ $mood == on ]] && echo 100 || echo 0)%"; done
  done
}
look guest SABER_PHOSPHOR_LARGO 'Saber Phosphor Largo | Diet: Meat and Fruit | Favorite: Cuberry | Plorts: Saber Plort, Phosphor Plort' eats
AT='60 14 -120' THERE='60 15 -114'; for n in host guest; do send $n 'aim off'; send $n "tp $AT"; done; settle 1
look host ROCK_SLIME 'Rock Slime | Diet: Veggie | Favorite: Heart Beet | Plorts: Rock Plort' eats
AT='95 17 -152' THERE='95 17 -146'; for n in host guest; do send $n 'aim off'; send $n "tp $AT"; done; settle 1
look guest PINK_PLORT 'Pink Plort | Type: Plort' no
finish
