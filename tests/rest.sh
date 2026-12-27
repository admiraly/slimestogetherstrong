#!/usr/bin/env bash
# Everything must rest where its owner has it, also when it came to rest while the connection was gone (tests/badnet.py):
# toys that fall when a dropout starts and toys that appear during one, from both players.
# Usage: tests/rest.sh [options for tests/badnet.py]   (see tests/lib.sh for the setup, takes about a minute)
. "$(dirname "$0")/lib.sh"
JOIN_PORT=$((PORT + 1))
mkfifo "$RUN/dropouts"
python3 "$(dirname "$0")/badnet.py" "$JOIN_PORT" "$PORT" "$@" <"$RUN/dropouts" >"$RUN/badnet.log" 2>&1 9>&- &
pids+=($!); exec 8>"$RUN/dropouts"

start_both $CODE
join; sleep 3
send host pos; await host 'AUTOTEST\] pos' 5
read -r x y z _ <<<"$(last host 'AUTOTEST\] pos ')"
send guest "tp $x $y $z"; sleep 1
drop() { for i in -4 -2 0 2 4; do awk -v i="$i" -v x="$x" -v y="$y" -v z="$z" -v id="$1" -v side="$2" 'BEGIN { print "spawn", id, 1, x + i, y + 6, z + side }'; done; } # five toys above the ground
send host "$(drop BIG_ROCK_TOY 6)"; send guest "$(drop CRYSTAL_BALL_TOY -6)"; sleep 0.4
echo 8 >&8; sleep 0.5 # seconds without a connection
send host "$(drop BIG_ROCK_TOY 9)"; send guest "$(drop CRYSTAL_BALL_TOY -9)"; sleep 5
send host still; send guest still
until grep -q "dropout over" "$RUN/badnet.log"; do sleep 0.1; done; sleep 3
in_place "the host's toys that came to rest during a dropout" BIG_ROCK_TOY 10
in_place "the guest's toys that came to rest during a dropout" CRYSTAL_BALL_TOY 10
finish
