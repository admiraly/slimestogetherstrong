#!/usr/bin/env bash
# What a typo, a crash, a full disk and going back to a backup do to the host's player ID, the world and a guest's vacpack.
# Usage: tests/saves.sh   (see tests/lib.sh for the setup)
# The host's saves and mod folder are on a small disk of their own, which only the host sees. It needs no root, but a system that lets users make namespaces.
. "$(dirname "$0")/lib.sh"
MOD="$GAME/SlimesTogetherStrong" ID=0c0ffee0-1111-4222-8333-444455556666
WORLD=$(basename "$(ls "$SAVES"/*_*.sav | head -1)" .sav); WORLD=${WORLD%_*}

mkdir -p "$RUN/host/disk" "$RUN/host/saves" "$MOD"
unshare -Urm bash -c '
  mount -t tmpfs -o size=40m tmpfs "$1/disk" && mkdir "$1/disk/saves" "$1/disk/mod" && cp -a "$3/." "$1/disk/saves/" &&
  mount --bind "$1/disk/saves" "$1/saves" && mount --bind "$1/disk/mod" "$2" && touch "$1/disk/ready" && exec sleep infinity' - "$RUN/host" "$MOD" "$SAVES" 9>&- &
NS=$! DISK="/proc/$!/root$RUN/host/disk"; pids+=("$NS")
for _ in {1..50}; do [[ -e $DISK/ready ]] && break; sleep 0.1; done
[[ -e $DISK/ready ]] || { fail "couldn't make the host's disk"; exit 1; }
HOST_VIA=(nsenter -t "$NS" -U -m --preserve-credentials)
GUESTS="$DISK/mod/$WORLD" BACKUPS="$DISK/mod/Backups/$WORLD"

vac_on_disk() { grep -oE '"Id":3,"Count":[0-9]+' "$GUESTS/$GUEST_ID.json" 2>/dev/null | grep -oE '[0-9]+$'; } # the guest's pink slimes, as stored by the host
vac() { send guest vac; await guest 'vac DEFAULT' 10 "$1" >/dev/null; last guest 'vac DEFAULT ' | cut -d' ' -f1; } # nth time
money() { send host currency; await host 'AUTOTEST\] currency' 10 "$1" >/dev/null; last host 'AUTOTEST\] currency '; } # nth time
set_vac() { send guest "vacset 0 PINK_SLIME $1"; await guest 'vacset done' 10 "$2" >/dev/null; sleep 1; } # count, nth time
runs=0
stop_host() { # signal: ends the host and puts its log aside, so the next run starts an empty one
  kill "-$1" "$HOST" 2>/dev/null; while kill -0 "$HOST" 2>/dev/null; do sleep 0.2; done
  mv "$RUN/host/player.log" "$RUN/host/player-$((++runs)).log"
}
start_host() { start host -srmp-host "$PORT" -srmp-code $CODE; HOST=${pids[-1]}; await host 'hosting on' 60 || exit 1; }

# 1. A comma is missing in userdata.json. The host keeps their ID.
printf '{\n  "UUID": "%s"\n  "CheckDLC": true,\n  "IgnoredMods": []\n}' $ID >"$DISK/mod/userdata.json"
cp "$DISK/mod/userdata.json" "$RUN/broken.json"
start_both $CODE; HOST=${pids[-2]}
same 'the ID after a typo' "$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["UUID"])' "$DISK/mod/userdata.json" 2>&1 | tail -1)" $ID
cmp "$RUN/broken.json" "$DISK"/mod/userdata.json.bad-* && echo 'ok   the broken file is kept' || fail 'the broken file is gone'

# 2. A backup holds the world, SRML's data and the guest, all from the same moment.
join; sleep 3
set_vac 7 1
send host save; await host 'AUTOTEST\] saved' 20 || exit 1
MONEY=$(money 1)
send host $'stophosting\nhost '"$PORT"; await host 'hosting on' 20 2 || exit 1
BACKUP=$(ls -d "$BACKUPS"/*_host-start | tail -1)
same 'worlds in the backup' "$(cd "$BACKUP/saves" && ls ./*.sav | sort | tr '\n' ' ')" "$(cd "$DISK/saves" && ls ./"$WORLD"_*.sav | sort | tr '\n' ' ')"
same "SRML's files in the backup" "$(cd "$BACKUP/saves" && ls ./*.mod)" "$(cd "$DISK/saves" && ls ./"$WORLD"_*.mod)"
cmp "$BACKUP/guests/$GUEST_ID.json" "$GUESTS/$GUEST_ID.json" && echo 'ok   the guest is in the backup' || fail 'the guest is not in the backup'

# 3. The disk is full. Nothing that was there is lost, nobody is thrown out, and with space again everything is saved.
await guest 'scene .* -> 2 ' 30 2
before=$(ls "$BACKUPS")
send host stophosting; await host 'stopped hosting' 10 2
head -c "$(($(stat -f -c '%a * %S' "$DISK") - 400000))" /dev/zero >"$DISK/fill" # leaves room for two of the save's files
send host "host $PORT"; await host 'hosting on' 20 3
await host 'Save backup failed' 5
same 'backups after one that failed' "$(ls "$BACKUPS")" "$before"
sleep 3; join 2; sleep 3
head -c 1000000 /dev/zero >>"$DISK/fill" 2>/dev/null
set_vac 9 2
send host savequit; await host 'quit to the menu: in the world=True hosting=True' 20
same "the guest's file on the full disk" "$(vac_on_disk)" 7
rm "$DISK/fill"
send host save; await host 'AUTOTEST\] saved' 20 2
same "the guest's file with space again" "$(vac_on_disk)" 9
same 'times the guest was sent to the menu' "$(grep -cE 'scene .* -> 2 ' "$RUN/guest/player.log")" 2

# 4. The guest leaves after the last save and the host's game crashes. World and guest are both as they were saved, not one of each.
set_vac 20 3
send host 'money 1000'; sleep 1
send guest disconnect
await host 'Player disconnected' 20
stop_host KILL
same "the guest's file after the crash" "$(vac_on_disk)" 9
start_host
same "the host's money after the crash" "$(money 1)" "$MONEY"
await guest 'scene .* -> 2 ' 30 3; sleep 4; join 3; sleep 3
same "the guest's vacpack after the crash" "$(vac 1)" PINK_SLIMEx9

# 5. Things go wrong and are saved, and the player goes back to the backup as the readme says.
set_vac 30 4
send host 'money 5000'; sleep 1
send host $'save\nquit'; while kill -0 "$HOST" 2>/dev/null; do sleep 0.2; done
same "the guest's file after quitting" "$(vac_on_disk)" 30
stop_host TERM
mkdir "$DISK/moved"; mv "$DISK/saves/$WORLD"* "$DISK/moved/"
cp "$BACKUP"/saves/* "$DISK/saves/"
rm -r "$GUESTS"; cp -r "$BACKUP/guests" "$GUESTS"
start_host
same "the host's money after going back" "$(money 1)" "$MONEY"
await guest 'scene .* -> 2 ' 30 4; sleep 4; join 4; sleep 3
same "the guest's vacpack after going back" "$(vac 2)" PINK_SLIMEx7

# The first run's log has the errors of the full disk; finish looks at the last one's.
errors=$(grep -E '(Exception|Error)' "$RUN/host/player-2.log" | cut -c1-200 | sort | uniq -c | sort -rn | head)
[[ -z $errors ]] && echo 'ok   host after the crash: no errors in its log' || { fail 'host after the crash: errors in its log'; echo "$errors"; }
finish
