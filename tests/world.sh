#!/usr/bin/env bash
# The world and its progress: storages, treasure pods, gadget sites, firestorms, new crates, the Ruins portal and ambushes are the same for both
# players, whoever of them is there, and nothing gets lost or doubled when both do the same at once.
# Usage: tests/world.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
#   STS_PARTS  only these parts, for example "viktor pods"; "joined" needs "before", and "podquit" has to be the last
. "$(dirname "$0")/lib.sh"
RANCH='92 15 -105' LAB='918 24 -225' DESERT='-153.5 1053.3 463.7' DECORIZER='95 17 -152' PORTAL='60 0 1095'
PORTAL_SLOTS='puz1816262212 puz0893698183 puz1834640994 puz2053822935 puz1273652423'

expect() { [[ $2 == "$3" ]] && echo "ok   $1: $2" || fail "$1: '$2' instead of '$3'"; } # what, value, right value
expect_both() { expect "$1 (host)" "$(ask host "$2")" "$3"; expect "$1 (guest)" "$(ask guest "$2")" "$3"; } # what, command, right result
both() { send host "$1"; send guest "$1"; } # command
go() { send "$1" "goto HOME $2"; } # name, place
total() { local n; n=$(ask "$1" "actors $2"); echo "${n#* }"; } # name, item: how many are in the world

before() { # what the host has before the guest comes
  go host "$RANCH"; sleep 1
  sites=($(ask host 'freesites 6'))
  for i in 0 1 2; do send host "place ${sites[$i]} EXTRACTOR_DRILL_NOVICE"; done
  send host 'fabricate LAMP_PINK 12'
  send host "stay VIKTOR_LAB $LAB 5"; sleep 6
  for i in 1 2 3; do send host 'viktor put DEEP_BRINE_CRAFT'; done
  send host "stay HOME $RANCH 2"; sleep 1
}

joined() {
  expect_both 'drills on joining, and room for more' "drills ${sites[3]}" '3 more'
  expect_both 'in the storage in the lab' viktor 'DEEP_BRINE_CRAFT 3'
  expect_both 'gadgets fabricated' 'cracker TREASURE_CRACKER_2' '12 locked'
  send host "place ${sites[3]} EXTRACTOR_DRILL_NOVICE"; send host "place ${sites[4]} EXTRACTOR_DRILL_NOVICE"; settle 0.5
  expect_both 'after two more drills' "drills ${sites[5]}" '5 more'
  send guest "place ${sites[5]} EXTRACTOR_DRILL_NOVICE"; settle 0.5
  expect_both 'after the last one' "drills ${sites[5]}" '6 full'
}

