# Slimes Together Strong

Multiplayer for the original **Slime Rancher** (the first game), built for the native Linux version.

The goal is the original game with flawless multiplayer and strong quality-of-life improvements.

> **Status: early development.** There is no release yet. The code is being audited and tested first.

## What works today

- The mod builds and runs on the native Linux build of the game, without Proton.
- A host and a guest can play together in the automated test, which runs both on one PC.

## Playing over the internet

One of you hosts, the others join. The world and its save stay on the host's PC.

1. The host opens **UDP port 16500** in their router and forwards it to their PC. If the router supports UPnP and it's
   switched on in the game's Multiplayer screen, the mod does this by itself.
2. The host clicks *Host this game* and sends the others their public IP address and the **join code** shown there.
3. The others type both once. The game remembers them.

The join code keeps strangers out: without it the host refuses the connection. It stays the same every time you host.

**If the host can't open a port** (common on Starlink, mobile internet and shared IPv4 addresses), let someone who can
host instead. Otherwise put both PCs in one private network with [Tailscale](https://tailscale.com) or WireGuard and
join with the host's address there.

## Layout

| Folder | What it is |
|---|---|
| `src/Mod` | The mod, loaded by [SRML](https://github.com/SlimeRancherModding/SRML) 0.2.1c |
| `tools/Setup` | Installs SRML into a copy of the game on Linux |
| `tests/coop.sh` | Runs a silent host and guest on one PC and checks that they play together |
| `tests/Unit` | Tests that don't need the game: `dotnet test tests/Unit` |

## Building

You need Slime Rancher, the .NET 10 SDK and SRML's official `SRMLInstaller.exe`
([0.2.1c](https://github.com/SlimeRancherModding/SRML/releases/tag/v0.2.1)). Work on a copy of the game folder, not
your Steam install.

```sh
dotnet run --project tools/Setup -- /path/to/game-copy /path/to/SRMLInstaller.exe
dotnet build src/Mod/SlimesTogetherStrong.csproj -c Release -p:GameDir=/path/to/game-copy
cp src/Mod/bin/Release/SlimesTogetherStrong.dll /path/to/game-copy/SRML/Mods/
```

## Credits and licence

This is a fork of [MultiSlomer](https://github.com/Lemonior/MultiSlomer), which builds on
[calm-coop](https://github.com/DevScyu/calm-coop) and [SRMP](https://github.com/SatyPardus/SlimeRancherMods).
See [CREDITS.md](CREDITS.md). Licensed under the [GNU GPL v3](LICENSE), like the projects it comes from.

Slime Rancher is made by Monomi Park. This project isn't affiliated with or endorsed by Monomi Park. You need your
own copy of the game.
