#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-only
# Packs a release build (PlayerBuild.Release*, docs/data-setup.md section 5) with Velopack's vpk into an installer, a full
# package and, when the previous version's full package lies in the output folder, a delta package
# (docs/distribution.md). Runs on macOS; needs vpk (dotnet tool install -g vpk), for Windows mingw-w64 and ImageMagick
# (brew install mingw-w64 imagemagick), for Linux squashfs (brew install squashfs); for macOS only what macOS brings.
#
#   tools/velopack/pack.sh win   <version> <folder of the Windows release build> <output folder>
#   tools/velopack/pack.sh linux <version> <folder of the Linux release build>   <output folder>
#   tools/velopack/pack.sh osx   <version> <the macOS release build's DreamForge.app> <output folder>
#
# <version> is the one the build was made with (bundleVersion or -buildVersion), as the game list shows it: three numbers,
# for Windows and Linux also with a pre-release or build part (1.0.0-beta.1).
set -euo pipefail

if [ $# -ne 4 ]; then
    sed -n '8,10p' "$0" >&2
    exit 2
fi
platform=$1 version=$2 build=$3 output=$4
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../.." && pwd)
icon_png="$repo/Unity_DF_Alternative/Assets/DreamForge/Editor/ReleaseIcon.png"
vpk=${VPK:-vpk}
# vpk targets .NET 8 to 10; on a machine with only a newer runtime it runs on that one.
export DOTNET_ROLL_FORWARD=${DOTNET_ROLL_FORWARD:-Major}

# Velopack takes no others, and a short one such as 1.0 stands in every build as another setting's value.
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$ ]] || { echo "the version has to be three numbers (1.2.3), not $version" >&2; exit 2; }

[ -d "$build" ] || { echo "no build folder: $build" >&2; exit 1; }
# Its real path: find looks into no link, and cp would copy the link and write into the build itself.
build=$(cd "$build" && pwd -P)

# Only a release build goes out: nothing of Steam (the names of Editor/BuildRelease.cs) and no folder Unity marks as not
# to be shipped. A plain build, or a release build whose own check failed, stops here.
left=$(find "$build" \( -iname '*steam*' -o -iname '*_BackUpThisFolder_ButDontShipItWithYourGame' -o -iname '*_DoNotShip' \) -print)
if [ -n "$left" ]; then
    echo "not a release build, these must not go out:" >&2
    echo "$left" >&2
    exit 1
fi
# Nor does a path of the building machine (its account and folder names): no file may hold this home folder's or this
# checkout's path, as UTF-8 or UTF-16 text. PlayerBuild keeps them out of a release build. No file is excepted; the paths
# in Unity's own libraries are of Unity's machines (/Users/bokken/...) and don't match.
python3 -I - "$build" "${HOME:-}" "$repo" <<'PY' || exit 1
import os, sys
build, *own = sys.argv[1:]
own = {path.rstrip("/") + "/" for path in own if path.strip("/")}
if not own:
    sys.exit("no path of this machine to look for (HOME is empty)")
needles = [path.encode(code) for path in own for code in ("utf-8", "utf-16-le")]
def stop(error):
    raise error
held, files = [], 0
for folder, dirs, names in os.walk(build, onerror=stop):
    for name in names + [d for d in dirs if os.path.islink(os.path.join(folder, d))]:
        path = os.path.join(folder, name)
        if os.path.islink(path):
            data = os.fsencode(os.readlink(path)) + b"/"
        else:
            with open(path, "rb") as f:
                data = f.read()
        files += 1
        if any(needle in data for needle in needles):
            held.append(path)
if not files:
    sys.exit(f"no file in the build: {build}")
if held:
    print("these files hold a path of the building machine and must not go out:", *sorted(held), sep="\n", file=sys.stderr)
    sys.exit(1)
PY
# The build must be one of the platform named, and the version packed must be the build's (Unity keeps bundleVersion in
# globalgamemanagers; in a macOS app under Contents/Resources/Data).
case "$platform" in
    win)
        [ -f "$build/DreamForge.exe" ] && [ ! -L "$build/DreamForge.exe" ] && [ -f "$build/UnityPlayer.dll" ] || { echo "not a Windows build: $build" >&2; exit 1; }
        data=DreamForge_Data ;;
    linux)
        [ -f "$build/DreamForge.x86_64" ] && [ -f "$build/UnityPlayer.so" ] || { echo "not a Linux build: $build" >&2; exit 1; }
        data=DreamForge_Data ;;
    osx)
        [ -f "$build/Contents/MacOS/DreamForge" ] && [ -f "$build/Contents/Info.plist" ] || { echo "not a macOS app (give the DreamForge.app): $build" >&2; exit 1; }
        data=Contents/Resources/Data ;;
    *)
        echo "platform must be win, linux or osx" >&2
        exit 2 ;;
esac
# Looked for as Unity writes a text, its length (four bytes) before it and zeros up to the next four bytes after it, so
# that 1.2.3 isn't found in 1.2.30.
if ! python3 -I - "$version" "$build/$data/globalgamemanagers" <<'PY'
import sys
text = sys.argv[1].encode()
with open(sys.argv[2], "rb") as f:
    sys.exit(len(text).to_bytes(4, "little") + text + bytes(-len(text) % 4) not in f.read())
PY
then
    echo "the build at $build does not carry version $version ($data/globalgamemanagers)" >&2
    exit 1
fi

mkdir -p "$output"
work=$(mktemp -d "${TMPDIR:-/tmp}/dreamforge-pack.XXXXXX")
trap 'rm -rf "$work"' EXIT

