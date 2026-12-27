#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""Checks which network connections a Linux player build opens (the Linux counterpart of tools/net_probe.sh).

Usage: tools/net_probe_linux.py [--allow-github] <executable or AppImage> <seconds> <log folder> [app args...]
  e.g. xvfb-run -a tools/net_probe_linux.py --allow-github ~/Apps/DreamForge.AppImage 30 ~/netprobe

Starts the app muted and throttled (nice 15) with Steam off (DREAMFORGE_STEAM=0, DREAMFORGE_STEAM_APPID removed), without
adding -game, so the game list opens and an installed release build checks for updates. It needs a display: run it
under xvfb-run, or in a desktop session. Every 5 ms it reads the sockets of the app and its child processes straight
from /proc (the open files of each process, /proc/net/tcp, tcp6, udp, udp6), so connections of a few milliseconds are
seen too; polling `ss` from a shell missed the update check's short connections (thor, 21.12.2026). Unix sockets (the
display, name lookups through the system's resolver) are not network connections and are left out.

Without --allow-github every TCP or UDP socket counts, as on macOS: a build without the update check (a plain build, a
release build that Velopack didn't install, or any build started with -game) has to show none. With --allow-github TCP to
port 443 is allowed: to GitHub's address ranges as https://api.github.com/meta lists them (api, web, git, pages, packages;
GitHub's download hosts lie in pages' range) and to the addresses api.github.com, github.com,
objects.githubusercontent.com and release-assets.githubusercontent.com resolve to, both looked up at the start and at the
end; and DNS on a loopback address (port 53). GitHub hands out changing addresses, so a name lookup of its own alone gave
false alarms. An address is all the probe sees: another call of the app to GitHub looks the same as the update check, so
read sockets.txt.

