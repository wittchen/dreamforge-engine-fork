#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""Redraw the engine's exported HD originals on a finer pixel grid with local AI models, keeping transparency.

Reads every <HD folder>/originals/RES<n>/*.png (written by the engine's "Export ALL ..." actions, see
docs/hd-textures.md) and writes <HD folder>/RES<n>/<same name>.png, the override files the engine reads.

usage: hd_upscale.py HD_FOLDER --models DIR [--game KEY] [--neighbours FILE] [--heads FILE]
                     [--force] [--smooth] [--workers N]
  HD_FOLDER     the folder holding originals/ (e.g. D:\\Games\\menzo_hd)
  --models      folder with the model files (not part of this repository; see docs/hd-textures.md)
  --game        strahd, menzo or prophet: which RES2 entries are figures (default: from the folder's name)
  --neighbours  which RES4 pictures meet in the game, one line "entry left right above below" each, tab-separated,
                "-" for none (default: originals/RES4/neighbours.txt, which the export of every level writes; without it
                the halves of a wall face as "all textures.txt" pairs them)
  --heads       parts of pictures to be drawn by EPX instead of a model, for faces of a few pixels: one line
                "RES3/12.png left top right bottom" each, in the original's pixels, or "RES3/12.png whole"
  --smooth      write the models' smooth 4x pictures instead of going back to a pixel grid
  --workers     processes that go back to the pixel grid beside the GPU (default 6)
  --force       redo files whose output already exists (default: skip them, so runs are resumable)

NOT standard library only, unlike the other tools: needs PyTorch with GPU support, spandrel, numpy and
Pillow (pip install torch spandrel numpy pillow; pick the torch build for your GPU). Runs with the CUDA build
on an NVIDIA GPU and with the ROCm build, which keeps the torch.cuda interface, on an AMD GPU.

Per picture:
  1. Surroundings: walls, floors and ceilings are enlarged with 16 pixels of what lies beside them in the game (the
     other half of the face, the next wall; a tile beside itself), the compass band as the ring it is, the 8 pixels
     wide cloud tiles in rows of changing order. Nothing of that is kept; it only makes the edges meet.
  2. Transparent pixels' RGB := nearest opaque colour, so the model doesn't pull black into the edges.
  3. Colour: 1x clean-up model (takes the dither away), then a 4x model: Fatal Pixels for figures, items and
     cursors, PBRify for surfaces, portraits, screens and sky (KINDS).
  4. Alpha: the 4x model on the mask as grey, kept only within 2 output pixels of the original outline.
  5. Back to a pixel grid, 3x the original for RES4 and 2x for the rest: averaged, then the colours of each original
     pixel's block shifted towards that pixel's colour (wholly, or by half for surfaces and sky), then every pixel set to
     the nearest colour the original picture has (Oklab), alpha 0 or 255. An original pixel of
     which nothing is left comes back as it was. Except for surfaces and sky, places where the
     model strayed too far from the original are drawn by EPX, a rule that only copies original pixels. The places
     --heads names are drawn by EPX too; the cut runs where the two versions differ least, up to CUT pixels off the box.
  6. RGB under transparent pixels := nearest opaque colour, so smaller mip levels get no seams.
Speckled surfaces (grass, sand: RES4 pictures of dots without lines) skip all of this: a model makes worms and scratches
of the dots, so EPX draws them, at 2x. A picture that meets one that isn't speckled keeps the model.
Fonts are left out (the model invents detail and makes small text worse): every file a folder's manifest.txt marks
FLAGGED, and RES0 entries whose first picture is number 33 or later (letters from "!" on). Pictures with no opaque
pixel are left out too. Both are listed in HD_FOLDER/upscale_skipped.txt, written anew by each run.
Outputs are written as NAME.png.part and renamed, so an interrupted run never leaves a half-written file.
A file that fails is reported at the end and the run goes on; exit code 1 if any failed, 2 for wrong
arguments, 130 if the run was interrupted.
"""
import argparse, collections, concurrent.futures, glob, multiprocessing, os, random, re, sys, time, traceback

import numpy as np
from PIL import Image, ImageFilter

CLEANUP = '1x-DitherDeleterV3-Smooth.pth'
FATAL = '4x-Fatal-Pixels.pth'
PBRIFY = '4x-PBRify_UpscalerV4.pth'
# kind: (4x model, scale of the result, share of the way to the original pixel's colour, EPX where the model strays)
KINDS = {
    'surface': (PBRIFY, 3, .5, False),
    'sky': (PBRIFY, 2, .5, False),
    'screen': (PBRIFY, 2, 1, True),
    'figure': (FATAL, 2, 1, True),
}
SPECKLE_BACKGROUND = 17     # original pixels over which a surface's light and dark patches are taken out
STRAYED = .035      # mean Oklab distance over 3x3 original pixels from which EPX draws the place
PAD = 16            # original pixels of surroundings
CUT = 3             # original pixels the cut around a head may leave its box
CLOUD_ROWS = 4      # in how many different orders cloud tiles are enlarged
# RES2 entries that show a body: the paperdolls
BODIES = {'strahd': range(5, 9), 'menzo': range(12, 20), 'prophet': [11, 12, 13, 14, 41, 42, 43]}


def fmt(s):
    s = int(s)
    return f'{s // 3600}h{s // 60 % 60:02d}m{s % 60:02d}s' if s >= 3600 else f'{s // 60}m{s % 60:02d}s'


# ---- back to a pixel grid; pictures as float RGBA, 0 to 1 ----

def oklab(c):
    c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    to_lms = np.array([[.4122214708, .5363325363, .0514459929], [.2119034982, .6806995451, .1073969566], [.0883024619, .2817188376, .6299787005]])
    to_lab = np.array([[.2104542553, .7936177850, -.0040720468], [1.9779984951, -2.4285922050, .4505937099], [.0259040371, .7827717662, -.8086757660]])
    return np.cbrt(np.maximum(c @ to_lms.T, 0)) @ to_lab.T


def snap(rgb, palette):
    """Every pixel's nearest colour of the palette."""
    lab, pal = oklab(rgb.reshape(-1, 3)), oklab(palette)
    best = np.empty(len(lab), int)
    for i in range(0, len(lab), 4096):
        best[i:i + 4096] = ((lab[i:i + 4096, None] - pal[None]) ** 2).sum(2).argmin(1)
    return palette[best].reshape(rgb.shape)


def shrink(big, w, h):
    """Averaged to w x h, colours weighted by alpha."""
    pre = big.copy()
    pre[..., :3] *= big[..., 3:]
    a = np.stack([np.asarray(Image.fromarray(pre[..., i]).resize((w, h), Image.BOX)) for i in range(4)], 2)
    a[..., :3] /= np.maximum(a[..., 3:], 1e-4)
    return np.clip(a, 0, 1)


def pixelate(orig, big, n, bind):
    h, w = orig.shape[:2]
    small = shrink(big, w * n, h * n)
    rgb, alpha = small[..., :3], small[..., 3]
    o = orig.repeat(n, 0).repeat(n, 1)

    def block_mean(x):
        return x.reshape(h, n, w, n, -1).mean((1, 3)).repeat(n, 0).repeat(n, 1)
    weight = (alpha > .5)[..., None].astype(np.float32)
    mean = block_mean(rgb * weight) / np.maximum(block_mean(weight), 1e-4)
    rgb = np.where(o[..., 3:] > .5, np.clip(rgb + bind * (o[..., :3] - mean), 0, 1), rgb)
    palette = np.unique(orig[orig[..., 3] > .5][:, :3], axis=0)
    r = np.dstack([snap(rgb, palette), (alpha > .5).astype(np.float32)])
    lost = (o[..., 3] > .5) & (block_mean(r[..., 3]) == 0)[..., 0]      # sparks of one pixel: the model takes them for noise
    r[lost] = o[lost]
    return r


def epx(orig):
    """Scale2x / EPX: each pixel becomes four, a corner taking the colour two neighbours agree on."""
    k = (orig * 255).round().astype(int)
    k = k[..., 0] << 24 | k[..., 1] << 16 | k[..., 2] << 8 | k[..., 3]
    k[orig[..., 3] < .5] = 0
    p = np.pad(k, 1, mode='edge')
    a, b, c, d = p[:-2, 1:-1], p[1:-1, 2:], p[1:-1, :-2], p[2:, 1:-1]
    r = np.empty((k.shape[0] * 2, k.shape[1] * 2), k.dtype)
    r[::2, ::2] = np.where((c == a) & (c != d) & (a != b), a, k)
    r[::2, 1::2] = np.where((a == b) & (a != c) & (b != d), b, k)
    r[1::2, ::2] = np.where((d == c) & (d != b) & (c != a), c, k)
    r[1::2, 1::2] = np.where((b == d) & (b != a) & (d != c), d, k)
    return np.dstack([(r >> 24) & 255, (r >> 16) & 255, (r >> 8) & 255, r & 255]).astype(np.float32) / 255


def guarded(orig, big, bind):
    """2x, with EPX where the enlarged picture strays from the original."""
    h, w = orig.shape[:2]
    r, e, small = pixelate(orig, big, 2, bind), epx(orig), shrink(big, w, h)
    dist = np.sqrt(((oklab(small[..., :3]) - oklab(orig[..., :3])) ** 2).sum(2))
    dist[(orig[..., 3] < .5) | (small[..., 3] < .6)] = 0
    p = np.pad(dist, 1)
    mean = sum(p[1 + i:h + 1 + i, 1 + j:w + 1 + j] for i in (-1, 0, 1) for j in (-1, 0, 1)) / 9
    strayed = (mean > STRAYED).repeat(2, 0).repeat(2, 1) & (r[..., 3] > .5) & (e[..., 3] > .5)
    r[strayed] = e[strayed]
    return r


def seam(cost, start):
    """The cheapest way across cost's columns, a step of one row at most between two; start is given back if nothing is gained."""
    n, w = cost.shape
    total, back = cost[:, 0].copy(), np.zeros((n, w), int)
    for x in range(1, w):
        p = np.pad(total, 1, constant_values=np.inf)
        near = np.stack([p[1:-1], p[:-2] + 1e-4, p[2:] + 1e-4])
        k = near.argmin(0)
        back[:, x] = np.arange(n) + np.array([0, -1, 1])[k]
        total = near.min(0) + cost[:, x]
    y = np.empty(w, int)
    y[-1] = total.argmin() if total.min() < cost[start].sum() else start
    if total.min() >= cost[start].sum():
        return np.full(w, start)
    for x in range(w - 1, 0, -1):
        y[x - 1] = back[y[x], x]
    return y


def with_head(orig, r, box):
    """r with the box (left, top, right, bottom; None: the whole picture) drawn by EPX, cut where the two differ least."""
    e = epx(orig)
    if box is None:
        return e
    h, w = orig.shape[:2]
    x0, y0, x1, y1 = max(box[0], 0), max(box[1], 0), min(box[2], w), min(box[3], h)
    if x0 >= x1 or y0 >= y1:
        raise ValueError(f'head {box} is outside the picture ({w} x {h})')
    d = np.sqrt(((oklab(r[..., :3]) - oklab(e[..., :3])) ** 2).sum(2)) * (r[..., 3] > .5) * (e[..., 3] > .5) + abs(r[..., 3] - e[..., 3])
    d = d.reshape(h, 2, w, 2).mean((1, 3))
    lines = np.pad(d, ((1, 1), (0, 0)))
    lines = lines[:-1] + lines[1:]                          # lines[y]: what a cut above row y goes through
    inside = np.zeros((h, w), bool)
    if y1 < h:
        lo, hi = max(y1 - CUT, y0 + 1), min(y1 + CUT, h - 1)
        bottom = lo + seam(lines[lo:hi + 1, x0:x1], y1 - lo)
    else:
        bottom = np.full(x1 - x0, h)
    for x, y in zip(range(x0, x1), bottom):
        inside[y0:y, x] = True
    if box[1] > 0:                                          # the other sides: straight unless a pixel or two off is better
        lo, hi = max(y0 - CUT, 0), min(y0 + CUT, y1 - 1)
        for x, y in zip(range(x0, x1), lo + seam(lines[lo:hi + 1, x0:x1], y0 - lo)):
            inside[:y, x] = False
            inside[y:y0, x] = True
    cols = np.pad(d, ((0, 0), (1, 1)))
    cols = (cols[:, :-1] + cols[:, 1:]).T
    if not inside.any():                                    # a box so low that the cuts crossed: straight ones
        inside[y0:y1, x0:x1] = True
    rows = np.flatnonzero(inside.any(1))
    a, b = rows[0], rows[-1] + 1
    for x, step in ((x0, -1), (x1, 1)):
        if 0 < x < w:
            lo, hi = (max(x - CUT, 0), min(x + CUT, x1 - 1)) if step < 0 else (max(x - CUT, x0 + 1), min(x + CUT, w))
            for y, c in zip(range(a, b), lo + seam(cols[lo:hi + 1, a:b], x - lo)):
                if step < 0:
                    inside[y, c:x] = inside[y, x]
                    inside[y, x0:c] = False
                else:
                    inside[y, x:c] = inside[y, x - 1]
                    inside[y, c:x1] = False
    inside = inside.repeat(2, 0).repeat(2, 1)
    return np.where(inside[..., None], e, r)


def speckled(a):
    """Dots without a drawing: hardly a pixel goes with those around it, and none make lines."""
    h, w = a.shape[:2]
    if min(h, w) < 2 * SPECKLE_BACKGROUND or (a[..., 3] < 255).any():
        return False
    lab = oklab(a[..., :3] / 255)

    def mean(x, kx, ky):
        p = np.pad(x, ((ky // 2, ky // 2), (kx // 2, kx // 2), (0, 0)), mode='wrap')
        c = np.pad(p, ((1, 0), (1, 0), (0, 0))).cumsum(0).cumsum(1)
        return (c[ky:, kx:] - c[:-ky, kx:] - c[ky:, :-kx] + c[:-ky, :-kx]) / (kx * ky)

    def spread(x):
        return ((x - x.mean((0, 1))) ** 2).sum(2).mean()
    dots = lab - mean(lab, SPECKLE_BACKGROUND, SPECKLE_BACKGROUND)     # without what is light or dark over a wide stretch
    if spread(dots) < 1e-5:
        return False                                                   # one colour
    # how much is left when a stretch is averaged, 1 for pure noise
    patch = spread(mean(dots, 3, 3)) * 9 / spread(dots)
    slants = [np.mean([np.roll(dots, (i, i * s), (0, 1)) for i in range(-3, 4)], 0) for s in (1, -1)]
    lines = sorted(spread(x) * 7 / spread(dots) for x in [mean(dots, 7, 1), mean(dots, 1, 7)] + slants)
    return bool(patch <= 2.75 and lines[-1] <= 2.12                    # dots
                or patch <= 2.2 and lines[-1] <= 2.7 and lines[-2] <= 1.2)     # short strokes, all one way: blades of grass


def bleed(rgb, mask):
    """Fill pixels where mask is False with the nearest True pixel's colour (8-neighbour dilation)."""
    if not mask.any():
        return np.zeros_like(rgb)
    rgb = rgb.astype(np.float32).copy()
    known = mask.copy()
    while not known.all():
        acc = np.zeros_like(rgb)
        cnt = np.zeros(mask.shape, np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dy == dx == 0:
                    continue
                k = np.roll(known, (dy, dx), (0, 1))
                acc += np.roll(rgb, (dy, dx), (0, 1)) * k[..., None]
                cnt += k
        new = (~known) & (cnt > 0)
        rgb[new] = acc[new] / cnt[new][:, None]
        known |= new
    return rgb.round().astype(np.uint8)


def finish(orig, big, kind, columns, smooth, dst, heads=()):
    """Goes back to the pixel grid and writes the file; columns: which of the picture's to write (the compass),
    None for all; heads: the boxes for EPX."""
    if kind != 'speckle' and not smooth:
        _, n, bind, guard = KINDS[kind]
        o, b = orig.astype(np.float32) / 255, big.astype(np.float32) / 255
        r = guarded(o, b, bind) if guard else pixelate(o, b, n, bind)
        for box in heads:
            r = with_head(o, r, box)
        r = (r * 255).round().astype(np.uint8)
        big = np.dstack([bleed(r[..., :3], r[..., 3] > 0), r[..., 3]])
    if columns is not None:
        n = big.shape[1] // orig.shape[1]
        big = big[:, [c * n + i for c in columns for i in range(n)]]
    if not big[..., 3].any():
        raise RuntimeError('nothing left of the picture')
    Image.fromarray(big, 'RGBA').save(dst + '.part', format='PNG')
    os.replace(dst + '.part', dst)
    return big.shape[1], big.shape[0]


# ---- the models ----

class Upscaler:
    def __init__(self, models_dir):
        import torch
        from spandrel import ModelLoader
        self.torch = torch
        if not torch.cuda.is_available():
            raise SystemExit('error: PyTorch found no GPU (needs the CUDA build with an NVIDIA GPU, or the ROCm build with an AMD GPU)')

        def load(name, scale):
            path = os.path.join(models_dir, name)
            if not os.path.exists(path):
                raise SystemExit(f'error: model file not found: {path}')
            d = ModelLoader().load_from_file(path)
            if d.scale != scale:
                raise SystemExit(f'error: {name} is {d.scale}x; a {scale}x model is needed')
            d.cuda().eval()
            return d
        self.pre = load(CLEANUP, 1)
        self.models = {name: load(name, 4) for name in (FATAL, PBRIFY)}

    def run(self, d, a):
        torch = self.torch
        with torch.inference_mode():
            x = torch.from_numpy(a.astype(np.float32) / 255).permute(2, 0, 1)[None].cuda()
            # the descriptor, not d.model: it pads the picture to the window size some models need
            y = d(x).clamp(0, 1)[0].permute(1, 2, 0).float().cpu().numpy()
        if not np.isfinite(y).all():
            raise RuntimeError('the model gave no numbers')
        return (y * 255 + .5).astype(np.uint8)

    def enlarge(self, a, model):
        """An RGBA picture 4x, smooth."""
        height, width = a.shape[:2]     # rounded up to multiples of 32: every new size makes the ROCm build compile for seconds
        a = np.pad(a, ((0, -height % 32), (0, -width % 32), (0, 0)), mode='edge')
        d, al = self.models[model], a[..., 3]
        h, w = al.shape
        col = self.run(d, self.run(self.pre, bleed(a[..., :3], al > 0)))
        if col.shape[:2] != (h * 4, w * 4):
            raise RuntimeError(f'unexpected model output size {col.shape} for {w}x{h}')
        if (al == 255).all():
            return np.dstack([col, np.full((h * 4, w * 4), 255, np.uint8)])[:height * 4, :width * 4]
        am = self.run(d, np.repeat(al[..., None], 3, 2)).astype(np.float32).mean(2)
        am[am < 16] = 0
        am[am > 239] = 255
        near = Image.fromarray(al).resize((w * 4, h * 4), Image.NEAREST)
        am[np.asarray(near.filter(ImageFilter.MaxFilter(5))) == 0] = 0      # beyond 2 px (half a source pixel) outside
        am[np.asarray(near.filter(ImageFilter.MinFilter(5))) > 0] = 255     # further than 2 px inside
        return np.dstack([col, am.round().astype(np.uint8)])[:height * 4, :width * 4]


# ---- what is what ----

def number(name):
    return int(re.match(r'\d+', name)[0])


def fonts(src_dir, names):
    """The files manifest.txt marks FLAGGED, and RES0's unmarked fonts."""
    out = set()
    man = os.path.join(src_dir, 'manifest.txt')
    if os.path.exists(man):
        with open(man, encoding='utf-8', errors='replace') as f:
            out = {line.split('\t', 1)[0] for line in f if 'FLAGGED' in line}
    if os.path.basename(src_dir) == 'RES0':
        first = {}
        for n in names:
            m = re.fullmatch(r'(\d+)_(\d+)\.png', n)
            if m:
                first[m[1]] = min(int(m[2]), first.get(m[1], 1 << 30))
        out |= {n for n in names if '_' in n and first.get(n.split('_')[0], 0) >= 33}
    return out


def kinds(res, sizes, game):
    """Kind by file name for one folder's pictures, sizes: name -> (width, height)."""
    if res == 'RES0':       # the cursors: an entry of ten or more pictures of 16 x 32
        frames = collections.Counter(number(n) for n, s in sizes.items() if s == (16, 32))
        return {n: 'figure' if frames[number(n)] >= 10 else 'screen' for n in sizes}
    if res == 'RES1':       # portraits, else items: their icons and as worn or held
        return {n: 'screen' if s == (48, 80) else 'figure' for n, s in sizes.items()}
    if res == 'RES2':
        return {n: 'figure' if number(n) in BODIES.get(game, ()) else 'screen' for n in sizes}
    return dict.fromkeys(sizes, {'RES3': 'figure', 'RES4': 'surface', 'RES8': 'sky'}.get(res, 'screen'))


def listed_neighbours(src_dir):
    """The two halves of a wall face stand in turn along a wall: each half's most frequent partner is on both its sides."""
    path = os.path.join(src_dir, 'all textures.txt')
    faces = collections.defaultdict(dict)
    if os.path.exists(path):
        with open(path, encoding='utf-8', errors='replace') as f:
            for line in f:
                m = re.match(r'(\d+)(?:_p\d+)?\.png ', line)
                if m:
                    for face, half in re.findall(r'(L\d+: wall type \d+ face \d+(?: upper row| lower row)?) (left|right) half', line):
                        faces[face][half] = int(m[1])
    partners = collections.defaultdict(collections.Counter)
    for f in faces.values():
        if len(f) == 2:
            partners[f['left']][f['right']] += 1
            partners[f['right']][f['left']] += 1
    return {e: [p.most_common(1)[0][0]] * 2 + [None, None] for e, p in partners.items()}


def read_neighbours(path):
    with open(path) as f:
        rows = [line.split() for line in f if line.strip() and line[0] != '#']
    return {int(r[0]): [None if x == '-' else int(x) for x in r[1:5]] for r in rows}


def read_heads(path):
    """folder/file -> its boxes, None for the whole picture."""
    out = collections.defaultdict(list)
    with open(path) as f:
        for i, line in enumerate(f, 1):
            t = line.split()
            if not t or t[0][0] == '#':
                continue
            if not (t[1:] == ['whole'] or len(t) == 5 and all(re.fullmatch(r'-?\d+', x) for x in t[1:])):
                raise SystemExit(f'error: {path}:{i}: expected "RES<n>/<file>.png left top right bottom" or "... whole"')
            out[t[0]].append(None if t[1] == 'whole' else tuple(map(int, t[1:])))
    return out


def load(path):
    return np.asarray(Image.open(path).convert('RGBA'))


def with_neighbours(src, neighbours):
    """A RES4 picture with PAD pixels around it, and how many of them left and above."""
    a = load(src)
    h, w = a.shape[:2]
    folder, name = os.path.split(src)
    around = neighbours.get(number(name))
    if around is None:
        if (a[..., 3] < 255).any():
            return a, 0, 0          # a picture put on a wall, nothing meets it
        py = PAD if h == w else 0   # a tile lies beside itself on all sides, a wall on two
        return np.pad(a, ((py, py), (PAD, PAD), (0, 0)), mode='wrap'), PAD, py

    def picture(entry):
        for other in (re.sub(r'^\d+', str(entry), name), f'{entry}.png'):   # in the same palette set if there is one
            if entry is not None and os.path.exists(os.path.join(folder, other)):
                b = load(os.path.join(folder, other))
                return b
        return None
    left, right, above, below = map(picture, around)
    if left is None or left.shape[0] != h:
        left = a[:, ::-1]
    if right is None or right.shape[0] != h:
        right = a[:, ::-1]

    def full(strip, before, after, axis):
        """A strip of a picture smaller than PAD, brought to PAD with its outermost pixels."""
        lacks, wide = PAD - strip.shape[axis], [(0, 0)] * 3
        wide[axis] = (before * lacks, after * lacks)
        return np.pad(strip, wide, mode='edge')
    p = np.concatenate([full(left[:, -PAD:], 1, 0, 1), a, full(right[:, :PAD], 0, 1, 1)], 1)
    if above is None and below is None:
        return p, PAD, 0

    def row(b, edge):
        return np.pad(b[edge], ((0, 0), (PAD, PAD), (0, 0)), mode='edge') if b is not None and b.shape[1] == w else None
    top, bottom = row(above, slice(-PAD, None)), row(below, slice(0, PAD))
    top, bottom = p[PAD - 1::-1] if top is None else top, p[:-PAD - 1:-1] if bottom is None else bottom
    return np.concatenate([full(top, 1, 0, 0), p, full(bottom, 0, 1, 0)], 0), PAD, PAD


def is_cloud(size):
    return size[0] == 8 and size[1] > 64


def cloud_runs(names):
    """Cloud tiles that belong together: entries that follow one another, eight at most (seven drawn and a spare)."""
    runs = []
    for n in sorted(names, key=lambda n: (n[len(str(number(n))):], number(n))):
        if not runs or len(runs[-1]) == 8 or number(n) != number(runs[-1][-1]) + 1 or '_p' in n:
            runs.append([])
        runs[-1].append(n)
    return runs


def enlarge_clouds(up, tiles, model):
    """The tiles 4x, each the mean of what it became beside different others."""
    order = [i for r in range(CLOUD_ROWS) for i in random.Random(r).sample(range(len(tiles)), len(tiles))]
    strip = np.pad(np.concatenate([tiles[i] for i in order], 1), ((0, 0), (PAD, PAD), (0, 0)), mode='wrap')
    big = up.enlarge(strip, model)[:, PAD * 4:]
    return [np.mean([big[:, k * 32:k * 32 + 32] for k, i in enumerate(order) if i == t], 0).round().astype(np.uint8) for t in range(len(tiles))]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('hd_folder')
    ap.add_argument('--models', required=True)
    ap.add_argument('--game', choices=sorted(BODIES))
    ap.add_argument('--neighbours')
    ap.add_argument('--heads')
    ap.add_argument('--smooth', action='store_true')
    ap.add_argument('--workers', type=int, default=6)
    ap.add_argument('--force', action='store_true')
    a = ap.parse_args()
    if a.workers < 1:
        ap.error('--workers has to be 1 or more')
    root = os.path.abspath(a.hd_folder)
    orig = os.path.join(root, 'originals')
    game = a.game or next((g for g in BODIES if os.path.basename(root).startswith(g)), None)

    sets = sorted((d for d in os.listdir(orig) if re.fullmatch(r'RES\d+', d) and os.path.isdir(os.path.join(orig, d))),
                  key=lambda d: int(d[3:])) if os.path.isdir(orig) else []
    if not sets:
        print(f'No originals/RES*/ folders under {root}. Export the originals from the engine first.')
        return 2
    if 'RES2' in sets and game is None:
        print(f'error: can\'t tell the game from the folder name {os.path.basename(root)}; give --game')
        return 2

    heads = read_heads(a.heads) if a.heads else {}
    for f in heads:
        if not os.path.exists(os.path.join(orig, f)):
            print(f'warning: {a.heads} names {f}, which is not among the originals')
        elif re.match(r'RES[48]/', f):
            print(f'error: {a.heads} names {f}; heads go into pictures of 2x with a model that is held to the original, not RES4 or RES8')
            return 2

    jobs, skipped, stats, neighbours = [], [], {}, {}   # a job: folder, kind, the files enlarged together
    for s in sets:
        src_dir, dst_dir = os.path.join(orig, s), os.path.join(root, s)
        names = sorted((os.path.basename(f) for f in glob.glob(os.path.join(src_dir, '*.png'))), key=lambda n: (number(n), n))
        font = fonts(src_dir, names)
        st = stats[s] = {'found': len(names), 'left out': 0, 'exists': 0, 'todo': 0, 'done': 0, 'failed': 0}
        os.makedirs(dst_dir, exist_ok=True)
        if s == 'RES4':
            exported = os.path.join(src_dir, 'neighbours.txt')
            listed = a.neighbours or (exported if os.path.exists(exported) else None)
            neighbours = read_neighbours(listed) if listed else listed_neighbours(src_dir)
        sizes = {}
        for n in names:
            with Image.open(os.path.join(src_dir, n)) as im:
                blank = n not in font and im.convert('RGBA').getchannel('A').getextrema()[1] == 0
                sizes[n] = im.size
            if n in font or blank:
                skipped.append(f'{s}/{n}\t{"font" if n in font else "blank"}')
                st['left out'] += 1
                del sizes[n]
        kind = kinds(s, sizes, game)
        if s == 'RES4' and not a.smooth:
            dots = {n for n in sizes if speckled(load(os.path.join(src_dir, n)))}
            entries = {number(n) for n in sizes} - {number(n) for n in set(sizes) - dots}     # in all their palette sets
            meets = {e: {x for x in around if x is not None} for e, around in neighbours.items()}
            for e, around in list(meets.items()):
                for x in around:
                    meets.setdefault(x, set()).add(e)
            while True:                                                                      # and all they meet
                mixed = {e for e in entries if meets.get(e, set()) - entries}
                if not mixed:
                    break
                entries -= mixed
            kind.update((n, 'speckle') for n in sizes if number(n) in entries)
        clouds = [n for n in sizes if s == 'RES8' and is_cloud(sizes[n])]
        for group in [[n] for n in sizes if n not in clouds] + cloud_runs(clouds):
            todo = [n for n in group if a.force or not os.path.exists(os.path.join(dst_dir, n))]
            st['exists'] += len(group) - len(todo)
            st['todo'] += len(todo)
            if todo:
                jobs.append((s, kind[group[0]], group, todo))

    total, count = sum(st['found'] for st in stats.values()), sum(st['todo'] for st in stats.values())
    print(f'Found {total} PNGs in {len(sets)} folders; {count} to process' + (' (--force: redoing existing)' if a.force else '') + '. Output:')
    for s in sets:
        st = stats[s]
        print(f'  originals/{s}/ -> {os.path.join(root, s)}/   {st["found"]} found, {st["todo"]} to do, '
              f'{st["exists"]} already done, {st["left out"]} left out')
    with open(os.path.join(root, 'upscale_skipped.txt'), 'w') as f:
        f.write('# Not enlarged on purpose (fonts and pictures with nothing in them). Written by hd_upscale.py.\n')
        f.writelines(f'{line}\n' for line in skipped)

    failed, t0, interrupted = [], time.time(), False

    def fail(s, name, e):
        stats[s]['failed'] += 1
        failed.append((f'{s}/{name}', f'{type(e).__name__}: {e}'))
        print(f'{s}/{name} FAILED: {type(e).__name__}: {e}', flush=True)
        if os.environ.get('UPSCALE_DEBUG'):
            traceback.print_exception(e, file=sys.stdout)

    if jobs:
        print(f'Loading models from {a.models} ...', flush=True)
        up = Upscaler(a.models)
        t0 = time.time()   # ETA from the first image on, not counting model loading
        waiting, i = {}, 0

        def collect(at_most):
            while len(waiting) > at_most:
                for f in concurrent.futures.wait(waiting, return_when=concurrent.futures.FIRST_COMPLETED).done:
                    s, name = waiting.pop(f)
                    try:
                        f.result()
                        stats[s]['done'] += 1
                    except Exception as e:
                        fail(s, name, e)
        with concurrent.futures.ProcessPoolExecutor(a.workers, multiprocessing.get_context('spawn')) as pool:
            try:
                for s, kind, group, todo in jobs:
                    model, columns, src_dir = KINDS[kind][0] if kind != 'speckle' else None, None, os.path.join(orig, s)
                    try:
                        pictures = [load(os.path.join(src_dir, n)) for n in group]
                        if kind == 'speckle':
                            h, w = pictures[0].shape[:2]
                            p, px, py = with_neighbours(os.path.join(src_dir, group[0]), neighbours)
                            big = [(epx(p.astype(np.float32) / 255) * 255).round().astype(np.uint8)[py * 2:(py + h) * 2, px * 2:(px + w) * 2]]
                        elif len(group) > 1 or s == 'RES8' and is_cloud(pictures[0].shape[1::-1]):
                            big = enlarge_clouds(up, pictures, model)
                        else:
                            p, px, py = pictures[0], 0, 0
                            h, w = p.shape[:2]
                            if s == 'RES4':
                                p, px, py = with_neighbours(os.path.join(src_dir, group[0]), neighbours)
                            elif h == 14 and w in (192, 232):       # the compass: 192 pixels round, the first repeated after them
                                columns, w = [c % 192 for c in range(w)], 192
                                pictures[0] = p[:, :192]
                                p, px = np.pad(pictures[0], ((0, 0), (PAD, PAD), (0, 0)), mode='wrap'), PAD
                            big = [up.enlarge(p, model)[py * 4:(py + h) * 4, px * 4:(px + w) * 4]]
                    except Exception as e:
                        for n in todo:
                            fail(s, n, e)
                        continue
                    for n, o, b in zip(group, pictures, big):
                        if n in todo:
                            i += 1
                            waiting[pool.submit(finish, o, b, kind, columns, a.smooth, os.path.join(root, s, n),
                                                heads.get(f'{s}/{n}', ()))] = (s, n)
                    collect(4 * a.workers)
                    if i % 25 < len(todo):
                        el = time.time() - t0
                        print(f'[{i}/{count}] {s}/{todo[-1]} ({kind})   elapsed {fmt(el)}, ETA {fmt(el / max(i, 1) * (count - i))}', flush=True)
                collect(0)
            except KeyboardInterrupt:
                interrupted = True
                print('\nInterrupted. Re-run the same command to resume.')
    else:
        print('Nothing to do.')

    print(f'\nSummary (time {fmt(time.time() - t0)}):')
    print(f'  {"folder":<7} {"done":>6} {"skipped":>8} {"left out":>9} {"failed":>7}')
    for s in sets + ['total']:
        st = stats[s] if s != 'total' else {k: sum(x[k] for x in stats.values()) for k in stats[sets[0]]}
        print(f'  {s:<7} {st["done"]:>6} {st["exists"]:>8} {st["left out"]:>9} {st["failed"]:>7}')
    print('  (skipped: the output already existed; left out: see upscale_skipped.txt)')
    for n, err in failed:
        print(f'  FAILED {n}: {err}')
    return 130 if interrupted else 1 if failed else 0


if __name__ == '__main__':
    sys.exit(main())
