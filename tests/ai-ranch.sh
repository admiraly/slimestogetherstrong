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
send host $'opengate UNLOCK_GROTTO\nprogress UNLOCK_MOCHI_MISSIONS 1\nprogress MOCHI_REWARDS 3'; sleep 0.5 # and so that one can get there, and to Mochi's manor and the plots there
silo=$(plot SILO cellRanch_Home); coop=$(plot COOP cellRanch_Grotto WALLS); feeder=$(plot CORRAL cellRanch_Grotto WALLS FEEDER); hungry=$(plot CORRAL cellRanch_Home WALLS)
mochi=$(plot SILO cellVALLEY_MochiEstate)
[[ $mochi == plot* && $silo == plot* && $coop == plot* && $feeder == plot* && $hungry == plot* ]] || { fail "couldn't build: '$silo' '$coop' '$feeder' '$hungry'"; exit 1; }
send host 'tp 107 14 -108'; comes; send ai emptyvac

if [[ $half != 2 ]]; then
echo '--- gardens' # first, as what grows there ripens while it does the rest
job 'nothing to harvest yet' Harvest 40 'Nothing is ripe in the gardens'
for n in host ai; do send $n ripen; done; sleep 1
job 'it harvests' Harvest 90 done
holds 'the beets' plot0359741256 BEET_VEGGIE:29

echo '--- a silo far away, where it has never been: through a teleporter'
send host "stock ${mochi%% *} HONEY_PLORT"; job 'it brings what is in there' 'Bring - 1 HONEY_PLORT' 120 done; (($(grep -c 'through space .* VALLEY: by the teleporter' "$RUN/ai/player.log") > 0)) && echo 'ok   it took the teleporter' || fail "it didn't take the teleporter"; same 'the plort' "$(there HONEY_PLORT 12)" 1; send host 'tidy HONEY_PLORT'
mochi=$(plot SILO cellVALLEY_MochiEstate); send host "stock ${mochi%% *} HONEY_PLORT"; job 'also when it is built while the AI player is elsewhere' 'Bring - 1 HONEY_PLORT' 120 done; same 'the plort' "$(there HONEY_PLORT 12)" 1; send host 'tidy HONEY_PLORT'

send host 'progress UNLOCK_VALLEY 1'; send ai 'goto VALLEY -756 7.8 -889.5'; sleep 6; helper Come >/dev/null; is_near 'should it be on a race track, it gets back' host ai 6 90; helper Wait >/dev/null

echo '--- clearing up'
send host $'spawn PRIMORDY_OIL_CRAFT 3 101 13 -103\nspawn PINK_PLORT 2 98 13 -110\nspawn PINK_ROCK_LARGO 1 96 13 -108'; sleep 2
job 'it clears up, and the Lab with the refinery is still locked' ClearUp 90 'No refinery for Primordy Oil'
send host 'opengate UNLOCK_LAB'; sleep 0.5
holds 'the plorts' ${silo%% *} PINK_PLORT:2

echo '--- slimes that got out'
send host 'tidy PINK_ROCK_LARGO PHOSPHOR_TABBY_LARGO'; into "$hungry" PINK_SLIME 1; into "$hungry" PINK_ROCK_LARGO 1; sleep 2 # those in the save are so many that they get out again, and make a Tarr of one that hops in
send host $'spawn PINK_ROCK_LARGO 1 96 13 -108\nspawn PINK_SLIME 1 101 13 -103'; sleep 2
from=$(lines); helper ClearUp >/dev/null; held=; for i in {1..400}; do held=$(ask ai holding); [[ $held == PINK_ROCK_LARGO ]] && break; sleep 0.2; done; same 'it has picked up the large one' "$held" PINK_ROCK_LARGO; helper Wait >/dev/null; sleep 0.5
same 'stopped with one in front of it: it lets go' "$(ask ai holding)" NONE
for _ in 1 2 3; do # it may have been at the corral already when it let go, and slimes hop in and out of those with low walls
  job 'it brings them back' ClearUp 90 'done|There is nothing to clear up'; [[ $(ask host 'incorral PINK_ROCK_LARGO') == 2 ]] && break