Writes into the log folder: player.log (-logFile), sockets.txt (every socket seen: time, process, protocol, peer),
allowed.txt (ranges and addresses), summary.txt.
Exit code: 0 no socket (or, with --allow-github, none outside the allowed ones), 1 a socket outside them, 2 bad
arguments, 3 the positive probe failed (a socket of this script's own isn't seen), 4 the app was still running 10 s
after SIGTERM and was killed, 5 the app ended before the time was up, 6 the open files or socket tables of one of its
processes can't be read (both prove nothing). A socket outside goes before 5 and 6.
"without entry" in summary.txt counts sockets that were never in the four tables: Unix sockets, unused ones, and any that
closed between the two looks at /proc.
"""
import collections
import ipaddress
import json
import os
import signal
import socket
import subprocess
import sys
import time
import urllib.request

HOSTS = ["api.github.com", "github.com", "objects.githubusercontent.com", "release-assets.githubusercontent.com"]
META_KEYS = ["api", "web", "git", "pages", "packages"]
TABLES = ["tcp", "tcp6", "udp", "udp6"]
unreadable = collections.Counter()      # what the system refused to show, how often: then an empty result proves nothing


def usage():
    print(__doc__.split("\n\n")[1], file=sys.stderr)
    sys.exit(2)


def resolve():
    found = set()
    for host in HOSTS:
        try:
            for info in socket.getaddrinfo(host, 443, proto=socket.IPPROTO_TCP):
                found.add(info[4][0])
        except OSError:
            pass   # no network: the name adds nothing
    return found


def github_ranges(notes):
    try:
        with urllib.request.urlopen("https://api.github.com/meta", timeout=20) as answer:
            meta = json.load(answer)
        return [ipaddress.ip_network(c) for k in META_KEYS for c in meta.get(k, [])]
    except Exception as e:   # noqa: BLE001 - the probe goes on with the name lookups alone
        notes.append(f"GitHub's address ranges can't be read: {e}")
        return []


def allowed_github(protocol, address, port, ranges, addresses):
    """Whether a peer can be the update check's: TCP, port 443, one of GitHub's addresses."""
    return (protocol.lower().startswith("tcp") and port == 443
            and (str(address) in addresses or any(address in r for r in ranges if r.version == address.version)))


def refused(e, pid, what):
    """Keeps a refusal. A process or a file that is gone (it ended, or there is no IPv6) is none, nor is one that has ended
    and waits for its parent: the system shows its open files to root only."""
    if isinstance(e, PermissionError):
        try:
            with open(f"/proc/{pid}/stat") as f:
                if f.read().rsplit(")", 1)[1].split()[0] not in "ZX":
                    unreadable[f"{comm(pid)}[{pid}] {what}"] += 1
        except (OSError, IndexError):
            pass


def peer(hex_addr):
    """An address:port from /proc/net (little-endian words) as (ip, port)."""
    addr, port = hex_addr.split(":")
    raw = bytes.fromhex(addr)
    words = b"".join(raw[i:i + 4][::-1] for i in range(0, len(raw), 4))
    ip = ipaddress.ip_address(words)
    if ip.version == 6 and ip.ipv4_mapped:
        ip = ip.ipv4_mapped
    return str(ip), int(port, 16)


def tables(pid):
    """inode -> (protocol, peer ip, peer port), from the network namespace of process pid."""
    sockets = {}
    for name in TABLES:
        try:
            with open(f"/proc/{pid}/net/{name}") as f:
                next(f)
                for line in f:
                    parts = line.split()
                    ip, port = peer(parts[2])
                    sockets[parts[9]] = (name, ip, port)
        except (OSError, StopIteration) as e:
            refused(e, pid, f"net/{name}")
    return sockets


def socket_inodes(pid):
    inodes, denied = set(), None
    try:
        for fd in os.listdir(f"/proc/{pid}/fd"):
            try:
                target = os.readlink(f"/proc/{pid}/fd/{fd}")
            except OSError as e:
                denied = e if isinstance(e, PermissionError) else denied
                continue
            if target.startswith("socket:["):
                inodes.add(target[8:-1])
    except OSError as e:
        denied = e
    refused(denied, pid, "fd")
    return inodes


def tree(root):
    """root and all its descendants, from /proc/*/stat."""
    children = {}
    for entry in os.listdir("/proc"):
        if not entry.isdigit():
            continue
        try:
            with open(f"/proc/{entry}/stat") as f:
                ppid = int(f.read().rsplit(")", 1)[1].split()[1])
        except (OSError, ValueError, IndexError):
            continue
        children.setdefault(ppid, []).append(int(entry))
    found, todo = [root], [root]
    while todo:
        for child in children.get(todo.pop(), []):
            found.append(child)
            todo.append(child)
    return found


def comm(pid):
    try:
        with open(f"/proc/{pid}/comm") as f:
            return f.read().strip()
    except OSError:
        return "?"


def main():
    args = sys.argv[1:]
    allow_github = bool(args) and args[0] == "--allow-github"
    if allow_github:
        args = args[1:]
    if len(args) < 3 or not args[1].isdigit() or int(args[1]) <= 0:
        usage()
    exe, seconds, logdir, app_args = args[0], int(args[1]), args[2], args[3:]
    if not (os.path.isfile(exe) and os.access(exe, os.X_OK)):
        print(f"not an executable: {exe}", file=sys.stderr)
        sys.exit(2)
    os.makedirs(logdir, exist_ok=True)
    logdir = os.path.abspath(logdir)
    notes = []

    ranges, addresses = [], set()
    if allow_github:
        ranges = github_ranges(notes)
        addresses = resolve()

    # Positive probe: a listening socket of this script must be seen the same way.
    probe = socket.socket()
    probe.bind(("127.0.0.1", 0))
    probe.listen()
    own = os.getpid()
    seen = tables(own)
    if not any(i in seen for i in socket_inodes(own)):
        print("positive probe failed: this script's own socket isn't seen in /proc", file=sys.stderr)
        sys.exit(3)
    probe.close()
    unreadable.clear()

    env = dict(os.environ, DREAMFORGE_STEAM="0")
    env.pop("DREAMFORGE_STEAM_APPID", None)
    app = subprocess.Popen([exe, *app_args, "-mute", "-logFile", os.path.join(logdir, "player.log")], env=env,
                           stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                           preexec_fn=lambda: os.nice(15))
    start = time.strftime("%H:%M:%S")
    known = {}       # inode -> (time, process, protocol, ip, port) or None while not in the tables
    pids, polls, gone_early = [app.pid], 0, None
    end_at = time.monotonic() + seconds
    next_tree = 0.0
    try:
        while time.monotonic() < end_at:
            if app.poll() is not None:
                gone_early = polls
                break
            now = time.monotonic()
            if now >= next_tree:
                pids = tree(app.pid)
                next_tree = now + 0.1
            polls += 1
            fresh = []
            for pid in pids:
                for inode in socket_inodes(pid):
                    # again as long as it has no peer: it may have been caught before its connect()
                    if known.get(inode) is None or ipaddress.ip_address(known[inode][3]).is_unspecified:
                        fresh.append((inode, pid))
            if fresh:
                table = tables(app.pid)
                for inode, pid in fresh:
                    if inode in table:
                        protocol, ip, port = table[inode]
                        first = known.get(inode)
                        known[inode] = (first[0] if first else time.strftime("%H:%M:%S"), f"{comm(pid)}[{pid}]", protocol, ip, port)
                    else:
                        known.setdefault(inode, None)   # a unix socket, or closed already
            time.sleep(0.005)
    finally:
        if allow_github:
            addresses |= resolve()
        if app.poll() is None:
            # The AppImage's runtime passes the signal on to the program, as a desktop's quit would.
            app.send_signal(signal.SIGTERM)
        try:
            rc = app.wait(timeout=10)
        except subprocess.TimeoutExpired:
            rc = None

    with open(os.path.join(logdir, "allowed.txt"), "w") as f:
        f.writelines(f"{r}\n" for r in ranges)
        f.writelines(f"{a}\n" for a in sorted(addresses))
    outside, lines = 0, []
    for entry in sorted(e for e in known.values() if e is not None):
        when, who, protocol, ip, port = entry
        address = ipaddress.ip_address(ip)
        if address.is_unspecified:
            verdict = "not connected"   # a listening or unconnected socket: the app has no business with one either
        elif not allow_github:
            verdict = "socket"
        elif address.is_loopback and port == 53:
            verdict = "allowed (DNS)"
        elif allowed_github(protocol, address, port, ranges, addresses):
            verdict = "allowed (GitHub)"
        else:
            verdict = "outside"
        if not verdict.startswith("allowed"):
            outside += 1
        lines.append(f"{when} {who} {protocol} {ip}:{port} {verdict}\n")
    with open(os.path.join(logdir, "sockets.txt"), "w") as f:
        f.writelines(lines)

    denied = sorted(what for what, n in unreadable.items() if n > 1)     # once: caught while it ended
    summary = (f"pid {app.pid} start {start} end {time.strftime('%H:%M:%S')} exit {rc if rc is not None else 'running'} "
               f"polls {polls} sockets {len(lines)} outside {outside} without entry {sum(e is None for e in known.values())}"
               + (f" gone-early after poll {gone_early}" if gone_early is not None else "")
               + (f" allowed {len(ranges)} ranges {len(addresses)} addresses" if allow_github else "")
               + "".join(f"; {n}" for n in notes)
               + (f"; not readable: {', '.join(denied)}" if denied else ""))
    with open(os.path.join(logdir, "summary.txt"), "w") as f:
        f.write(summary + "\n")
    print(summary)
    if rc is None:
        app.kill()
        sys.exit(4)
    if outside:
        sys.exit(1)
    if gone_early is not None:
        sys.exit(5)
    if denied:
        sys.exit(6)
    sys.exit(0)


if __name__ == "__main__":
    main()
