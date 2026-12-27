#!/usr/bin/env bash
# One-time rewards and world events: each happens once for the whole party, also when both players trigger it in the same moment.
# Usage: tests/rewards.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
#   STS_PARTS  only these parts, for example "exchange gordos"
. "$(dirname "$0")/lib.sh"
RANCH='92 15 -105' OGDEN='905 5 482' NUTS='-975 2 772' PINK='-104 1 12' ROCK='224 7 143' PHOSPHOR='-172 -2 124' REEF_SITE_AT='-253 0 181'
CRATES=CRATE_REEF_01,CRATE_QUARRY_01,CRATE_MOSS_01,CRATE_DESERT_01,CRATE_RUINS_01,CRATE_WILDS_01,CRATE_PARTY_01 # on holidays the game replaces some crates with party crates
EXCHANGE=1158486649 OGDENS_EXCHANGE=-1520775564 PINK_GORDO=gordo1686430858 ROCK_GORDO=gordo1831887310 PHOSPHOR_GORDO=gordo1173217994 REEF_SITE=site1300003534

ask() { # name, command: its result, without the command's name
  local log="$RUN/$1/player.log" n line i
  n=$(wc -l <"$log"); send "$1" "$2"
  for i in {1..40}; do
    line=$(tail -n +$((n + 1)) "$log" | grep -F "[AUTOTEST] ${2%% *} " | tail -1)
    [[ -n $line ]] && { sed -E "s/.*AUTOTEST\] ${2%% *} //; s/ +$//" <<<"$line"; return; }
    sleep 0.1
  done
}
total() { local n; n=$(ask "$1" "actors $2"); echo "${n#* }"; } # name, item: how many are in the world
marks=0
arrived() { # returns once each side has handled all the other sent before
  while [[ -e $RUN/host/cmd || -e $RUN/guest/cmd ]]; do sleep 0.05; done
  send guest "mark $((++marks))"
  await guest "mark $marks is back" 60 >/dev/null || { echo "FAIL guest: a message to the host didn't come back"; exit 1; }
}
settle() { arrived; sleep "$1"; arrived; } # seconds the game itself needs for what it's doing
at_once() { # host's command, guest's command: both run in the same moment
  local t=$(($(date +%s%3N) + 1200)); t=${t:0:-3}.${t: -3} # in seconds
  send host "at $t $1"; send guest "at $t $2"
  sleep 1.4
}
go() { send "$1" "tp $2"; } # name, place
expect() { [[ $2 == "$3" ]] && echo "ok   $1: $2" || fail "$1: '$2' instead of '$3'"; } # what, value, right value
expect_both() { expect "$1 (host)" "$(ask host "$2")" "$3"; expect "$1 (guest)" "$(ask guest "$2")" "$3"; } # what, command, right result

