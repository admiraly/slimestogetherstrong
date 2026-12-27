#!/usr/bin/env bash
# Two-player test of items, crops, storage and money: both players use the same things at the same moment, use what the other
# one owns, and walk away and come back so that ownership moves. Nothing may get lost, doubled or stuck, and both games must
# show the same. Extra options go to both games, for example a bad connection:
#   STS_GAME=~/slimerancher-test tests/items.sh -srmp-lag 250 -srmp-loss 0.05
. "$(dirname "$0")/lib.sh"
# Places and things in the test save
SILO=plot0359741256 GARDEN=plot1516838724 GROWN=plot0206229813 CORRAL=plot1924356083 PATCH=1271803584 AT_PATCH='105.5 16.5 361'
SITE=site1631678323 POD=pod0706498857 GADGET=EXTRACTOR_DRILL_NOVICE
declare -A before

tell() { while [[ -e $RUN/$1/cmd ]]; do sleep 0.05; done; send "$1" "$2"; } # like send, but waits until the last commands were read
both() { tell host "$1"; tell guest "$1"; }
ran() { while [[ -e $RUN/host/cmd || -e $RUN/guest/cmd ]]; do sleep 0.05; done; sleep 0.3; }
together() { # what the host does, [what the guest does]: at the same moment
  local at=$(($(date +%s) + 2))
  tell host "$(sed "s/^/at $at /" <<<"$1")"; tell guest "$(sed "s/^/at $at /" <<<"${2:-$1}")"
  sleep 5
}
agree() { # what, test command, [pattern of what it must print]: both games print the same within 15 seconds
  local end=$((SECONDS + 15)) h g
  until both "$2"; ran; h=$(last host "\] $2 ") g=$(last guest "\] $2 "); [[ $h == "$g" && $h == ${3:-*} ]] || ((SECONDS >= end)); do sleep 0.5; done
  same "$1" "$h" "$g"
  [[ $h == ${3:-*} ]] || fail "$1: '$h' instead of '$3'"
}
near() { # what, test command, tolerance: the numbers in what both games print differ by less than this
  both "$2"; ran; local h g; h=$(last host "\] $2 ") g=$(last guest "\] $2 ")
  paste <(tr ' =' '\n\n' <<<"$h") <(tr ' =' '\n\n' <<<"$g") | awk -v t="$3" 'NF != 2 || $1 - $2 >= t || $2 - $1 >= t { off = 1 } END { exit off }' &&
    echo "ok   $1: ${h%% *} and ${g%% *}" || fail "$1: '$h' and '$g'"
}
part() { last "$1" "\] tally $2 .*$3=" | cut -d' ' -f1; }
total() { echo $(($(part "$1" "$2" shared) + $(part host "$2" vac) + $(part guest "$2" vac))); } # as the first player's game sees it, with both vacpacks
tally() { local id; both "$(printf 'tally %s\n' "$@")"; ran; for id; do now[host$id]=$(total host "$id") now[guest$id]=$(total guest "$id"); done; }
from_now() { # items...: gained counts them from now on
  local id; local -A now; tally "$@"
  for id; do before[host$id]=${now[host$id]} before[guest$id]=${now[guest$id]}; done
}
gained() { # item, [how many more there must be than at from_now]: in both games within 15 seconds
  local end=$((SECONDS + 15)) h g; local -A now
  until tally "$1"; h=$((now[host$1] - before[host$1])) g=$((now[guest$1] - before[guest$1])); ((h == g && h == ${2:-g} || SECONDS >= end)); do sleep 0.5; done
  same "$1 gained" "$h" "$g"
  ((h == ${2:-h})) || fail "$1: $h more instead of $2"
}

start_both $CODE "$@" -srmp-lag 100
join
sleep 4

echo "== a garden and a wild patch when the guest arrives"
agree "crops" "garden $GROWN"
near "next crops" "nextcrops $GROWN" 0.5 # a watered garden grows faster, which only its owner's game keeps count of
agree "next crops of a patch" "nextcrops -1053390666"
agree "actors the cells list wrong" index "twice=0 destroyed=0 wrong=0"

