#!/usr/bin/env bash
# What the game says about the slime a player looks at: its favourite food, its plorts and how hungry it is, also for the other player's slimes and while that changes.
# Usage: tests/sight.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
stand() { # the place the host stands at; the guest stands beside it, as neither can see through the other
  local x rest n; read -r x rest <<<"$1"
  for n in host guest; do send $n 'aim off'; done; send host "tp $1"; send guest "tp $((x + 2)) $rest"; settle 1
}

start_both $CODE "$@"
join
for n in host guest; do send $n tough; done

look() { # who owns it, type, what the game says about it apart from the hunger
  local id n
  send "$1" "spawn $2 1 $THERE"; settle 1.5; send "$1" still
  for n in host guest; do send $n "aim $2"; done; sleep 1
  id=$(places "$1" "$2" | awk '$5 == "L" { id = $1 } END { print id }') # the one it owns, not those in the wild
  for n in host guest; do same "$n: the $1's $2" "$(ask $n target | sed -E 's/ [|] Hunger.*//')" "$3"; done
  [[ $4 == eats ]] || return
  for mood in on off on; do
    send "$1" "mood $id hungry $mood"; settle 1.2
    for n in host guest; do same "$n: hungry $mood" "$(ask $n target | grep -oE 'Hunger: .*')" "Hunger: $([[ $mood == on ]] && echo 100 || echo 0)%"; done
  done
}
THERE='90 15 -134'; stand '90 14 -140'
look guest SABER_PHOSPHOR_LARGO 'Saber Phosphor Largo | Diet: Meat and Fruit | Favorite: Cuberry | Plorts: Saber Plort, Phosphor Plort' eats
THERE='60 15 -114'; stand '60 14 -120'
look host ROCK_SLIME 'Rock Slime | Diet: Veggie | Favorite: Heart Beet | Plorts: Rock Plort' eats
THERE='95 17 -146'; stand '95 17 -152'
look guest PINK_PLORT 'Pink Plort | Type: Plort' no
finish
