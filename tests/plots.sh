#!/usr/bin/env bash
# Two-player test of the ranch while one of the players is far away: what the other one builds, sets, plants and tears down there is the same
# for both, also once the player who was away comes home.
# Usage: tests/plots.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
CORRAL=plot1924356083 PLACE=plot1516838724 # in the test save: a corral with a feeder, and a garden to build on
HOME_AT='HOME 113.8 16 -95' FAR='DESERT 119.9 1077 917.5' # in another part of the world, so the ranch isn't only asleep but switched off

says() { # what, test command, pattern: both games print the same, and it fits the pattern, within 10 seconds
  local end=$((SECONDS + 10)) h g
  until h=$(ask host "$2") g=$(ask guest "$2"); [[ $h == "$g" && $h == $3 ]] || ((SECONDS >= end)); do sleep 0.5; done
  [[ $h == "$g" && $h == $3 ]] && echo "ok   $1: $h" || fail "$1: host '$h', guest '$g', not '$3'"
}
changes() { # who is at home, who is away, the feeder's next speed: everything on the ranch that a player can change
  local here=$1 away=$2 speed=$3
  echo "== the $here is at home, the $away is far away"
  send "$here" "goto $HOME_AT"; send "$away" "goto $FAR"; settle 4
  same "the ranch is switched off for the $away" "$(ask "$away" "ison $PLACE")" False
  send "$here" "setplot $PLACE SILO"; settle 1
  send "$here" "plotupgrade $PLACE STORAGE2"; send "$here" "stock $PLACE BEET_VEGGIE"; send "$here" "siloslot $PLACE"; send "$here" "feederspeed $CORRAL"; settle 1
  says 'a new silo' "standing $PLACE" 'SILO(NONE) model=SILO upgrades=STORAGE2 * slots=1,0,0,0 holds=BEET_VEGGIEx1'
  says 'the feeder' "standing $CORRAL" "CORRAL(NONE) * speed=$speed *"
  says 'places with another number of plots than one' twice 0
  send "$away" "goto $HOME_AT"; settle 4
  says 'the silo when both are home' "standing $PLACE" 'SILO(NONE) model=SILO upgrades=STORAGE2 * slots=1,0,0,0 holds=BEET_VEGGIEx1'
  send "$away" "stock $PLACE BEET_VEGGIE"; says 'one more in it' "standing $PLACE" 'SILO(NONE) * holds=BEET_VEGGIEx2'
  send "$away" "goto $FAR"; settle 4
  send "$here" "setplot $PLACE GARDEN"; settle 1; send "$here" "plant CARROT_VEGGIE $PLACE"; settle 1
  says 'a garden in its place' "standing $PLACE" 'GARDEN(CARROT_VEGGIE) model=GARDEN upgrades= * slots=0,0,0,0 holds='
  send "$here" "setplot $PLACE EMPTY"; settle 1
  says 'torn down' "standing $PLACE" 'EMPTY(NONE) model=EMPTY upgrades= *'
  send "$away" "goto $HOME_AT"; settle 4
  says 'nothing there when both are home' "standing $PLACE" 'EMPTY(NONE) model=EMPTY upgrades= * slots=0,0,0,0 holds='
  says 'places with another number of plots than one' twice 0
}

start_both $CODE "$@"
join
settle 2; says 'after joining, places with another number of plots than one' twice 0
changes host guest Fast
changes guest host Slow
finish