exchange() {
  go host "$RANCH"; go guest "$RANCH"; settle 2
  send host 'offer GENERAL DEEP_BRINE_CRAFT 2 JELLYSTONE_CRAFT 3'; settle 0.5
  send host "handin $EXCHANGE DEEP_BRINE_CRAFT"; settle 0.5
  expect_both 'half of the offer handed in' 'offers GENERAL' 'GENERAL testDEEP_BRINE_CRAFTJELLYSTONE_CRAFT DEEP_BRINE_CRAFT=1/2'
  send guest "handin $EXCHANGE DEEP_BRINE_CRAFT"; settle 1
  expect_both 'the guest completed the offer: rewards' 'actors JELLYSTONE_CRAFT' 'JELLYSTONE_CRAFT 3'
  expect_both 'offers left' 'offers GENERAL' ''

  send host 'offer GENERAL DEEP_BRINE_CRAFT 1 SPIRAL_STEAM_CRAFT 3'; settle 0.5
  at_once "handin $EXCHANGE DEEP_BRINE_CRAFT" "handin $EXCHANGE DEEP_BRINE_CRAFT"; settle 1
  expect_both 'both handed in the last item: rewards' 'actors SPIRAL_STEAM_CRAFT' 'SPIRAL_STEAM_CRAFT 3'
  expect_both 'the item that was too late is given back' 'actors DEEP_BRINE_CRAFT' 'DEEP_BRINE_CRAFT 1'
  expect_both 'offers left' 'offers GENERAL' ''

  # A daily offer both picked at once, and a late packet about the last one.
  at_once 'offer GENERAL LAVA_DUST_CRAFT 2 BUZZ_WAX_CRAFT 1' 'offer GENERAL WILD_HONEY_CRAFT 2 HEXACOMB_CRAFT 1'; settle 0.5
  expect_both 'both picked an offer at once' 'offers GENERAL' 'GENERAL testLAVA_DUST_CRAFTBUZZ_WAX_CRAFT LAVA_DUST_CRAFT=0/2'
  send guest 'offerclear GENERAL'; settle 0.5
  expect_both 'offer after a late packet' 'offers GENERAL' 'GENERAL testLAVA_DUST_CRAFTBUZZ_WAX_CRAFT LAVA_DUST_CRAFT=0/2'

  # The host is far away.
  go host "$OGDEN"; sleep 2
  send guest "handin $EXCHANGE LAVA_DUST_CRAFT 2"; settle 1
  expect_both 'completed with the host far away: rewards' 'actors BUZZ_WAX_CRAFT' 'BUZZ_WAX_CRAFT 1'
  expect_both 'offers left' 'offers GENERAL' ''
}