case "$platform" in
    win)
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
        mv -f "$work/DreamForge.exe" "$work/app/DreamForge.exe"
        "$vpk" "[win]" pack --runtime win-x64 --packId DreamForge --packVersion "$version" --packTitle DreamForge \
            --packAuthors wittchen --packDir "$work/app" --mainExe DreamForge.exe --icon "$work/DreamForge.ico" \
            --outputDir "$output"
        # No portable zip: the owner wants the installer only (21.12.2026). vpk 1.2.161 makes it unless asked not to with
        # its hidden --noPortable, which the macOS branch uses and this one has not tried yet; so here the zip goes again,
        # and assets.win.json, the list of files to upload, leaves it out.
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
        "$vpk" "[linux]" pack --runtime linux-x64 --packId DreamForge --packVersion "$version" --packTitle DreamForge \
            --packAuthors wittchen --packDir "$build" --mainExe DreamForge.x86_64 --icon "$icon_png" \
            --outputDir "$output"
        ;;
    osx)
        # The installer and the app show CFBundleShortVersionString, which Unity takes from bundleVersion; Apple allows up
        # to three numbers there, so a pre-release such as 1.0.0-beta.1 stops here.
        shown=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$build/Contents/Info.plist") \
            || { echo "no CFBundleShortVersionString in $build/Contents/Info.plist" >&2; exit 1; }
        [ "$shown" = "$version" ] || { echo "the app's CFBundleShortVersionString is '$shown', not $version" >&2; exit 1; }
        [[ "$version" =~ ^[0-9]+(\.[0-9]+){0,2}$ ]] || { echo "macOS wants up to three numbers as the version, not $version" >&2; exit 1; }
        # vpk puts Velopack's updater (UpdateMac) and its manifest (sq.version) into the bundle, which breaks the seal of
        # Unity's ad hoc signature, and signs the bundle again with the identity given: "-" is ad hoc, the only signature
        # without a paid Apple certificate (owner, 21.12.2026). It signs with the hardened runtime and Velopack's default
        # entitlements for .NET (JIT, unsigned executable memory, no library validation, dyld environment variables, Apple
        # events), with which Unity's Mono starts (tried 21.12.2026). No zip (--noPortable): the installer only, as for
        # Windows.
        "$vpk" "[osx]" pack --packId DreamForge --packVersion "$version" --packTitle DreamForge --packAuthors wittchen \
            --packDir "$build" --mainExe DreamForge --noPortable --signAppIdentity - --outputDir "$output"
        # The installer doesn't start the app by itself (owner, 21.12.2026): Velopack's script does that in its one line
        # with "open", which goes out here. The installer isn't signed, so it can be put together again.
        setup="$output/DreamForge-osx-Setup.pkg"
        pkgutil --expand "$setup" "$work/setup"
        script="$work/setup/1.pkg/Scripts/postinstall"
        [ "$(grep -c ' open ' "$script")" = 1 ] || { echo "Velopack's postinstall script is not the known one" >&2; exit 1; }
        sed -i '' '/ open /d' "$script"
        pkgutil --flatten "$work/setup" "$work/flat.pkg"
        # pkgutil writes the account that packs into the installer's table of contents as the files' owner: the same
        # files go into an archive without owners.
        mkdir "$work/flat"
        (cd "$work/flat" && xar -xf "$work/flat.pkg" \
            && xar --compression none --distribution --prop-exclude=user --prop-exclude=group --prop-exclude=uid \
                --prop-exclude=gid -cf "$work/setup.pkg" -- *)
        xar --dump-toc="$work/toc.xml" -f "$work/setup.pkg"
        grep -q '<name>Payload</name>' "$work/toc.xml" || { echo "the installer's table of contents names no Payload" >&2; exit 1; }
        if grep -q -E '<(user|group)>' "$work/toc.xml"; then echo "the installer still names its files' owner" >&2; exit 1; fi
        mv "$work/setup.pkg" "$setup"
        # The app in the installer must carry a whole signature, else it doesn't start once its seal is checked.
        pkgutil --expand-full "$output/DreamForge-osx-Setup.pkg" "$work/pkg" >/dev/null
        app=$(find "$work/pkg" -maxdepth 3 -name DreamForge.app -type d -print -quit)
        [ -n "$app" ] || { echo "no DreamForge.app in $output/DreamForge-osx-Setup.pkg" >&2; exit 1; }
        codesign --verify --deep --strict "$app" || { echo "the app in the installer is not signed whole" >&2; exit 1; }
        # So must the app an update installs: the full package's lib/app, unpacked as Velopack's updater does (every
        # file 755, each "<name>.__symlink" made a link to the path it holds; Velopack's bundle.rs, 1.2.161).
        unzip -q "$output/DreamForge-$version-osx-full.nupkg" 'lib/app/*' -d "$work/full"
        mv "$work/full/lib/app" "$work/full/DreamForge.app"
        find "$work/full/DreamForge.app" -type f -exec chmod 755 {} +
        find "$work/full/DreamForge.app" -name '*.__symlink' -print0 | while IFS= read -r -d '' link; do
            ln -s "$(cat "$link")" "${link%.__symlink}"
            rm "$link"
        done
        codesign --verify --deep --strict "$work/full/DreamForge.app" \
            || { echo "the app in DreamForge-$version-osx-full.nupkg is not signed whole" >&2; exit 1; }
        ;;
esac
ls -l "$output"
