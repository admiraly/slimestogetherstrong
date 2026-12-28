#!/usr/bin/env bash
# What a joining guest gets and what a guest can't do to the host's world: a slow link, a world with broken parts,
# packets no real guest would send, two guests joining at once, and coming back in another part of the world.
# Usage: tests/join.sh   (see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
GUEST2_ID=5757ac1e-0000-4000-8000-000000000002 LAG="-srmp-lag 400"
DOCKS=site0330549746 VIKTORS_LAB=-798199400 SILO=plot0359741256
EXPECTED='Refused: |not a position|Could not (send|apply) .*: System' # the broken parts and bad packets below

count() { grep -cE "$2" "$RUN/$1/player.log"; }
report() { # names...: each writes down the world as it is now
  local n; declare -A before
  for n in "$@"; do before[$n]=$(count "$n" 'ranches done'); send "$n" $'world\nranches'; done
  for n in "$@"; do await "$n" 'ranches done' 15 $((before[$n] + 1)) >/dev/null || echo "FAIL $n: no report"; done
}
differences() { # one side's last report, another's, parts to leave out
  local part a b
  for part in $(grep -oE '\] world [a-zA-Z]+: ' "$RUN/$1/player.log" | sed 's/.*world //; s/: //' | sort -u); do
    [[ " ${3:-} " == *" $part "* ]] && continue
    a=$(last "$1" "\] world $part:") b=$(last "$2" "\] world $part:")
    [[ $a == "$b" ]] || echo "$part ($1 <, $2 >): $(diff <(tr ' ' '\n' <<<"$a") <(tr ' ' '\n' <<<"$b") | grep '^[<>]' | head -4 | tr '\n' ' ' | cut -c1-300)"
  done
}
same_worlds() { # two names, parts to leave out: compares their worlds as they are now, again while something may still be on its way (at this lag a queue takes seconds to drain)
  local found
  for _ in {1..6}; do
    report "$1" "$2"; found=$(differences "$@")
    [[ -z $found ]] && { echo "ok   $1 and $2 have the same world${3:+ apart from $3}"; return; }
    sleep 2
  done
  while read -r line; do fail "$line"; done <<<"$found"
}
ranch() { last host "ranch $1 " | grep -oE "$2=[^ ]*" | cut -d= -f2; } # cell, players|owner|asleep

