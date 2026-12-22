#!/bin/bash
# Checks whether a macOS player build opens network connections: starts it muted, windowed and throttled,
# looks at its sockets once a second, records nettop's count, then quits it the regular way.
# Usage: tools/net_probe.sh [--allow-github] <DreamForge.app> <seconds> <log folder> [app args...]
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
# --allow-github is for an installed release build, whose game list looks for updates on GitHub (docs/distribution.md):
# no -game is added, so the list opens, and the update check's connections are allowed, and only they. A helper looks at
# the sockets of the app and its child processes with lsof about 20 times a second (the check's connections last well under a
# second, and the polls once a second missed them; netstat is quicker but cuts IPv6 addresses short) and allows peers in
# GitHub's address ranges and the addresses of GitHub's API and download hosts, as tools/net_probe_linux.py does. Before
# that it must see a connection of its own (exit 3 otherwise). It is not throttled, so it keeps up with the app. It
# writes connections.txt (each socket seen: time, process, protocol, peer, verdict), allowed.txt and watcher.txt (its
# polls per second). The exit code is then 1 for any socket other than the update check's (a peer outside them, or a
# socket with a port but no peer, such as a listener; one without address and port carried nothing and is only listed), and 6 when the app ended before the time was up (that proves
# nothing; net_probe_linux.py says 5, which here means no data-path.txt).
# The run is muted (-mute) and throttled (taskpolicy -b nice -n 15), with Steam off (DREAMFORGE_STEAM=0; a player build
# has the Steam module on by default, which talks to the local Steam client) and DREAMFORGE_STEAM_APPID removed.
set -euo pipefail

# --- arguments: app bundle or executable, seconds, log folder ---
usage() { echo "usage: $0 [--allow-github] <DreamForge.app or its executable> <seconds> <log folder> [app args...]" >&2; exit 2; }
allow_github=
if [ "${1:-}" = --allow-github ]; then allow_github=1; shift; fi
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
[ -n "$allow_github" ] || case " $* " in *" -game "*) ;; *) set -- -game strahd "$@" ;; esac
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
trap 'kill "$pid" 2>/dev/null || true; [ -z "${watcher:-}" ] || kill "$watcher" 2>/dev/null || true; exit 130' INT TERM HUP

# --- with --allow-github: the helper that sees the update check's short connections (see the head of this file) ---
# It runs as long as the app does (the script below ends the app or stops with exit 4), at most twice the probe's time
# and two minutes, and leaves its verdict in watcher.txt.
watcher=
if [ -n "$allow_github" ]; then
  python3 -I - "$(cd "$(dirname "$0")" && pwd)" "$pid" "$((2 * seconds + 120))" "$logdir" <<'PY' &
import ipaddress, os, socket, subprocess, sys, threading, time
tools, root, limit, logdir = sys.argv[1], int(sys.argv[2]), float(sys.argv[3]), sys.argv[4]
sys.path.insert(0, tools)
from net_probe_linux import github_ranges, resolve   # the same allowed peers as on Linux

started = set()
lookup = threading.Thread(target=lambda: started.update(resolve()), daemon=True)   # GitHub's addresses at the start
lookup.start()


def alive(pid):
    try:
        os.kill(pid, 0)
        return True
    except ProcessLookupError:
        return False
    except PermissionError:
        return True


def tree(pid):
    """pid and all its descendants, from ps."""
    children = {}
    for line in subprocess.run(["ps", "-axo", "pid=,ppid="], capture_output=True, text=True).stdout.splitlines():
        parts = line.split()
        if len(parts) == 2:
            children.setdefault(int(parts[1]), []).append(int(parts[0]))
    found, todo = [pid], [pid]
    while todo:
        for child in children.get(todo.pop(), []):
            found.append(child)
            todo.append(child)
    return found


def parse(peer):
    """"1.2.3.4:443" or "[2606:50c0::1]:443" as (address, port)."""
    if peer.startswith("["):
        host, port = peer[1:].split("]:", 1)
    else:
        host, port = peer.rsplit(":", 1)
    address = ipaddress.ip_address(host)
    if address.version == 6 and address.ipv4_mapped:
        address = address.ipv4_mapped
    return address, int(port) if port.isdigit() else 0


connected = {}   # (pid, fd, peer) -> (time, process, protocol)
waiting = {}     # (pid, fd) -> (time, process, protocol, name): a socket without a peer, so far


