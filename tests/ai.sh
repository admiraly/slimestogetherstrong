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
same 'Tarrs left' "$(there TARR_SLIME 60)" 0

helper Wait >/dev/null; send ai 'tp -40 -30 60'; await ai 'Knocked out at' 15; sleep 1
same 'it fell into the sea and is home with all it had' "$(ask ai hud | grep -oE '(Carrot|Pink_Plort):[1-9]+' | sort | tr '\n' ' ')" 'Carrot:1 Pink_Plort:2 '
is_near 'the player went on' host ai 60 1
home=$(place ai); send ai 'tp 107 14 -108'; sleep 1; from=$(place ai); helper GoHome >/dev/null; await ai 'GoHome ended: done' 15
awk -v there="$(metres "$home" "$from")" -v now="$(metres "$home" "$(place ai)")" 'BEGIN { exit !(there > 20 && now < 3) }' && echo 'ok   it is home' || fail "it was at $from and is at $(place ai) now, and home is $home"
send ai 'wander 8 7'; await ai 'wandered arrived' 70; same 'its walks' "$(last ai 'wandered ' | cut -d' ' -f1-3)" 'arrived=8 noway=0 failed=0'

echo '--- its menu, and leaving'
MENU=SlimesTogetherAiPlayer; menu() { same "$1" "$(ask host aimenu | sed 's/ selected=.*//')" "$2"; }
selected() { same "$1" "$(ask host aimenu | sed 's/.*selected=//')" "$2"; }
helper Follow >/dev/null; until_ai 'it has something to do' 'Following' 5
tap host $MENU; menu 'its key opens the menu' 'open time=1 keys=menu'
for i in 1 2 3 4; do send host 'nav down'; done; selected 'the fourth button' 'Wait 0'
helper Wait >/dev/null; until_ai 'it stops, so the button says something else' '^Here Wait -' 5; selected 'the same one is selected' 'Wait 0'
tap host $MENU; menu 'its key closes it' 'closed time=1 keys=playing'
send host 'goto DESERT 119.9 1077 917.5'; send ai 'goto HOME 107 14 -108'; sleep 3 # so that the ranch goes on for the AI player only
ranch() { ask host ranches >/dev/null; sleep 0.3; grep 'AUTOTEST\] ranch cellRanch_Home ' "$RUN/host/player.log" | tail -1 | grep -oE 'asleep=[a-z0-9]+' | sed 's/[0-9]\+/yes/'; }
same 'the ranch is awake' "$(ranch)" asleep=no
walked
tap host $MENU; send host 'press Send the AI player away'; until_ai 'it has gone' '^Away Wait -' 5; sleep 0.5
same 'its game has ended' "$(ai_games)" 0
same 'single player again' "$(ask host pos | grep -o 'server=.*')" 'server=False client=False'
menu 'the menu is still open, and time stands still' 'open time=0 keys=menu'
tap host $MENU; sleep 0.5; menu 'and goes on when it closes' 'closed time=1 keys=playing'
same 'the ranch counts the time it sleeps' "$(ranch)" asleep=yes
helper Call >/dev/null; for i in {1..25}; do (($(ai_games) > 0)) && break; sleep 0.2; done; same 'called again: its game starts' "$(ai_games)" 1; helper SendAway >/dev/null; sleep 1
for i in 1 2; do send host $'helper Call\nhelper SendAway'; sleep 1; done; same 'called and sent away again: no game is left over' "$(ai_games)" 0
finish host ai
