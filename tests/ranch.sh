#!/usr/bin/env bash
# Two-player test of what goes on by itself: gold and lucky slimes that get hit, Tarrs on the hunt, chicks that grow up, slimes that dry out,
# and the ranch and its drones while the players sleep, are away and come home alone. All of it happens once, whoever is there.
# Usage: tests/ranch.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
# Places and things in the test save
CORRAL=plot1924356083 GARDEN=plot1516838724 SITE=site1631678323
HOME_AT='113.8 16 -95' FAR='105.5 16.5 361' AWAY='78 14.5 -128' # that far from the players
OPEN='90 18 -128' # as far, and nothing is in the way of a slime that runs away

both() { send host "$1"; send guest "$1"; }
says() { # what, test command, [pattern]: both games print the same, and it fits the pattern, within 10 seconds
  local end=$((SECONDS + 10)) h g
  until h=$(ask host "$2") g=$(ask guest "$2"); [[ $h == "$g" && $h == ${3:-*} ]] || ((SECONDS >= end)); do sleep 0.5; done
  [[ $h == "$g" && $h == ${3:-*} ]] && echo "ok   $1: $h" || fail "$1: host '$h', guest '$g'${3:+, not '$3'}"
}
count() { local n=0 id; for id in "${@:2}"; do n=$((n + $(ask "$1" "tally $id" | sed -E 's/.*shared=([0-9]+).*/\1/'))); done; echo $n; } # name, items...: how many there are in the world
counts() { # what, items..., how many: in both games within 10 seconds
  local end=$((SECONDS + 10)) h g want=${*: -1} items=("${@:2:$#-2}")
  until h=$(count host "${items[@]}") g=$(count guest "${items[@]}"); ((h == want && g == want || SECONDS >= end)); do sleep 0.5; done
  same "$1 (host)" "$h" "$want"; same "$1 (guest)" "$g" "$want"
}
skip() { # hours: someone sleeps
  local n; send host "sky $1"; sleep 1
  for n in host guest; do until [[ $(ask $n clock) == *skipping=False* ]]; do sleep 0.3; done; done
  settle 2
}
less() { [[ $2 =~ ^-?[0-9]+$ && $2 -lt $3 ]] && echo "ok   $1: $2" || fail "$1: '$2', not less than $3"; } # what, number, limit
names() { tr ' ' '\n' <<<"$1" | tail -n +2 | LC_ALL=C sort; } # what wild prints: the slimes, one per line
runs() { # what: the host's gold or lucky slime runs away, or is gone already
  local i r; for i in {1..10}; do r=$(ask host runs); [[ $r == False ]] || break; sleep 0.3; done; [[ $r == False ]] && fail "$1 runs away" || echo "ok   $1 runs away"
}
health() { ask "$1" vitals | grep -oE 'health=[0-9]+' | cut -d= -f2; }
hunted() { # who has the Tarr, the other one, who stands near it: the first bite is for them and hurts once
  local i h
  for i in {1..30}; do [[ $(health "$1") == 100 && $(health "$2") == 100 ]] && break; sleep 0.5; done # they heal
  send "$1" "spawn TARR_SLIME 1 $AWAY"
  for i in {1..60}; do h=$(health "$2"); [[ $h == 100 && $(health "$1") == 100 ]] || break; sleep 0.2; done
  same "the $2's health after a bite of the $1's Tarr" "$h" 80; same "the $1's health" "$(health "$1")" 100
  send "$1" 'tidy TARR_SLIME'
}
drone_night() { # what, hours: the drone sells the plorts from the collector meanwhile, whoever's game it is in
  local before now i
  both dronewater; send host "collected $CORRAL PHOSPHOR_PLORT 40"; arrived; before=$(ask host currency)
  skip "$2"
  says "$1: plorts left in the collector" "collected $CORRAL PHOSPHOR_PLORT"; less "$1: that many" "$(ask host "collected $CORRAL PHOSPHOR_PLORT" | sed 's/.* //')" 12
  says "$1: money" currency; less "$1: money before" "${before%% *}" "$(ask host currency | cut -d' ' -f1)"
}

start_both $CODE "$@"
join
send host 'tp 90 16 -140'; send guest 'tp 92 16 -138'; settle 3

echo '== gold and lucky slimes of the host'
gold=$(count host GOLD_PLORT)
send host "spawn GOLD_SLIME 1 $OPEN"; settle 2
send guest 'throw CARROT_VEGGIE GOLD_SLIME'; runs 'a gold slime the guest hit'
counts 'gold plorts for that' GOLD_PLORT $((gold + 1)); send host 'tidy GOLD_SLIME CARROT_VEGGIE'
send host "spawn GOLD_SLIME 1 $OPEN"; settle 2
at_once 'throw CARROT_VEGGIE GOLD_SLIME' 'throw CARROT_VEGGIE GOLD_SLIME'
counts 'gold plorts when both hit one' GOLD_PLORT $((gold + 3)); send host 'tidy GOLD_SLIME CARROT_VEGGIE'
for _ in {1..3}; do # it may hop towards a player or into something to eat, and then runs away rightly
  send host "spawn GOLD_SLIME 1 $OPEN"; settle 2; calm=$(ask host runs); [[ $calm == False ]] && break
  send host 'tidy GOLD_SLIME'