def poll(pids):
    out = subprocess.run(["lsof", "-nP", "-i", "-a", "-p", ",".join(map(str, pids)), "-F", "pcfPn"],
                         capture_output=True, text=True).stdout
    pid = command = fd = protocol = None
    for line in out.splitlines():
        if not line:
            continue
        field, value = line[0], line[1:]
        if field == "p":
            pid = value
        elif field == "c":
            command = value
        elif field == "f":
            fd = value
        elif field == "P":
            protocol = value
        elif field == "n":
            when, who = time.strftime("%H:%M:%S"), f"{command}[{pid}]"
            if "->" in value:
                connected.setdefault((pid, fd, value.split("->", 1)[1]), (when, who, protocol))
            else:   # listening, or caught between socket() and connect(): judged at the end
                waiting.setdefault((pid, fd), (when, who, protocol, value))


# --- positive probe: a connection of this helper's own must be seen and read the same way ---
listener = socket.socket()
listener.bind(("127.0.0.1", 0))
listener.listen()
client = socket.create_connection(listener.getsockname())
own, port = str(os.getpid()), listener.getsockname()[1]
poll([os.getpid()])
seen = [peer for (p, fd, peer) in connected if p == own]
ok = any(parse(peer) == (ipaddress.ip_address("127.0.0.1"), port) for peer in seen)
client.close()
listener.close()
connected.clear()
waiting.clear()
if not ok:
    with open(os.path.join(logdir, "watcher.txt"), "w") as f:
        f.write(f"positive probe failed: lsof showed no connection to 127.0.0.1:{port} of this helper ({seen})\n")
    sys.exit(3)

pids, next_tree, polls = [root], 0.0, 0
begin = time.monotonic()
end = begin + limit
while time.monotonic() < end and alive(root):
    now = time.monotonic()
    if now >= next_tree:
        pids = tree(root)
        next_tree = now + 0.1
    polls += 1
    poll(pids)
    time.sleep(0.02)
took = max(time.monotonic() - begin, 0.001)

notes = []
ranges = github_ranges(notes)
lookup.join(30)
if lookup.is_alive():
    notes.append("the name lookup at the start had not finished")
addresses = set(started) | resolve()   # and at the end: GitHub hands out changing addresses
with open(os.path.join(logdir, "allowed.txt"), "w") as f:
    f.writelines(f"{r}\n" for r in ranges)
    f.writelines(f"{a}\n" for a in sorted(addresses))
unused, lines = 0, []
for (pid, fd, peer), (when, who, protocol) in connected.items():
    address, port = parse(peer)
    if address.is_loopback and port == 53:
        verdict = "allowed (DNS)"
    elif str(address) in addresses or any(address in r for r in ranges if r.version == address.version):
        verdict = "allowed (GitHub)"
    else:
        verdict = "outside"
    lines.append((when, f"{when} {who} {protocol} {peer} {verdict}\n", verdict))
for (pid, fd), (when, who, protocol, name) in waiting.items():
    if any(p == pid and f == fd for (p, f, _) in connected):
        continue   # it connected later: judged by its peer above
    if name == "*:*":
        # Made but never given an address or a port, so nothing went through it (Unity's Mono makes one before the update
        # check's first connection). Listed, not counted: on Linux such a socket isn't even in /proc/net/tcp.
        unused += 1
        lines.append((when, f"{when} {who} {protocol} {name} unused\n", "allowed"))
        continue
    # It has a port but no peer: a listener or a bound socket, which the app has no business with.
    lines.append((when, f"{when} {who} {protocol} {name} not connected\n", "not connected"))
lines.sort()
outside = sum(1 for _, _, verdict in lines if not verdict.startswith("allowed"))
with open(os.path.join(logdir, "connections.txt"), "w") as f:
    f.writelines(line for _, line, _ in lines)
with open(os.path.join(logdir, "watcher.txt"), "w") as f:
    f.write(f"watcher positive probe ok, polls {polls} ({polls / took:.0f} a second), sockets {len(lines)} "
            f"outside {outside} unused {unused}, allowed {len(ranges)} ranges {len(addresses)} addresses"
            + "".join(f"; {n}" for n in notes) + "\n")
sys.exit(1 if outside else 0)
PY
  watcher=$!
fi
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
summary="pid $pid start $start end $end exit $rc polls $asked with-socket $with_socket child-hits $child_hits${gone_early:+ gone-early after $gone_early s}"
watched=0
if [ -n "$watcher" ]; then
  wait "$watcher" || watched=$?
  summary="$summary; $(cat "$logdir/watcher.txt" 2>/dev/null || echo "no verdict from the watcher (exit $watched)")"
fi
echo "$summary" | tee -a "$polls" >"$logdir/summary.txt"
cat "$logdir/summary.txt"
[ "$rc" != running ] || exit 4
if [ -n "$watcher" ]; then
  # GitHub's sockets are allowed here, so the polls' count doesn't decide; the watcher's verdict does.
  [ "$watched" -ne 3 ] || exit 3
  [ "$watched" -eq 0 ] || exit 1
  [ -z "$gone_early" ] || exit 6
  exit 0
fi
[ "$with_socket" -eq 0 ] || exit 1
exit 0
