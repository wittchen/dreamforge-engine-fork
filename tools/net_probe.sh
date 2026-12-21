#!/bin/bash
# Checks whether a macOS player build opens network connections: starts it muted, windowed and throttled,
# looks at its sockets once a second, records nettop's count, then quits it the regular way.
# Usage: tools/net_probe.sh <DreamForge.app> <seconds> <log folder> [app args...]
#   e.g. tools/net_probe.sh Unity_DF_Alternative/Builds/macOS/DreamForge.app 60 .arbeit/netprobe
# The app gets the game data through DREAMFORGE_DATA_PATH, set to the data-path.txt at the root of this checkout
# (docs/data-setup.md); without that file the probe stops (exit 5), since an app without game data only shows the game
# list and the probe would prove nothing about a game. Unless the app args name a game (-game), it starts Strahd's
# Possession (-game strahd), which plays its intro film. Further app args go through, e.g. -batchmode for a run
# without a window.
# Writes into the log folder: player.log (the app's own log, -logFile), lsof.txt (every poll that saw a socket),
# polls.txt (one line per second, child processes), nettop.txt and summary.txt.
# Exit code: 0 no socket seen, 1 a socket seen, 2 bad arguments, 3 the positive probe failed (lsof sees nothing),
# 4 the app was still running 10 s after a SIGTERM that follows 30 s after the quit request (a run with -batchmode has
# no window for the quit request, so the signal ends it), 5 no data-path.txt at the root of this checkout.
# Read nettop.txt too: lsof only sees sockets open at a poll.
# The run is muted (-mute) and throttled (taskpolicy -b nice -n 15), with Steam off (DREAMFORGE_STEAM=0; a player build
# has the Steam module on by default, which talks to the local Steam client) and DREAMFORGE_STEAM_APPID removed.
set -euo pipefail

# --- arguments: app bundle or executable, seconds, log folder ---
usage() { echo "usage: $0 <DreamForge.app or its executable> <seconds> <log folder> [app args...]" >&2; exit 2; }
[ $# -ge 3 ] || usage
app=$1 seconds=$2 logdir=$3
shift 3
case $seconds in '' | *[!0-9]*) usage ;; esac
[ "$seconds" -gt 0 ] || usage
if [ -d "$app" ]; then
  exe_name=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$app/Contents/Info.plist")
  exe="$app/Contents/MacOS/$exe_name"
else
  exe=$app
fi
[ -x "$exe" ] || { echo "not an executable: $exe" >&2; exit 2; }
# --- game data: the data-path.txt of this checkout, checked for, never read ---
data_path="$(cd "$(dirname "$0")/.." && pwd)/data-path.txt"
if [ ! -e "$data_path" ]; then
  echo "no data-path.txt at the root of this checkout ($data_path): an app without game data only shows the game list" >&2
  exit 5
fi
case " $* " in *" -game "*) ;; *) set -- -game strahd "$@" ;; esac
mkdir -p "$logdir"
logdir=$(cd "$logdir" && pwd)
polls="$logdir/polls.txt" sockets="$logdir/lsof.txt"
: >"$polls"
: >"$sockets"

# --- positive probe: lsof must see a socket of a process we opened one in ---
# A listener on the loopback address, any free port, for a few seconds; the same lsof call as the polls must list it,
# otherwise an empty poll below would prove nothing.
python3 -I -c 'import socket, time
s = socket.socket(); s.bind(("127.0.0.1", 0)); s.listen(); time.sleep(10)' &
probe_pid=$!
probe_seen=
for _ in 1 2 3 4 5 6 7 8 9 10; do
  if [ -n "$(lsof -nP -i -a -p "$probe_pid" 2>/dev/null || true)" ]; then probe_seen=1; break; fi
  sleep 0.5
done
kill "$probe_pid" 2>/dev/null || true
wait "$probe_pid" 2>/dev/null || true
if [ -z "$probe_seen" ]; then
  echo "positive probe failed: lsof saw no socket of a test listener (pid $probe_pid)" | tee "$logdir/summary.txt" >&2
  exit 3
fi
echo "positive probe: lsof saw the test listener's socket" >>"$polls"

