#!/bin/bash
# Starts a macOS player build that contains KlickTestDriver.cs, and sends it commands (listed in that file).
# Usage: tools/app_driver/drive.sh start <DreamForge.app> <folder> [app args...]
#        tools/app_driver/drive.sh send <folder> <pid> <command> [command...]
#   e.g. drive.sh start .../DreamForge.app "$T" &   then   drive.sh send "$T" 4711 "play strahd"
# start: muted, throttled, Steam off, with the player's folder in <folder>/home and the game data from the data-path.txt
# at the root of this checkout; it waits for the app and writes its exit code to <folder>/exit.txt. Each process answers
# in <folder>/out-<pid>.txt; the new process after a way back to the list has a file of its own.
# send: prints the last answer; exit 1 when the app didn't fetch the commands within 10 s.
# The window size and place are kept in the preferences all builds share, not in <folder>.
set -u
usage() { sed -n '3,4p' "$0" >&2; exit 2; }
[ $# -ge 3 ] || usage
case $1 in
start)
    app=$2; mkdir -p "$3/home/Library/Logs" "$3/home/Library/Application Support"; dir=$(cd "$3" && pwd); shift 3
    data=$(cd "$(dirname "$0")/../.." && pwd)/data-path.txt
    [ -e "$data" ] || { echo "no $data" >&2; exit 5; }
    env HOME="$dir/home" CFFIXED_USER_HOME="$dir/home" DREAMFORGE_DATA_PATH="$data" DREAMFORGE_STEAM=0 \
        DREAMFORGE_KLICKTEST="$dir" taskpolicy -b nice -n 15 "$app/Contents/MacOS/DreamForge" -mute "$@" \
        >/dev/null 2>&1 </dev/null
    code=$?
    echo "$(date +%H:%M:%S) exit $code" >> "$dir/exit.txt"
    exit $code ;;
send)
    [ $# -ge 4 ] || usage
    dir=$2; pid=$3; shift 3
    fetched() { for _ in $(seq 1 40); do [ -e "$dir/cmd-$pid.txt" ] || return 0; sleep 0.25; done; return 1; }
    fetched || { echo "not fetched" >&2; exit 1; }
    printf '%s\n' "$@" > "$dir/.new-$pid" && mv "$dir/.new-$pid" "$dir/cmd-$pid.txt"
    fetched || { echo "not fetched" >&2; exit 1; }
    sleep 0.25; tail -1 "$dir/out-$pid.txt" ;;
*) usage ;;
esac
