#!/usr/bin/env bash
# The AI player out in the wild: it brings things, feeds a gordo and collects what there is in an area, but only where
# the players have been and no closed gate is in the way.
# Usage: tests/ai-wild.sh   (see tests/lib.sh for the setup)
#        tests/ai-wild.sh 1 or 2: only its first or second half
. "$(dirname "$0")/ai-lib.sh"
BEACH="-240 3 -122" BEACH_GORDO=gordo0806598363
half=${1:-}; [[ $half == [12] ]] && shift || half=
start_alone "$@"
send host 'tp 107 14 -108'; comes; send ai emptyvac

if [[ $half != 2 ]]; then
echo '--- bringing things'
send host 'tidy slimes' # those on the ranch would eat what it brings
job 'more than fits into the vacpack, from the silos' 'Bring - 30 CARROT_VEGGIE' 90 done; same 'the carrots' "$(there CARROT_VEGGIE 15)" 30; echo "     within 30 m: $(there CARROT_VEGGIE 30)"
send host 'tidy CUBERRY_FRUIT'; (while sleep 2; do send ai 'grow CUBERRY_FRUIT'; done) & grows=$! # there is one tree that it can get to, and slimes may eat what falls from it
TRIES=3 job 'fruit that grows in the reef' 'Bring - 1 CUBERRY_FRUIT' 180 done; kill $grows; same 'the cuberries' "$(there CUBERRY_FRUIT 15)" 1
TRIES=3 job 'slimes that live there' 'Bring - 2 ROCK_SLIME' 180 done; same 'the slimes' "$(there ROCK_SLIME 15)" 2
job 'what there is nowhere' 'Bring - 1 HONEY_PLORT' 60 'I found no Honey Plort'
send host 'tidy slimes'; send host 'spawn HONEY_PLORT 24 90 13 -108'; sleep 2; from=$(lines); helper 'Bring - 30 HONEY_PLORT' >/dev/null
for i in {1..200}; do (($(there HONEY_PLORT 6) >= 5)) && break; sleep 0.2; done; send host 'tp 107 14 -130' # the player walks on when the first ones are there
for i in {1..400}; do (($(since "$from" 'Bring ended') > 0)) && break; sleep 0.2; done
same 'less than they asked for, to a player who walks on' "$(grep -oE 'Bring ended: .*' "$RUN/ai/player.log" | tail -1 | xargs)" 'Bring ended: I found only 24 Honey Plort'
send host 'tp 107 14 -108'

echo '--- a gordo'
send host 'tp -100 3 22'; sleep 2
job 'it feeds the gordo until it pops' 'FeedGordo gordo1686430858' 300 'The Pink Gordo has popped!'
same 'the key is for the players' "$(there KEY 30)" 1
job 'it has popped already' 'FeedGordo gordo1686430858' 5 'That gordo has popped already'
fi

if [[ $half != 1 ]]; then
echo '--- collecting'
job 'not where nobody has been' "Collect - 2" 5 'No player has been there yet'
before=$(stored plot0359741256 CARROT_VEGGIE POGO_FRUIT BEET_VEGGIE)
from=$(lines); helper 'Collect - 1' >/dev/null; until_ai 'it collects in the reef' 'Collect Collecting in Dry Reef' 5
for i in {1..1200}; do (($(since "$from" 'says: Storing') > 1)) && break; sleep 0.25; done
helper Wait >/dev/null; until_ai 'and stops at once' '^Here Wait -' 2
after=$(stored plot0359741256 CARROT_VEGGIE POGO_FRUIT BEET_VEGGIE); [[ $before != "$after" ]] && echo "ok   it stored: $before, now $after" || fail "it stored nothing: $after"

echo '--- closed gates'
same 'what they bar' "$(ask host 'barred REEF RUINS DESERT QUARRY MOSS WILDS')" 'REEF=143/254 RUINS=152/167 DESERT=237/417 QUARRY=0/249 MOSS=0/225 WILDS=0/103'
send ai "tp $BEACH"; sleep 3; helper Come >/dev/null; is_near 'should it be behind one, it gets back' host ai 6 60; helper Wait >/dev/null
send host "tp $BEACH"; sleep 3; send host 'tidy slimes'; send host "spawn HONEY_PLORT 2 $BEACH"; sleep 2 # nobody else goes there until the gate is open: slimes would eat them
send host 'tp 107 14 -108'; sleep 1
job 'it fetches nothing from behind a gate' 'Bring - 1 HONEY_PLORT' 60 'I found no Honey Plort'
job 'and feeds no gordo there' "FeedGordo $BEACH_GORDO" 5 'The Tabby Gordo is behind a closed gate'
send host 'keys 1'; sleep 0.5; send host 'gate door1089650386 open'; send ai 'upgrade JETPACK'; sleep 1 # without one there is no way up to that gate
same 'the gate to the beach is open' "$(ask host 'barred REEF')" 'REEF=0/254'
job 'now it does' 'Bring - 1 HONEY_PLORT' 240 done; same 'the plort' "$(there HONEY_PLORT 15)" 1
ask host visited >/dev/null; same 'with all gates open' "$(ask host 'barred REEF RUINS DESERT')" 'REEF=0/254 RUINS=0/167 DESERT=0/417'

echo '--- a new order'
send host 'tp -100 3 22'; sleep 1; send ai 'tp 107 14 -108'; sleep 2; from=$(place ai)
helper Come >/dev/null; sleep 1.5; helper Wait >/dev/null; sleep 5
same 'a teleport is cancelled with what it was for' "$(place ai)" "$from"; helper Come >/dev/null; is_near 'and without a new order it goes there' host ai 6 15
fi
walked
finish host ai