rm -f "$GAME"/SlimesTogetherStrong/*/"$GUEST2_ID".json*
start guest2 -srmp-code $CODE -srmp-uuid $GUEST2_ID -srmp-date 2026-07-03 $LAG # another day than for the host: other gordos would come
start_both $CODE -srmp-date 2026-12-20 $LAG
await guest2 'scene .* -> 2 ' 30 || exit 1

# The host has a turret at the docks and is far away, so the ranch sleeps. One part of its world can't be sent and one plot can't be applied.
send host "placeturret $DOCKS"$'\nsilomood\nsecondlook PINK_SLIME\nsecondlook ROCK_SLIME\nslimelook PINK_SLIME 1\nslimelook ROCK_SLIME 1\nslimelook ROCK_SLIME 0\nbreak on\ntp -253.9 5 163.5'
await host 'break on' 10
sleep 1
for n in guest guest2; do send $n $'secondlook PINK_SLIME\nsecondlook ROCK_SLIME'; done
send guest $'version 9.9.9\njoin 127.0.0.1:'"$PORT $CODE"
await guest 'Disconnected: Version mismatch: the host runs .*, you run 9.9.9' 15
version=$(last guest 'version was ')
report host
asleep=$(ranch cellRanch_Docks asleep)
send guest "version $version"; await guest 'version was 9.9.9' 5
join
send guest sentearly; await guest '\] sent early' 10
same 'what the guest sent from the world it loaded first' "$(last guest '\] sent early ')" 'PlayerLoaded RegionChange'
await host 'Could not send the treasure pods for guest' 5
await guest "Could not apply the host's land plot" 5
same_worlds host guest 'pods plots'
same 'the plot with the silo' "$(last host "$SILO=" | cut -d' ' -f1)" "$(last guest "$SILO=" | cut -d' ' -f1)"
same 'since when the docks sleep' "$asleep" "$(ranch cellRanch_Docks asleep)"

# Nothing a guest sends may spoil the host's world.
send host $'break off\ntp 62.7 15 -131'; await host 'break off' 10
sleep 2
report host; cp "$RUN/host/player.log" "$RUN/before.log"
refused=(
  'PlayerUpgrade {"Upgrade":200}' 'PlayerUpgradeUnlock {"Upgrade":200}' 'GadgetAdd {"ID":60000}' 'GadgetAddBlueprint {"ID":60000}'
  'GadgetRefineryAdd {"ID":60000,"Count":1}' 'GadgetRefineryAdd {"ID":4,"Count":-50}' 'GadgetFabricate {"ID":60000}' 'SpawnResourceWater {"PlotID":"","Amount":"NaN"}' "GadgetRotation {\"ID\":\"$DOCKS\",\"Rotation\":\"NaN\"}"
  'PediaUnlock {"IDs":[60000]}' 'WorldMapUnlock {"Zone":200}' 'WorldSelectPalette {"Type":0,"Pal":60000}' 'WorldSelectPalette {"Type":200,"Pal":0}'
  'WorldProgress {"Type":60000,"Amount":5}' 'WorldMailSend {"Type":200,"Key":"x"}' 'WorldFastForward {"FastForwardTill":1e300}' 'WorldFastForward {"FastForwardTill":"NaN"}'
  'WorldSlimeLook {"Slime":60000,"Look":1}' 'WorldSlimeLook {"Slime":4,"Look":2}' 'WorldSlimeLook {"Slime":4,"Look":200}'
  'WorldSwitchActivate {"ID":"switch0397448800","State":200}' 'AccessDoorOpen {"ID":"door0093257359","State":200}' 'WorldDecorizerSetting {"ID":"decorizer0082177968","Selected":60000}'
  "LandPlotSiloSlot {\"ID\":\"$SILO\",\"ActivatorID\":0,\"Slot\":77}" "LandPlotUpgrade {\"ID\":\"$SILO\",\"Upgrade\":200}" "LandPlotSiloAmmoAdd {\"ID\":\"$SILO\",\"Count\":-5}"
  'LandPlotFeederSpeed {"ID":"plot1924356083","Speed":200}' 'PlayerPosition {"RegionSet":200}' 'PlayerTeleport {"ID":1,"RegionSet":200}' 'PlayerCurrency {"Adjust":1000,"Type":99}'
  'ExchangeOffer {"Type":200,"Offer":{"requests":[],"rewards":[],"offerId":"x","rancherId":"x"}}' 'ActorSpawn {"ID":5,"Ident":60000}' 'ActorSpawn {"ID":5,"Ident":4,"RegionSet":200}'
  'AchievementCounts {"Sums":{"60000":5}}' 'AchievementCounts {"Sums":{"0":2000000000}}' 'AchievementCounts {"Sums":{"0":-5}}' 'AchievementCounts {"Records":{"60000":5}}' 'AchievementCounts {"PinkSlimeFoods":[4]}'
)
before=$(count host 'Refused: ')
send guest "$(printf 'packet %s\n' "${refused[@]}" 'WorldProgress {"Type":2002,"Amount":1}' 'PlayerLoaded {}' 'WorldDecorizer {"Contents":{"60000":2000000000},"Settings":{}}')"
sleep 3
report host
same 'packets refused' $(($(count host 'Refused: ') - before)) ${#refused[@]}
mkdir -p "$RUN/earlier"; mv "$RUN/before.log" "$RUN/earlier/player.log"
differ=$(differences earlier host); [[ -z $differ ]] && echo 'ok   nothing changed' || fail "the host's world changed: $differ"
same 'times the guest was let in' "$(count host 'Spawning guest ')" 1

# An actor a guest claims becomes that guest's, whatever the packet says. A region does too, but as this guest isn't there it lets go again. A long message is cut on arrival.
send host 'where PINK_ROCK_LARGO 60'; await host 'where PINK_ROCK_LARGO#' 10
slime=$(last host 'where PINK_ROCK_LARGO#' | cut -d' ' -f1)
send guest "packet RegionOwner {\"ID\":$VIKTORS_LAB,\"Owner\":99}"$'\n'"packet ActorOwner {\"ID\":$slime,\"Owner\":99}"$'\npacket PlayerChat {"message":"'"$(printf 'x%.0s' {1..3000})"'"}'
sleep 2
send host $'where PINK_ROCK_LARGO 60\nranches\nchatlast'; await host 'chatlast' 10
same 'who owns the slime' "$(last host "where PINK_ROCK_LARGO#$slime owner=" | cut -d' ' -f1)" R2
same 'who runs the lab' "$(ranch cellVIKTOR_ViktorLab owner)" 0
same 'length of the long message' "$(last host 'chatlast ')" 207 # "guest: " and 200 more
same 'the ranch is run by the host' "$(ranch cellRanch_Home owner)" 1

# The guest goes to the desert and leaves there. It comes back there, at the same moment as another guest arrives.
send guest $'goto DESERT -45.7 1045 291'; sleep 2
send host 'ranches'; sleep 1
same 'who is at the ranch' "$(ranch cellRanch_Home players)" 1
send guest disconnect
await guest 'scene .* -> 2 ' 30 2 || exit 1
sleep 4 # the menu has to settle before it can join again
send guest "join 127.0.0.1:$PORT $CODE"; send guest2 "join 127.0.0.1:$PORT $CODE"
await host 'Player connected: guest2' 20
send host ornament # what changes while they load must not be added twice
await guest 'multiplayer fully loaded' 60 2 || exit 1
await guest2 'multiplayer fully loaded' 60 || exit 1
for _ in {1..10}; do # both start at the ranch until the host hears where the first guest really is
  send host ranches; sleep 1; [[ $(ranch cellRanch_Home players | tr , '\n' | wc -l) == 2 ]] && break
done
same_worlds host guest; same_worlds host guest2
send host patches; send guest 'patches awake'; await host '\] patches' 10 >/dev/null; await guest '\] patches' 10 >/dev/null
awk 'NR == FNR { host[$1] = $2; next } { n++; if (!($1 in host) || (d = host[$1] - $2) > 0.2 || d < -0.2) { bad++; print "     patch " $1 ": " host[$1] " and " $2 } }
  END { print (n && !bad ? "ok   " : "FAIL ") "the guest knows when the patches around it grow: " n + 0 " checked, " bad + 0 " wrong"; exit !n || bad }' \
  <(last host '\] patches ' | tr ' =' '\n ') <(last guest '\] patches ' | tr ' =' '\n ') || fails=$((fails + 1))
send guest 'packet PlayerAnimation {"ID":99,"Type":1,"internalData":[{"fData":0.25}]}'
sleep 2
for n in host guest guest2; do send $n players; done
for n in host guest guest2; do await $n '\] places' 10 >/dev/null; done
same 'whom the first guest sees' "$(last guest '\] players ')" 'guest=me guest2=1.00 host=1.00'
same 'whom the second guest sees' "$(last guest2 '\] players ')" 'guest=0.25 guest2=me host=1.00'
same 'where the first guest sees everyone' "$(last guest '\] places ')" "$(last host '\] places ')"
same 'where the second guest sees everyone' "$(last guest2 '\] places ')" "$(last host '\] places ')"
same 'who is at the ranch' "$(ranch cellRanch_Home players | tr , '\n' | wc -l)" 2 # the host and the second guest
same "errors in the second guest's log" "$(errors_in "$RUN/guest2/player.log" | wc -l)" 0
finish
