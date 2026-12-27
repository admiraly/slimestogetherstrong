#!/usr/bin/env bash
# Packs what players download: the mod and the program that installs it.
# Usage: tools/release.sh <Slime Rancher folder with SRML>
set -euo pipefail

root=$(cd "$(dirname "$0")/.." && pwd)
game=$(realpath "${1:?Usage: tools/release.sh <Slime Rancher folder with SRML>}")
version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' "$root/src/Mod/modinfo.json")
name=SlimesTogetherStrong-$version-linux
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
out=$work/$name
mkdir "$out"

grep -qF "AssemblyVersion(\"$version.0\")" "$root/src/Mod/Properties/AssemblyInfo.cs" \
    || { echo "modinfo.json and AssemblyInfo.cs have different versions" >&2; exit 1; }

dotnet build "$root/src/Mod" -c Release -p:GameDir="$game" --no-incremental -v quiet -nologo
dotnet publish "$root/tools/Setup" -c Release -r linux-x64 --self-contained -o "$work/setup" -v quiet -nologo \
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none
cp "$root/src/Mod/bin/Release/SlimesTogetherStrong.dll" "$root/README.md" "$root/CREDITS.md" "$root/LICENSE" "$out/"
cp "$work/setup/slimes-setup" "$out/install"

# The licences of what is inside the two programs
runtime=$(grep -A1 '"Microsoft.NETCore.App.Runtime.linux-x64"' "$root/tools/Setup/obj/project.assets.json" | sed -n 's/.*"\[\([^,]*\),.*/\1/p' | head -1)
dotnet_licences=$(dotnet nuget locals global-packages --list | sed 's/^[^/]*//')/microsoft.netcore.app.runtime.linux-x64/$runtime
{
    printf 'Lidgren.Network, in SlimesTogetherStrong.dll\n\n'; cat "$root/src/Mod/Lidgren.Network/LICENSE"
    printf '\n\n----------\nMono.Cecil, in install\n\n'; cat "$root/tools/Setup/Licences/Mono.Cecil.txt"
    printf '\n\n----------\n.NET, in install\n\n'; cat "$dotnet_licences/LICENSE.TXT" "$dotnet_licences/THIRD-PARTY-NOTICES.TXT"
} > "$out/THIRD-PARTY-NOTICES.txt"

# Nothing about the PC it was built on may get out
for file in "$out"/*; do
    if { strings "$file"; strings -el "$file"; } | grep -F -e "$HOME" -e "$root" -e "$game"; then
        echo "$(basename "$file") holds a path of this PC" >&2
        exit 1
    fi
done

chmod 644 "$out"/*
chmod 755 "$out/install"
mkdir -p "$root/dist"
tar -C "$work" --owner=0 --group=0 --numeric-owner -czf "$root/dist/$name.tar.gz" "$name"
echo "dist/$name.tar.gz"
