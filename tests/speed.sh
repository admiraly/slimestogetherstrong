#!/usr/bin/env bash
# What the mod costs: messages, bytes, time and garbage with 100 slimes around both players, then with the players far apart.
# Then that every slime rests exactly where its owner has it, also after the players meet again. Needs a Debug build, takes about a minute.
# Usage: tests/speed.sh [-srmp-lag MS] [-srmp-loss FRACTION]
. "$(dirname "$0")/lib.sh"
FAR='-575.7 24 -175.3' # another zone, out of reach of the ranch

measure() { # name: both sides at once, for ten seconds
  send host 'speed start'; send guest 'speed start'; sleep 10
  send host "speed stop $1"; send guest "speed stop $1"
  await host "speed $1 game" 10; await guest "speed $1 game" 10
}
smooth() { # name: how evenly the other player's slimes move here, the first second left out
  awk '/actorprobe on/ { seconds = 0; lines = "" } /actorprobe actors=/ && seconds++ { lines = lines $0 "\n" } END { printf "%s", lines }' "$RUN/$1/player.log" | sed -E 's/.*actors=([0-9]+) maxSpeed=([0-9.]+)m.* jerk=([0-9.]+) maxUpdatesInFrame=([0-9]+).*/\1 \2 \4 \3/' | sort -k2n |
    awk -v n="$1" '{ v[NR] = $2; if ($3 > most) most = $3; if ($1 > actors) actors = $1; jerk += $4 } END { printf "     %s: %d of the other player'"'"'s actors, the fastest one in each second %s m/s (median), %s m/s (highest), drawn %d time(s) a frame, jerk %.2f\n", n, actors, v[int((NR + 1) / 2)], v[NR], most, jerk / NR }'
}
places() { grep -oE "place $2#.*" "$RUN/$1/player.log" | sed -E 's/[^#]*#(\S+) (\S+) (\S+) (\S+).*/\1 \2 \3 \4/' | LC_ALL=C sort; } # name, type: actor ID and position
in_place() { # what, type, how many: every actor of the type is at the same place in both games
  send host "speed places $2"; send guest "speed places $2"
  await host "places $2 done" 5; await guest "places $2 done" 5
  read -r shared off worst <<<"$(LC_ALL=C command join <(places host "$2") <(places guest "$2") |
    awk '{ d = sqrt(($2-$5)^2 + ($3-$6)^2 + ($4-$7)^2); if (d > 0.05) off++; if (d > worst) worst = d } END { print NR, off + 0, worst + 0 }')"
  echo "     $1: $shared shared, $off more than 5 cm off, the worst $worst m"
  ((shared >= $3 && off == 0)) && echo "ok   $1" || fail "$1"
}

at_most() { # name, near or far, packet type, how many: messages of this type it sent per second
  local rate; rate=$(grep -oE "speed $2 sent $3 messages/s=[0-9.]+" "$RUN/$1/player.log" | sed 's/.*=//')
  awk -v rate="${rate:-0}" -v most="$4" 'BEGIN { exit rate > most }' && echo "ok   $1 $2: ${rate:-0} $3 messages/s" || fail "$1 $2: $rate $3 messages/s, more than $4"
}

start_both $CODE "$@"
send host 'speed packets'; await host 'packets types=[1-9][0-9]* wrong=0' 5 # the same bytes as Lidgren's own field by field writing
join
sleep 3
send host pos; await host 'AUTOTEST\] pos' 5
read -r x y z _ <<<"$(last host 'AUTOTEST\] pos ')"
send guest 'actorprobe 40'; await guest "players=1 \(host at $x $y $z " 5 # the guest sees the host where it is, although it stood still all the time
send guest 'actorprobe off'
crowd() { for i in {0..9}; do awk -v i="$i" -v x="$x" -v y="$y" -v z="$z" -v id="$1" 'BEGIN { print "spawn", id, 5, x + i % 5 * 2 - 4, y + 2, z + int(i / 5) * 3 + 3 }'; done; } # 50 slimes in front of the host
send guest "tp $x $y $z"$'\n'"$(crowd ROCK_SLIME)"; send host "$(crowd PINK_SLIME)"
sleep 5
measure near
for n in host guest; do send $n 'actorprobe 40'; done; sleep 11
for n in host guest; do send $n 'actorprobe off'; done
smooth host; smooth guest
send guest still; sleep 1.5
in_place "the guest's slimes at rest" ROCK_SLIME 45

send guest "tp $FAR"; sleep 5
measure far
send host still; sleep 1
send guest "tp $x $y $z"; sleep 4
in_place "the host's slimes after meeting again" PINK_SLIME 45
for n in host guest; do
  at_most $n near ActorPosition 60
  at_most $n far ActorPosition 30
done
at_most host near FireStormMode 1
for n in host guest; do echo "--- $n"; grep -oE 'speed (near|far) .*' "$RUN/$n/player.log"; done
finish
