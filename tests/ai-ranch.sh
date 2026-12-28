#!/usr/bin/env bash
# The AI player's work on the ranch, one job after the other, also in parts of the ranch that sleep until it gets there.
# Usage: tests/ai-ranch.sh   (see tests/lib.sh for the setup)
#        tests/ai-ranch.sh 1 or 2: only its first or second half
. "$(dirname "$0")/ai-lib.sh"
half=${1:-}; [[ $half == [12] ]] && shift || half=
start_alone "$@"
plot() { local p; p=$(ask host "build $*"); echo "$p"; } # type, cell, upgrade...: "ID x y z"
into() { local id x y z; read -r id x y z <<<"$1"; send host "spawn $2 $3 $x $(awk "BEGIN { print $y + 2 }") $(awk "BEGIN { print $z + ${4:-0} }")"; } # plot, type, count, metres from its middle

send host 'tp 256.9 9 -148.5'; sleep 1.5 # so that the Grotto is awake
silo=$(plot SILO cellRanch_Home); coop=$(plot COOP cellRanch_Grotto WALLS); feeder=$(plot CORRAL cellRanch_Grotto WALLS FEEDER); hungry=$(plot CORRAL cellRanch_Home WALLS)
mochi=$(plot SILO cellVALLEY_MochiEstate)
[[ $mochi == plot* && $silo == plot* && $coop == plot* && $feeder == plot* && $hungry == plot* ]] || { fail "couldn't build: '$silo' '$coop' '$feeder' '$hungry'"; exit 1; }
send host 'tp 107 14 -108'; comes; send ai emptyvac

if [[ $half != 2 ]]; then
echo '--- a silo far away, where it has never been'
send host "stock ${mochi%% *} HONEY_PLORT"; job 'it brings what is in there' 'Bring - 1 HONEY_PLORT' 60 done; same 'the plort' "$(there HONEY_PLORT 12)" 1; send host 'tidy HONEY_PLORT'
mochi=$(plot SILO cellVALLEY_MochiEstate); send host "stock ${mochi%% *} HONEY_PLORT"; job 'also when it is built while the AI player is elsewhere' 'Bring - 1 HONEY_PLORT' 60 done; same 'the plort' "$(there HONEY_PLORT 12)" 1; send host 'tidy HONEY_PLORT'

echo '--- clearing up'
send host $'spawn PRIMORDY_OIL_CRAFT 3 101 13 -103\nspawn PINK_PLORT 2 98 13 -110\nspawn PINK_ROCK_LARGO 1 96 13 -108'; sleep 2
job 'it clears up, and the Lab with the refinery is still locked' ClearUp 60 'No refinery for Primordy Oil'
send host 'opengate UNLOCK_LAB'; sleep 0.5
holds 'the plorts' ${silo%% *} PINK_PLORT:2

echo '--- slimes that got out'
into "$hungry" PINK_SLIME 1; sleep 2; large=$(ask host 'onplot plot1796182480 PINK_ROCK_LARGO')
send host $'spawn PINK_ROCK_LARGO 1 96 13 -108\nspawn PINK_SLIME 1 101 13 -103'; sleep 2
from=$(lines); helper ClearUp >/dev/null; held=; for i in {1..150}; do held=$(ask ai holding); [[ $held == PINK_ROCK_LARGO ]] && break; sleep 0.2; done; same 'it has picked up the large one' "$held" PINK_ROCK_LARGO; helper Wait >/dev/null; sleep 0.5
same 'stopped with one in front of it: it lets go' "$(ask ai holding)" NONE
job 'it brings them back' ClearUp 60 done
now=$(ask host 'onplot plot1796182480 PINK_ROCK_LARGO'); ((now > large)) && echo "ok   the large one: $large, then $now" || fail "the large one: $large, then $now"
same 'the small one' "$(ask host "onplot ${hungry%% *} PINK_SLIME")" 2

