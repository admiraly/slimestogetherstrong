#!/usr/bin/env bash
# The AI player in a single-player world: it comes, does what it is asked for and leaves the world as it was. Its game never outlives the host's.
# Usage: tests/ai.sh   (see tests/lib.sh for the setup)
. "$(dirname "$0")/ai-lib.sh"
start_alone "$@"
same 'nobody there yet' "$(helper)" 'Away Wait -'
send host 'upgrade LIQUID_SLOT'
comes
is_near 'it stands next to the player' host ai 6 1

send host 'tp 107 14 -108'; sleep 0.5; helper Follow >/dev/null; is_near 'it follows' host ai 6 15
send host $'spawn PINK_PLORT 2 103 13 -106\nspawn CARROT_VEGGIE 1 109 13 -104\nspawn PINK_PLORT 2 113.8 12.6 -116'
until_ai 'it picks up what lies around' 'Picking up' 10; until_ai 'and goes on following' 'Following host' 25; sleep 3
same 'its vacpack: not what is in the corral' "$(ask ai hud | grep -oE '[A-Z][A-Za-z_]+:[1-9][0-9]*' | sort | tr '\n' ' ')" 'Carrot:1 Pink_Plort:2 '
send ai 'stow WATER_LIQUID 20'; send host $'tough\nspawn TARR_SLIME 1 99 13 -104'
until_ai 'it keeps Tarrs away' 'Keeping a Tarr away' 10; until_ai 'until they are gone' 'Following host' 40
[[ $(ask host 'count 60') == *TARR* ]] && fail 'the Tarr is still there' || echo 'ok   no Tarr left'

helper Wait >/dev/null; send ai 'tp -40 -30 60'; await ai 'Knocked out at' 15; sleep 1
same 'it fell into the sea and is home with all it had' "$(ask ai hud | grep -oE '(Carrot|Pink_Plort):[1-9]+' | sort | tr '\n' ' ')" 'Carrot:1 Pink_Plort:2 '
is_near 'the player went on' host ai 60 1
helper GoHome >/dev/null; await ai 'GoHome ended: done' 15; until_ai 'it is home' '^Here Wait -' 5
send ai 'wander 8 7'; await ai 'wandered arrived' 70; same 'walks that failed' "$(last ai 'wandered arrived=.* failed=' | cut -d' ' -f1)" 0

helper SendAway >/dev/null; until_ai 'it has gone' '^Away Wait -' 5; sleep 1.5
same 'its game has ended' "$(ai_games)" 0
same 'single player again' "$(ask host pos | grep -o 'server=.*')" 'server=False client=False'
finish host ai
