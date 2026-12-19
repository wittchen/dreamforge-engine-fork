// SPDX-License-Identifier: GPL-3.0-only
// The app icon of a player build (Games/Strahd/StrahdAppIcon.cs): the cut from the title picture and the ICNS file macOS
// reads. A broken file shows no error anywhere, only the generic icon, so the file is taken apart here: every entry a
// PNG with valid checksums whose pixels inflate back to the picture. Made-up pictures; no game data.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdAppIconTests
    {
        const int Size = StrahdAppIcon.Size;

        /// <summary>A 320 x 400 title picture whose every pixel tells where it is.</summary>
        static byte[] Title(int width, int height)
        {
            var o = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = (y * width + x) * 4;
                    o[i] = (byte)x; o[i + 1] = (byte)y; o[i + 2] = (byte)((x >> 8) | (y >> 8) << 4); o[i + 3] = 255;
                }
            return o;
        }

        static int[] Pixel(byte[] rgba, int width, int x, int y)
        {
            int i = (y * width + x) * 4;
            return new int[] { rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3] };
        }

        [Test]
        public void TheCutFillsTheSquareEachGamePixelFiveByThree()
        {
            var title = Title(320, 400);
            var icon = StrahdAppIcon.Render(title, 320, 400);
            Assert.That(icon.Length, Is.EqualTo(Size * Size * 4));
            // The cut 205 x 342 at (115, 16) becomes 1025 x 1026; the square keeps its first 1024 columns and rows.
            Assert.That(Pixel(icon, Size, 0, 0), Is.EqualTo(Pixel(title, 320, 115, 16)), "top left of the cut");
            Assert.That(Pixel(icon, Size, 4, 2), Is.EqualTo(Pixel(title, 320, 115, 16)), "one game pixel is 5 x 3");
            Assert.That(Pixel(icon, Size, 5, 3), Is.EqualTo(Pixel(title, 320, 116, 17)), "the next game pixel");
            Assert.That(Pixel(icon, Size, 1023, 1023), Is.EqualTo(Pixel(title, 320, 319, 357)), "bottom right of the square");
            int seeThrough = 0;
            for (int i = 3; i < icon.Length; i += 4)
                if (icon[i] != 255) seeThrough++;
            Assert.That(seeThrough, Is.EqualTo(0), "every pixel is opaque: no transparent rim");
        }

        [Test]
        public void ShrinkingAveragesColourOverTheCoveredPartAndAlphaOverTheBlock()
        {
            // 2 x 2 -> 1: one opaque red pixel, one opaque blue, two transparent black.
            var block = new byte[] { 255, 0, 0, 255, 0, 0, 255, 255, 0, 0, 0, 0, 0, 0, 0, 0 };
            Assert.That(StrahdAppIcon.Shrink(block, 2, 2), Is.EqualTo(new byte[] { 128, 0, 128, 128 }));
        }

        [Test]
        public void TheIcnsHoldsEverySizeAsAPngThatInflatesToThePicture()
        {
            var square = StrahdAppIcon.Render(Title(320, 400), 320, 400);
            byte[] icns = StrahdAppIcon.Icns(square);

            Assert.That(Encoding.ASCII.GetString(icns, 0, 4), Is.EqualTo("icns"));
            Assert.That(BigEndian(icns, 4), Is.EqualTo(icns.Length), "the file's length");
            var sides = new Dictionary<string, int>();
            for (int at = 8; at < icns.Length;)
            {
                string type = Encoding.ASCII.GetString(icns, at, 4);
                int length = BigEndian(icns, at + 4);
                Assert.That(length, Is.GreaterThan(8).And.LessThanOrEqualTo(icns.Length - at), type);
                var png = new byte[length - 8];
                Buffer.BlockCopy(icns, at + 8, png, 0, png.Length);
                int side = CheckPng(png, type, out byte[] pixels);
                Assert.That(pixels, Is.EqualTo(StrahdAppIcon.Shrink(square, Size, Size / side)), type + ": pixels");
                sides[type] = side;
                at += length;
            }
            Assert.That(sides, Is.EqualTo(new Dictionary<string, int>
            {
                ["icp4"] = 16, ["ic11"] = 32, ["icp5"] = 32, ["ic12"] = 64, ["ic07"] = 128, ["ic13"] = 256,
                ["ic08"] = 256, ["ic14"] = 512, ["ic09"] = 512, ["ic10"] = 1024,
            }));
        }

        /// <summary>Checks one PNG (signature, chunk CRCs, zlib header and Adler-32) and returns its side and RGBA pixels.</summary>
        static int CheckPng(byte[] png, string type, out byte[] pixels)
        {
            Assert.That(png[..8], Is.EqualTo(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }), type + ": signature");
            int width = 0, height = 0;
            var idat = new MemoryStream();
            for (int at = 8; at < png.Length;)
            {
                int length = BigEndian(png, at);
                string chunk = Encoding.ASCII.GetString(png, at + 4, 4);
                Assert.That(BigEndian(png, at + 8 + length), Is.EqualTo((int)Crc32(png, at + 4, length + 4)), $"{type}: {chunk} CRC");
                if (chunk == "IHDR")
                {
                    width = BigEndian(png, at + 8);
                    height = BigEndian(png, at + 12);
                    Assert.That(png[(at + 16)..(at + 21)], Is.EqualTo(new byte[] { 8, 6, 0, 0, 0 }), type + ": 8-bit RGBA");
                }
                if (chunk == "IDAT") idat.Write(png, at + 8, length);
                at += 12 + length;
            }
            Assert.That(width, Is.EqualTo(height), type + ": square");
            byte[] z = idat.ToArray();
            Assert.That((z[0] << 8 | z[1]) % 31, Is.EqualTo(0), type + ": zlib header check");
            var rows = new MemoryStream();
            using (var inflate = new DeflateStream(new MemoryStream(z, 2, z.Length - 6), CompressionMode.Decompress))
                inflate.CopyTo(rows);
            byte[] raw = rows.ToArray();
            Assert.That(BigEndian(z, z.Length - 4), Is.EqualTo((int)Adler32(raw)), type + ": Adler-32");
            Assert.That(raw.Length, Is.EqualTo(height * (width * 4 + 1)), type + ": rows");
            pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                Assert.That(raw[y * (width * 4 + 1)], Is.EqualTo(0), type + ": filter byte");
                Buffer.BlockCopy(raw, y * (width * 4 + 1) + 1, pixels, y * width * 4, width * 4);
            }
            return width;
        }

        static int BigEndian(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];

        static uint Crc32(byte[] data, int start, int count)
        {
            uint crc = 0xFFFFFFFFu;
            for (int i = start; i < start + count; i++)
            {
                crc ^= data[i];
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
            return crc ^ 0xFFFFFFFFu;
        }

        static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            foreach (byte x in data) { a = (a + x) % 65521; b = (b + a) % 65521; }
            return b << 16 | a;
        }
    }
}
