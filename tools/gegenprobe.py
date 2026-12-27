#!/usr/bin/env python3
"""Counter-check: break the code on purpose and see whether the tests go red.

Each probe replaces one piece of text in FILE (it must occur exactly once), runs the tests that
FILTER selects and puts FILE back byte for byte from a copy this tool takes first, never through
git: uncommitted changes in FILE survive. Several probes run one after another, each on the file
as it was. Before the first probe the tests run once on the unchanged file and must pass;
otherwise a red probe would prove nothing.

    python3 -I tools/gegenprobe.py \\
        Unity_DF_Alternative/Assets/DreamForge/Simulation/Screens/FilmPlayer.cs \\
        --filter "FullyQualifiedName~FilmPlayerTests" \\
        --swap 'Math.Max(1, file.TicksPerFrame)' 'file.TicksPerFrame' \\
        --swap 'e.Second + 1' 'e.Second'

OLD and NEW are taken literally; for line breaks use the shell's $'...\\n...' quoting.
The tests run through tools/dotnet_lock.sh, throttled (taskpolicy -b where there is one,
nice -n 15, -m:1). A run that takes longer than --timeout seconds is stopped and counts as hung.

Results per probe:
  red          a test failed: the tests hold this piece of code (failed tests listed)
  GREEN        every selected test ran and passed: the tests don't hold this piece of code
  SKIPPED      no test failed, but some did not run (ignored, inconclusive): no evidence, narrow --filter
  NO BUILD     the probe doesn't compile: no evidence, write a probe that does
  HUNG / FAILED  no result: no evidence

FILE is put back after each probe, on errors and on Ctrl+C, SIGTERM or SIGHUP. The copy also
lies on disk (its path is printed); after a kill -9 the next call refuses to start until the
copy has been put back by hand.

Exit codes:
  0  every probe red
  1  at least one probe green, skipped, not compiling, hung or failed
  2  usage error, OLD not found exactly once, the baseline isn't green, or a copy from an
     earlier run is still there
"""
import argparse
import hashlib
import os
import platform
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LOCK = ROOT / "tools" / "dotnet_lock.sh"
TRX = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"


class Stop(Exception):
    """A signal arrived: stop the run, put the file back, exit."""

    def __init__(self, signum):
        super().__init__(signal.Signals(signum).name)
        self.code = 128 + signum


def on_signal(signum, _frame):
    raise Stop(signum)


def run_tests(args, results):
    """Runs the filtered tests once. Returns (status, detail lines)."""
    trx = Path(results) / "run.trx"
    if trx.exists():
        trx.unlink()
    cmd = [str(LOCK)]
    if platform.system() == "Darwin" and shutil.which("taskpolicy"):
        cmd += ["taskpolicy", "-b"]
    cmd += ["nice", "-n", "15", "dotnet", "test", args.project, "-m:1", "--nologo",
            "--filter", args.filter, "--logger", "trx;LogFileName=run.trx", "--results-directory", results]
    env = dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en")
    proc = subprocess.Popen(cmd, cwd=ROOT, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                            text=True, start_new_session=True)
    try:
        out, _ = proc.communicate(timeout=args.timeout)
    except subprocess.TimeoutExpired:
        stop_group(proc)
        return "HUNG", [f"no result after {args.timeout} s, stopped"]
    except BaseException:
        stop_group(proc)
        raise
    if not trx.exists():
        errors = sorted({e.strip() for e in re.findall(r"error CS\d+: [^\r\n\[]*", out)})
        if errors:
            return "NO BUILD", errors[:5]
        return "FAILED", ["no test result; last output:"] + out.strip().splitlines()[-8:]
    root = ET.parse(trx).getroot()
    failed, passed, skipped = [], 0, []
    for r in root.iter(TRX + "UnitTestResult"):
        outcome = r.get("outcome")
        if outcome == "Passed":
            passed += 1
        elif outcome == "Failed":
            msg = r.find(f"{TRX}Output/{TRX}ErrorInfo/{TRX}Message")
            first = "".join((msg.text or "").strip().splitlines()[:1]) if msg is not None else ""
            failed.append(f"{r.get('testName')}: {first}")
        else:
            skipped.append(f"{outcome}: {r.get('testName')}")
    if failed:
        return "red", failed
    if proc.returncode:   # with no test failed: the run broke off
        return "FAILED", [f"dotnet test ended with {proc.returncode} after {passed} passed tests; last output:"] + out.strip().splitlines()[-8:]
    if skipped:
        return "SKIPPED", [f"{len(skipped)} tests did not run, {passed} passed"] + skipped[:5]
    if passed == 0:
        return "FAILED", ["the filter selects no test that runs"]
    return "GREEN", [f"{passed} tests passed"]