done
same 'the large one, in whichever corral' "$(ask host 'incorral PINK_ROCK_LARGO')" 2; send host 'where PINK_ROCK_LARGO 60' # the way to its own leads past others, and it may have been let go there
same 'the small one' "$(ask host "onplot ${hungry%% *} PINK_SLIME")" 2; send host 'tidy PINK_ROCK_LARGO'
same 'the oil that it still had, in the refinery' "$(ask host 'refinery PRIMORDY_OIL_CRAFT')" 'PRIMORDY_OIL_CRAFT 3'

echo '--- chickens, and another part of the ranch'
into "$coop" HEN 7 -2; into "$coop" ROOSTER 3 1; into "$coop" CHICK 2 3; sleep 4
job 'it collects the extra chickens' Chickens 120 done
send host 'tp 256.9 9 -148.5'; sleep 2
same 'what the coop needs stays' "$(there HEN) $(there ROOSTER) $(there CHICK)" '4 2 2'
same 'the others' "$(stored ${silo%% *} HEN ROOSTER)" 'HEN:3 ROOSTER:1'
fi
if [[ $half != 1 ]]; then
echo '--- feeding'
into "$hungry" PINK_SLIME 4; into "$feeder" PINK_SLIME 2; sleep 2; send host 'starve PINK_SLIME'; sleep 1.5
carrots=$(stored plot0359741256 CARROT_VEGGIE | cut -d: -f2)
job 'it feeds one corral only' "Feed ${feeder%% *}" 120 done
holds 'the food for the feeder' plot0359741256 CARROT_VEGGIE:$((carrots - 20)); holds 'in the feeder' ${feeder%% *} CARROT_VEGGIE:20
job 'then all of them' Feed 150 done
holds 'one for each hungry slime' plot0359741256 CARROT_VEGGIE:$((carrots - 24))
into "$hungry" PINK_SLIME 4; sleep 2; send host 'starve PINK_SLIME'; sleep 1.5; helper "Feed ${hungry%% *}" >/dev/null; until_ai 'food for four more' 'Feed Getting Carrot' 10; send host "setplot ${hungry%% *} EMPTY"
until_ai 'someone tears it down meanwhile: it just stops' '^Here Wait -' 30; same 'what it says' "$(grep -oE 'Feed ended: .*' "$RUN/ai/player.log" | tail -1 | xargs)" 'Feed ended: done'; send host 'tidy PINK_SLIME'

echo '--- plorts'
same 'the plort collectors are full' "$(stored plot1924356083 TABBY_PLORT PHOSPHOR_PLORT)" 'TABBY_PLORT:30 PHOSPHOR_PLORT:30'
sold=$(ask host 'counted PLORTS_SOLD'); money=$(ask host currency); job 'it sells the plorts' 'Plorts sell' 200 done
(($(ask host currency) > money + 300)) && echo "ok   money: $money, then $(ask host currency)" || fail "money: $money, then $(ask host currency)"
now=$(ask host 'counted PLORTS_SOLD'); ((${now#*=} >= ${sold#*=} + 60)) && echo "ok   that counts for the player's achievements: $sold, then $now" || fail "that counts for the player's achievements: $sold, then $now"
same 'the AI player itself gets no achievements' "$(ask ai earned)" none
left=$(ask host 'collected plot1924356083 TABBY_PLORT' | sed 's/.* //'); ((left < 10)) && echo "ok   left in a plort collector: $left" || fail "left in a plort collector: $left" # the slimes make new ones meanwhile

echo '--- everything, until it is stopped'
send ai 'goto HOME 107 14 -108'; sleep 2 # it begins where it is
from=$(lines); helper RunRanch >/dev/null; until_ai 'it does all of it' 'RunRanch (Everything|No )' 240
(($(since "$from" 'through space .* VALLEY: by the teleporter') > 0)) && echo 'ok   it has been to the part far away' || fail 'it never went to the part far away'
helper Wait >/dev/null; until_ai 'and stops at once' '^Here Wait -' 2
fi
walked
finish host ai
