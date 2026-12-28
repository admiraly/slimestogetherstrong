#!/usr/bin/env bash
# Achievements: what happens in the shared world counts for both players, once each, whoever does it and whichever game it runs in. Joining a
# world in which everything is done earns nothing, and what a guest has earned is still there after the host closes the game.
# Usage: tests/achievements.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
RANCH='92 15 -105' PINK='-104 1 12' PINK_GORDO=gordo1686430858 EXCHANGE=1158486649

counted() { ask "$1" "counted $2" | tr ' ' '\n' | cut -d= -f2 | xargs; } # name, stats: their numbers
remember() { STATS=$1 HOST=$(counted host "$1") GUEST=$(counted guest "$1"); } # stats
both_got() { # what, how much more of each both have since then, "?" for more of it, the same for both
  local n before now i more; read -ra more <<<"$2"
  local gains=()
  for n in host guest; do
    [[ $n == host ]] && before=$HOST || before=$GUEST
    read -ra before <<<"$before"; read -ra now <<<"$(counted $n "$STATS")"
    for i in "${!more[@]}"; do before[i]=$((now[i] - before[i])); [[ ${more[i]} == '?' && ${before[i]} -gt 0 && $n == host ]] && more[i]=${before[i]}; done
    gains+=("${before[*]}")
  done
  same "$1: $STATS ($(xargs <<<"${more[*]}"))" "${gains[0]}" "${more[*]}"
  same "$1, for the guest" "${gains[1]}" "${more[*]}"
}
has() { # what, name, achievement: within 5 seconds
  local all; for _ in {1..20}; do all=$(ask "$2" earned); [[ ,$all, == *,$3,* ]] && { echo "ok   $1: $3"; return; }; sleep 0.25; done; fail "$1: no $3 but $all"
}
has_not() { [[ ,$(ask "$2" earned), != *,$3,* ]] && echo "ok   $1: no $3" || fail "$1: $3"; }

start_both $CODE "$@"
send host finished; send host "tp $RANCH"; sleep 1
corral=$(ask host 'build CORRAL cellRanch_Home WALLS'); read -r _ x y z <<<"$corral"
[[ $corral == plot* ]] || { fail "couldn't build a corral: $corral"; exit 1; }
into() { send host "spawn $1 1 $x $(awk "BEGIN { print $y + 2 }") $z"; } # slime: into the corral
for slime in PINK_SLIME ROCK_SLIME TABBY_SLIME PHOSPHOR_SLIME PINK_ROCK_LARGO PINK_TABBY_LARGO; do
  for _ in {1..5}; do into $slime; sleep 1; (($(ask host "onplot ${corral%% *} $slime") > 0)) && break; done # another one if it bounced off the others and out
done; sleep 2
has 'a world in which everything is done' host FIND_HOBSONS_END; has 'with six kinds of slimes in a corral' host CORRAL_SLIME_TYPES
join; settle 2
echo '== joining'
same 'the guest earned nothing by joining' "$(ask guest earned)" none
same 'and nothing counted' "$(counted guest 'COMPLETED_SLIMEPEDIA FIND_HOBSONS_END PLORTS_SOLD CURRENCY')" '0 0 0 0'
send guest "tp $RANCH"; settle 3
send guest fabricated; into HONEY_SLIME; settle 3
has_not 'the 101st gadget, for someone who has just come' guest FABRICATE_GADGETS_C; has_not 'nor the seventh kind of slime' guest CORRAL_SLIME_TYPES
into PINK_PHOSPHOR_LARGO; settle 3
has 'the third kind of largo' host CORRAL_LARGO_TYPES; has 'which came after the guest' guest CORRAL_LARGO_TYPES

echo '== selling'
remember 'PLORTS_SOLD CURRENCY DAY_CURRENCY'
send guest 'deposit PINK_PLORT 3'; settle 0.5
both_got 'the guest sold' '3 ? ?'
remember 'PLORTS_SOLD CURRENCY DAY_CURRENCY'
send host 'deposit PINK_PLORT 98'; settle 0.5
both_got 'the host sold' '98 ? ?'
has 'more than 100 plorts together' host SELL_PLORTS_A; has 'the same' guest SELL_PLORTS_A
send host 'money 2000'; settle 0.5
remember 'CURRENCY'
at_once 'buy CORRAL 100' 'buy GARDEN 100'; settle 1
both_got 'money given back is not earned' '0'