def stop_group(proc):
    """Stops the test run and everything it started; the lock script frees the lock on SIGTERM."""
    try:
        os.killpg(proc.pid, signal.SIGTERM)
        proc.wait(timeout=30)
    except subprocess.TimeoutExpired:
        os.killpg(proc.pid, signal.SIGKILL)
        proc.wait()
        print(f"  killed hard; if the lock stays: rmdir \"{tempfile.gettempdir()}/dreamforge-dotnet.lock\"",
              file=sys.stderr)
    except ProcessLookupError:
        pass


def put_back(path, original):
    if path.read_bytes() != original:
        path.write_bytes(original)
    if path.read_bytes() != original:
        raise SystemExit(f"could not put {path} back; the copy stays")


def hold_signals():
    """While the file goes back, a second Ctrl+C must not cut the write short."""
    for s in (signal.SIGINT, signal.SIGTERM, signal.SIGHUP):
        signal.signal(s, signal.SIG_IGN)


def main():
    p = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    p.add_argument("file", help="the file to break, relative to the repository root or absolute")
    p.add_argument("--filter", required=True, help="dotnet test --filter expression, e.g. FullyQualifiedName~FilmPlayerTests")
    p.add_argument("--swap", nargs=2, action="append", required=True, metavar=("OLD", "NEW"),
                   help="one probe: replace OLD (exactly once in FILE) by NEW; repeat for more probes")
    p.add_argument("--project", default="dotnet/DreamForge.Tests", help="test project (default: %(default)s)")
    p.add_argument("--timeout", type=int, default=900, help="seconds per test run before it counts as hung (default: %(default)s)")
    p.add_argument("--no-baseline", action="store_true", help="skip the run on the unchanged file")
    args = p.parse_args()

    path = Path(args.file)
    path = (path if path.is_absolute() else ROOT / path).resolve()
    if not path.is_file():
        p.error(f"no such file: {path}")
    original = path.read_bytes()
    for i, (old, _new) in enumerate(args.swap, 1):
        n = original.count(old.encode())
        if n != 1:
            print(f"probe {i}: OLD found {n} times, needs exactly once: {old!r}", file=sys.stderr)
            return 2

    copies = Path(tempfile.gettempdir()) / "gegenprobe"
    copies.mkdir(exist_ok=True)
    copy = copies / (hashlib.sha1(str(path).encode()).hexdigest()[:12] + "-" + path.name)
    if copy.exists():
        print(f"a copy of {path} from an earlier run is still there: {copy}\n"
              f"compare, put it back if it is the right one (cp \"{copy}\" \"{path}\"), then remove it",
              file=sys.stderr)
        return 2
    copy.write_bytes(original)
    print(f"copy of {path.name}: {copy}")

    for s in (signal.SIGINT, signal.SIGTERM, signal.SIGHUP):
        signal.signal(s, on_signal)
    verdicts = []
    try:
        with tempfile.TemporaryDirectory(prefix="gegenprobe-") as results:
            if not args.no_baseline:
                print("baseline (unchanged file) ...", flush=True)
                status, detail = run_tests(args, results)
                if status != "GREEN":
                    print(f"baseline is {status}, not green: no probe proves anything", file=sys.stderr)
                    for line in detail:
                        print(f"  {line}", file=sys.stderr)
                    return 2
                print(f"  {detail[0]}")
            for i, (old, new) in enumerate(args.swap, 1):
                path.write_bytes(original.replace(old.encode(), new.encode(), 1))
                try:
                    print(f"probe {i}: {old!r} -> {new!r}", flush=True)
                    status, detail = run_tests(args, results)
                finally:
                    put_back(path, original)
                note = {"red": "red as expected", "GREEN": "GREEN: the tests don't hold this",
                        "NO BUILD": "NO BUILD: doesn't compile, no evidence"}.get(status, f"{status}: no evidence")
                print(f"  {note}")
                for line in detail:
                    print(f"    {line}")
                verdicts.append(status)
    except Stop as stop:
        hold_signals()
        put_back(path, original)
        copy.unlink()
        print(f"stopped by {stop}; {path.name} put back", file=sys.stderr)
        return stop.code
    finally:
        hold_signals()
        if path.read_bytes() == original:
            copy.unlink(missing_ok=True)
        else:
            put_back(path, original)
            copy.unlink(missing_ok=True)
    print(f"{path.name} put back unchanged; {verdicts.count('red')} of {len(verdicts)} probes red")
    return 0 if all(v == "red" for v in verdicts) else 1


if __name__ == "__main__":
    sys.exit(main())
