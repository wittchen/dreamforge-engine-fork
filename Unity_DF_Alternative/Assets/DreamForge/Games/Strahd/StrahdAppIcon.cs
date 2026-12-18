// SPDX-License-Identifier: GPL-3.0-only
// The macOS app icon of a player build, made from the user's game data when the app is built (Editor/PlayerBuild.cs,
// through GameProfile.AppIcon).
// No picture of the game is kept in the repository. When a second game gets an icon, the PNG and ICNS writing moves to a
// shared place.
using System;
using System.IO;
using System.IO.Compression;
using DreamForge.Core;

namespace DreamForge.Games
{
    /// <summary>
    /// The app icon: Strahd before the moon and the bats, cut from the title picture (<see cref="StrahdsPossession"/>'s
    /// <see cref="GameProfile.TitlePicture"/>, RES0 entry 97 in palette 12) and enlarged without smoothing, each game
    /// pixel 5 x 3 icon pixels (the 320 x 400 screen's pixel shape on a 4:3 display, docs/formats/images.md), filling the
    /// whole square of 1024: macOS rounds the corners of such an icon, while it puts one with a transparent rim, smaller,
    /// on a grey plate. The owner chose this cut on 18 December 2026 (candidate B, filling the square).
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the app icon of a player build; the original is a DOS program without one")]
    public static class StrahdAppIcon
    {
        /// <summary>
        /// The cut from the title picture, in game pixels: 205 x 342 at (115, 16), enlarged 1025 x 1026, of which the
        /// square keeps the first 1024 columns and rows (the last column and row of the cut only in part).
        /// </summary>
        public const int CropX = 115, CropY = 16, CropWidth = 205, CropHeight = 342;
        /// <summary>Icon pixels per game pixel, across and down.</summary>
        public const int PixelWidth = 5, PixelHeight = 3;
        /// <summary>The side of the largest icon picture.</summary>
        public const int Size = 1024;

        /// <summary>
        /// The ICNS file's picture types and their sides (Apple's icon family types holding PNG data): every size macOS
        /// asks for, from 16 up to 512 at double density (1024).
        /// </summary>
        static readonly (string Type, int Side)[] Types =
        {
            ("icp4", 16), ("ic11", 32), ("icp5", 32), ("ic12", 64), ("ic07", 128), ("ic13", 256),
            ("ic08", 256), ("ic14", 512), ("ic09", 512), ("ic10", 1024),
        };

        /// <summary>
        /// The icon as an ICNS file, read from Strahd's game files (data-path.txt). Returns null and sets
        /// <paramref name="error"/> when a file is missing or can't be read; never throws.
        /// </summary>
        public static byte[] Icns(out string error)
        {
            var profile = StrahdsPossession.Profile;
            byte[] title = profile.TitlePicture.Read(profile.Key, out int width, out int height, out error);
            if (title == null) return null;
            try
            {
                return Icns(Render(title, width, height));
            }
            catch (Exception e)
            {
                error = $"app icon: {e.GetType().Name}: {e.Message}";
                return null;
            }
        }

        /// <summary>
        /// The square icon picture (RGBA, top row first, <see cref="Size"/> x <see cref="Size"/>): the cut from the title
        /// picture <paramref name="rgba"/> (<paramref name="width"/> x <paramref name="height"/>, top row first), each pixel
        /// <see cref="PixelWidth"/> x <see cref="PixelHeight"/>, from its top left corner over the whole square.
        /// </summary>
        public static byte[] Render(byte[] rgba, int width, int height)
        {
            if (CropX + CropWidth > width || CropY + CropHeight > height)
                throw new ArgumentException($"the title picture is {width} x {height}, too small for the icon's cut");
            var o = new byte[Size * Size * 4];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int from = ((CropY + y / PixelHeight) * width + CropX + x / PixelWidth) * 4;
                    Buffer.BlockCopy(rgba, from, o, (y * Size + x) * 4, 4);
                }
            return o;
        }

        /// <summary>
        /// The ICNS file of the square picture <paramref name="square"/> (RGBA, <see cref="Size"/> x <see cref="Size"/>):
        /// one PNG per entry of <see cref="Types"/>, the smaller ones averaged down from it.
        /// </summary>
        public static byte[] Icns(byte[] square)
        {
            var file = new MemoryStream();
            file.Write(new byte[8], 0, 8);   // "icns" and the file's length, written at the end
            foreach (var (type, side) in Types)
            {
                byte[] png = Png(Shrink(square, Size, Size / side), side, side);
                WriteType(file, type);
                WriteBigEndian(file, 8 + png.Length);
                file.Write(png, 0, png.Length);
            }
            byte[] icns = file.ToArray();
            WriteType(icns, 0, "icns");
            WriteBigEndian(icns, 4, icns.Length);
            return icns;
        }

