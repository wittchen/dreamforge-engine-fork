#!/usr/bin/env python3
"""Resolve the conflict blocks of a text file word by word (3-way merge per block).

Meant for files where a whole paragraph stands on one line (docs/architecture.md): when two
branches change different words of the same paragraph, git reports the whole line as a conflict.

The blocks must carry the base (diff3 style). Rewrite them that way first; this discards
hand edits in that file:

    git checkout --conflict=diff3 -- docs/architecture.md
    python3 -I tools/word_merge.py docs/architecture.md

Exit codes:
  0  every block merged, file written
  1  the same word changed on both sides in at least one block: file left untouched,
     the blocks are listed by line; resolve them by hand
  2  usage or format error (no base section, unbalanced markers): file left untouched
"""
import os
import re
import subprocess
import sys
import tempfile


MARKER = re.compile(r"^(<{7}|\|{7}|={7}|>{7})(?: |\r?\n|$)")


def encode(text):
    """One token per line: each word, each space and each line break, escaped so the lines join back exactly."""
    toks = re.findall(r"[^ \n]+|[ \n]", text)
    return "".join(t.replace("\\", "\\\\").replace("\n", "\\n") + "\n" for t in toks)


def decode(lines):
    return "".join(re.sub(r"\\(.)", lambda m: "\n" if m.group(1) == "n" else m.group(1), l)
                   for l in lines.split("\n")[:-1])


def merge_block(ours, base, theirs):
    """Word-level `git merge-file` of one block; None if the same word changed on both sides."""
    with tempfile.TemporaryDirectory() as d:
        paths = []
        for name, text in (("ours", ours), ("base", base), ("theirs", theirs)):
            path = os.path.join(d, name)
            with open(path, "w", encoding="utf-8", newline="") as f:
                f.write(encode(text))
            paths.append(path)
        r = subprocess.run(["git", "merge-file", "-p", *paths], capture_output=True)
    # Decoded here, not by subprocess: that would turn "\r\n" into "\n".
    if r.returncode < 0 or r.returncode > 127:
        raise SystemExit("git merge-file failed: " + r.stderr.decode("utf-8", "replace").strip())
    return None if r.returncode else decode(r.stdout.decode("utf-8"))


def parse(lines):
    """Plain lines as strings, conflict blocks as (start line, ours, base, theirs). ValueError on bad markers."""
    out, block, part, start = [], None, None, 0
    for n, line in enumerate(lines, 1):
        m = MARKER.match(line)
        kind = m.group(1)[0] if m else None
        if block is None:
            if kind == "<":
                block, part, start = {"o": [], "b": [], "t": []}, "o", n
            elif kind in ("|", ">"):
                raise ValueError("line %d: marker outside a conflict block" % n)
            else:
                out.append(line)
        elif kind == "|" and part == "o":
            part = "b"
        elif kind == "=" and part == "b":
            part = "t"
        elif kind == "=" and part == "o":
            raise ValueError("line %d: block without base; run git checkout --conflict=diff3 -- <file>" % start)
        elif kind == ">" and part == "t":
            out.append((start, "".join(block["o"]), "".join(block["b"]), "".join(block["t"])))
            block = None
        elif kind is not None:
            raise ValueError("line %d: unexpected marker in the block from line %d" % (n, start))
        else:
            block[part].append(line)
    if block is not None:
        raise ValueError("line %d: conflict block not closed" % start)
    return out


def main(argv):
    if len(argv) != 1:
        print(__doc__, file=sys.stderr)
        return 2
    path = argv[0]
    with open(path, encoding="utf-8", newline="") as f:
        lines = f.read().splitlines(keepends=True)
    try:
        items = parse(lines)
    except ValueError as e:
        print("%s: %s; file left untouched" % (path, e), file=sys.stderr)
        return 2
    blocks = [i for i in items if not isinstance(i, str)]
    if not blocks:
        print("%s: no conflict blocks" % path)
        return 0
    result, conflicts = [], []
    for item in items:
        if isinstance(item, str):
            result.append(item)
            continue
        start, ours, base, theirs = item
        merged = merge_block(ours, base, theirs)
        if merged is None:
            conflicts.append("%s:%d: same word changed on both sides: %s" % (path, start, ours[:60].rstrip()))
        else:
            result.append(merged)
    if conflicts:
        print("\n".join(conflicts), file=sys.stderr)
        print("%d of %d blocks in conflict; file left untouched, resolve them by hand" % (len(conflicts), len(blocks)),
              file=sys.stderr)
        return 1
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write("".join(result))
    print("%s: %d blocks merged" % (path, len(blocks)))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
