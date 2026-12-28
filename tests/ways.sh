#!/usr/bin/env bash
# Makes the maps that the AI player follows over long distances, src/Mod/Ai/Ways/*.txt. Only needed again when it can walk or leap differently
# than before (Paths.cs, Leaps.cs, Body.cs). The maps are part of the mod, so it has to be built and installed between the two steps.
# Usage: tests/ways.sh measure SET         looks at every place in that part of the world and writes its map: 1 to 15 minutes
#        tests/ways.sh leaps SET [N OF [FILE]]   does all leaps of that map for real, or every OFth from the Nth (0 is the first), but not those
#                                          listed in the file, and takes out those that go wrong: about a second each. Measuring again
#                                          finds others instead of them, so this goes on until none goes wrong
# SET is HOME, DESERT, VALLEY or VIKTOR_LAB. See tests/lib.sh for the setup.
. "$(dirname "$0")/lib.sh"
declare -A starts=([HOME]='90 14 -144' [DESERT]='119.9 1076.4 917.5' [VALLEY]='234.2 13.4 -959.4' [VIKTOR_LAB]='934.2 21.5 -236.2')
what=$1 set=$2 start=${starts[$2]} map="$(dirname "$0")/../src/Mod/Ai/Ways/$2.txt"
mkdir -p "$RUN/host/saves"; cp -a "$SAVES/." "$RUN/host/saves/"
start host -srmp-host none; await host 'scene .* -> 3 ' 90 || exit 1
sleep 4; send host "goto $set $start"; sleep 6
if [[ $what == measure ]]; then
  cp "$DEV/leaps-failed.txt" "$RUN/host/" 2>/dev/null
  send host "measure $start"; await host 'measure end' 1800 || exit 1
  grep -oE '\] measure .*' "$RUN/host/player.log" | grep -v barred | cut -c3-
  cp "$RUN/host/routes-$set.txt" "$map"
else
  send host "tryleaps ${3:-0} ${4:-1} ${5:-}"; await host 'measure end' 3000 || exit 1
  last host 'AUTOTEST\] leaps '
  # Its places are written in the log as they are in the map
  grep -oE '\] leap .* FAIL' "$RUN/host/player.log" | tr -d '(),' | awk '{ print $5, $6, $7, $8, $9, $10, $4 }' >"$RUN/failed"
  exec 8>"$DEV/ways"; flock 8 # several of these may end at once
  sed "s/^/$set /" "$RUN/failed" >>"$DEV/leaps-failed.txt"
  awk 'FILENAME == ARGV[1] { failed[$0]; next } # it may be empty
    { line[++n] = $0; place[n - 1] = $1 " " $2 " " $3 }
    END { for (i = 1; i <= n; i++) {
      count = split(line[i], part, " "); out = place[i - 1]
      for (k = 4; k <= count; k++) { split(part[k], leg, "/"); if (!((place[i - 1] " " place[leg[1]] " " leg[3]) in failed)) out = out " " part[k] }
      print out } }' "$RUN/failed" "$map" >"$RUN/map"
  same 'the map has all its places' "$(wc -l <"$RUN/map")" "$(wc -l <"$map")"
  [[ $(wc -l <"$RUN/map") == "$(wc -l <"$map")" ]] && cp "$RUN/map" "$map"
fi
finish host