        /// <summary>
        /// <paramref name="rgba"/> (<paramref name="side"/> x <paramref name="side"/>) made <paramref name="factor"/> times
        /// smaller: each block of factor x factor pixels becomes one, its colour averaged over the block's covered part
        /// (weighted by alpha, so transparent pixels don't darken it) and its alpha over the whole block.
        /// </summary>
        public static byte[] Shrink(byte[] rgba, int side, int factor)
        {
            if (factor == 1) return rgba;
            int n = side / factor, area = factor * factor;
            var o = new byte[n * n * 4];
            for (int by = 0; by < n; by++)
                for (int bx = 0; bx < n; bx++)
                {
                    long r = 0, g = 0, b = 0, a = 0;
                    for (int y = by * factor; y < (by + 1) * factor; y++)
                        for (int x = bx * factor; x < (bx + 1) * factor; x++)
                        {
                            int i = (y * side + x) * 4, alpha = rgba[i + 3];
                            r += rgba[i] * alpha; g += rgba[i + 1] * alpha; b += rgba[i + 2] * alpha; a += alpha;
                        }
                    int k = (by * n + bx) * 4;
                    if (a == 0) continue;
                    o[k] = (byte)((r + a / 2) / a);
                    o[k + 1] = (byte)((g + a / 2) / a);
                    o[k + 2] = (byte)((b + a / 2) / a);
                    o[k + 3] = (byte)((a + area / 2) / area);
                }
            return o;
        }

        /// <summary>A PNG file of <paramref name="rgba"/> (8-bit RGBA, top row first, no filter).</summary>
        public static byte[] Png(byte[] rgba, int width, int height)
        {
            var rows = new byte[height * (width * 4 + 1)];   // each row starts with its filter byte 0
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(rgba, y * width * 4, rows, y * (width * 4 + 1) + 1, width * 4);

            var zlib = new MemoryStream();
            zlib.WriteByte(0x78);   // zlib header: deflate, 32 KB window, default compression
            zlib.WriteByte(0x9C);
            using (var deflate = new DeflateStream(zlib, CompressionLevel.Optimal, true))
                deflate.Write(rows, 0, rows.Length);
            WriteBigEndian(zlib, (int)Adler32(rows));

            var header = new byte[13];
            WriteBigEndian(header, 0, width);
            WriteBigEndian(header, 4, height);
            header[8] = 8;   // bits per channel
            header[9] = 6;   // RGBA

            var png = new MemoryStream();
            png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            WriteChunk(png, "IHDR", header);
            WriteChunk(png, "IDAT", zlib.ToArray());
            WriteChunk(png, "IEND", Array.Empty<byte>());
            return png.ToArray();
        }

        static void WriteChunk(Stream s, string type, byte[] data)
        {
            WriteBigEndian(s, data.Length);
            var typed = new byte[4 + data.Length];
            WriteType(typed, 0, type);
            Buffer.BlockCopy(data, 0, typed, 4, data.Length);
            s.Write(typed, 0, typed.Length);
            WriteBigEndian(s, (int)Crc32(typed));
        }

        static uint[] crcTable;

        /// <summary>PNG's CRC-32 (polynomial 0xEDB88320, start and end inverted).</summary>
        static uint Crc32(byte[] data)
        {
            if (crcTable == null)
            {
                var t = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    t[n] = c;
                }
                crcTable = t;
            }
            uint crc = 0xFFFFFFFFu;
            foreach (byte b in data) crc = crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        /// <summary>zlib's Adler-32 checksum.</summary>
        static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            foreach (byte x in data)
            {
                a = (a + x) % 65521;
                b = (b + a) % 65521;
            }
            return (b << 16) | a;
        }

        static void WriteType(Stream s, string type)
        {
            for (int i = 0; i < 4; i++) s.WriteByte((byte)type[i]);
        }

        static void WriteType(byte[] o, int at, string type)
        {
            for (int i = 0; i < 4; i++) o[at + i] = (byte)type[i];
        }

        static void WriteBigEndian(Stream s, int v)
        {
            s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v);
        }

        static void WriteBigEndian(byte[] o, int at, int v)
        {
            o[at] = (byte)(v >> 24); o[at + 1] = (byte)(v >> 16); o[at + 2] = (byte)(v >> 8); o[at + 3] = (byte)v;
        }
    }
}
