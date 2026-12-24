// SPDX-License-Identifier: GPL-3.0-only
// Reads the PNG files of an HD folder: 8 bits a channel, RGB, RGBA or a palette, not interlaced. The engine itself reads
// its pictures with Unity; this is for tools/hd_package and the tests.
using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace DreamForge.HdPackageTool
{
    public static class PngReader
    {
        /// <summary>The file's pixels as RGBA, top row first, the colour under transparent points as the file has it.</summary>
        public static byte[] Rgba(byte[] png, out int width, out int height)
        {
            if (png.Length < 8 || png[0] != 0x89 || png[1] != 'P') throw new InvalidDataException("no PNG file");
            width = height = 0;
            int type = -1;
            byte[] palette = null, alpha = Array.Empty<byte>();
            using var packed = new MemoryStream();
            for (int at = 8; at < png.Length;)
            {
                int n = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
                var data = png.AsSpan(at + 8, n);
                switch (Encoding.ASCII.GetString(png, at + 4, 4))
                {
                    case "IHDR":
                        width = BinaryPrimitives.ReadInt32BigEndian(data);
                        height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                        type = data[9];
                        if (data[8] != 8 || (type != 2 && type != 3 && type != 6) || data[12] != 0)
                            throw new InvalidDataException($"a PNG of {data[8]} bits, type {type}, interlace {data[12]}");
                        break;
                    case "PLTE": palette = data.ToArray(); break;
                    case "tRNS": alpha = data.ToArray(); break;
                    case "IDAT": packed.Write(data); break;
                }
                at += n + 12;
            }
            if (type != 3 && alpha.Length > 0) throw new InvalidDataException("a PNG with a transparent colour instead of an alpha channel");
            packed.Position = 0;
            int size = type == 3 ? 1 : type == 2 ? 3 : 4, row = width * size;
            var raw = new byte[(row + 1) * height];
            using (var z = new ZLibStream(packed, CompressionMode.Decompress)) z.ReadExactly(raw);
            var points = new byte[row * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < row; x++)
                {
                    int left = x >= size ? points[y * row + x - size] : 0, up = y > 0 ? points[(y - 1) * row + x] : 0;
                    int corner = x >= size && y > 0 ? points[(y - 1) * row + x - size] : 0;
                    int guess = raw[y * (row + 1)] switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, 4 => Paeth(left, up, corner), var f => throw new InvalidDataException($"PNG filter {f}") };
                    points[y * row + x] = (byte)(raw[y * (row + 1) + 1 + x] + guess);
                }
            var rgba = new byte[width * height * 4];
            for (int i = 0; i < width * height; i++)
            {
                int k = points[type == 3 ? i : 0];
                Array.Copy(type == 3 ? palette : points, type == 3 ? k * 3 : i * size, rgba, i * 4, 3);
                rgba[i * 4 + 3] = type == 6 ? points[i * 4 + 3] : type == 3 && k < alpha.Length ? alpha[k] : (byte)255;
            }
            return rgba;
        }

        static int Paeth(int a, int b, int c)
        {
            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }
    }
}
