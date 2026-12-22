// SPDX-License-Identifier: GPL-3.0-only
// NAME.DFA, the films of Menzoberranzan and Stone Prophet: docs/formats/cutscenes.md, ".DFA". Read frame by frame from a
// stream, decoded onto one picture that stays from frame to frame: four VGA planes one after another, as the player keeps it.
using System;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>What a chunk of a film does (its u32 type; the four letters before it are only a name).</summary>
    public enum DfaChunk
    {
        /// <summary>The frame ends.</summary>
        End = 0,
        /// <summary>256 x RGB with 6 bits per component.</summary>
        Palette = 1,
        /// <summary>The picture's bytes as they stand.</summary>
        Copy = 2,
        /// <summary>Words and matches from a start position on.</summary>
        Words = 3,
        /// <summary>Lines changed in segments of bytes.</summary>
        ByteLines = 4,
        /// <summary>Lines changed in segments of words.</summary>
        WordLines = 5,
        /// <summary>Stretches of words changed over the whole picture.</summary>
        WordRuns = 6,
        /// <summary>Words, matches and skips from the picture's start on.</summary>
        WordsAndSkips = 7,
        /// <summary>The picture cleared (P only; M's player has no such type).</summary>
        Clear = 8,
    }

    /// <summary>
    /// A film: a header of 128 bytes, then chunks (docs/formats/cutscenes.md, ".DFA"). Open reads the header;
    /// <see cref="Next"/> plays it frame by frame. Owns the stream it was opened on.
    /// </summary>
    public sealed class DfaFile : IDisposable
    {
        /// <summary>A palette chunk's bytes: 256 x RGB, 6 bits per component.</summary>
        public const int PaletteBytes = 768;
        const int HeaderBytes = 128, ChunkHead = 12;
        /// <summary>The largest picture taken, and the longest chunk: far above the films' 320 x 400, so a broken size is an error and no huge buffer.</summary>
        const int MaxPicture = 1 << 20, MaxChunk = 1 << 22;

        /// <summary>The film's frames, its picture's columns and rows, and the milliseconds a frame stands by the header (M's program has its own rate per film).</summary>
        public int Frames { get; }
        public int Width { get; }
        public int Height { get; }
        public int Milliseconds { get; }
        /// <summary>The name errors are reported with (the file's name).</summary>
        public string Name { get; }

        /// <summary>The picture after the frames read so far, <see cref="Width"/> x <see cref="Height"/> palette indices, row by row; the same array all the film.</summary>
        public byte[] Pixels { get; }
        /// <summary>The palette, <see cref="PaletteBytes"/> bytes with 6 bits per component, black at the start; the same array all the film.</summary>
        public byte[] Palette { get; } = new byte[PaletteBytes];
        /// <summary>Counts the palette chunks read, so a reader takes a new palette once.</summary>
        public int PaletteVersion { get; private set; }
        /// <summary>The frames read so far.</summary>
        public int Frame { get; private set; }

        readonly Stream stream;
        readonly bool planar;
        readonly byte[] picture;                 // the planes one after another
        readonly byte[] head = new byte[ChunkHead];
        byte[] data = new byte[0x8000];          // the chunk's data
        int length;                              // the bytes of it the chunk brought

        DfaFile(Stream stream, string name, int frames, int width, int height, int milliseconds, bool planar)
        {
            this.stream = stream;
            Name = name;
            Frames = frames;
            Width = width;
            Height = height;
            Milliseconds = milliseconds;
            this.planar = planar;
            picture = new byte[width * height];
            Pixels = new byte[width * height];
        }

        /// <summary>
        /// The film on <paramref name="stream"/> (read from where it stands), up to its first chunk; the file owns the
        /// stream. <see cref="InvalidDataException"/> when it is no film or cut short, the stream then closed.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0003d8fc")]
        public static DfaFile Open(Stream stream, string name = "DFA")
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            try
            {
                var h = new byte[HeaderBytes];
                if (AnmFile.ReadAll(stream, h, HeaderBytes) < HeaderBytes) throw new InvalidDataException($"{name}: the header is cut short");
                if (h[0] != 'D' || h[1] != 'F' || h[2] != 'I' || h[3] != 'A') throw new InvalidDataException($"{name}: no DFA film");
                int U16(int at) => h[at] | h[at + 1] << 8;
                uint U32(int at) => (uint)(U16(at) | U16(at + 2) << 16);
                int width = U16(8), height = U16(10);
                uint first = U32(16);
                if (width == 0 || height == 0 || width % 4 != 0 || width * (long)height > MaxPicture) throw new InvalidDataException($"{name}: a picture of {width} x {height}");
                if (first < HeaderBytes || first > MaxChunk) throw new InvalidDataException($"{name}: the first chunk at {first}");
                var gap = new byte[first - HeaderBytes];
                if (AnmFile.ReadAll(stream, gap, gap.Length) < gap.Length) throw new InvalidDataException($"{name}: the file ends before the first chunk");
                return new DfaFile(stream, name, U16(6), width, height, (int)Math.Min(U32(12), int.MaxValue), h[5] == 1);
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }

        public void Dispose() => stream.Dispose();

        /// <summary>
        /// Reads the next frame onto <see cref="Pixels"/> and <see cref="Palette"/>; false when the film has none left. A
        /// chunk of an unknown type, one whose data end before what it draws or that draws outside the picture, and a file
        /// that ends inside a frame are an <see cref="InvalidDataException"/>.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0003d764")]
        [NotOriginal(NotOriginalKind.Addition, "a broken file is a format error; the original writes past its buffer and ends the program at an unknown type")]
        public bool Next()
        {
            if (Frame >= Frames) return false;
            for (;;)
            {
                if (AnmFile.ReadAll(stream, head, ChunkHead) < ChunkHead) throw Broken("the file ends inside the frame");
                uint size = (uint)(head[4] | head[5] << 8 | head[6] << 16 | head[7] << 24);
                uint type = (uint)(head[8] | head[9] << 8 | head[10] << 16 | head[11] << 24);
                if (size > MaxChunk) throw Broken($"a chunk of {size} bytes");
                length = (int)size;
                if (data.Length < length) data = new byte[Math.Max(length, 2 * data.Length)];
                if (AnmFile.ReadAll(stream, data, length) < length) throw Broken($"the file ends inside a chunk of type {type}");
                if (type == (uint)DfaChunk.End) break;
                try { Draw(type); }
                catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException)
                {
                    throw Broken($"a chunk of type {type} ({length} bytes) runs past its data or the picture");
                }
            }
            Rows();
            Frame++;
            return true;
        }

        void Draw(uint type)
        {
            switch ((DfaChunk)type)
            {
                case DfaChunk.Palette:
                    if (length < PaletteBytes) throw new ArgumentException();
                    Buffer.BlockCopy(data, 0, Palette, 0, PaletteBytes);
                    PaletteVersion++;
                    break;
                case DfaChunk.Copy: Buffer.BlockCopy(data, 0, picture, 0, length); break;
                case DfaChunk.Words: DrawWords(); break;
                case DfaChunk.ByteLines: DrawByteLines(); break;
                case DfaChunk.WordLines: DrawWordLines(); break;
                case DfaChunk.WordRuns: DrawWordRuns(); break;
                case DfaChunk.WordsAndSkips: DrawWordsAndSkips(); break;
                case DfaChunk.Clear: Array.Clear(picture, 0, picture.Length); break;
                default: throw Broken($"a chunk of the unknown type {type}");
            }
        }

        int Byte(int at) => at < length ? data[at] : throw new ArgumentException();
        int Word(int at) => Byte(at) | Byte(at + 1) << 8;

        // n bytes of the chunk's data from p into the picture at q.
        void Take(int p, int q, int n)
        {
            if (p + n > length) throw new ArgumentException();
            Buffer.BlockCopy(data, p, picture, q, n);
        }

        // A match word: (top 3 bits + 2) words from the low 13 bits' words back, read and written one after another, so a
        // short way back repeats itself. Gives the position after it.
        int Match(int q, int word)
        {
            int n = ((word >> 13) + 2) * 2, from = q - (word & 0x1FFF) * 2;
            for (int k = 0; k < n; k++) picture[q + k] = picture[from + k];
            return q + n;
        }

        [PortedFrom("menzo-code2", "0x0003dc58")]
        void DrawWords()
        {
            long tokens = (uint)(Word(0) | Word(2) << 16);
            int q = Word(4) | Word(6) << 16, p = 8, control = 0, left = 0;
            for (; tokens > 0; tokens--)
            {
                if (left == 0) { control = Word(p); p += 2; left = 16; }
                if ((control & 1) != 0) q = Match(q, Word(p));
                else { Take(p, q, 2); q += 2; }
                p += 2;
                control >>= 1;
                left--;
            }
        }

        [PortedFrom("menzo-code2", "0x0003dccc")]
        void DrawWordsAndSkips()
        {
            int tokens = Word(0), p = 2, q = 0, control = 0, left = 0;
            for (; tokens > 0; tokens--)
            {
                if (left == 0) { control = Word(p); p += 2; left = 8; }
                if ((control & 1) != 0) q = Match(q, Word(p));
                else if ((control & 2) != 0) q += Word(p);
                else { Take(p, q, 2); q += 2; }
                p += 2;
                control >>= 2;
                left--;
            }
        }

        // A line of the two line types is as long as the picture is wide, but runs over the planes' buffer, not over a row.
        [PortedFrom("menzo-code2", "0x0003dc08")]
        void DrawByteLines()
        {
            int first = Word(0), lines = Word(2), p = 4;
            for (int y = 0; y < lines; y++)
            {
                int q = (first + y) * Width;
                for (int segments = Byte(p++); segments > 0; segments--)
                {
                    q += Byte(p);
                    int n = (sbyte)Byte(p + 1);
                    p += 2;
                    if (n >= 0) { Take(p, q, n); p += n; }
                    else
                    {
                        n = -n;
                        byte v = (byte)Byte(p++);
                        for (int k = 0; k < n; k++) picture[q + k] = v;
                    }
                    q += n;
                }
            }
        }

        [PortedFrom("menzo-code2", "0x0003db94")]
        void DrawWordLines()
        {
            int lines = Word(0), p = 2, line = 0;
            for (; lines > 0; lines--)
            {
                int segments = Word(p);
                p += 2;
                while (segments >= 0xC000) { line += (0x10000 - segments) * Width; segments = Word(p); p += 2; }      // lines left as they are
                if (segments >= 0x8000)                                                                               // the line's last byte
                {
                    picture[line + Width - 1] = (byte)segments;
                    segments = Word(p);
                    p += 2;
                    if (segments >= 0x8000) throw new ArgumentException();
                }
                int q = line;
                for (; segments > 0; segments--)
                {
                    q += Byte(p);
                    int n = (sbyte)Byte(p + 1);
                    p += 2;
                    if (n >= 0) { n *= 2; Take(p, q, n); p += n; }
                    else
                    {
                        n *= -2;
                        for (int k = 0; k < n; k++) picture[q + k] = (byte)Byte(p + (k & 1));
                        p += 2;
                    }
                    q += n;
                }
                line += Width;
            }
        }

        [PortedFrom("menzo-code2", "0x0003db68")]
        void DrawWordRuns()
        {
            long tokens = (uint)(Word(0) | Word(2) << 16);
            for (int p = 4, q = 0; tokens > 0; tokens--)
            {
                int n = Byte(p) * 2;
                q += Byte(p + 1) * 2;
                p += 2;
                Take(p, q, n);
                p += n;
                q += n;
            }
        }

        // The planes as rows of pixels: plane p holds the pixels with x mod 4 = p. Shown by 0x0003d5ec, a plane at a time.
        [PortedFrom("menzo-code2", "0x0003d5ec")]
        void Rows()
        {
            if (!planar) { Buffer.BlockCopy(picture, 0, Pixels, 0, picture.Length); return; }
            int bytes = picture.Length / 4;
            for (int plane = 0, s = 0; plane < 4; plane++)
                for (int k = 0, x = plane; k < bytes; k++, x += 4) Pixels[x] = picture[s++];
        }

        Exception Broken(string what) => new InvalidDataException($"{Name}: frame {Frame}: {what}");
    }
}
