# Slimes Together Strong

Multiplayer for the original **Slime Rancher** (the first game), built for the native Linux version.

It's the original game with multiplayer and a few quality-of-life improvements. It runs without Proton.

The mod is still young. It has been tested with two games on one PC, on good and on bad connections, but not yet by many
players. If something goes wrong, please open an [issue](https://github.com/admiraly/slimestogetherstrong/issues) with the
newest log of both players from `SlimesTogetherStrong/Logs` in the game's folder. A guest's log holds the host's IP address:
take it out first.

## Installing

You need Slime Rancher from Steam, in its Linux version. Everyone who plays along does the same:

1. Close the game. Download `SlimesTogetherStrong-…-linux.tar.gz` from the
   [releases](https://github.com/admiraly/slimestogetherstrong/releases) and unpack it.
2. Open a terminal in the unpacked folder and run `./install`. It finds the game in Steam, downloads the mod loader
   [SRML](https://github.com/SlimeRancherModding/SRML) from its own release page and adds both to the game. If it can't
   find the game, give it the folder: `./install "/path/to/Slime Rancher"`.
3. Start the game from Steam as always. *Multiplayer* is in the main menu and in the pause menu.

Your worlds stay as they are, but copy `~/.config/unity3d/Monomi Park/Slime Rancher` somewhere before the first start
anyway: that is where the game keeps them.

- **A new version of the mod**: do the same with the new download.
- **After an update of the game**, or when Steam has verified its files: run `./install` again.
- **Removing it**: delete `SRML/Mods/SlimesTogetherStrong.dll` in the game's folder. To remove the mod loader too, delete the
  `SRML` folder and let Steam verify the game's files.

## What it adds to the game

- **Two more vacpack slots** for everyone, from the start. They hold what the normal slots hold and grow with the tank
  upgrades. Keys 5 and 6; the water slot moves to 7. Without the mod the world still loads, only what was in these two
  slots is lost.

- **Storage overview**: how much of everything is in all silos and the refinery, and in which part of the ranch. Tab, or
  the Back button (Select, Share) of a controller.

- **Ranch alerts**: when a slime escapes its corral, a drone's battery is empty or a Tarr is on the ranch, every player hears
  of it, wherever they are. A slime that one of you takes out doesn't count, and the same alert comes at most once a minute.

- **Slime info**: looking at a slime also shows its favorite food, its plorts and how hungry it is.

- **Map pins**: right-click on the map to place a pin, click on it to remove it. With a controller, A does both in the middle of
  the map. Every player sees all pins, each player's have their own color, and they are saved with the world.

- **Teleports on the map**: home (H, or X on a controller) and to your friend (F, or Y), as buttons and keys. They are free and
  take three seconds. They don't work out of or into Nimble Valley and the Slimulation.

- **Ping**: V, or left on a controller's D-pad, marks what you look at for everyone for ten seconds, with its name and how far it
  is, also through walls. The other players hear a soft note.

Every key and controller button of the mod can be changed in the game's own controls menu.

## The AI player

A third pair of hands, in single player and together with your friends: a helper that you give tasks to. It does nothing on its
own. Its menu is on C, and under *AI Player* in the pause menu. A controller has no free button for it, but you can give it one
in the controls menu.

- **With you**: it follows you, picks up what lies around and keeps Tarrs away with water. Or it comes to you, goes home or
  waits where it is.
- **On the ranch**: it feeds the slimes in the corrals you choose, collects plorts and stores or sells them, harvests the gardens,
  collects the chickens that a coop doesn't need, and clears up: loose things go into the silos, or into the refinery if they are
  for crafting, and escaped slimes back into their corral. It can also do all of this over and over.
- **In the wild**: it brings you what you ask for, feeds the gordo you are at until it pops, or collects everything in an area. It
  only goes to areas that a player has been to and never behind a gate that is still closed. What a gordo drops it leaves to you.

It gets around as you do: it walks, jumps, flies with the jetpack once you have it, and takes the teleporters that are on. For long
ways, and where it can't walk up to you, it also uses the two teleports on the map, home and to a player.

You always see what it is doing, above its head and in its menu, and you can stop it at any time. It sells plorts only when you tell
it to, never gold ones, and doesn't spend money or open anything. It can't be hurt.

It is a second, hidden copy of the game on the host's PC, which needs about 2 GB of memory and half a processor core. No artificial
intelligence service is behind it. While it is there in single player, menus don't pause the game, as in multiplayer.

## Playing together

- The world belongs to all of you: money, upgrades, storage, progress and mail are shared. Each player has their own vacpack.
- Menus don't pause the game. When one of you sleeps or is knocked out, the time passes for everyone.
- Enter opens the chat, Enter sends, Escape closes it. The key can be changed like the others.
- Tutorials don't come up while you play together. They wait until you play that world alone.
- Steam achievements work. What happens in your shared world counts for all of you, whoever does it, the AI player included: selling,
  feeding slimes, bursting gordos, opening gates and so on. What concerns only one player counts for that player, like the places
  they have been to. Joining a world doesn't give you what was achieved there before.

## Playing over the internet

One of you hosts, the others join. The world and its save stay on the host's PC.

1. The host opens **UDP port 16500** in their router and forwards it to their PC. If the router supports UPnP and it's
   switched on in the game's Multiplayer screen, the mod does this by itself.
2. The host clicks *Host this game* and sends the others their public IP address and the **join code** shown there. If UPnP
   opened the port, the screen shows the address too. Otherwise a web search for "what is my IP address" does.
3. The others type both once. The game remembers them.

If the host's PC has a firewall of its own, it must let UDP port 16500 in. Otherwise it blocks the others, and also the
router's answer when the mod asks it to open the port. For the usual ones:

- ufw (Ubuntu, Mint): `sudo ufw allow 16500/udp`
- firewalld (Fedora, openSUSE): `sudo firewall-cmd --permanent --add-port=16500/udp`, then `sudo firewall-cmd --reload`

Everyone needs the same version of this mod, the same other SRML mods and the same DLC. The host's PC says what differs when
someone can't join.

The join code keeps strangers out: without it the host refuses the connection. It stays the same every time you host.

**If the host can't open a port** (common on Starlink, mobile internet and shared IPv4 addresses), let someone who can
host instead. Otherwise put both PCs in one private network with [Tailscale](https://tailscale.com) or WireGuard and
join with the host's address there.

## Backups

While you host, the mod backs up your world: every time you start hosting, and after the game's own autosave when the
last backup is at least 10 minutes old. A backup holds the world's save files, SRML's data for them, and the guests'
positions and vacpacks. The newest 30 stay, and so does the last one of each of the last 30 days you played.

They are in `SlimesTogetherStrong/Backups` in the game's folder: a folder for each world, and in it one for each backup,
named after its date and time. Renaming a backup or moving it somewhere else keeps it for good.

To go back to one:

1. Close the game. If Steam Cloud is on for Slime Rancher, switch it off first, or Steam may bring the newer saves back.
2. Open `~/.config/unity3d/Monomi Park/Slime Rancher`, where the game keeps its saves. Move every file whose name starts
   with the world's name, for example `20261226131328_MyRanch`, to another folder. All of them, because the game always
   continues with the newest it finds.
3. Copy everything from the backup's `saves` folder there.
4. In the game's folder, move the world's folder in `SlimesTogetherStrong` (not the one in `Backups`) somewhere else, and
   copy the backup's `guests` folder there under the world's name. If the backup has no `guests` folder, nobody had joined yet.

## Layout

| Folder | What it is |
|---|---|
| `src/Mod` | The mod, loaded by [SRML](https://github.com/SlimeRancherModding/SRML) 0.2.1c |
| `tools/Setup` | The installer: puts SRML and the mod into the game |
| `tools/release.sh` | Packs the mod and the installer for players |
| `tests/ways.sh` | Not a test: makes the maps in `src/Mod/Ai/Ways` that the AI player finds its way with |
| `tests/coop.sh` | Runs a silent host and guest on one PC and checks that they play together |
| `tests/items.sh` | The same for items, crops, storage and money: nothing may get lost or doubled |
| `tests/join.sh` | What a joining guest gets, also with another one at the same time, and what the host refuses |
| `tests/saves.sh` | The same, with a typo, a full disk, a crash and going back to a backup |
| `tests/badnet.sh` | The same, with the guest on a connection that lags, loses packets and drops out |
| `tests/speed.sh` | The same with a hundred slimes: what the mod costs in messages, time and garbage, and whether every slime rests where its owner has it |
| `tests/rest.sh` | Whether things that come to rest during a connection dropout end up at the same place for both players; `tests/badnet.py` is the bad connection |
| `tests/rewards.sh` | Whether rewards and world events happen once for the whole party, also when both players trigger them in the same moment |
| `tests/achievements.sh` | What counts for achievements: for both players, once each, but not what the world had before a guest came |
| `tests/world.sh` | The world for both players, whoever is where: storages, gadget sites, treasure pods, firestorms, crates, the Ruins portal and ambushes, also when both use them in the same moment |
| `tests/clock.sh` | Sleeping and dying at the same time: both clocks end at the later time |
| `tests/ranch.sh` | What goes on by itself happens once, whoever is there: slimes that get hit or hunt, chicks that grow up, and the ranch and its drones while the players sleep or are away |
| `tests/plots.sh` | What one player builds, sets, plants and tears down on the ranch while the other is far away is the same for both |
| `tests/slimulation.sh` | Viktor's Slimulation: the same for everyone inside, and only made up anew when nobody is |
| `tests/vacpack.sh` | The two extra vacpack slots, also in the save file and without the mod, and choosing other keys |
| `tests/storage.sh` | The storage overview, by key and by controller, and that nothing else happens behind an open screen |
| `tests/sight.sh` | What the game shows about the slime you look at, also when it is the other player's |
| `tests/alerts.sh` | The ranch alerts, on both sides, and that nothing raises a false one |
| `tests/pins.sh` | The pins on the map, also after leaving and after loading the world again |
| `tests/teleport.sh` | The teleports on the map: arriving next to the other player, on safe ground, and when they must not work |
| `tests/ping.sh` | The ping: name, distance, following what moves, and the sound |
| `tests/menus.sh` | Vacuuming, the chat and tutorials when a menu is open or a player is knocked out, and that a returning guest looks where they looked |
| `tests/lost.sh` | The host or the guest is gone at the worst moment: while the guest loads, right after, and with an item on its way out of a silo |
| `tests/ai.sh` | The AI player in single player: it comes, follows, helps and goes, and its copy of the game never outlives the player's |
| `tests/ai-ways.sh` | Its long ways through the whole world: it walks, jumps, flies and takes teleporters, and never gets anywhere in another way |
| `tests/ai-together.sh` | The AI player with a friend, who can ask it for things too, also when either game ends without warning |
| `tests/ai-ranch.sh` | Its work on the ranch, one job after the other, also in parts of the ranch far away |
| `tests/ai-wild.sh` | What it does in the wild: bringing things, feeding a gordo, collecting in an area, and never behind a closed gate |
| `tests/upnp.sh` | Whether the mod gets a router to open the port and to close it again; `tests/router.py` is the router |
| `tests/Unit` | Tests that don't need the game: `dotnet test tests/Unit` |

## Building

You need Slime Rancher and the .NET 10 SDK. Work on a copy of the game folder, not your Steam install.

```sh
dotnet run --project tools/Setup -- /path/to/game-copy
dotnet build src/Mod -c Release -p:GameDir=/path/to/game-copy
cp src/Mod/bin/Release/SlimesTogetherStrong.dll /path/to/game-copy/SRML/Mods/
```

`tools/release.sh /path/to/game-copy` packs what players download into `dist`.

## Credits and licence

This is a fork of [MultiSlomer](https://github.com/Lemonior/MultiSlomer), which builds on
[calm-coop](https://github.com/DevScyu/calm-coop) and [SRMP](https://github.com/SatyPardus/SlimeRancherMods).
See [CREDITS.md](CREDITS.md). Licensed under the [GNU GPL v3](LICENSE), like the projects it comes from.

Slime Rancher is made by Monomi Park. This project isn't affiliated with or endorsed by Monomi Park. You need your
own copy of the game.