echo '== slimes'
remember 'CHICKENS_FED_SLIMES FED_AIRBORNE'
send host 'spawn TABBY_SLIME 1 92 17 -105'; settle 2
send host 'catch TABBY_SLIME HEN'; settle 3
both_got 'a slime of the host ate a hen that nobody threw' '1 0'
remember 'CHICKENS_FED_SLIMES FED_AIRBORNE'
send host 'spawn PRIMORDY_OIL_CRAFT 1 80 17 -100'; settle 1.5
send guest 'throw HEN PRIMORDY_OIL_CRAFT'; settle 0.3
hen=$(ask host 'thrown HEN'); hen=${hen%% *}
[[ $hen =~ ^-?[0-9]+$ ]] && echo "ok   the host knows that the guest threw a hen: $hen" || fail "the host knows that the guest threw a hen: $hen"
send host "catch TABBY_SLIME $hen"; settle 3
both_got 'it caught the hen that the guest threw' '1 1'
has 'the achievement for it' guest FEED_AIRBORNE; has 'the same' host FEED_AIRBORNE
tabby=$(ask host 'pounce TABBY_SLIME'); arrived
same 'a slime of the host pounces, and the guest knows' "$tabby" "${tabby%% *} $(ask guest "pounces ${tabby%% *}")"
for i in {1..40}; do [[ $(ask guest "pounces ${tabby%% *}") == False ]] && break; sleep 0.25; done
same 'and that it has landed' "$(ask guest "pounces ${tabby%% *}")" False

echo '== what the host does for everyone'
gate=$(ask host gates | tr '|' '\n' | grep -m1 LOCKED | awk '{print $1}')
remember 'OPENED_SLIME_GATES BURST_GORDOS'
send host 'keys 1'; send guest 'keys 1'; settle 0
send guest "gate $gate open"; settle 1
both_got 'the guest opened a slime gate' '1 0'
has 'the achievement for it' guest OPEN_SLIME_GATE; has 'the same' host OPEN_SLIME_GATE
send guest "tp $PINK"; settle 3
full=$(ask guest "gordo $PINK_GORDO"); full=${full#*/}; full=${full%% *}
send host "gordoset $PINK_GORDO $((full - 1))"; send guest "gordoset $PINK_GORDO $((full - 1))"; settle 0
send guest "gordoeat $PINK_GORDO CARROT_VEGGIE"; settle 4
both_got 'the guest burst a gordo' '1 1'
has 'the achievement for it' guest BURST_GORDO
send guest "tp $RANCH"; settle 1
remember 'FULFILL_EXCHANGE_EARLY'
send host 'offer GENERAL DEEP_BRINE_CRAFT 1 JELLYSTONE_CRAFT 1'; settle 0.5
send guest "handin $EXCHANGE DEEP_BRINE_CRAFT"; settle 1
both_got 'the guest fulfilled an offer' '1'
remember 'CURRENCY'
send host acceptors; had=$(ask host currency); mochis=$(grep -oE 'acceptor .*takes=\S*MOCHI_RECUR' "$RUN/host/player.log" | awk '{ print $2 }')
send host 'offer MOCHI_RECUR DEEP_BRINE_CRAFT 1 NEWBUCKS_MOCHI 1'; settle 0.5
send guest "handin $mochis DEEP_BRINE_CRAFT"; settle 1.5
both_got 'what Mochi pays counts once' 200
same 'and is paid once' "$(ask host currency) $(ask guest currency)" "$((had + 200)) $((had + 200))"

echo '== what concerns one player only'
remember 'VISITED_MOSS'
send guest 'tp -272 15 414'; settle 4
same 'only the guest was in the Moss Blanket' "$(counted host VISITED_MOSS) $(($(counted guest VISITED_MOSS) > 0))" "$HOST 1"
has_not 'so not the host' host DISCOVERED_MOSS; has 'but the guest' guest DISCOVERED_MOSS

echo '== the host closes the game'
earned=$(ask guest earned) counts=$(counted guest 'PLORTS_SOLD CURRENCY')
kill -INT "${pids[0]}" 2>/dev/null; send host quit
await guest 'scene .* -> 2 ' 60 2 || exit 1
sleep 3
same 'the guest still has everything' "$(ask guest earned)" "$earned"
same 'and the counts' "$(counted guest 'PLORTS_SOLD CURRENCY')" "$counts"
finish
