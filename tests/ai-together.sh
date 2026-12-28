#!/usr/bin/env bash
# The AI player and a friend: it stays while the host starts and stops hosting and goes on with what it was doing, listens to the guest too,
# no one else can pass for it, and when its game or the host's ends in whatever way, the rest is as it should be.
# Usage: tests/ai-together.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/ai-lib.sh"
EXPECTED='Socket' # the host's game is killed at the end
mkdir -p "$RUN/guest"; start guest -srmp-code $CODE -srmp-uuid $GUEST_ID "$@"
start_alone "$@"; await guest 'scene .* -> 2 ' 30 || exit 1
comes

helper RunRanch >/dev/null; until_ai 'it works on the ranch' '^Here RunRanch' 5
send host "host $PORT"; await host "Hosting on port $PORT" 10
until_ai 'the host hosts for friends: it leaves for a moment' '^Coming' 10; until_ai 'and is back at work' '^Here RunRanch' 60
join; until_ai 'the guest sees it' '^Here' 5 guest
same 'everyone is there' "$(ask host players | grep -oE 'AI Player|guest|host' | sort -u | xargs)" 'AI Player guest host'
send guest 'tp 107 14 -108'; sleep 0.5; helper Follow guest >/dev/null; until_ai 'it follows the guest' 'Following guest' 5 guest; is_near 'to where they are' guest ai 6 15
send guest 'goto DESERT 119.9 1077 917.5'; sleep 2; is_near 'also into the desert' guest ai 6 25
send guest 'goto HOME 107 14 -108'; sleep 2; job 'it brings the guest what they ask for' 'Bring - 3 CARROT_VEGGIE' 60 done guest; is_near 'to where they are' guest ai 6 1; same 'all of it' "$(ask guest 'count 15' | grep -oE 'CARROT_VEGGIE=[0-9]+')" CARROT_VEGGIE=3
send guest 'goto DESERT 119.9 1077 917.5'; sleep 2
helper Come host >/dev/null; is_near 'the host calls it, and it comes' host ai 6 25; until_ai 'and waits there' '^Here Wait -' 5

walked
pkill -9 -f "$DATA/player.log"; until_ai 'its game crashed, and everyone is told' '^Failed .*its copy of the game ended' 15; until_ai 'the guest too' '^Failed' 5 guest
same 'the guest is still there' "$(ask guest pos | grep -o 'server=.*')" 'server=False client=True'
comes
helper Follow guest >/dev/null; until_ai 'it follows the guest again' 'Following guest' 5
send host stophosting; await guest 'scene .* -> 2 ' 20 2; until_ai 'the host stops hosting: it stays, and follows the one who is left' '^Here Follow Following host' 60
same 'for this PC only' "$(grep -c 'for this PC only' "$RUN/host/player.log")" 2
helper Come host >/dev/null; until_ai 'it is done' '^Here Wait -' 25; n=$(lines)
send host "host $PORT"; until_ai 'the host hosts again' '^Coming' 10; until_ai 'it is back' '^Here' 60; sleep 2
same 'and does nothing twice' "$(since $n 'Asked by') $(helper)" '0 Here Wait -'
kill -9 "${pids[1]}"; pkill -9 -f "$RUN/host/player.log"; sleep 2
same 'the host was killed: its game ends too' "$(ai_games)" 0
finish host guest ai