echo "== both at the same moment"
tell host "tp 90 16 -140"; tell guest "tp 92 16 -138"
both "refinery PINK_PLORT 10
refinery ROCK_PLORT 6
refinery RAD_PLORT 3
upgrade TREASURE_CRACKER_1"
tell host "uproot $GARDEN"; agree "cleared garden" "garden $GARDEN" "nothing planted"
from_now MANGO_FRUIT PEAR_FRUIT PARSNIP_VEGGIE OCAOCA_VEGGIE ONION_VEGGIE
tell host "spawn ONION_VEGGIE 1 91 15 -139"
gained ONION_VEGGIE 1
together "earn 6
earn 4 NONE
put MANGO_FRUIT $SILO 1
plant PARSNIP_VEGGIE $GARDEN
gadget $GADGET make
grab ONION_VEGGIE" "earn 2
earn 3 NONE
put PEAR_FRUIT $SILO 1
plant OCAOCA_VEGGIE $GARDEN
gadget $GADGET make
grab ONION_VEGGIE"
agree "money after both earned" currency 316
agree "silo" "slots $SILO" "0:CARROT_VEGGIEx121 1:MANGO_FRUITx1 4:POGO_FRUITx27 8:BEET_VEGGIEx14"
agree "garden" "garden $GARDEN" "PARSNIP_VEGGIE watered=False*"
gained MANGO_FRUIT 1; gained PEAR_FRUIT 1; gained PARSNIP_VEGGIE 0; gained OCAOCA_VEGGIE 1; gained ONION_VEGGIE 1
agree "gadgets made" "gadget $GADGET" 1; agree "pink plorts left in the refinery" "refinery PINK_PLORT" 0
together "pay 100
take $SILO 1
refine PINK_PLORT 3" "pay 7
take $SILO 1
refine PINK_PLORT 2
water $GARDEN"
agree "money after both paid" currency 209
agree "silo" "slots $SILO" "0:CARROT_VEGGIEx121 4:POGO_FRUITx27 8:BEET_VEGGIEx14"
gained MANGO_FRUIT 1
agree "pink plorts in the refinery" "refinery PINK_PLORT" 5
agree "watered garden" "garden $GARDEN" "PARSNIP_VEGGIE watered=True*"

echo "== both buy the same"
together "earn 1000" "earn 1"; agree "money before" currency 1210
together "buy CORRAL 100" "buy GARDEN 100"
agree "money, everything paid for once" currency 710
agree "what they bought" bought "*=True *=True partner=* *=OPEN *=CORRAL" # the host was first

echo "== food and plorts of the other player"
from_now POGO_FRUIT
tell host "spawn PINK_SLIME 1 91 15 -139"; tell guest "spawn POGO_FRUIT 1 91 15 -140"
gained POGO_FRUIT 1
for i in 1 2 3; do tell host "chomp PINK_SLIME POGO_FRUIT"; sleep 2; done
gained POGO_FRUIT 0
both "tp 113.8 14 -95"; sleep 3
tabby() { last host "\] slots $CORRAL 0:TABBY_PLORTx" | cut -d' ' -f1; }
tell host "slots $CORRAL"; ran; stored=$(tabby)
tell host "spawn TABBY_PLORT 3 113 13.5 -98"; tell guest "spawn TABBY_PLORT 3 114.5 13.5 -98"; sleep 2
for i in 1 2 3 4 5; do # it ignores the button while it is still at it, which it also is every hour
  tell guest "collect $CORRAL"; sleep 4; tell host "slots $CORRAL"; ran; (($(tabby) >= stored + 6)) && break
done
agree "plort collector" "slots $CORRAL"
(($(tabby) >= stored + 6)) || fail "plort collector: $(tabby) tabby plorts instead of the $stored from before and 6 new ones"

