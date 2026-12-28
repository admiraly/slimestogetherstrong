#!/usr/bin/env bash
# The ranch alerts: both players hear of a slime that escaped, an empty drone and a Tarr, wherever they are and whoever is at the ranch, and of each only once.
# It also counts when everyone leaves the ranch right after. A slime that jumps high or that a player carries out didn't escape.
# Usage: tests/alerts.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
EXPECTED='Refused: ' # the bad packets at the end
RANCH='100 14 -108' FAR='86.7 10 198.9' DRONE_SITE=site1254878536
alerts() { grep -oE 'alerted .*' "$RUN/$1/player.log" | sed -E 's/ +$//'; } # name: all it has shown
ids() { send "$1" "where $2 60"; ask "$1" holding >/dev/null; grep -oE "where $2#\S+ owner=L" "$RUN/$1/player.log" | sed -E 's/.*#(\S+) .*/\1/' | tail -n "$3"; } # name, type, how many: actor IDs of those it moves
lives() { # name, corral, how many
  local n; for _ in {1..40}; do n=$(ask "$1" "corral cellRanch_Home $2" | sed 's/.* //'); [[ $n == "$3" ]] && break; sleep 0.25; done; same "$1: slimes living in corral $2" "$n" "$3"
}

start_both $CODE "$@"
join
for n in host guest; do send $n tough; done
send host "tp $RANCH"; settle 1; lives host 0 6; lives host 2 6 # number 1 is the high walls of number 0
send host 'tidy PINK_ROCK_LARGO'; lives host 0 0 # six large ones are so many that they push each other over the wall
for at in '112 14 -114.5' '115.6 14 -114.5' '113.8 14 -118'; do send host "spawn PINK_ROCK_LARGO 1 $at"; sleep 1; done; lives host 0 3

mapfile -t rocks < <(ids host PINK_ROCK_LARGO 6)
for n in host guest; do send $n 'calm PINK_ROCK_LARGO'; done # sometimes one of the others really jumps over the wall
for _ in {1..9}; do send host "carry ${rocks[0]} 113.8 20.5 -116"; sleep 0.5; done # over 4 seconds above the walls
same 'after jumping high' "$(alerts host)$(alerts guest)-" -

for at in '113.8 14 -116' '116 14 -118' '112 14 -112'; do # another one may be in between
  send guest "tp $at"; settle 1
  send guest 'aim PINK_ROCK_LARGO'; sleep 0.5; send guest 'hold Vac'
  for _ in {1..20}; do held=$(ask guest holding); [[ $held == NONE ]] || break 2; sleep 0.2; done
  send guest 'aim off'; send guest release
done
[[ $held == NONE ]] && send guest 'where PINK_ROCK_LARGO 8' # to see why
send guest 'aim off'; send guest 'tp 100 14 -122'; sleep 1.5; send guest release; settle 5
same 'what the guest carried out' "$held" PINK_ROCK_LARGO
send guest 'where PINK_ROCK_LARGO 8'; ask guest holding >/dev/null
[[ -n $(sed -n '/> where PINK_ROCK_LARGO 8/,$p' "$RUN/guest/player.log" | grep 'owner=L') ]] && echo 'ok   it is outside' || fail 'it is not outside'
same 'after a player took one out' "$(alerts host)$(alerts guest)-" -

send guest "tp $FAR"; settle 2
lives host 0 2
mapfile -t rocks < <(ids host PINK_ROCK_LARGO 6)
for id in "${rocks[@]}"; do send host "carry $id 97 14 -124"; done # all at once, also the one that was out already
for n in host guest; do await $n 'alerted SlimeEscaped 0 PINK_ROCK_LARGO' 10; done
for _ in {1..60}; do shown=$(ask guest alert); [[ $shown == none ]] || break; sleep 0.25; done # after what the game itself announces
same "on the guest's screen" "$shown" 'Pink Rock Largo escaped its corral | Ranch Alert! | The Ranch'
send host "placedrone $DRONE_SITE"; settle 2; send host "drain $DRONE_SITE"
for n in host guest; do await $n 'alerted DroneEmpty 1 NONE' 10; done
send host "carry $(ids host PHOSPHOR_TABBY_LARGO 1) 97 14 -92"; send host "tp $FAR" # it's out, and the ranch falls asleep
for n in host guest; do await $n 'alerted SlimeEscaped 0 PHOSPHOR_TABBY_LARGO' 10; done

send guest "tp $RANCH"; settle 2; lives guest 2 5
send guest 'spawn BOOM_SLIME 1 113.8 14 -99'; settle 1; lives guest 2 6
send guest "carry $(ids guest BOOM_SLIME 1) 97 14 -92"
for n in host guest; do await $n 'alerted SlimeEscaped 0 BOOM_SLIME' 10; done
send guest 'spawn TARR_SLIME 2 90 14 -140'
for n in host guest; do await $n 'alerted Tarr 0 NONE' 10; done
settle 3

send guest "$(printf 'packet RanchAlert %s\n' '{"Kind":0,"Part":3}' '{"Kind":9,"Part":3}' '{"Kind":2,"Part":200}' '{"Kind":2,"Part":3,"Ident":4}' '{"Kind":1,"Part":3,"Ident":60000}')"
settle 1
same 'packets refused' "$(grep -c 'Refused: ' "$RUN/host/player.log")" 5
all='alerted DroneEmpty 1 NONE,alerted SlimeEscaped 0 BOOM_SLIME,alerted SlimeEscaped 0 PHOSPHOR_TABBY_LARGO,alerted SlimeEscaped 0 PINK_ROCK_LARGO,alerted Tarr 0 NONE'
for n in host guest; do same "$n: all alerts" "$(alerts $n | LC_ALL=C sort | paste -sd,)" "$all"; done
finish
