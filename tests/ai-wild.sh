#!/usr/bin/env bash
# The AI player out in the wild: it brings things, feeds a gordo and collects what there is in an area, but only where the players have been.
# Usage: tests/ai-wild.sh   (see tests/lib.sh for the setup)
#        tests/ai-wild.sh 1 or 2: only its first or second half
. "$(dirname "$0")/ai-lib.sh"
half=${1:-}; [[ $half == [12] ]] && shift || half=
start_alone "$@"
send host 'tp 107 14 -108'; comes; send ai emptyvac

if [[ $half != 2 ]]; then
echo '--- bringing things'
job 'more than fits into the vacpack, from the silos' 'Bring - 30 CARROT_VEGGIE' 90 done; same 'the carrots' "$(there CARROT_VEGGIE 15)" 30
lie=$(there CUBERRY_FRUIT 15); job 'fruit that grows in the reef' 'Bring - 3 CUBERRY_FRUIT' 60 done; same 'the cuberries' "$(there CUBERRY_FRUIT 15)" $((${lie:-0} + 3))
job 'slimes that live there' 'Bring - 2 ROCK_SLIME' 60 done; same 'the slimes' "$(there ROCK_SLIME 15)" 2
job 'what there is nowhere' 'Bring - 1 HONEY_PLORT' 60 'I found no Honey Plort'
send host 'tidy slimes'; send host 'spawn HONEY_PLORT 24 90 13 -108'; sleep 2; from=$(lines); helper 'Bring - 30 HONEY_PLORT' >/dev/null
for i in {1..200}; do (($(there HONEY_PLORT 6) >= 5)) && break; sleep 0.2; done; send host 'tp 107 14 -130' # the player walks on when the first ones are there
for i in {1..400}; do (($(since "$from" 'Bring ended') > 0)) && break; sleep 0.2; done
same 'less than they asked for, to a player who walks on' "$(grep -oE 'Bring ended: .*' "$RUN/ai/player.log" | tail -1 | xargs)" 'Bring ended: I found only 24 Honey Plort'
send host 'tp 107 14 -108'

echo '--- a gordo'
send host 'tp -100 3 22'; sleep 2
job 'it feeds the gordo until it pops' 'FeedGordo gordo1686430858' 150 'The Pink Gordo has popped!'
same 'the key is for the players' "$(there KEY 30)" 1
job 'it has popped already' 'FeedGordo gordo1686430858' 5 'That gordo has popped already'
fi

if [[ $half != 1 ]]; then
echo '--- collecting'
job 'not where nobody has been' "Collect - 2" 5 'No player has been there yet'
before=$(stored plot0359741256 CARROT_VEGGIE POGO_FRUIT BEET_VEGGIE)
from=$(lines); helper 'Collect - 1' >/dev/null; until_ai 'it collects in the reef' 'Collect Collecting in Dry Reef' 5
for i in {1..600}; do (($(since "$from" 'says: Storing') > 1)) && break; sleep 0.25; done
helper Wait >/dev/null; until_ai 'and stops at once' '^Here Wait -' 2
after=$(stored plot0359741256 CARROT_VEGGIE POGO_FRUIT BEET_VEGGIE); [[ $before != "$after" ]] && echo "ok   it stored: $before, now $after" || fail "it stored nothing: $after"

echo '--- a new order'
send host 'tp -100 3 22'; sleep 1; send ai 'tp 107 14 -108'; sleep 2; from=$(place ai)
helper Come >/dev/null; sleep 1.5; helper Wait >/dev/null; sleep 5
same 'a teleport is cancelled with what it was for' "$(place ai)" "$from"; helper Come >/dev/null; is_near 'and without a new order it goes there' host ai 6 15
fi
finish host ai