echo "== a drone"
both "tp 70 14 -122"; tell host "tidy slimes"; sleep 3
carries() { # regex: waits up to 2 minutes until the drone carries that; it is slow on a bad connection
  for i in $(seq 240); do tell host cargo; ran; [[ $(last host '\] cargo ') =~ $1 ]] && return; done; fail "the drone never carried $1"
}
agree "money before" currency; money=$(last host '\] currency '); from_now HUNTER_PLORT # no slime around here makes these, and any would eat them
tell host "placedrone $SITE"; tell guest "spawn HUNTER_PLORT 6 72 13.5 -118"; sleep 1
tell host "dronewater
droneprog $SITE m.drone.target.identifiable.hunter_plort m.drone.source.name.free_range m.drone.destination.name.plort_market"
carries 'HUNTER_PLORTx[2-6]'; agree "drone's cargo" cargo
carries '^empty$'; agree "drone's cargo after selling" cargo; agree "money the drone made" currency
(($(last host '\] currency ') > money)) || fail "the drone sold nothing"
tell guest "spawn HUNTER_PLORT 3 72 13.5 -118"; carries HUNTER_PLORT
tell guest "undrone $SITE"; agree "drones after taking it down" cargo "no drones"
agree "money after taking it down" currency; tell host "price HUNTER_PLORT"; ran
gained HUNTER_PLORT $((9 - ($(last host '\] currency ') - money) / $(last host '\] price ')))

echo "== a treasure pod"
from_now DEEP_BRINE_CRAFT LAVA_DUST_CRAFT
both "tp 141 -3 13"; sleep 6
together "pod $POD open"
gained DEEP_BRINE_CRAFT 2; gained LAVA_DUST_CRAFT 1
agree "pod" "pod $POD" OPEN

echo "== a wild phase lemon tree"
both "tp 78 25 684"; sleep 6
both "lemontree now"; sleep 5
agree "tree" lemontree; from_now LEMON_FRUIT PEAR_FRUIT # no pears grow around here
tell host "phase PEAR_FRUIT"; gained LEMON_FRUIT 1
tell guest "phase PEAR_FRUIT"; gained LEMON_FRUIT 2; gained PEAR_FRUIT 0
agree "tree after two fruits" lemontree

echo "== crops while the players come and go"
tell guest "tp $AT_PATCH"; sleep 6
tell guest "sprout $PATCH"; sleep 3
agree "crops the guest's game grew" "garden $PATCH"
near "when they ripen" "nextcrops $PATCH" 0.02 # setting the guest's clock back waters its plants for a few seconds of the game
tell host "tp $AT_PATCH"; sleep 6
tell guest "tp 92 16 -138"; sleep 6
agree "the same crops, now the host's" "garden $PATCH"; agree "when they ripen" "nextcrops $PATCH"
tell host "sky 7"; sleep 4
agree "ripe crops" "garden $PATCH"
[[ $(last host "\] garden $PATCH ") == *RIPE* && $(last host "\] garden $PATCH ") != *UNRIPE* ]] || fail "crops didn't ripen after the host took them over"
tell guest "tp $AT_PATCH"; sleep 6
tell host "tp 90 16 -140"; sleep 6
agree "the same crops, the guest's again" "garden $PATCH"; near "when they spoil" "nextcrops $PATCH" 0.02
both "tp 90 16 -140"; sleep 6
agree "actors and regions nobody simulates" unowned "actors=0 regions=0"
both mine; ran
shared=$(LC_ALL=C comm -12 <(last host '\] mine ' | tr ' ' '\n' | LC_ALL=C sort) <(last guest '\] mine ' | tr ' ' '\n' | LC_ALL=C sort) | tr '\n' ' ')
same "actors both simulate" none "${shared:-none}"
agree "actors the cells list wrong" index "twice=0 destroyed=0 wrong=0"

echo "== an item one player brings home, where the other is"
tell host "tp $AT_PATCH"; sleep 6
tell host "spawn STRANGE_DIAMOND_CRAFT 3 $AT_PATCH"; sleep 2
tell host "carry STRANGE_DIAMOND_CRAFT 90 17 -138
tp 91 16 -139"; sleep 4
agree "actors the cells list wrong" index "twice=0 destroyed=0 wrong=0"
tell guest "grab STRANGE_DIAMOND_CRAFT"; sleep 5
agree "after the other one took it" index "twice=0 destroyed=0 wrong=0"

echo "== an item the guest's game can't show an effect for"
EXPECTED='^System.ArgumentNullException: Value cannot be null' # the missing effect
from_now BEET_VEGGIE
tell host "spawn BEET_VEGGIE 1 91 15 -139"; gained BEET_VEGGIE 1
tell guest "breakfx BEET_VEGGIE"; tell host "grab BEET_VEGGIE"; sleep 5
gained BEET_VEGGIE 1
finish
