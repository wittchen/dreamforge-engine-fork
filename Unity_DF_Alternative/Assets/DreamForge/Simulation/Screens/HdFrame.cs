// SPDX-License-Identifier: GPL-3.0-only
// The play screen with HD pictures (docs/hd-textures.md): its recorded drawing calls composed again at four times the size,
// and the palette each of its pictures is exported in. No Unity: the presentation reads the files and shows the pixels.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The pixels of an HD picture, top row first, each the bytes red, green, blue, alpha in memory order (a little-endian
    /// number: red in the low byte); empty: the picture has no HD file.
    /// </summary>
    public readonly ref struct HdPixels
    {
        public readonly int Width, Height;
        public readonly ReadOnlySpan<uint> Px;
        public HdPixels(int width, int height, ReadOnlySpan<uint> px) { Width = width; Height = height; Px = px; }
        public bool IsEmpty => Px.IsEmpty;

        /// <summary>
        /// Where a pixel of a drawn picture takes its colour from, along one side: its middle lies at <paramref name="at"/> of
        /// the picture's pixels, and it is <paramref name="step"/> of them wide. Read between two pixels there, an enlarged
        /// picture keeps sharp edges: a colour is mixed only where the drawn pixel lies over both, by its share of each.
        /// The shaders do the same (SharpPixels.hlsl).
        /// </summary>
        public static float Sharp(float at, float step)
        {
            float edge = (float)Math.Floor(at + 0.5f);
            return edge + Math.Clamp((at - edge) / Math.Min(step, 1), -0.5f, 0.5f);
        }
    }

    /// <summary>The HD picture that replaces <paramref name="picture"/>, empty when there is none.</summary>
    public delegate HdPixels HdPictures(Picture picture);

    /// <summary>
    /// Composes the play screen (<see cref="PlayScreen.Compose"/>) at <see cref="Scale"/> times the size with HD pictures in
    /// place of the originals that have one. Everything else, the bars, areas, texts and pictures without a file, is drawn as
    /// blocks of its original pixels. An HD picture is stretched, its pixels with sharp edges, over the original's rectangle and laid over what stands by
    /// its alpha. A picture drawn through a colour map (a member's or a hand's state) has the map's colours too
    /// (<see cref="Tint"/>), and one shown in other colours than the file's those (<see cref="Show"/>).
    ///
    /// The 3D view's window comes from the originals, pixel for pixel: where an original picture has the see-through colour in
    /// it, the block is clear, whatever the HD file has there. Only the pieces drawn over the window's edges have the HD
    /// file's own outline.
    ///
    /// Only the part of the screen whose calls changed is drawn again.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "HD pictures on the play screen, 24.12.2026")]
    public sealed class HdFrameComposer
    {
        public const int Scale = 4;
        /// <summary>So many stretched pictures are kept; with more, those the screen doesn't show are dropped.</summary>
        const int Kept = 64;

        /// <summary>The size in pixels, <see cref="Scale"/> times the screen's.</summary>
        public readonly int Width, Height;
        /// <summary>The composed screen, bottom row first (as a texture takes it), pixels as in <see cref="HdPixels"/>.</summary>
        public readonly uint[] Px;

        readonly int cols, rows, seeThrough;
        readonly ScreenBox window;
        readonly List<IndexedCanvas.Op> last = new List<IndexedCanvas.Op>();
        readonly Dictionary<(string Res, int Entry, int Frame, byte[] Map), uint[]> stretched = new Dictionary<(string, int, int, byte[]), uint[]>();
        Palette shown, files;

        /// <param name="window">The 3D view's window on the screen.</param>
        /// <param name="seeThrough">The colour that is clear in the window; below 0 all of the window is.</param>
        public HdFrameComposer(int cols, int rows, ScreenBox window, int seeThrough)
        {
            this.cols = cols;
            this.rows = rows;
            this.window = window;
            this.seeThrough = seeThrough;
            Width = cols * Scale;
            Height = rows * Scale;
            Px = new uint[Width * Height];
        }

        /// <summary>Whether the screen shows a picture that has an HD one.</summary>
        public static bool Overridden(IndexedCanvas canvas, HdPictures hd)
        {
            foreach (var op in canvas.Ops) if (!Hd(op, hd).IsEmpty) return true;
            return false;
        }

        /// <summary>The next <see cref="Compose"/> draws everything again: the colours the originals are shown in have changed.</summary>
        public void Forget()
        {
            last.Clear();
            stretched.Clear();
        }

        /// <summary>
        /// Draws <paramref name="canvas"/>'s calls, the originals in <paramref name="palette"/>; returns whether anything changed
        /// since the last time. <paramref name="filePalette"/> has the colours the originals of the HD files are exported in;
        /// <paramref name="palette"/> may be brighter, or that of a party that sees in the dark.
        /// </summary>
        public bool Compose(IndexedCanvas canvas, Palette palette, Palette filePalette, HdPictures hd)
        {
            var dirty = Changed(canvas.Ops);
            if (dirty.W <= 0 || dirty.H <= 0) return false;
            shown = palette;
            files = filePalette;
            if (stretched.Count > Kept) DropUnused(canvas.Ops);
            Fill(dirty, 0);
            foreach (var op in canvas.Ops)
            {
                var box = Cut(Bounds(op), dirty);
                if (box.W <= 0 || box.H <= 0) continue;
                if (op.What != IndexedCanvas.Op.Kind.Draw)
                {
                    Fill(box, Colour(op.Colour));
                    var clear = Cut(box, window);
                    if (op.Colour == seeThrough && clear.W > 0) Fill(clear, 0);
                    continue;
                }
                var img = Hd(op, hd);
                if (img.IsEmpty) DrawOriginal(op, box);
                else DrawHd(op, box, Stretched(op, img));
            }
            var inWindow = Cut(window, dirty);
            if (inWindow.W > 0 && inWindow.H > 0)
            {
                if (seeThrough < 0) Fill(inWindow, 0);
                ColourEdges(dirty);
            }
            last.Clear();
            last.AddRange(canvas.Ops);
            return true;
        }

        // ---- what changed ----

        // The box around every call that differs from the last time's: those between the calls that are the same at the
        // beginning and those at the end.
        ScreenBox Changed(List<IndexedCanvas.Op> ops)
        {
            if (last.Count == 0) return new ScreenBox(0, 0, cols, rows);
            int same = 0, least = Math.Min(ops.Count, last.Count);
            while (same < least && Same(ops[same], last[same])) same++;
            int tail = 0;
            while (tail < least - same && Same(ops[ops.Count - 1 - tail], last[last.Count - 1 - tail])) tail++;
            int x0 = cols, y0 = rows, x1 = 0, y1 = 0;
            void Add(List<IndexedCanvas.Op> list)
            {
                for (int i = same; i < list.Count - tail; i++)
                {
                    var b = Bounds(list[i]);
                    if (b.W <= 0 || b.H <= 0) continue;
                    x0 = Math.Min(x0, b.X); y0 = Math.Min(y0, b.Y);
                    x1 = Math.Max(x1, b.X + b.W); y1 = Math.Max(y1, b.Y + b.H);
                }
            }
            Add(ops);
            Add(last);
            return new ScreenBox(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
        }

        static bool Same(IndexedCanvas.Op a, IndexedCanvas.Op b) =>
            a.What == b.What && a.X == b.X && a.Y == b.Y && a.W == b.W && a.H == b.H && a.Rows == b.Rows && a.Mirror == b.Mirror
            && a.Colour == b.Colour && a.Recolour == b.Recolour && a.Remap == b.Remap && a.Shade == b.Shade
            && a.Clip.X == b.Clip.X && a.Clip.Y == b.Clip.Y && a.Clip.W == b.Clip.W && a.Clip.H == b.Clip.H
            && a.Picture.Pixels == b.Picture.Pixels && a.Picture.Start == b.Picture.Start
            && a.Picture.Width == b.Picture.Width && a.Picture.Height == b.Picture.Height
            && a.Picture.Res == b.Picture.Res && a.Picture.Entry == b.Picture.Entry && a.Picture.Frame == b.Picture.Frame;

        // The screen pixels a call may change.
        ScreenBox Bounds(IndexedCanvas.Op o)
        {
            var all = new ScreenBox(0, 0, cols, rows);
            if (o.What == IndexedCanvas.Op.Kind.Fill) return all;
            if (o.What == IndexedCanvas.Op.Kind.Rect) return Cut(new ScreenBox(o.X, o.Y, o.W, o.H), all);
            var b = Cut(new ScreenBox(o.X, o.Y, o.Picture.Width, Math.Min(o.Picture.Height, o.Rows)), all);
            return o.Clip.W != 0 || o.Clip.H != 0 ? Cut(b, o.Clip) : b;
        }

        static ScreenBox Cut(ScreenBox a, ScreenBox b)
        {
            int x0 = Math.Max(a.X, b.X), y0 = Math.Max(a.Y, b.Y);
            return new ScreenBox(x0, y0, Math.Max(0, Math.Min(a.X + a.W, b.X + b.W) - x0), Math.Max(0, Math.Min(a.Y + a.H, b.Y + b.H) - y0));
        }

        // ---- drawing ----

        static HdPixels Hd(IndexedCanvas.Op op, HdPictures hd) =>
            op.What == IndexedCanvas.Op.Kind.Draw && op.Picture.Res != null && op.Recolour == null && op.Shade == 0 ? hd(op.Picture) : default;

        uint Colour(int k) => k < 0 ? 0 : Rgb(shown, k) | 0xFF000000;

        static uint Rgb(Palette p, int k) => (uint)(p.Rgb[k * 3] | p.Rgb[k * 3 + 1] << 8 | p.Rgb[k * 3 + 2] << 16);

        /// <summary>Where the block of screen pixel (<paramref name="x"/>, <paramref name="y"/>)'s row <paramref name="down"/> begins in <see cref="Px"/>.</summary>
        int At(int x, int y, int down) => (Height - 1 - y * Scale - down) * Width + x * Scale;

        void Fill(ScreenBox b, uint colour)
        {
            for (int y = b.Y; y < b.Y + b.H; y++)
                for (int down = 0; down < Scale; down++) Array.Fill(Px, colour, At(b.X, y, down), b.W * Scale);
        }

        void Block(int x, int y, int k)
        {
            uint colour = Clear(x, y, k) ? 0 : Colour(k);
            for (int down = 0; down < Scale; down++)
                for (int i = At(x, y, down), end = i + Scale; i < end; i++) Px[i] = colour;
        }

        // The 3D view shows through colour k at this screen pixel.
        bool Clear(int x, int y, int k) => k == seeThrough && window.Contains(x, y);

        // The original's pixel of the picture that the call draws at a screen pixel: its colour on the screen, -1 for none.
        static int Original(IndexedCanvas.Op op, int col, int row)
        {
            var p = op.Picture;
            byte k = p.Pixels[p.Start + row * p.Width + col];
            if (p.Transparent != SpriteSheet.NoTransparency && k == p.Transparent) return -1;
            return op.Recolour ?? (op.Remap != null ? op.Remap[k] : (byte)(k - op.Shade));
        }

        static int Column(IndexedCanvas.Op op, int x) => op.Mirror ? op.Picture.Width - 1 - (x - op.X) : x - op.X;

        void DrawOriginal(IndexedCanvas.Op op, ScreenBox box)
        {
            for (int y = box.Y; y < box.Y + box.H; y++)
                for (int x = box.X; x < box.X + box.W; x++)
                {
                    int k = Original(op, Column(op, x), y - op.Y);
                    if (k >= 0) Block(x, y, k);
                }
        }

        void DrawHd(IndexedCanvas.Op op, ScreenBox box, ReadOnlySpan<uint> px)
        {
            int width = op.Picture.Width * Scale;
            for (int y = box.Y; y < box.Y + box.H; y++)
                for (int x = box.X; x < box.X + box.W; x++)
                {
                    int col = Column(op, x), k = Original(op, col, y - op.Y);
                    if (k >= 0 && Clear(x, y, k)) { Block(x, y, k); continue; }
                    // Under a see-through part of the first picture (the frame) stands the original's pixel, but not in the window.
                    uint under = k >= 0 && !window.Contains(x, y) ? Colour(k) : 0;
                    for (int down = 0; down < Scale; down++)
                    {
                        int to = At(x, y, down), from = ((y - op.Y) * Scale + down) * width + col * Scale;
                        for (int i = 0; i < Scale; i++)
                        {
                            uint s = px[from + (op.Mirror ? Scale - 1 - i : i)], d = Px[to + i];
                            Px[to + i] = Over(s, d >> 24 == 0 ? under : d);
                        }
                    }
                }
        }

        /// <summary><paramref name="s"/> laid over <paramref name="d"/> by its alpha; what lies under may be clear itself.</summary>
        static uint Over(uint s, uint d)
        {
            uint a = s >> 24, b = d >> 24;
            if (a == 255 || b == 0) return s;
            if (a == 0) return d;
            uint rest = b * (255 - a), sum = a * 255 + rest;      // both times 255
            uint o = (sum + 127) / 255 << 24;
            for (int c = 0; c < 24; c += 8) o |= ((s >> c & 255) * a * 255 + (d >> c & 255) * rest + sum / 2) / sum << c;
            return o;
        }

        /// <summary>
        /// A clear pixel beside a drawn one takes its colour, still clear: the display's smooth scaling mixes the two, which
        /// would darken the edge otherwise.
        /// </summary>
        void ColourEdges(ScreenBox dirty)
        {
            var b = Cut(new ScreenBox(dirty.X - 1, dirty.Y - 1, dirty.W + 2, dirty.H + 2), Cut(window, new ScreenBox(0, 0, cols, rows)));
            int left = b.X * Scale, right = left + b.W * Scale, top = Height - b.Y * Scale, bottom = top - b.H * Scale;
            for (int y = bottom; y < top; y++)
                for (int x = left; x < right; x++)
                {
                    if (Px[y * Width + x] >> 24 != 0) continue;
                    uint best = 0;
                    for (int v = Math.Max(0, y - 1); v <= Math.Min(Height - 1, y + 1); v++)
                        for (int u = Math.Max(0, x - 1); u <= Math.Min(Width - 1, x + 1); u++)
                            if (Px[v * Width + u] >> 24 > best >> 24) best = Px[v * Width + u];
                    Px[y * Width + x] = best & 0xFFFFFF;
                }
        }

        // ---- the HD pictures at the screen's scale ----

        ReadOnlySpan<uint> Stretched(IndexedCanvas.Op op, HdPixels img)
        {
            var p = op.Picture;
            var map = Changes(op.Remap) ? op.Remap : null;
            int w = p.Width * Scale, h = p.Height * Scale;
            bool fits = img.Width == w && img.Height == h, other = ShownInOthers(p, map, files, shown);
            if (fits && map == null && !other) return img.Px;
            if (stretched.TryGetValue((p.Res, p.Entry, p.Frame, map), out var px)) return px;
            px = fits ? img.Px.ToArray() : Stretch(img, w, h);
            if (map != null) Tint(px, p, map, files);
            if (other) Show(px, w, h, p, map, files, shown);
            return stretched[(p.Res, p.Entry, p.Frame, map)] = px;
        }

        void DropUnused(List<IndexedCanvas.Op> ops)
        {
            var used = new HashSet<(string, int, int, byte[])>();
            foreach (var op in ops)
                if (op.What == IndexedCanvas.Op.Kind.Draw) used.Add((op.Picture.Res, op.Picture.Entry, op.Picture.Frame, Changes(op.Remap) ? op.Remap : null));
            foreach (var key in new List<(string, int, int, byte[])>(stretched.Keys)) if (!used.Contains(key)) stretched.Remove(key);
        }

        // Whether a colour map changes any colour (that of a member or a hand at ease leaves them all).
        static bool Changes(byte[] map)
        {
            if (map != null) for (int i = 0; i < map.Length; i++) if (map[i] != i) return true;
            return false;
        }

        /// <summary>
        /// <paramref name="img"/> at <paramref name="w"/> x <paramref name="h"/> pixels: enlarged with sharp edges, smooth and with
        /// several samples to a pixel where it is made much smaller. Colours count by their alpha, so that see-through neighbours don't darken an edge.
        /// </summary>
        static uint[] Stretch(HdPixels img, int w, int h)
        {
            var o = new uint[w * h];
            float stepX = (float)img.Width / w, stepY = (float)img.Height / h;
            int nx = Math.Max(1, (int)Math.Ceiling(stepX / 2)), ny = Math.Max(1, (int)Math.Ceiling(stepY / 2));
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int j = 0; j < ny; j++)
                        for (int i = 0; i < nx; i++)
                        {
                            float u = HdPixels.Sharp((x + (i + 0.5f) / nx) * stepX, stepX) - 0.5f, v = HdPixels.Sharp((y + (j + 0.5f) / ny) * stepY, stepY) - 0.5f;
                            int x0 = (int)Math.Floor(u), y0 = (int)Math.Floor(v);
                            float fx = u - x0, fy = v - y0;
                            for (int q = 0; q < 4; q++)
                            {
                                float share = ((q & 1) == 0 ? 1 - fx : fx) * ((q & 2) == 0 ? 1 - fy : fy);
                                uint c = img.Px[Math.Clamp(y0 + (q >> 1), 0, img.Height - 1) * img.Width + Math.Clamp(x0 + (q & 1), 0, img.Width - 1)];
                                share *= c >> 24;
                                r += (c & 255) * share; g += (c >> 8 & 255) * share; b += (c >> 16 & 255) * share; a += share;
                            }
                        }
                    uint alpha = Byte(a / (nx * ny));
                    if (alpha != 0) o[y * w + x] = Byte(r / a) | Byte(g / a) << 8 | Byte(b / a) << 16 | alpha << 24;
                }
            return o;
        }

        static uint Byte(float v) => (uint)Math.Clamp((int)(v + 0.5f), 0, 255);

        /// <summary>
        /// The colours of a state's map (dead, busy, poisoned ...) on an HD picture <paramref name="px"/> of the original
        /// <paramref name="p"/>, both in <paramref name="palette"/>. The map goes from one palette number to another, which an HD pixel doesn't
        /// have: it is taken for a mix of the original's pixels at its place and around it, the nearer in colour the more, and gets the
        /// same mix of their mapped colours, as much brighter or darker as it is than the mix. A pixel in the very
        /// colour of the original's there gets exactly the mapped colour.
        /// </summary>
        static void Tint(uint[] px, Picture p, byte[] map, Palette palette)
        {
            int w = p.Width * Scale;
            for (int i = 0; i < px.Length; i++)
            {
                uint s = px[i];
                if (s >> 24 == 0) continue;
                int col = i % w / Scale, row = i / w / Scale;
                uint rgb = s & 0xFFFFFF;
                int here = p.Opaque(col, row) ? p.Pixels[p.Start + row * p.Width + col] : -1;
                if (here >= 0 && Rgb(palette, here) == rgb) { px[i] = Rgb(palette, map[here]) | s & 0xFF000000; continue; }
                var mix = new Mix(rgb);
                for (int y = row - 1; y <= row + 1; y++)
                    for (int x = col - 1; x <= col + 1; x++)
                        if (p.Opaque(x, y)) { int k = p.Pixels[p.Start + y * p.Width + x]; mix.Add(Rgb(palette, k), Rgb(palette, map[k])); }
                if (mix.Empty) for (int k = 0; k < Palette.Colours; k++) mix.Add(Rgb(palette, k), Rgb(palette, map[k]));     // beyond the original's outline
                px[i] = mix.Mapped() | s & 0xFF000000;
            }
        }

        /// <summary>Whether <paramref name="shown"/> has one of the picture's colours (through <paramref name="map"/>, null: none) other than <paramref name="own"/>.</summary>
        public static bool ShownInOthers(Picture p, byte[] map, Palette own, Palette shown)
        {
            for (int i = 0; i < p.Width * p.Height; i++)
            {
                int k = p.Pixels[p.Start + i];
                if (map != null) k = map[k];
                if (Rgb(shown, k) != Rgb(own, k)) return true;
            }
            return false;
        }

        /// <summary>
        /// Takes an HD picture <paramref name="px"/>, <paramref name="w"/> x <paramref name="h"/> pixels in the rows' order of
        /// <see cref="HdPixels"/>, of the original <paramref name="p"/>, drawn through <paramref name="map"/>
        /// (null: none), from the colours <paramref name="own"/> to those shown: each pixel moves as the original's pixels at its
        /// place and around it do, the nearer in colour the more; where none of them changes it stays.
        /// </summary>
        public static void Show(Span<uint> px, int w, int h, Picture p, byte[] map, Palette own, Palette shown)
        {
            for (int row = 0; row < p.Height; row++)
                for (int col = 0; col < p.Width; col++)
                {
                    var near = new List<(uint From, uint To)>(9);
                    bool moves = false;
                    for (int y = row - 1; y <= row + 1; y++)
                        for (int x = col - 1; x <= col + 1; x++)
                        {
                            if (!p.Opaque(x, y)) continue;
                            int k = p.Pixels[p.Start + y * p.Width + x];
                            if (map != null) k = map[k];
                            uint from = Rgb(own, k), to = Rgb(shown, k);
                            moves |= from != to;
                            if (x == col && y == row) near.Insert(0, (from, to)); else near.Add((from, to));
                        }
                    if (!moves) continue;
                    for (int y = row * h / p.Height; y < (row + 1) * h / p.Height; y++)
                        for (int x = col * w / p.Width; x < (col + 1) * w / p.Width; x++)
                        {
                            uint s = px[y * w + x];
                            if (s >> 24 == 0) continue;
                            if (p.Opaque(col, row) && near[0].From == (s & 0xFFFFFF)) { px[y * w + x] = near[0].To | s & 0xFF000000; continue; }
                            float weight = 0, r = 0, g = 0, b = 0;
                            foreach (var (from, to) in near)
                            {
                                int dr = Part(s, 0) - Part(from, 0), dg = Part(s, 8) - Part(from, 8), db = Part(s, 16) - Part(from, 16);
                                float d = 1 + dr * dr + dg * dg + db * db, share = 1 / (d * d);
                                weight += share;
                                r += share * (Part(to, 0) - Part(from, 0)); g += share * (Part(to, 8) - Part(from, 8)); b += share * (Part(to, 16) - Part(from, 16));
                            }
                            px[y * w + x] = Byte(Part(s, 0) + r / weight) | Byte(Part(s, 8) + g / weight) << 8 | Byte(Part(s, 16) + b / weight) << 16 | s & 0xFF000000;
                        }
                }

            static int Part(uint colour, int shift) => (int)(colour >> shift & 255);
        }

        struct Mix
        {
            readonly int r, g, b;
            float weight, light, mr, mg, mb;

            public Mix(uint colour) : this() { r = (int)(colour & 255); g = (int)(colour >> 8 & 255); b = (int)(colour >> 16 & 255); }

            public bool Empty => weight == 0;

            public void Add(uint from, uint to)
            {
                int fr = (int)(from & 255), fg = (int)(from >> 8 & 255), fb = (int)(from >> 16 & 255);
                float d = 1 + (fr - r) * (fr - r) + (fg - g) * (fg - g) + (fb - b) * (fb - b), share = 1 / (d * d);
                weight += share;
                light += share * Light(fr, fg, fb);
                mr += share * (to & 255); mg += share * (to >> 8 & 255); mb += share * (to >> 16 & 255);
            }

            static int Light(int r, int g, int b) => 2 * r + 5 * g + b;

            public uint Mapped()
            {
                float gain = Math.Clamp((Light(r, g, b) + 64) / (light / weight + 64), 0.5f, 2f) / weight;
                return Byte(mr * gain) | Byte(mg * gain) << 8 | Byte(mb * gain) << 16;
            }
        }
    }

    public static class HdFrameArt
    {
        /// <summary>
        /// The COLORS palette the play screen shows entry <paramref name="entry"/> of RES file <paramref name="group"/> in, so
        /// that its original is exported in the colours the game has; -1 when the play screen doesn't draw it or names no
        /// palette of its own for it. S: each palette set has frame pictures of its own. M and P: the colours of the level's
        /// wall set, of which the play screen's pictures, the items and the portraits use only those all sets share.
        /// </summary>
        public static int PaletteSet(PlayScreenLayout l, WorldNumbers numbers, SpellTables spells, int hudBase, int group, int entry)
        {
            if (l == null) return -1;
            var s = l.Strip;
            if (l.PaletteSetByLevel != null)
            {
                var panel = spells?.Panel;
                foreach (var (inGroup, first, stride) in new[]
                         {
                             (l.Group, l.Entry, l.SetStride), (l.Group, l.SecondHalfEntry, l.SetStride), (0, l.ViewPiecesEntry, l.SetStride),
                             (s?.Group ?? 0, s?.EmptyEntry ?? -1, s?.SetStride ?? 0), (s?.Group ?? 0, s?.BackgroundEntry ?? -1, s?.SetStride ?? 0), (s?.Group ?? 0, s?.CasterEntry ?? -1, s?.SetStride ?? 0),
                             (panel?.Group ?? 0, panel?.PanelEntry ?? -1, panel?.SetStride ?? 0), (panel?.Group ?? 0, panel?.TabEntry ?? -1, panel?.SetStride ?? 0),
                         })
                {
                    int set = group == inGroup ? Set(l, first, stride, entry) : -1;
                    if (set >= 0) return set;
                }
                return -1;
            }
            int common = numbers?.WallSetPalette ?? -1;
            if (common < 0) return -1;
            if (group == 1 || group == 2) return common;
            if (group != 0 || s == null) return -1;
            if (entry == s.ReadyEntry || s.HurtEntry >= 0 && entry >= s.HurtEntry && entry <= s.HurtEntry + (s.HurtByWounds ? 2 : 0)) return common;
            if (spells != null && hudBase >= 0)
                foreach (var anim in spells.FxAnims) if (entry == hudBase + anim.Image) return common;
            return -1;
        }

        /// <summary>Whether the entry is the frame of a palette set, or one of its halves (S): its see-through colour is no picture.</summary>
        public static bool IsFrame(PlayScreenLayout l, int group, int entry) =>
            l?.PaletteSetByLevel != null && group == l.Group && (Set(l, l.Entry, l.SetStride, entry) >= 0 || Set(l, l.SecondHalfEntry, l.SetStride, entry) >= 0);

        // The palette set whose picture the entry is, of one kind that begins at first; -1: none's.
        static int Set(PlayScreenLayout l, int first, int stride, int entry)
        {
            int at = entry - first, sets = 0;
            foreach (int set in l.PaletteSetByLevel) sets = Math.Max(sets, set + 1);
            return first >= 0 && stride > 0 && at >= 0 && at % stride == 0 && at / stride < sets ? at / stride : -1;
        }
    }
}
