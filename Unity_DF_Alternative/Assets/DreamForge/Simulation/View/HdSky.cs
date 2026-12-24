// SPDX-License-Identifier: GPL-3.0-only
// The sky of the 3D window with HD pictures in it (docs/hd-textures.md, "Sky"). Without an HD file none of this runs.
using System;
using System.Collections.Generic;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>An HD picture's pixels: RGBA, 4 bytes each, top row first.</summary>
    public sealed class HdSkyPixels
    {
        public readonly int Width, Height;
        public readonly byte[] Rgba;

        public HdSkyPixels(int width, int height, byte[] rgba)
        {
            if (width <= 0 || height <= 0 || rgba == null || rgba.Length != width * height * 4) throw new ArgumentException("the pixels don't fit the size");
            Width = width; Height = height; Rgba = rgba;
        }
    }

    /// <summary>
    /// Composes the sky again at <see cref="Scale"/> times the original's pixels from the calls it was drawn with
    /// (<see cref="IndexedCanvas.Ops"/>), into a layer that lies over the picture behind the 3D view: an HD picture stretched
    /// over its original's place, one without a file as blocks of its original's pixels. A pixel of the layer is see-through
    /// (alpha 0) wherever the picture below already shows the same, so what has no HD file stays the original's own pixels;
    /// it is opaque wherever an HD picture or the original it replaces has a part in it. Order, place, clip, clouds and
    /// shade are those of the calls. A picture is brought to size and shaded once (<see cref="Prepared"/>), and a layer is
    /// composed only when its calls differ from the last ones.
    /// </summary>
    public sealed class HdSky
    {
        /// <summary>Layer pixels per original pixel, across and down.</summary>
        public const int Scale = 4;
        /// <summary>Pixels the prepared pictures may hold in all (16 MB) before they are made anew.</summary>
        const int MostPrepared = 4 << 20;

        /// <summary>
        /// One layer: <see cref="Rows"/> of the canvas from its top. <see cref="Px"/> is R in the lowest byte, the bottom row
        /// first, as a texture takes it; colours stand under see-through pixels too, so a smooth filter mixes in no black.
        /// </summary>
        public sealed class Layer
        {
            public readonly int Rows;
            public const int Width = ViewBackdrop.Size * Scale;
            public int Height => Rows * Scale;
            public uint[] Px { get; internal set; }
            /// <summary>An HD picture is in it; else nothing of it is to be shown.</summary>
            public bool Shown { get; internal set; }
            internal readonly List<IndexedCanvas.Op> Calls = new List<IndexedCanvas.Op>();
            internal bool Stale = true;

            public Layer(int rows) { Rows = rows; }
        }

        /// <summary>The window's rows of the sky, and those above the window that mouse look shows.</summary>
        public readonly Layer Window = new Layer(ViewSky.Rows), Above = new Layer(ViewShift.MaxRows);

        /// <summary>A picture at the layer's size in the colours shown: alpha 0 leaves the pixel alone, or (<see cref="Reveal"/>) shows what lies behind it.</summary>
        sealed class Prepared
        {
            public int Width, Height;
            public uint[] Px;      // top row first
            public bool Hd, Opaque;
        }

        /// <summary>An HD picture's see-through pixel where its original has one: the layer has to show what lies behind.</summary>
        const uint Reveal = 1, Alpha = 0xFF000000;

        readonly Func<int, HdSkyPixels> files;
        readonly Dictionary<int, HdSkyPixels> pictures = new Dictionary<int, HdSkyPixels>();
        readonly Dictionary<(int Entry, int Shade, byte[] Map), Prepared> prepared = new Dictionary<(int, int, byte[]), Prepared>();
        readonly List<byte[]> maps = new List<byte[]>();
        int preparedPixels;
        Palette shown, own;

        /// <param name="files">The HD picture of a sky entry in the palette set now shown, or null.</param>
        public HdSky(Func<int, HdSkyPixels> files) { this.files = files; }

        /// <summary>
        /// The colours from now on: <paramref name="shown"/> those the picture behind the view is drawn in, which may be brighter
        /// or those of a party that sees in the dark; <paramref name="own"/> those of the palette set the HD files are of, as
        /// COLORS has them, from which the HD pictures are taken to the shown ones. The HD pictures are asked for again.
        /// </summary>
        public void SetColours(Palette shown, Palette own)
        {
            this.shown = shown;
            this.own = own;
            pictures.Clear();
            Forget();
            Window.Stale = Above.Stale = true;
        }

        void Forget()
        {
            prepared.Clear();
            maps.Clear();
            preparedPixels = 0;
        }

        /// <summary>
        /// Brings <paramref name="layer"/> to the calls of <paramref name="canvas"/>; whether it changed. Only rows of the
        /// layer are drawn on: the floor covers a cloud tile's rows below them.
        /// </summary>
        public bool Compose(IndexedCanvas canvas, Layer layer)
        {
            if (!layer.Stale && Same(layer.Calls, canvas.Ops)) return false;
            layer.Stale = false;
            layer.Calls.Clear();
            layer.Calls.AddRange(canvas.Ops);
            bool before = layer.Shown;
            layer.Shown = false;
            foreach (var op in layer.Calls)
                if (op.What == IndexedCanvas.Op.Kind.Draw && Hd(op.Picture.Entry) != null) { layer.Shown = true; break; }
            if (!layer.Shown) return before;
            layer.Px ??= new uint[Layer.Width * layer.Height];
            foreach (var op in layer.Calls)
                switch (op.What)
                {
                    case IndexedCanvas.Op.Kind.Fill:
                        Array.Fill(layer.Px, Colour(op.Colour));
                        break;
                    case IndexedCanvas.Op.Kind.Rect:
                        Rect(layer, op);
                        break;
                    case IndexedCanvas.Op.Kind.RepeatTop:
                        for (int y = 0; y < layer.Height - 1; y++)
                            Array.Copy(layer.Px, (layer.Height - 1) * Layer.Width, layer.Px, y * Layer.Width, Layer.Width);
                        break;
                    default:
                        Draw(layer, op);
                        break;
                }
            return true;
        }

        static bool Same(List<IndexedCanvas.Op> a, List<IndexedCanvas.Op> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                IndexedCanvas.Op p = a[i], q = b[i];
                if (p.What != q.What || p.X != q.X || p.Y != q.Y || p.W != q.W || p.H != q.H || p.Colour != q.Colour || p.Shade != q.Shade
                    || p.Picture.Entry != q.Picture.Entry || p.Picture.Pixels != q.Picture.Pixels || !SameMap(p.Remap, q.Remap)) return false;
            }
            return true;
        }

        static bool SameMap(byte[] a, byte[] b) => a == b || a != null && b != null && a.AsSpan().SequenceEqual(b);

        HdSkyPixels Hd(int entry)
        {
            if (entry < 0) return null;
            return pictures.TryGetValue(entry, out var p) ? p : pictures[entry] = files(entry);
        }

        /// <summary>A colour of the picture below, see-through.</summary>
        uint Colour(int k) => k < 0 ? 0 : Rgb(shown, k);

        static uint Rgb(Palette p, int k) => (uint)(p.Rgb[k * 3] | p.Rgb[k * 3 + 1] << 8 | p.Rgb[k * 3 + 2] << 16);

        void Rect(Layer layer, IndexedCanvas.Op op)
        {
            int left = Math.Max(0, op.X) * Scale, right = Math.Min(ViewBackdrop.Size, op.X + op.W) * Scale;
            for (int y = Math.Max(0, op.Y) * Scale; y < Math.Min(layer.Rows, op.Y + op.H) * Scale && left < right; y++)
                Array.Fill(layer.Px, Colour(op.Colour), (layer.Height - 1 - y) * Layer.Width + left, right - left);
        }

        void Draw(Layer layer, IndexedCanvas.Op op)
        {
            var p = Prepare(op);
            int left = Math.Max(0, Math.Max(op.X, op.Clip.X)) * Scale, top = Math.Max(0, Math.Max(op.Y, op.Clip.Y)) * Scale;
            int right = Math.Min(Layer.Width, Math.Min(op.X * Scale + p.Width, (op.Clip.X + op.Clip.W) * Scale));
            int bottom = Math.Min(layer.Height, Math.Min(op.Y * Scale + p.Height, (op.Clip.Y + op.Clip.H) * Scale));
            if (right <= left) return;
            var px = layer.Px;
            for (int y = top; y < bottom; y++)
            {
                int from = (y - op.Y * Scale) * p.Width + left - op.X * Scale, to = (layer.Height - 1 - y) * Layer.Width + left;
                if (p.Opaque) { Array.Copy(p.Px, from, px, to, right - left); continue; }
                for (int x = left; x < right; x++, from++, to++)
                {
                    uint s = p.Px[from], a = s >> 24;
                    if (s == 0) continue;
                    if (a == 0) px[to] |= Alpha;
                    else if (a == 255) px[to] = p.Hd ? s : s & ~Alpha;
                    else px[to] = Mix(px[to], s, a);
                }
            }
        }

        static uint Mix(uint under, uint over, uint a)
        {
            uint Channel(int shift) => ((over >> shift & 0xFF) * a + (under >> shift & 0xFF) * (255 - a) + 127) / 255 << shift;
            return Alpha | Channel(0) | Channel(8) | Channel(16);
        }

        // ---- the pictures ----

        /// <summary>The call's picture at the layer's size and in the call's shade. An original's pixels carry alpha 255 until they are drawn, so that black isn't see-through.</summary>
        Prepared Prepare(IndexedCanvas.Op op)
        {
            var map = op.Remap;
            if (map != null)
            {
                int at = maps.FindIndex(m => SameMap(m, map));
                if (at < 0) maps.Add(map); else map = maps[at];
            }
            var key = (op.Picture.Entry, op.Shade, map);
            if (prepared.TryGetValue(key, out var p)) return p;
            var o = op.Picture;
            p = new Prepared { Width = o.Width * Scale, Height = o.Height * Scale, Px = new uint[o.Width * o.Height * Scale * Scale] };
            var hd = Hd(o.Entry);
            for (int k = 0; k < Palette.Colours; k++) shaded[k] = map != null ? map[k] : (byte)(k - op.Shade);
            if (hd != null) FromFile(p, hd, o);
            else
                for (int y = 0; y < p.Height; y++)
                for (int x = 0; x < p.Width; x++)
                    if (o.Opaque(x / Scale, y / Scale))
                        p.Px[y * p.Width + x] = Alpha | Rgb(shown, shaded[o.Pixels[o.Start + y / Scale * o.Width + x / Scale]]);
            p.Hd = hd != null;
            // An original is copied without its alpha (Draw), so only an HD picture goes over whole.
            p.Opaque = p.Hd && Array.TrueForAll(p.Px, s => s >= Alpha);
            if (preparedPixels + p.Px.Length > MostPrepared) Forget();
            preparedPixels += p.Px.Length;
            return prepared[key] = p;
        }

        /// <summary>
        /// The HD picture at the layer's size, in the colours shown and darkened as its original is (<see cref="Shading"/>). A pixel in exactly the
        /// colour its original has there takes exactly the colour the original is shaded to.
        /// </summary>
        void FromFile(Prepared p, HdSkyPixels hd, Picture o)
        {
            var px = Resize(hd, p.Width, p.Height);
            shading.Begin(o, own, shown, shaded);
            for (int row = 0; row < o.Height; row++)
            for (int column = 0; column < o.Width; column++)
            {
                bool covers = o.Opaque(column, row);
                int k = o.Pixels[o.Start + row * o.Width + column];
                uint plain = Rgb(own, k), to = Rgb(shown, shaded[k]);
                for (int y = row * Scale; y < (row + 1) * Scale; y++)
                for (int i = y * p.Width + column * Scale, end = i + Scale; i < end; i++)
                {
                    uint s = px[i];
                    if (s >> 24 == 0) p.Px[i] = covers ? Reveal : 0;
                    else p.Px[i] = s & Alpha | (covers && plain == (s & ~Alpha) ? to : shading.Of(s & ~Alpha));
                }
            }
        }

        /// <summary>The palette index each index becomes in the shade a picture is prepared in, and what that does to other colours.</summary>
        readonly byte[] shaded = new byte[Palette.Colours];
        readonly Shading shading = new Shading();

        /// <summary>
        /// What a shade does to any colour of an HD picture. The original's shade steps lead from palette index to palette
        /// index, which an HD picture doesn't have; so each colour of the original picture says where it goes, and a colour
        /// between them goes where the near ones do, the nearer the more (their weight falls with the fourth power of the
        /// distance), its difference from each shrunk as that one's brightness is.
        /// </summary>
        sealed class Shading
        {
            readonly List<(int R, int G, int B, int ToR, int ToG, int ToB, float Gain)> colours = new List<(int, int, int, int, int, int, float)>();
            bool none;
            /// <summary>By colour cell, 8 steps of a channel wide: the gain and what is added; Of tells the picture it was worked out for.</summary>
            readonly (int Of, float Gain, float R, float G, float B)[] cells = new (int, float, float, float, float)[32 * 32 * 32];
            int picture;

            /// <summary>From now on for picture <paramref name="o"/> in <paramref name="own"/>, whose index k is shaded to <paramref name="shaded"/>[k] in <paramref name="shown"/>.</summary>
            public void Begin(Picture o, Palette own, Palette shown, byte[] shaded)
            {
                picture++;
                colours.Clear();
                none = true;
                var used = new bool[Palette.Colours];
                for (int y = 0; y < o.Height; y++)
                for (int x = 0; x < o.Width; x++)
                    if (o.Opaque(x, y)) used[o.Pixels[o.Start + y * o.Width + x]] = true;
                float before = 0, after = 0;
                for (int k = 0; k < used.Length; k++)
                    if (used[k]) { before += Bright(own, k); after += Bright(shown, shaded[k]); }
                float all = before > 0 ? after / before : 1;
                for (int k = 0; k < used.Length; k++)
                {
                    if (!used[k]) continue;
                    int t = shaded[k];
                    if (Rgb(shown, t) != Rgb(own, k)) none = false;
                    float b = Bright(own, k), gain = b > 0 ? Bright(shown, t) / b : all;
                    byte[] from = own.Rgb, to = shown.Rgb;
                    colours.Add((from[k * 3], from[k * 3 + 1], from[k * 3 + 2], to[t * 3], to[t * 3 + 1], to[t * 3 + 2], Math.Min(gain, 1.5f)));
                }
            }

            static float Bright(Palette p, int k) => 0.299f * p.Rgb[k * 3] + 0.587f * p.Rgb[k * 3 + 1] + 0.114f * p.Rgb[k * 3 + 2];

            /// <summary>The shaded colour of <paramref name="s"/>, both without alpha.</summary>
            public uint Of(uint s)
            {
                if (none) return s;
                int r = (int)(s & 0xFF), g = (int)(s >> 8 & 0xFF), b = (int)(s >> 16);
                ref var c = ref cells[(r >> 3) << 10 | (g >> 3) << 5 | b >> 3];
                if (c.Of != picture) c = Cell(r | 7, g | 7, b | 7);
                return Byte(r * c.Gain + c.R) | Byte(g * c.Gain + c.G) << 8 | Byte(b * c.Gain + c.B) << 16;
            }

            static uint Byte(float v) => v <= 0 ? 0 : v >= 255 ? 255 : (uint)(v + 0.5f);

            /// <summary>The cell whose last colour is (r, g, b), worked out for the one in its middle.</summary>
            (int, float, float, float, float) Cell(int r, int g, int b)
            {
                (r, g, b) = (r - 3, g - 3, b - 3);
                float sum = 0, gain = 0, addR = 0, addG = 0, addB = 0;
                foreach (var c in colours)
                {
                    float d = (c.R - r) * (c.R - r) + (c.G - g) * (c.G - g) + (c.B - b) * (c.B - b) + 1, w = 1 / (d * d);
                    sum += w;
                    gain += w * c.Gain;
                    addR += w * (c.ToR - c.R * c.Gain);
                    addG += w * (c.ToG - c.G * c.Gain);
                    addB += w * (c.ToB - c.B * c.Gain);
                }
                return (picture, gain / sum, addR / sum, addG / sum, addB / sum);
            }
        }

        // ---- the size ----

        /// <summary>
        /// The picture at another size, each pixel the mean of those it covers: a larger one keeps its pixels as sharp blocks. See-through pixels lend no colour. R in the lowest byte, top row first.
        /// </summary>
        internal static uint[] Resize(HdSkyPixels hd, int width, int height)
        {
            var o = new uint[width * height];
            var d = hd.Rgba;
            if (hd.Width == width && hd.Height == height)
            {
                for (int i = 0; i < o.Length; i++) o[i] = (uint)(d[i * 4] | d[i * 4 + 1] << 8 | d[i * 4 + 2] << 16 | d[i * 4 + 3] << 24);
                return o;
            }
            Taps(hd.Width, width, out var fromX, out var weightX);
            Taps(hd.Height, height, out var fromY, out var weightY);
            var rows = new float[hd.Height * width * 4];      // brought to width, colours times alpha
            for (int y = 0; y < hd.Height; y++)
            for (int x = 0; x < width; x++)
                for (int t = 0; t < weightX[x].Length; t++)
                {
                    int s = (y * hd.Width + fromX[x] + t) * 4, to = (y * width + x) * 4;
                    float w = weightX[x][t], a = w * d[s + 3] / 255f;
                    rows[to] += a * d[s];
                    rows[to + 1] += a * d[s + 1];
                    rows[to + 2] += a * d[s + 2];
                    rows[to + 3] += a;
                }
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int t = 0; t < weightY[y].Length; t++)
                {
                    int s = ((fromY[y] + t) * width + x) * 4;
                    float w = weightY[y][t];
                    r += w * rows[s];
                    g += w * rows[s + 1];
                    b += w * rows[s + 2];
                    a += w * rows[s + 3];
                }
                uint alpha = (uint)(Math.Min(a, 1) * 255 + 0.5f);
                if (alpha > 0) o[y * width + x] = Round(r / a) | Round(g / a) << 8 | Round(b / a) << 16 | alpha << 24;
            }
            return o;
        }

        static uint Round(float v) => v >= 255 ? 255 : (uint)(v + 0.5f);

        /// <summary>For each of <paramref name="to"/> pixels the first of <paramref name="from"/> pixels it takes from, and the weights of that one and the next.</summary>
        static void Taps(int from, int to, out int[] first, out float[][] weights)
        {
            first = new int[to];
            weights = new float[to][];
            double step = (double)from / to;
            for (int i = 0; i < to; i++)
            {
                // the stretch of the source it covers
                double low = i * step, high = Math.Min(from, low + step);
                int at = first[i] = Math.Min(from - 1, (int)(low + 1e-6)), end = Math.Max(at + 1, (int)Math.Ceiling(high - 1e-6));
                var w = weights[i] = new float[end - at];
                for (int k = 0; k < w.Length; k++) w[k] = (float)((Math.Min(high, at + k + 1) - Math.Max(low, at + k)) / (high - low));
            }
        }
    }
}
