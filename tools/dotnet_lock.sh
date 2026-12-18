#!/bin/bash
# Runs one command while holding a lock that all checkouts on this computer share (main checkout,
# worktrees, exports), so that dotnet builds and test runs go one after another.
# Usage: tools/dotnet_lock.sh <command> [args...]   e.g. tools/dotnet_lock.sh dotnet test -m:1 dotnet/DreamForge.Tests
# Waits while another call holds the lock, frees it when the command ends or is interrupted (Ctrl+C, kill;
# a kill of this script alone frees it once the command has finished) and exits with the command's exit code.
# After a hard kill (kill -9) or a crash, remove the lock by hand:
# rmdir "${TMPDIR:-/tmp}/dreamforge-dotnet.lock"
[ $# -gt 0 ] || { echo "usage: $0 <command> [args...]" >&2; exit 2; }
lock="${TMPDIR:-/tmp}"
lock="${lock%/}/dreamforge-dotnet.lock"
if ! mkdir "$lock" 2>/dev/null; then
  echo "waiting for $lock" >&2
  until mkdir "$lock" 2>/dev/null; do sleep 5; done
fi
trap 'rmdir "$lock"' EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
trap 'exit 129' HUP
"$@"
