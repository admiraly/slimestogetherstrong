#!/usr/bin/env bash
# What goes on with a menu, the map or the chat open: the other player doesn't go on vacuuming, the chat stays out of the way of the menus, no tutorials
# come and none get lost for playing alone. And that a returning guest looks where they looked.
# Usage: tests/menus.sh [-srmp-lag MS] [-srmp-loss FRACTION]   (extra options go to both games; see tests/lib.sh for the setup)
. "$(dirname "$0")/lib.sh"
CHAT=SlimesTogetherChat
tap() { send "$1" "hold $2"; sleep 0.3; send "$1" release; sleep 0.3; } # name, action: press its key
paused() { ask "$1" ui >/dev/null; sleep 0.3; tac "$RUN/$1/player.log" | sed '/AUTOTEST\] ui selected/q' | grep -cE 'path=.*[Pp]ause' | sed 's/^[1-9].*/yes/;s/^0/no/'; } # name: whether the pause menu is on the screen
chat() { ask "$1" chatstate | cut -d' ' -f1; } # name: open or closed
other() { [[ $1 == host ]] && echo guest || echo host; }
seen() { # what, whose vacpack, True or False: what the other player notices, at the latest after three seconds, as a busy PC draws few pictures
  local now; settle 0.3; for _ in {1..10}; do now=$(ask "$(other "$2")" "vacuums $2"); [[ $now == "heard=$3 seen=$3" ]] && break; sleep 0.3; done; same "$1" "$now" "heard=$3 seen=$3"
}

start_both $CODE "$@"
join
for n in host guest; do send $n tough; done
send guest 'tp 107 14 -108'; settle 1

echo '--- vacuuming'
for n in host guest; do
  send $n 'hold Vac'; seen "$n vacuums" $n True
  for screen in Menu OpenMap SlimesTogetherStorage; do
    send $n "hold $screen"; sleep 0.3; seen "$n opens $screen meanwhile" $n False
    case $screen in Menu) close=Unmenu ;; OpenMap) close=CloseMap ;; *) close=$screen ;; esac
    send $n release; sleep 0.3; tap $n $close; send $n 'hold Vac'; seen "$n is back" $n True
  done
  send $n kill; sleep 2; seen "$n is knocked out" $n False
  send $n release; sleep 14; seen "$n is awake" $n False
done

echo '--- the chat'
for n in host guest; do
  tap $n $CHAT; same "$n's chat" "$(chat $n)" open
  tap $n Menu; same "$n: the button for the menu closes it" "$(chat $n)" closed; same "$n: and opens no menu" "$(paused $n)" no
  tap $n Menu; same "$n: the second time it does" "$(paused $n)" yes
  tap $n $CHAT; same "$n: no chat on top of the menu" "$(chat $n)" closed
  tap $n Unmenu; same "$n: the menu is closed" "$(paused $n)" no
done
send guest 'chat hello'; said=$SECONDS; sleep 1
for n in host guest; do same "$n sees what the guest said" "$(ask $n chatstate)" 'closed shown=1'; done
sleep $((said + 8 - SECONDS)); same 'eight seconds later' "$(ask host chatstate)" 'closed shown=1'
sleep 3; same 'eleven' "$(ask host chatstate)" 'closed shown=0'

echo '--- tutorials'
same 'done in the save' "$(ask host 'tutorials LARGO')" '12 none on the screen'
same "at the guest's" "$(ask guest 'tutorials LARGO' | cut -d' ' -f2-)" 'none on the screen'

echo '--- where a returning guest looks'
same 'before leaving' "$(ask guest 'view 20 200')" '20 200'; settle 0.5
send guest disconnect; await host 'Player disconnected' 40; await guest 'scene .* -> 2 ' 20 2; sleep 1
join 2; same 'after coming back' "$(ask guest view)" '20 200'
finish