# --- start the app muted, windowed, throttled, with the game data, without Steam ---
# env, taskpolicy and nice each replace themselves with the next program, so $! is the app's own process id.
env -u DREAMFORGE_STEAM_APPID DREAMFORGE_STEAM=0 DREAMFORGE_DATA_PATH="$data_path" taskpolicy -b nice -n 15 "$exe" "$@" -mute \
  -screen-fullscreen 0 -screen-width 1280 -screen-height 800 -logFile "$logdir/player.log" \
  </dev/null >/dev/null 2>&1 &
pid=$!
# Interrupted (Ctrl+C, kill): don't leave the app running.
trap 'kill "$pid" 2>/dev/null || true; exit 130' INT TERM HUP
start=$(date '+%H:%M:%S')
sleep 0.5
echo "pid $pid: $(ps -o comm= -p "$pid" 2>/dev/null || echo 'already gone')" >>"$polls"

# --- poll once a second: sockets of the app and its children ---
asked=0 with_socket=0 child_hits=0 gone_early=
i=0
while [ "$i" -lt "$seconds" ]; do
  i=$((i + 1))
  if ! kill -0 "$pid" 2>/dev/null; then
    gone_early=$i
    echo "process gone before the end, after $i s" >>"$polls"
    break
  fi
  kids=$(pgrep -P "$pid" 2>/dev/null | paste -sd, - || true)
  if [ -n "$kids" ]; then
    child_hits=$((child_hits + 1))
    echo "$(date '+%H:%M:%S') child $kids" >>"$polls"
  fi
  out=$(lsof -nP -i -a -p "$pid${kids:+,$kids}" 2>/dev/null || true)
  asked=$((asked + 1))
  if [ -n "$out" ]; then
    with_socket=$((with_socket + 1))
    { echo "--- $(date '+%H:%M:%S')"; echo "$out"; } >>"$sockets"
  fi
  echo "$(date '+%H:%M:%S') poll $i" >>"$polls"
  sleep 1
done

# --- nettop: bytes per process, catches connections between two polls ---
# One sample (-L 1, CSV) of the app's totals since its start (-P one line per process, -x exact numbers).
# A header without a line for the app means it moved no bytes. Not taken after an early exit.
if [ -z "$gone_early" ]; then
  nettop_rc=0
  nettop -P -x -L 1 -p "$pid" >"$logdir/nettop.txt" 2>&1 || nettop_rc=$?
  [ "$nettop_rc" -eq 0 ] || echo "nettop failed with exit code $nettop_rc" >>"$logdir/nettop.txt"
else
  echo "not taken: the app quit after $gone_early s" >"$logdir/nettop.txt"
fi

# --- regular quit through AppKit, wait for the exit code ---
# A quit request, as from the Dock, lets the player write the end of its log (a signal cut the log short,
# docs/data-setup.md section 5). Only this run's process is asked.
if kill -0 "$pid" 2>/dev/null; then
  osascript -l JavaScript -e "ObjC.import('AppKit'); \$.NSRunningApplication.runningApplicationWithProcessIdentifier($pid).terminate" \
    >/dev/null 2>&1 || echo "quit request failed" >>"$polls"
fi
j=0
while [ "$j" -lt 30 ] && kill -0 "$pid" 2>/dev/null; do
  j=$((j + 1))
  sleep 1
done
if kill -0 "$pid" 2>/dev/null; then
  # No window takes the quit request (-batchmode): a signal to this run's process, which may cut its log short.
  echo "still running 30 s after the quit request: SIGTERM" >>"$polls"
  kill -TERM "$pid" 2>/dev/null || true
  k=0
  while [ "$k" -lt 10 ] && kill -0 "$pid" 2>/dev/null; do
    k=$((k + 1))
    sleep 1
  done
fi
if kill -0 "$pid" 2>/dev/null; then
  echo "still running 10 s after the SIGTERM" >>"$polls"
  rc=running
else
  rc=0
  wait "$pid" || rc=$?
fi
end=$(date '+%H:%M:%S')

# --- summary line and exit code ---
summary="pid $pid start $start end $end exit $rc polls $asked with-socket $with_socket child-hits $child_hits"
echo "$summary" | tee -a "$polls" >"$logdir/summary.txt"
cat "$logdir/summary.txt"
[ "$rc" != running ] || exit 4
[ "$with_socket" -eq 0 ] || exit 1
exit 0
