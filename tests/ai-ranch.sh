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
plot SILO cellVALLEY_MochiEstate >/dev/null
[[ $silo == plot* && $coop == plot* && $feeder == plot* && $hungry == plot* ]] || { fail "couldn't build: '$silo' '$coop' '$feeder' '$hungry'"; exit 1; }
send host 'tp 107 14 -108'; comes; send ai emptyvac

if [[ $half != 2 ]]; then
echo '--- clearing up'
send host $'spawn PRIMORDY_OIL_CRAFT 3 101 13 -103\nspawn PINK_PLORT 2 98 13 -110\nspawn PINK_ROCK_LARGO 1 96 13 -108'; sleep 2
job 'it clears up, and the Lab with the refinery is still locked' ClearUp 60 'No refinery for Primordy Oil'
send host 'opengate UNLOCK_LAB'; sleep 0.5
same 'the plorts' "$(stored ${silo%% *} PINK_PLORT)" PINK_PLORT:2

echo '--- gardens'
job 'nothing to harvest yet, but it puts away what it still has' Harvest 40 'Nothing is ripe in the gardens'
same 'the oil, in the refinery' "$(ask host 'refinery PRIMORDY_OIL_CRAFT')" 'PRIMORDY_OIL_CRAFT 3'
for n in host ai; do send $n ripen; done; sleep 1
job 'it harvests' Harvest 60 done
same 'the beets' "$(stored plot0359741256 BEET_VEGGIE)" BEET_VEGGIE:29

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
same 'the food for the feeder' "$(stored plot0359741256 CARROT_VEGGIE) $(stored ${feeder%% *} CARROT_VEGGIE)" "CARROT_VEGGIE:$((carrots - 20)) CARROT_VEGGIE:20"
job 'then all of them' Feed 60 done
same 'one for each hungry slime' "$(stored plot0359741256 CARROT_VEGGIE)" CARROT_VEGGIE:$((carrots - 24))

echo '--- plorts'
money=$(ask host currency); job 'it sells the plorts' 'Plorts sell' 110 done
(($(ask host currency) > money + 300)) && echo "ok   money: $money, then $(ask host currency)" || fail "money: $money, then $(ask host currency)"
same 'the plort collectors' "$(stored plot1924356083 TABBY_PLORT PHOSPHOR_PLORT)" 'TABBY_PLORT:0 PHOSPHOR_PLORT:0'

echo '--- everything, until it is stopped'
helper RunRanch >/dev/null; until_ai 'it does all of it' 'RunRanch (Everything|No )' 100
grep -q 'to (2[0-9][0-9]\.[0-9], .*-8[0-9][0-9]' "$RUN/ai/player.log" && echo 'ok   it has been to the part far away' || fail 'it never went to the part far away'
helper Wait >/dev/null; until_ai 'and stops at once' '^Here Wait -' 2
fi
finish host ai