ogden() { # his progress offers, with the host at home and the guest at his place
  local before; before=$(ask host 'progress OGDEN_REWARDS'); before=${before#* }
  go host "$RANCH"; go guest "$OGDEN"; settle 2
  send host 'offer OGDEN PEPPER_JAM_CRAFT 1 NONE 0'; settle 0.5
  at_once "handin $OGDENS_EXCHANGE PEPPER_JAM_CRAFT" "handin $OGDENS_EXCHANGE PEPPER_JAM_CRAFT"; settle 1
  expect_both "Ogden's progress" 'progress OGDEN_REWARDS' "OGDEN_REWARDS $((before + 1))"
}

look() { NEAR=$1 ITEM=$2; ask host watch >/dev/null; ask guest watch >/dev/null; } # place, item
expect_new() { expect_both "$1" "new $NEAR $ITEM" "$2"; } # what, how many of the item appeared there since look
full() { local n; n=$(ask "$1" "gordo $2"); n=${n#*/}; echo "${n%% *}"; } # name, gordo: how much it eats
pop() { # gordo, food, host's place, guest's place, who gives it the last bite: host, guest or both, reward
  go host "$3"; go guest "$4"; settle 3
  local full; full=$(full guest "$1")
  send host "gordoset $1 $((full - 1))"; send guest "gordoset $1 $((full - 1))"
  settle 0; look "$4" "$6"
  case $5 in
    both) at_once "gordoeat $1 $2" "gordoeat $1 $2" ;;
    *) send "$5" "gordoeat $1 $2"; sleep 1 ;;
  esac
}
popped() { # what, gordo, how many rewards it gives
  settle 3
  local n
  for n in host guest; do
    [[ $(ask $n "gordo $2") == *' -1/'*' hidden '* ]] && echo "ok   $1: gone ($n)" || fail "$1: not gone ($n): $(ask $n "gordo $2")"
  done
  expect_new "$1: rewards" "$3"
}
gordos() {
  pop $PINK_GORDO CARROT_VEGGIE "$PINK" "$PINK" both KEY
  popped 'both fed the last bite' $PINK_GORDO 1
  send guest "gordosend $PINK_GORDO 1"; settle 0.5
  popped 'after a late packet' $PINK_GORDO 1

  pop $ROCK_GORDO CARROT_VEGGIE "$RANCH" "$ROCK" guest $CRATES
  go guest "$RANCH" # leaves before it pops
  popped 'the host never came near and the guest left early' $ROCK_GORDO 3
}

keys() {
  local before keys gate
  go host "$RANCH"; go guest "$RANCH"; settle 1
  send host 'spawn KEY 1 92 20 -112'; settle 1
  before=$(ask host keys); keys=$(total host KEY)
  local key; key=$(ask host akey); at_once "takekey $key" "takekey $key"; settle 1
  expect_both 'keys after both touched one' keys $((before + 1))
  expect_both 'keys left in the world' 'actors KEY' "KEY $((keys - 1))"

  gate=$(ask host gates | tr '|' '\n' | grep -m1 LOCKED | awk '{print $1}')
  send host 'keys 2'; send guest 'keys 2'; settle 0
  at_once "gate $gate open" "gate $gate open"; settle 1
  expect_both 'keys after both opened one gate' keys 1
  expect_both 'the gate' "gate $gate" "$gate OPEN"
}

snares() {
  local site
  go host "$RANCH"; go guest "$RANCH"; settle 1
  for site in site1681690089 site1285032922; do send host "place $site GORDO_SNARE_MASTER"; settle 0; send host "bait $site CARROT_VEGGIE"; settle 0; done
  at_once 'snare site1681690089' 'snare site1681690089'; at_once 'snare site1285032922' 'snare site1285032922'; settle 1
  for site in site1681690089 site1285032922; do
    same "the gordo in $site" "$(ask host "gordo $site" | cut -d' ' -f2-3)" "$(ask guest "gordo $site" | cut -d' ' -f2-3)"
  done

  # A snare that fills while nobody is near, and is popped while the host is away.
  go guest "$REEF_SITE_AT"; sleep 2
  send guest "place $REEF_SITE GORDO_SNARE_MASTER"; settle 0; send guest "bait $REEF_SITE CARROT_VEGGIE"; settle 0
  go guest "$RANCH"; settle 2
  send host "snare $REEF_SITE PINK_GORDO"; settle 0.5
  expect_both 'the gordo that came while nobody was near' "gordo $REEF_SITE" "$REEF_SITE gordoPink(Clone) 0/30 shown loaded=False netId=$REEF_SITE rewards=unset"
  pop $REEF_SITE CARROT_VEGGIE "$RANCH" "$REEF_SITE_AT" guest $CRATES
  settle 3
  expect_both 'the snare is used up' "gordo $REEF_SITE" "$REEF_SITE none"
  expect_new 'its rewards' 3
}

echonet() {
  local n minutes
  go host "$RANCH"; go guest "$RANCH"; settle 1
  send host 'place site1670322427 ECHO_NET'; settle 1
  send guest 'echonet site1670322427'; settle 5
  for n in host guest; do # when both keep telling each other, it stays at 0
    minutes=$(ask $n 'echotime site1670322427')
    ((minutes >= 4)) && echo "ok   echo net's timer runs ($n): $minutes minutes" || fail "echo net's timer starts over all the time ($n): $minutes minutes"
  done
}

decorizer() {
  local id=decorizer2027434903 at='95 17 -152' echoes='stored RED_ECHO BLUE_ECHO'
  go host "$at"; go guest "$at"; settle 2
  send host 'spawn RED_ECHO 3 95 17 -152'; settle 1
  send host "cleanup $id"; settle 0.5
  expect_both 'decorizer after the host cleaned up' "$echoes" 'RED_ECHO=3,BLUE_ECHO=0'
  send host 'spawn BLUE_ECHO 2 95 17 -152'; settle 1
  send guest "cleanup $id"; settle 0.5
  expect_both 'decorizer after the guest cleaned up' "$echoes" 'RED_ECHO=3,BLUE_ECHO=2'
  send host 'spawn BLUE_ECHO 2 95 17 -152'; settle 1
  at_once "cleanup $id" "cleanup $id"; settle 1
  expect_both 'decorizer after both cleaned up at once' "$echoes" 'RED_ECHO=3,BLUE_ECHO=4'
}

race() { # the guest races and the host isn't at the start (nor is the guest: their game would let them fall to their death before the Valley has loaded)
  go host "$RANCH"; go guest "$RANCH"; settle 1
  send guest 'race qseg1697547952 start'; arrived
  [[ $(ask host 'generator qseg1697547952') =~ \ (COUNTDOWN|ACTIVE)$ ]] && echo 'ok   the host knows of the race' || fail 'the host knows nothing of the race'
  send guest 'race qseg1697547952 end'; settle 0.5
  expect 'and that it ended' "$(ask host 'generator qseg1697547952')" 'qseg1697547952 COOLDOWN'
}

looks() { # belongs to the world, like the ranch's colours: whoever chooses, the slimes look the same for both
  send host 'secondlook PINK_SLIME'; send guest 'secondlook PINK_SLIME'
  send host 'slimelook PINK_SLIME 1'; settle 0.5
  expect_both 'after the host chose a look' 'slimelook PINK_SLIME' 'PINK_SLIME SECRET_STYLE of CLASSIC,SECRET_STYLE, exist 2'
  send guest 'slimelook PINK_SLIME 0'; settle 0.5
  expect_both 'after the guest chose the old one' 'slimelook PINK_SLIME' 'PINK_SLIME CLASSIC of CLASSIC,SECRET_STYLE, exist 2'
  at_once 'slimelook PINK_SLIME 1' 'slimelook PINK_SLIME 1'; at_once 'slimelook PINK_SLIME 0' 'slimelook PINK_SLIME 1'; settle 0.5
  same 'after both chose at once' "$(ask host 'slimelook PINK_SLIME')" "$(ask guest 'slimelook PINK_SLIME')"
}

notes() { # the gordos of late December that burst when a player comes near (join.sh has PCs with different dates)
  local at before instruments
  expect_both "the gordo of the host's day" 'notes gordoEchoNote6' 'gordoEchoNote6 NOT_POPPED there=True body=True way=False notes=0 instruments='
  expect_both "the gordo of another day" 'notes gordoEchoNote2' 'gordoEchoNote2 NOT_POPPED there=False'
  at=$(ask host 'notesat gordoEchoNote6')
  go host "$RANCH"; go guest "$at"; sleep 15; settle 1
  before=$(ask host 'notes gordoEchoNote6')
  [[ $before =~ POPPED\ there=True\ .*\ notes=([1-9][0-9]*)\ instruments=[A-Z] && $before != *NOT_POPPED* ]] && echo "ok   it burst: $before" || fail "it burst: $before"
  local notes=${BASH_REMATCH[1]:-0}
  expect 'the same for the guest, who sees the way back to the ranch' "$(ask guest 'notes gordoEchoNote6')" "$(sed 's/body=[A-Za-z]* way=[A-Za-z]*/body=False way=True/' <<<"$before")"

  # Both come near at once.
  send host 'notesday gordoEchoNote8'; send guest 'notesday gordoEchoNote8'; settle 0
  at=$(ask host 'notesat gordoEchoNote8')
  at_once "tp $at" "tp $at"; sleep 15; settle 1
  before=$(ask host 'notes gordoEchoNote8'); echo "     $before"
  expect 'the same for the guest' "$(ask guest 'notes gordoEchoNote8')" "$before"
  instruments=$(grep -o '[^=]*$' <<<"$before" | tr ',' '\n' | wc -l)
  expect 'both came near at once: instruments' "$instruments" 2
  same 'errors about the gordos' "$(grep -c 'Could not handle packet \(EchoNote\|WorldInstr\)' "$RUN/host/player.log")" 0

  send guest 'instrument next'; settle 0.5
  same 'the instrument the guest chose' "$(ask host instrument)" "$(ask guest instrument)"
}

rush() { # rush mode's extra time comes to both, whoever opens the crate, and only one pick of an offer counts
  local before
  go host "$RANCH"; go guest "$RANCH"; settle 1
  ask host 'timeleft 900' >/dev/null; ask guest 'timeleft 900' >/dev/null
  send host 'offer GENERAL DEEP_BRINE_CRAFT 1 TIME_EXTENSION_12H 1'; settle 0.5
  send guest "handin $EXCHANGE DEEP_BRINE_CRAFT"; settle 2
  expect_both 'seconds more until the end' timeleft 43200

  before=$(ask host 'progress EXCHANGE_THORA') before=${before#* }
  at_once 'pick thora' 'pick thora'; settle 0.5
  expect_both 'both picked an offer of the same rancher' 'progress EXCHANGE_THORA' "EXCHANGE_THORA $((before + 1))"
  send guest 'offerclear GENERAL'; send host 'offerdrop'; settle 0.5
  send guest 'pick thora'; settle 0.5
  expect_both 'the guest picked the next one' 'progress EXCHANGE_THORA' "EXCHANGE_THORA $((before + 2))"
}

nutcracker() {
  go host "$NUTS"; go guest "$NUTS"; settle 3
  look "$NUTS" KOOKADOBA_FRUIT
  send guest 'crack -1267621221'; settle 5
  expect_new 'kookadoba fruit from a nut' 5
}

solo() { # single player: the host stops hosting and does it all alone
  local before gate at='92 15 -112'
  send host stophosting; sleep 3
  marks=0; arrived() { while [[ -e $RUN/host/cmd ]]; do sleep 0.05; done; } # nobody to wait for
  look() { NEAR=$1 ITEM=$2; ask host watch >/dev/null; }
  alone() { expect "alone: $1" "$(ask host "$2")" "$3"; }

  go host "$RANCH"; sleep 2
  send host 'offer GENERAL DEEP_BRINE_CRAFT 1 LAVA_DUST_CRAFT 3'; settle 0.5
  look "$RANCH" LAVA_DUST_CRAFT
  send host "handin $EXCHANGE DEEP_BRINE_CRAFT"; settle 1
  alone 'rewards of an offer' "new $NEAR $ITEM" 3; alone 'offers left' 'offers GENERAL' ''

  send host "spawn KEY 1 $at"; settle 1
  before=$(ask host keys); send host takekey; settle 0.5
  alone 'keys after touching one' keys $((before + 1))
  gate=$(ask host gates | tr '|' '\n' | grep -m1 LOCKED | awk '{print $1}')
  send host "gate $gate open"; settle 0.5
  alone 'keys after opening a gate' keys "$before"; alone 'the gate' "gate $gate" "$gate OPEN"

  go host "$PHOSPHOR"; sleep 2
  look "$PHOSPHOR" KEY
  send host "gordoset $PHOSPHOR_GORDO $(($(full host $PHOSPHOR_GORDO) - 1))"; settle 0; send host "gordoeat $PHOSPHOR_GORDO CUBERRY_FRUIT"; settle 3
  alone 'rewards of a gordo' "new $NEAR $ITEM" 1

  go host "$REEF_SITE_AT"; sleep 2
  send host "place $REEF_SITE GORDO_SNARE_MASTER"; settle 0; send host "bait $REEF_SITE CARROT_VEGGIE"; settle 0; send host "snare $REEF_SITE PINK_GORDO"; settle 1
  look "$REEF_SITE_AT" $CRATES
  send host "gordoset $REEF_SITE $(($(full host $REEF_SITE) - 1))"; settle 0; send host "gordoeat $REEF_SITE CARROT_VEGGIE"; settle 3
  alone 'rewards of a snared gordo' "new $NEAR $ITEM" 3; alone 'its snare' "gordo $REEF_SITE" "$REEF_SITE none"

  go host '95 17 -152'; sleep 2; send host 'spawn GOLD_ECHO 3 95 17 -152'; settle 1
  send host 'cleanup decorizer2027434903'; settle 0.5
  alone 'decorations stored' 'stored GOLD_ECHO' 'GOLD_ECHO=3'

  go host "$NUTS"; sleep 3
  look "$NUTS" KOOKADOBA_FRUIT
  send host 'crack -1267621221'; settle 5
  alone 'fruit from a nut' "new $NEAR $ITEM" 5
}

start_both ABCDEFGH -srmp-date 2026-12-20 "$@"
join
settle 2
for part in ${STS_PARTS:-exchange ogden gordos keys snares echonet decorizer looks notes rush race nutcracker solo}; do echo "--- $part"; $part; done
finish
