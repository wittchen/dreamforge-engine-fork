#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-only
# Packs a release build (PlayerBuild.Release*, docs/data-setup.md section 5) with Velopack's vpk into an installer, a full
# package and, when the previous version's full package lies in the output folder, a delta package
# (docs/distribution.md). Runs on macOS; needs vpk (dotnet tool install -g vpk), for Windows mingw-w64 and ImageMagick
# (brew install mingw-w64 imagemagick), for Linux squashfs (brew install squashfs).
#
#   tools/velopack/pack.sh win   <version> <folder of the Windows release build> <output folder>
#   tools/velopack/pack.sh linux <version> <folder of the Linux release build>   <output folder>
#
# <version> is the one the build was made with (bundleVersion or -buildVersion), as the game list shows it.
set -euo pipefail

if [ $# -ne 4 ]; then
    sed -n '8,9p' "$0" >&2
    exit 2
fi
platform=$1 version=$2 build=$3 output=$4
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../.." && pwd)
icon_png="$repo/Unity_DF_Alternative/Assets/DreamForge/Editor/ReleaseIcon.png"
vpk=${VPK:-vpk}
# vpk targets .NET 8 to 10; on a machine with only a newer runtime it runs on that one.
export DOTNET_ROLL_FORWARD=${DOTNET_ROLL_FORWARD:-Major}

[ -d "$build" ] || { echo "no build folder: $build" >&2; exit 1; }

# Only a release build goes out: nothing of Steam (the names of Editor/BuildRelease.cs) and no folder Unity marks as not
# to be shipped. A plain build, or a release build whose own check failed, stops here.
left=$(find "$build" \( -iname '*steam*' -o -iname '*_BackUpThisFolder_ButDontShipItWithYourGame' -o -iname '*_DoNotShip' \) -print)
if [ -n "$left" ]; then
    echo "not a release build, these must not go out:" >&2
    echo "$left" >&2
    exit 1
fi
# The version packed must be the build's (Unity keeps bundleVersion in globalgamemanagers).
if ! LC_ALL=C grep -a -q -F "$version" "$build/DreamForge_Data/globalgamemanagers" 2>/dev/null; then
    echo "the build at $build does not carry version $version (DreamForge_Data/globalgamemanagers)" >&2
    exit 1
fi

mkdir -p "$output"
work=$(mktemp -d "${TMPDIR:-/tmp}/dreamforge-pack.XXXXXX")
trap 'rm -rf "$work"' EXIT

case "$platform" in
    win)
        [ -f "$build/DreamForge.exe" ] && [ -f "$build/UnityPlayer.dll" ] || { echo "not a Windows build: $build" >&2; exit 1; }
        # The start program in place of Unity's DreamForge.exe (launcher.c), with Unity's exports and manifest and the
        # release icon.
        python3 -I "$here/unity_exe.py" "$build/DreamForge.exe" "$work"
        magick "$icon_png" -define icon:auto-resize=256,128,64,48,32,16 "$work/DreamForge.ico"
        printf '1 ICON "%s"\n1 24 "%s"\n' "$work/DreamForge.ico" "$work/launcher.manifest" > "$work/launcher.rc"
        x86_64-w64-mingw32-windres "$work/launcher.rc" -O coff -o "$work/launcher.res.o"
        x86_64-w64-mingw32-gcc -O2 -s -municode -mwindows -I "$work" -o "$work/DreamForge.exe" "$here/launcher.c" \
            "$work/launcher.res.o" -lshell32
        # The start program must export what Unity's exe exports, with the same values.
        python3 -I "$here/unity_exe.py" "$work/DreamForge.exe" "$work/check"
        cmp -s "$work/launcher.manifest" "$work/check/launcher.manifest" || { echo "the start program's manifest differs from Unity's" >&2; exit 1; }
        diff <(tail -n +2 "$work/unity_exports.h") <(tail -n +2 "$work/check/unity_exports.h") >&2 \
            || { echo "the start program's exports differ from Unity's" >&2; exit 1; }
        cp -R "$build" "$work/app"
        cp "$work/DreamForge.exe" "$work/app/DreamForge.exe"
        "$vpk" "[win]" pack --runtime win-x64 --packId DreamForge --packVersion "$version" --packTitle DreamForge \
            --packAuthors wittchen --packDir "$work/app" --mainExe DreamForge.exe --icon "$work/DreamForge.ico" \
            --outputDir "$output"
        # No portable zip: the owner wants the installer only (21.12.2026). vpk 1.2.161 has no switch against it, so the
        # zip goes again, and assets.win.json, the list of files to upload, leaves it out.
        rm -f "$output/DreamForge-win-Portable.zip"
        python3 -I - "$output/assets.win.json" <<'PY'
import json, sys
path = sys.argv[1]
with open(path) as f:
    assets = json.load(f)
with open(path, "w") as f:
    json.dump([a for a in assets if a.get("Type") != "Portable"], f)
PY
        ;;
    linux)
        [ -f "$build/DreamForge.x86_64" ] && [ -f "$build/UnityPlayer.so" ] || { echo "not a Linux build: $build" >&2; exit 1; }
        "$vpk" "[linux]" pack --runtime linux-x64 --packId DreamForge --packVersion "$version" --packTitle DreamForge \
            --packAuthors wittchen --packDir "$build" --mainExe DreamForge.x86_64 --icon "$icon_png" \
            --outputDir "$output"
        ;;
    *)
        echo "platform must be win or linux" >&2
        exit 2
        ;;
esac
ls -l "$output"
