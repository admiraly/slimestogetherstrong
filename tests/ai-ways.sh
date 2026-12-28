#!/usr/bin/env bash
# The AI player's long ways, done by the player of a single-player world and faster than they could play: from one thing in the world to another,
# chosen at random, with all gates open and all teleporters on. It walks, jumps, flies and takes teleporters, and never gets anywhere in another way.
# Usage: tests/ai-ways.sh [HOW MANY [SEED]]   (see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
count=${1:-12}
mkdir -p "$RUN/host/saves"; cp -a "$SAVES/." "$RUN/host/saves/"
start host -srmp-host none; await host 'scene .* -> 3 ' 60 || exit 1
sleep 4; send host "trips $count ${2:-1} all"; await host 'trips [0-9]+ of' $((60 + count * 40)) || exit 1
same 'its trips' "$(last host 'AUTOTEST\] trips ')" "$count of $count went well"
for by in 'the teleporter' home; do echo "     by $by: $(grep -c "through space .* by $by" "$RUN/host/player.log")"; done
same 'it got nowhere in another way' "$(grep -c 'through space .* BY NOTHING' "$RUN/host/player.log")" 0
finish host