viktor() {
  send guest "stay VIKTOR_LAB $LAB 5"; sleep 5.5; settle 0
  local i had; had=$(ask guest viktor)
  for ((i = ${had#* }; i < 3; i++)); do send guest 'viktor put DEEP_BRINE_CRAFT'; settle 0; done
  send guest 'viktor take'; settle 0.5
  expect_both 'after the guest took one, with the host elsewhere' viktor 'DEEP_BRINE_CRAFT 2'
  expect_both 'it is in the world' 'actors DEEP_BRINE_CRAFT' 'DEEP_BRINE_CRAFT 1'
  send host "stay VIKTOR_LAB $LAB 5"; sleep 5.5; send host 'viktor take'; settle 0.5
  at_once 'viktor take' 'viktor take'; settle 0.5
  expect_both 'after both took the last one' viktor 'NONE 0'
  expect_both 'they are in the world' 'actors DEEP_BRINE_CRAFT' 'DEEP_BRINE_CRAFT 3'

  at_once 'viktor put JELLYSTONE_CRAFT' 'viktor put SLIME_FOSSIL_CRAFT'; settle 0.5
  local in; in=$(ask host viktor)
  [[ $in == 'JELLYSTONE_CRAFT 1' || $in == 'SLIME_FOSSIL_CRAFT 1' ]] && echo "ok   one of two things went in: $in" || fail "both put something in: $in"
  same 'both see the same in it' "$in" "$(ask guest viktor)"
  expect_both 'the other one is given back' "actors $([[ $in == JELLY* ]] && echo SLIME_FOSSIL_CRAFT || echo JELLYSTONE_CRAFT)" "$([[ $in == JELLY* ]] && echo SLIME_FOSSIL_CRAFT || echo JELLYSTONE_CRAFT) 1"
  both "stay HOME $RANCH 2"; sleep 2
}

decorizer() {
  both "stay HOME $DECORIZER 2"; sleep 2.5; ask host deco >/dev/null; ask guest deco >/dev/null
  send guest 'deco put PINK_ORNAMENT'; settle 0.5
  expect_both 'the decoration the guest stored' deco 'PINK_ORNAMENT 1'
  at_once 'deco take' 'deco take'; settle 0.5
  expect_both 'after both took it' deco 'NONE 0'
  expect_both 'there is still one' 'actors PINK_ORNAMENT' 'PINK_ORNAMENT 1'
}

crackers() {
  local made; both 'upgrade TREASURE_CRACKER_1'; both "stay HOME $RANCH 1"; settle 1
  made=$(ask host 'cracker TREASURE_CRACKER_2'); made=${made% *}; same 'gadgets fabricated so far' "$made" "$(ask guest 'cracker TREASURE_CRACKER_2' | cut -d' ' -f1)"
  send guest "fabricate LAMP_PINK $((20 - made))"; sleep 3; settle 0.5
  expect_both 'when the guest has fabricated the rest' 'cracker TREASURE_CRACKER_2' '20 locked'
  send host 'sky 1.5'; sleep 2; settle 0.5
  expect_both 'an hour later' 'cracker TREASURE_CRACKER_2' '20 for sale'
}

sites() {
  both "stay HOME $RANCH 1"; settle 1
  local s lamps stations at; s=$(ask host 'freesites 1'); lamps=$(ask host 'gadget LAMP_RED'); stations=$(ask host 'gadget MED_STATION')
  at_once "place $s LAMP_RED" "place $s MED_STATION"; settle 0.5
  at=$(ask host "onsite $s")
  [[ $at == 'LAMP_RED standing=LAMP_RED' || $at == 'MED_STATION standing=MED_STATION' ]] && echo "ok   both used one site, there is one gadget: $at" || fail "both used one site: '$at'"
  same 'both see the same one' "$at" "$(ask guest "onsite $s")"
  at_once "pickup $s" "pickup $s"; settle 0.5
  expect_both 'after both picked it up' "onsite $s" 'NONE standing='
  expect_both 'red lamps left' 'gadget LAMP_RED' "LAMP_RED $((${lamps#* } + 1))"
  expect_both 'med stations left' 'gadget MED_STATION' "MED_STATION $((${stations#* } + 1))"

  local free taken; free=$(ask host "sitewindow $s")
  send guest "place $s LAMP_RED"; settle 0.5; taken=$(ask host 'sitewindow')
  [[ -n $taken && $taken != "$free" ]] && echo "ok   the host's open window noticed: '$free', then '$taken'" || fail "the host's open window still shows '$taken'"
  send host 'sitewindow close close'; send guest "pickup $s"; settle 0.5
}

kinds() { tr ',' '\n' <<<"$ITEMS" | sort | uniq -c; } # what is in the last pod, and how often
prizes() { # what: everything in the last pod came out once
  local n kind
  while read -r n kind; do expect_both "$1: $kind" "new $AT $kind" "$n"; done <<<"$(kinds)"
}
nextpod() { IFS=' ' read -r POD x y z ITEMS <<<"$(ask host "closedpod ${1:-few}")"; AT="$x $y $z"; OUT=$(tr -cd , <<<"$ITEMS," | wc -c); OUT=$((OUT + 4)); echo "     $POD at $AT: $ITEMS"; both watch; settle 0; } # OUT: after how many seconds everything is out
pods() {
  local n; for n in 1 2 3; do both "upgrade TREASURE_CRACKER_$n"; done
  go host "$RANCH"; settle 0.5
  nextpod; send guest "stay HOME $AT 2"; sleep 3; send guest "pod $POD open"; sleep $OUT; settle 0
  prizes 'the guest opened it with the host elsewhere'

  nextpod; both "stay HOME $AT 2"; sleep 3; send host "pod $POD open"; sleep 2; go host "$RANCH"; sleep $((OUT - 2)); settle 0
  prizes 'the host opened it and left'

  nextpod; both 'mode TIME_LIMIT_V2'; local before after; before=$(ask host funds)
  send guest "stay HOME $AT 2"; sleep 3; send guest "pod $POD open"; sleep 5; settle 0
  both 'mode CLASSIC'; after=$(ask host funds)
  ((after > before)) && echo "ok   in rush mode the pod pays $((after - before))" || fail "in rush mode the pod pays nothing: $before, then $after"
  same 'both have the money' "$after" "$(ask guest funds)"
}

storm() {
  go host "$RANCH"; send guest "stay DESERT $DESERT 4"; sleep 5
  local began fires there; send host storm; began=$SECONDS; sleep 16; settle 0
  fires=$(ask guest fires); echo "     around the guest after $((SECONDS - began)) s: $fires"
  [[ $fires == 'ACTIVE '* ]] && echo 'ok   it burns with only the guest in the desert' || fail 'nothing burns with only the guest in the desert'
  send host "stay DESERT $DESERT 4"; sleep 5; settle 0
  for _ in 1 2 3; do fires=$(ask host fires); there=$(ask guest fires); [[ $fires == "$there" ]] && break; sleep 0.5; done # one may start in between
  same 'both see the same fires' "$fires" "$there"
  sleep 6; settle 0; fires=$(ask guest fires | wc -w)
  # A column burns for 30 s, and the game lights one every 3 to 6 s for a player on their own.
  ((fires - 1 <= (SECONDS - began) / 3 + 1)) && echo "ok   no more fires than for one player: $((fires - 1)) after $((SECONDS - began)) s" || fail "$((fires - 1)) fires after $((SECONDS - began)) s"

  local slimes=("$(ask host 'throwfire 250')" "$(ask guest 'throwfire 250')") # one in 23 is a slime
  ((slimes[0] > 0 && slimes[1] == 0 || slimes[0] == 0 && slimes[1] > 0)) && echo "ok   only one game's fires throw slimes: ${slimes[*]}" || fail "slimes from the host's and from the guest's fires: ${slimes[*]}"
  both "stay HOME $RANCH 2"; sleep 2
}

crates() {
  local old new kept; send host evening; settle 1; old=$(ask host crates)
  send guest 'die 10'; sleep 12; settle 1; new=$(ask host crates)
  kept=$(tr ' ' '\n' <<<"$old $new" | sort | uniq -d | wc -l)
  [[ $kept == 0 && -n $new ]] && echo "ok   the guest slept: $(wc -w <<<"$new") new crates" || fail "the guest slept: $kept crates are still the old ones"
  same 'both see the same ones' "$(cksum <<<"$new")" "$(ask guest crates | cksum)"
}

portal() { # the host is elsewhere while the guest fills the slots
  go host "$RANCH"; send guest "stay HOME $PORTAL 4"; sleep 4.5
  send guest "portal $PORTAL_SLOTS"; sleep 6; settle 0
  expect_both 'the portal in the Ruins' portal open
}

ambush() { # the host's game runs the area, and the guest walks in; then both at once
  both "stay HOME $RANCH 1"; settle 1
  local id min max at who n; read -r id min max at <<<"$(ask host ambush)"; echo "     $min to $max slimes at $at"
  send host "stay HOME $at 3"; sleep 3; send guest "stay HOME $at 3"; sleep 3; settle 0
  for who in guest both; do
    both "ambush $id"; both watch; settle 0
    if [[ $who == guest ]]; then send guest "ambush $id enter"; else at_once "ambush $id enter" "ambush $id enter"; fi
    sleep 4; settle 0; n=$(ask host "newslimes $at")
    ((n >= min && n <= max)) && echo "ok   $who walked in: $n slimes" || fail "$who walked in: $n slimes instead of $min to $max"
    same 'for both' "$n" "$(ask guest "newslimes $at")"
  done
}

podquit() { # the guest leaves while the prizes come out, then the host saves, quits and comes back
  local n kind; declare -A had; for n in 1 2 3; do both "upgrade TREASURE_CRACKER_$n"; done
  go host "$RANCH"; settle 0.5
  nextpod many; while read -r n kind; do had[$kind]=$(total host "$kind"); done <<<"$(kinds)"
  send guest "stay HOME $AT 2"; sleep 3; send guest "pod $POD open"; sleep 5.2; send guest disconnect; sleep 1
  while read -r n kind; do echo "     when the guest left, $(($(total host "$kind") - had[$kind])) of $n $kind were out"; done <<<"$(kinds)"
  send host savequit; await host 'quit to the menu' 20; kill "${pids[0]}"; wait "${pids[0]}" 2>/dev/null
  mkdir "$RUN/again"; cp -a "$RUN/host/saves" "$RUN/again/"
  start again -srmp-host "$PORT" -srmp-code $CODE; await again 'hosting on' 60 || exit 1
  while read -r n kind; do had[$kind]=$(($(total again "$kind") - had[$kind])); done <<<"$(kinds)" # those that were out and saved
  send again tough; send again watch; send again "stay HOME $AT 3"; sleep $((OUT + 2))
  while read -r n kind; do expect "once the host is back: $kind" "$((had[$kind] + $(ask again "new $AT $kind")))" "$n"; done <<<"$(kinds)"
}

parts=${STS_PARTS:-before joined viktor decorizer crackers sites pods storm crates portal ambush podquit}
start_both ABCDEFGH "$@"
send host tough
[[ $parts == *before* ]] && { echo '--- before'; before; }
join; send guest tough; settle 2
for part in $parts; do [[ $part == before ]] || { echo "--- $part (${SECONDS}s)"; $part; }; done
for n in host guest; do
  n=$n:$(grep -c "couldn't be started" "$RUN/$n/player.log"); [[ ${n#*:} == 0 ]] && echo "ok   ${n%:*}: no effects on what sleeps" || fail "${n%:*}: ${n#*:} effects couldn't start"
done
finish