echo '--- gardens'
job 'nothing to harvest yet, but it puts away what it still has' Harvest 40 'Nothing is ripe in the gardens'
same 'the oil, in the refinery' "$(ask host 'refinery PRIMORDY_OIL_CRAFT')" 'PRIMORDY_OIL_CRAFT 3'
for n in host ai; do send $n ripen; done; sleep 1
job 'it harvests' Harvest 60 done
holds 'the beets' plot0359741256 BEET_VEGGIE:29

echo '--- chickens, and another part of the ranch'
into "$coop" HEN 7 -2; into "$coop" ROOSTER 3 1; into "$coop" CHICK 2 3; sleep 4
job 'it collects the extra chickens' Chickens 60 done
send host 'tp 256.9 9 -148.5'; sleep 2
same 'what the coop needs stays' "$(there HEN) $(there ROOSTER) $(there CHICK)" '4 2 2'
same 'the others' "$(stored ${silo%% *} HEN ROOSTER)" 'HEN:3 ROOSTER:1'
fi
if [[ $half != 1 ]]; then
echo '--- feeding'
into "$hungry" PINK_SLIME 4; into "$feeder" PINK_SLIME 2; sleep 2; send host 'starve PINK_SLIME'; sleep 1.5
carrots=$(stored plot0359741256 CARROT_VEGGIE | cut -d: -f2)
job 'it feeds one corral only' "Feed ${feeder%% *}" 60 done
holds 'the food for the feeder' plot0359741256 CARROT_VEGGIE:$((carrots - 20)); holds 'in the feeder' ${feeder%% *} CARROT_VEGGIE:20
job 'then all of them' Feed 60 done
holds 'one for each hungry slime' plot0359741256 CARROT_VEGGIE:$((carrots - 24))
into "$hungry" PINK_SLIME 4; sleep 2; send host 'starve PINK_SLIME'; sleep 1.5; helper "Feed ${hungry%% *}" >/dev/null; until_ai 'food for four more' 'Feed Getting Carrot' 10; send host "setplot ${hungry%% *} EMPTY"
until_ai 'someone tears it down meanwhile: it just stops' '^Here Wait -' 30; same 'what it says' "$(grep -oE 'Feed ended: .*' "$RUN/ai/player.log" | tail -1 | xargs)" 'Feed ended: done'; send host 'tidy PINK_SLIME'

echo '--- plorts'
same 'the plort collectors are full' "$(stored plot1924356083 TABBY_PLORT PHOSPHOR_PLORT)" 'TABBY_PLORT:30 PHOSPHOR_PLORT:30'
sold=$(ask host 'counted PLORTS_SOLD'); money=$(ask host currency); job 'it sells the plorts' 'Plorts sell' 110 done
(($(ask host currency) > money + 300)) && echo "ok   money: $money, then $(ask host currency)" || fail "money: $money, then $(ask host currency)"
now=$(ask host 'counted PLORTS_SOLD'); ((${now#*=} >= ${sold#*=} + 60)) && echo "ok   that counts for the player's achievements: $sold, then $now" || fail "that counts for the player's achievements: $sold, then $now"
same 'the AI player itself gets no achievements' "$(ask ai earned)" none
left=$(ask host 'collected plot1924356083 TABBY_PLORT' | sed 's/.* //'); ((left < 10)) && echo "ok   left in a plort collector: $left" || fail "left in a plort collector: $left" # the slimes make new ones meanwhile

echo '--- everything, until it is stopped'
send ai 'goto HOME 107 14 -108'; sleep 2 # it begins where it is
from=$(lines); helper RunRanch >/dev/null; until_ai 'it does all of it' 'RunRanch (Everything|No )' 100
(($(since "$from" 'to \(2[0-9][0-9]\.[0-9], .*-8[0-9][0-9]') > 0)) && echo 'ok   it has been to the part far away' || fail 'it never went to the part far away'
helper Wait >/dev/null; until_ai 'and stops at once' '^Here Wait -' 2
fi
finish host ai
