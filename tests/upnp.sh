#!/usr/bin/env bash
# Hosting behind a router that opens ports when asked (tests/router.py): the mod finds it, opens the port, shows the public
# address and closes the port again. Runs on a network of its own, so it never reaches a real router.
# Usage: tests/upnp.sh   (see tests/lib.sh for the setup)
[[ ${OWN_NETWORK:-} ]] || OWN_NETWORK=1 exec unshare -Urn "$0" "$@"
. "$(dirname "$0")/lib.sh"
unshare -n sh -c 'until ip addr add 10.77.0.1/24 dev lan 2>/dev/null; do sleep 0.1; done; ip link set lan up; exec python3 "$0" 10.77.0.1 203.0.113.7' \
  "$(dirname "$0")/router.py" >"$RUN/router.log" 2>&1 9>&- &
router=$!; pids+=("$router")
ip link set lo up
until [[ $(readlink /proc/$router/ns/net) != "$(readlink /proc/$$/ns/net)" ]]; do sleep 0.1; done # the router has its own network by now
ip link add home type veth peer name lan netns "$router"
ip addr add 10.77.0.2/24 dev home; ip link set home up; ip route add default via 10.77.0.1
until grep -q ready "$RUN/router.log"; do sleep 0.1; ((SECONDS < 20)) || { fail 'the router never started'; cat "$RUN/router.log"; exit 1; }; done
asked() { grep "^$1" "$RUN/router.log" | tail -1; }

mkdir -p "$RUN/host/saves"; cp -a "$SAVES/." "$RUN/host/saves/"
start host -srmp-host "$PORT" -srmp-code $CODE -srmp-upnp
await host 'hosting on' 60 || exit 1
await host 'UPnP port mapping open' 10
send host upnp; await host '\] upnp ' 5
same 'what the host sees' "$(last host '\] upnp ')" "Open port=$PORT public=203.0.113.7 enabled=True"
same 'what the router was asked to open' "$(asked AddPortMapping)" "AddPortMapping ExternalPort=$PORT Protocol=UDP InternalPort=$PORT InternalClient=10.77.0.2 Enabled=1 LeaseDuration=3600"
send host stophosting; await host 'UPnP port mapping deleted: True' 10
same 'what the router was asked to close' "$(asked DeletePortMapping)" "DeletePortMapping ExternalPort=$PORT Protocol=UDP"
echo '--- the router'; cat "$RUN/router.log"
same "errors in the host's log" "$(grep -cE '(Exception|Error)' "$RUN/host/player.log")" 0
((fails)) && echo "FAILED: $fails" || echo PASSED
exit $((fails > 0))
