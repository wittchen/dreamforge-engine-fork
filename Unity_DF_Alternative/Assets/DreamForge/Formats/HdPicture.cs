// SPDX-License-Identifier: GPL-3.0-only
// A finished HD picture between its package (HdPackage) and the PNG file in the HD folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>
    /// A picture as colour numbers with their colours, or as RGBA when it has more than 256 colours or half-transparent
    /// points. A transparent point has no colour of its own here; the PNG gives it the nearest opaque one.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "HD pictures the player can load; the original has only its own art")]
    public sealed class HdPicture
    {
        /// <summary>The longest side read from a package.</summary>
        public const int MaxSide = 8192;

        public int Width { get; }
        public int Height { get; }
        /// <summary>Three bytes per colour number; null: <see cref="Points"/> is RGBA.</summary>
        public byte[] Colours { get; }
        /// <summary>Colour number 0 is the transparent one.</summary>
        public bool HasTransparent { get; }
        /// <summary>Top row first: a colour number per point, or four bytes.</summary>
        public byte[] Points { get; }

        internal HdPicture(int width, int height, byte[] colours, bool hasTransparent, byte[] points)
        {
            Width = width;
            Height = height;
            Colours = colours;
            HasTransparent = hasTransparent;
            Points = points;
        }

        /// <summary>From RGBA, top row first. The colour under a fully transparent point is dropped.</summary>
        public static HdPicture FromRgba(int width, int height, byte[] rgba)
        {
            if (width < 1 || height < 1 || width > MaxSide || height > MaxSide || rgba.Length != width * height * 4)
                throw new ArgumentException($"{rgba.Length} bytes are no picture of {width} x {height}");
            var numbers = new Dictionary<int, byte>();
            var colours = new List<byte>();
            var points = new byte[width * height];
            bool transparent = false, whole = true;
            for (int i = 3; i < rgba.Length; i += 4)
            {
                transparent |= rgba[i] == 0;
                whole &= rgba[i] == 0 || rgba[i] == 255;
            }
            if (transparent) colours.AddRange(new byte[3]);
            for (int i = 0; whole && i < points.Length; i++)
            {
                int o = i * 4;
                if (rgba[o + 3] == 0) continue;
                int colour = rgba[o] | rgba[o + 1] << 8 | rgba[o + 2] << 16;
                if (!numbers.TryGetValue(colour, out byte k))
                {
                    if (colours.Count == 256 * 3) { whole = false; break; }
                    numbers[colour] = k = (byte)(colours.Count / 3);
                    colours.Add(rgba[o]); colours.Add(rgba[o + 1]); colours.Add(rgba[o + 2]);
                }
                points[i] = k;
            }
            if (whole) return new HdPicture(width, height, colours.ToArray(), transparent, points);
            var copy = (byte[])rgba.Clone();
            for (int i = 0; i < copy.Length; i += 4)
                if (copy[i + 3] == 0) copy[i] = copy[i + 1] = copy[i + 2] = 0;
            return new HdPicture(width, height, null, false, copy);
        }

        // ---- the PNG file ----

        /// <summary>
        /// The picture as a PNG file. Under a transparent point lies the colour of the nearest opaque one, as in the files
        /// hd_upscale.py writes: the engine's smaller mipmaps mix it in, and any other colour would show as a seam.
        /// </summary>
        public byte[] ToPng()
        {
            int n = Width * Height;
            var seen = new bool[n];
            for (int i = 0; i < n; i++) seen[i] = Colours != null ? !HasTransparent || Points[i] != 0 : Points[i * 4 + 3] != 0;
            int[] nearest = Nearest(seen);
            if (Colours == null) return Png(6, null, null, Rgba(seen, nearest), 4);

            // A number of its own for each colour that lies under transparent points; they come first, so tRNS stays short.
            var under = new int[256];
            var palette = new List<byte>();
            for (int i = 0; i < n; i++)
            {
                int k = Points[nearest[i]];
                if (seen[i] || under[k] != 0) continue;
                palette.Add(Colours[k * 3]); palette.Add(Colours[k * 3 + 1]); palette.Add(Colours[k * 3 + 2]);
                under[k] = palette.Count / 3;
            }
            int hidden = palette.Count / 3, first = HasTransparent ? 1 : 0, opaque = Colours.Length / 3 - first;
            if (hidden + opaque > 256) return Png(6, null, null, Rgba(seen, nearest), 4);
            for (int i = first * 3; i < Colours.Length; i++) palette.Add(Colours[i]);
            var points = new byte[n];
            for (int i = 0; i < n; i++) points[i] = (byte)(seen[i] ? hidden + Points[i] - first : under[Points[nearest[i]]] - 1);
            // Always a tRNS, if only to say that the first colour is opaque: every file then loads with an alpha channel, as the RGBA ones do.
            return Png(3, palette.ToArray(), hidden > 0 ? new byte[hidden] : new byte[] { 255 }, points, 1);
        }

        byte[] Rgba(bool[] seen, int[] nearest)
        {
            var o = new byte[Width * Height * 4];
            for (int i = 0; i < seen.Length; i++)
            {
                if (Colours == null) Array.Copy(Points, nearest[i] * 4, o, i * 4, 3);
                else Array.Copy(Colours, Points[nearest[i]] * 3, o, i * 4, 3);
                o[i * 4 + 3] = Colours == null ? Points[i * 4 + 3] : seen[i] ? (byte)255 : (byte)0;
            }
            return o;
        }

        /// <summary>For each point the nearest one that is <paramref name="seen"/>, counted in steps to one of the eight neighbours; itself when none is.</summary>
        int[] Nearest(bool[] seen)
        {
            var from = new int[seen.Length];
            var queue = new int[seen.Length];
            int head = 0, tail = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                from[i] = seen[i] ? i : -1;
                if (seen[i]) queue[tail++] = i;
            }
            while (head < tail)
            {
                int i = queue[head++], x = i % Width, y = i / Width;
                for (int ny = Math.Max(0, y - 1); ny <= Math.Min(Height - 1, y + 1); ny++)
                    for (int nx = Math.Max(0, x - 1); nx <= Math.Min(Width - 1, x + 1); nx++)
                    {
                        int j = ny * Width + nx;
                        if (from[j] >= 0) continue;
                        from[j] = from[i];
                        queue[tail++] = j;
                    }
            }
            for (int i = 0; i < from.Length; i++) if (from[i] < 0) from[i] = i;
            return from;
        }

        byte[] Png(byte colourType, byte[] palette, byte[] alpha, byte[] points, int bytesPerPoint)
        {
            using var png = new MemoryStream();
            png.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 }, 0, 8);
            var head = new byte[13];
            BigEndian(Width, head, 0); BigEndian(Height, head, 4);
            head[8] = 8; head[9] = colourType;
            Chunk(png, "IHDR", head);
            if (palette != null) Chunk(png, "PLTE", palette);
            if (alpha != null) Chunk(png, "tRNS", alpha);
            int row = Width * bytesPerPoint;
            var raw = new byte[(row + 1) * Height];   // a filter byte (0, none) before each row
            for (int y = 0; y < Height; y++) Array.Copy(points, y * row, raw, y * (row + 1) + 1, row);
            using (var data = new MemoryStream())
            {
                data.WriteByte(0x78); data.WriteByte(0xDA);
                using (var deflate = new DeflateStream(data, CompressionLevel.Optimal, true)) deflate.Write(raw, 0, raw.Length);
                uint a = 1, b = 0;
                foreach (byte v in raw) { a = (a + v) % 65521; b = (b + a) % 65521; }
                var sum = new byte[4];
                BigEndian((int)(b << 16 | a), sum, 0);
                data.Write(sum, 0, 4);
                Chunk(png, "IDAT", data.ToArray());
            }
            Chunk(png, "IEND", Array.Empty<byte>());
            return png.ToArray();
        }

        static void BigEndian(int v, byte[] to, int at)
        {
            to[at] = (byte)(v >> 24); to[at + 1] = (byte)(v >> 16); to[at + 2] = (byte)(v >> 8); to[at + 3] = (byte)v;
        }

        static void Chunk(Stream png, string type, byte[] data)
        {
            var b = new byte[data.Length + 12];
            BigEndian(data.Length, b, 0);
            Encoding.ASCII.GetBytes(type, 0, 4, b, 4);
            data.CopyTo(b, 8);
            uint crc = 0xFFFFFFFF;
            for (int i = 4; i < b.Length - 4; i++) crc = CrcTable[(crc ^ b[i]) & 255] ^ crc >> 8;
            BigEndian((int)~crc, b, b.Length - 4);
            png.Write(b, 0, b.Length);
        }

        static readonly uint[] CrcTable = MakeCrcTable();

        static uint[] MakeCrcTable()
        {
            var t = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ c >> 1 : c >> 1;
                t[i] = c;
            }
            return t;
        }
    }
}
