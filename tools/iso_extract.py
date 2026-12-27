#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""Minimal ISO 9660 extractor (primary volume descriptor only, stdlib only).

usage: iso_extract.py IMAGE OUTDIR [--list]
Keeps original timestamps. Strips ';1' version suffixes.
OUTDIR has to be new or empty: nothing that is there is overwritten. Stops with exit 1
at a name that would lead out of OUTDIR, at two entries of one name, at files in several
pieces and at an image that ends early; Macintosh resource forks (associated files) are
named and left out.
"""
import os, struct, sys, datetime

SECTOR = 2048


def read_dir(f, lba, size):
    f.seek(lba * SECTOR)
    data = f.read(size)
    if len(data) < size:
        raise IOError('the image ends inside a directory')
    pos = 0
    while pos < len(data):
        ln = data[pos]
        if ln == 0:  # pad to next sector
            pos = (pos // SECTOR + 1) * SECTOR
            continue
        rec = data[pos:pos + ln]
        ext = struct.unpack_from('<I', rec, 2)[0]
        dlen = struct.unpack_from('<I', rec, 10)[0]
        y, mo, d, h, mi, s = rec[18:24]
        flags = rec[25]
        nlen = rec[32]
        name = rec[33:33 + nlen]
        pos += ln
        if name in (b'\x00', b'\x01'):
            continue
        name = name.decode('ascii', 'replace').split(';')[0].rstrip('.')
        if name in ('', '.', '..') or any(c in name for c in '/\\\0'):
            raise IOError(f'a name that leads elsewhere: {name!r}')
        if flags & 4:
            print(f'left out, an associated file: {name}', file=sys.stderr)
            continue
        try:
            ts = datetime.datetime(1900 + y, mo, d, h, mi, s).timestamp()
        except ValueError:
            ts = None
        # more extents, an extended attribute record or interleaving: the content isn't one plain run
        yield name, ext, dlen, bool(flags & 2), ts, bool(flags & 0x80 or rec[1] or rec[26] or rec[27])


def walk(f, lba, size, rel, out, listing):
    for name, ext, dlen, isdir, ts, pieces in read_dir(f, lba, size):
        path = os.path.join(rel, name)
        if pieces and not listing:
            raise IOError(f'{path} lies on the image in several pieces, which this tool can not read')
        if isdir:
            if listing:
                print(f'{"<dir>":>12}  {path}/')
            else:
                os.mkdir(os.path.join(out, path))
            walk(f, ext, dlen, path, out, listing)
            continue
        if listing:
            print(f'{dlen:12d}  {path}')
            continue
        dst = os.path.join(out, path)
        f.seek(ext * SECTOR)
        left = dlen
        with open(dst, 'xb') as o:      # x: two entries of one name don't overwrite each other
            while left:
                chunk = f.read(min(left, 1 << 20))
                if not chunk:
                    raise IOError(f'short read in {path}')
                o.write(chunk)
                left -= len(chunk)
        if ts:
            os.utime(dst, (ts, ts))


def main():
    a = sys.argv[1:]
    listing = '--list' in a
    a = [x for x in a if x != '--list']
    if len(a) != 2:
        sys.exit(__doc__)
    img, out = a
    with open(img, 'rb') as f:
        f.seek(16 * SECTOR)
        pvd = f.read(SECTOR)
        if pvd[1:6] != b'CD001' or pvd[0] != 1:
            sys.exit('not an ISO 9660 primary volume descriptor')
        print('volume:', pvd[40:72].decode('ascii', 'replace').strip())
        root = pvd[156:156 + 34]
        lba = struct.unpack_from('<I', root, 2)[0]
        size = struct.unpack_from('<I', root, 10)[0]
        if not listing:
            os.makedirs(out, exist_ok=True)
            if os.listdir(out):
                sys.exit(f'{out} is not empty; give a new folder')
        walk(f, lba, size, '', out, listing)


if __name__ == '__main__':
    try:
        main()
    except OSError as e:
        sys.exit(f'error, the extracted files are not complete: {e}')