done
same 'a gold slime nobody is near runs away' "$calm" False
send guest 'visit GOLD_SLIME'; runs 'one the guest comes near'; send host 'tidy GOLD_SLIME CARROT_VEGGIE'; send guest 'tp 92 16 -138'
money=$(ask host currency | cut -d' ' -f1)
send host "spawn LUCKY_SLIME 1 $OPEN"; settle 4 # it can't bite right away
send guest 'throw STONY_HEN LUCKY_SLIME'; runs 'a lucky slime the guest hit'; settle 2
says 'money for that' currency; less 'money before' "$money" "$(ask host currency | cut -d' ' -f1)"; send host 'tidy LUCKY_SLIME STONY_HEN' # the tangle slime below would eat it and calm down

echo '== Tarrs'
send guest 'tp 72 16 -123'; settle 2; hunted host guest
send guest 'tp 90 16 -140'; send host 'tp 72 16 -123'; settle 2; hunted guest host
send host 'tp 90 16 -140'; send guest 'tp 92 16 -138'; settle 2

echo '== an angry tangle slime and eight chicks'
send host 'tidy ROOSTER' # the only ones of these in the save
send host 'spawn PAINTED_CHICK 4 91 15 -139'; send guest 'spawn PAINTED_CHICK 4 93 15 -141'
send host 'spawn TANGLE_SLIME 1 88 15 -139'; settle 1.5; both watch; send host 'rage TANGLE_SLIME'
skip 1.2; says 'pollen clouds in an hour' 'new 88 15 -139 POLLEN_CLOUD' 1; send host 'tidy TANGLE_SLIME'
skip 5; counts 'chicks that grew up' PAINTED_CHICK PAINTED_HEN ROOSTER 8

echo '== the host is at home, then both are'
both "tp $HOME_AT"; settle 3
send host "setplot $GARDEN POND"; send host "placedrone $SITE"; settle 1
send host "droneprog $SITE m.drone.target.identifiable.phosphor_plort m.drone.source.name.plort_collector m.drone.destination.name.plort_market"
send guest 'spawn PUDDLE_SLIME 1 113 13.5 -90'; settle 3; send guest "tp $FAR"; settle 3 # it lies on the dry ground when the guest goes
send host "intopond PUDDLE_SLIME $GARDEN"
drone_night 'the host at home' 8
send guest "tp $HOME_AT"; settle 3
counts 'the puddle slime in the pond when the guest is back' PUDDLE_SLIME 1
drone_night 'both at home' 8

echo '== a day without the host'
send host "setplot $GARDEN CORRAL"; settle 1
send host "tp $FAR"; settle 3
send guest "plotupgrade $GARDEN FEEDER"; send guest "feeder $CORRAL CUBERRY_FRUIT 90"
drone_night 'the guest at home' 24
send guest 'fed 60 now'
for i in {1..20}; do fed=$(ask guest "feeder $CORRAL"); [[ $fed == *' due=0' ]] && break; sleep 0.5; done
[[ $fed == *' food=66 due=0' ]] && echo "ok   the feeder after a day: $fed" || fail "the feeder after a day: '$fed'"
wild=$(ask host wild); send guest "tp $FAR"; settle 4
gone=$(comm -23 <(names "$wild") <(names "$(ask host wild)") | wc -l) wild=${wild%% *}
((wild >= 4 && gone * 2 < wild)) && echo "ok   the host's $wild wild slimes when the guest comes: $gone went" || fail "the host's $wild wild slimes when the guest comes: $gone went"
both "tp $HOME_AT"; settle 4
says 'what the drones know of the corral that got a feeder' "known $GARDEN" '*CORRAL feeders=1 *'
less "how hungry the slimes are that the guest fed" "$(ask host 'fed 60' | sed 's/.* //')" 20
settle 6; says 'the feeder since the host is back' "feeder $CORRAL" "$fed"

echo '== half a day without anyone, then the guest comes home alone'
send host 'spawn CRYSTAL_SLIME 4 113 13.5 -98'; send host 'spawn CARROT_VEGGIE 12 113 14.5 -98'
both dronewater; send host "collected $CORRAL PHOSPHOR_PLORT 40"; settle 1
both "tp $FAR"; settle 4; money=$(ask host currency | cut -d' ' -f1)
skip 12; send guest "tp $HOME_AT"; settle 5
says "things only one game knows" bare 0
made=(CRYSTAL_PLORT {PINK,ROCK,PHOSPHOR,TABBY}_CRYSTAL_LARGO) # their neighbours may have eaten a plort already
for i in {1..20}; do h=$(count host "${made[@]}") g=$(count guest "${made[@]}"); ((h > 0 && h == g)) && break; sleep 0.5; done
((h > 0 && h == g)) && echo "ok   plorts the slimes made: $h" || fail "plorts the slimes made: host $h, guest $g"
says 'plorts left in the collector' "collected $CORRAL PHOSPHOR_PLORT"; less 'that many' "$(ask host "collected $CORRAL PHOSPHOR_PLORT" | sed 's/.* //')" 20 # of those 40 and about 10 new ones
says 'the feeder' "feeder $CORRAL"
says 'money for the plorts' currency; less 'money before' "$money" "$(ask host currency | cut -d' ' -f1)"
finish
