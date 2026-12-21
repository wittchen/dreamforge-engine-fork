// SPDX-License-Identifier: GPL-3.0-only
// Writes made-up films in the .ANM format (docs/formats/cutscenes.md, ".ANM"; Formats/AnmFile.cs) for the films' tests:
// the header, frames of commands, and the commands with their data, as raw bytes or made from a picture. No value of the
// game's data is written here.
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using DreamForge.Formats;

namespace DreamForge.Tests.Films
{
    /// <summary>A command as the file has it: its type and its data.</summary>
    public readonly struct AnmCommandData
    {
        public AnmCommandData(int type, byte[] data)
        {
            Type = type;
            Data = data ?? Array.Empty<byte>();
        }

        public int Type { get; }
        public byte[] Data { get; }
    }

    /// <summary>
    /// A made-up film: <see cref="Frame"/> adds a frame of commands (<see cref="Anm"/> makes them), <see cref="ToArray"/>
    /// and <see cref="ToStream"/> write it. <see cref="FramesInHeader"/> writes another count into the header (a file
    /// that ends early); <see cref="Tail"/> adds bytes after the last frame (a command cut short).
    /// </summary>
    public sealed class AnmWriter
    {
        readonly List<AnmCommandData[]> frames = new List<AnmCommandData[]>();

        public AnmWriter(int ticksPerFrame = 1) => TicksPerFrame = ticksPerFrame;

        /// <summary>The header's ticks a frame waits.</summary>
        public int TicksPerFrame { get; set; }
        /// <summary>The header's frame count; null: the frames added.</summary>
        public int? FramesInHeader { get; set; }
        /// <summary>Bytes written after the last frame; null: none.</summary>
        public byte[] Tail { get; set; }
        /// <summary>The frames added so far.</summary>
        public int Frames => frames.Count;

        /// <summary>Adds a frame with <paramref name="commands"/> in their order (none: an empty frame).</summary>
        public AnmWriter Frame(params AnmCommandData[] commands)
        {
            frames.Add(commands ?? Array.Empty<AnmCommandData>());
            return this;
        }

        /// <summary>The file: u16 frames, u16 ticks; per frame u16 commands; per command u16 type, u32 length, data.</summary>
        public byte[] ToArray()
        {
            var o = new MemoryStream();
            var w = new BinaryWriter(o);       // little-endian, as the original's files
            w.Write((ushort)(FramesInHeader ?? frames.Count));
            w.Write((ushort)TicksPerFrame);
            foreach (var frame in frames)
            {
                w.Write((ushort)frame.Length);
                foreach (var c in frame)
                {
                    w.Write((ushort)c.Type);
                    w.Write((uint)c.Data.Length);
                    w.Write(c.Data);
                }
            }
            if (Tail != null) w.Write(Tail);
            w.Flush();
            return o.ToArray();
        }

        /// <summary>The file as a stream from its start.</summary>
        public MemoryStream ToStream() => new MemoryStream(ToArray(), writable: false);
    }

    /// <summary>The commands of a film, from raw data or made from a picture.</summary>
    public static class Anm
    {
        /// <summary>The picture's size (<see cref="AnmFile.Width"/> x <see cref="AnmFile.Height"/>).</summary>
        public const int Width = AnmFile.Width, Height = AnmFile.Height;
        /// <summary>A raw picture's planes: 4 x 0x5000 bytes, drawn from byte 0xFF0 of the page (row 51).</summary>
        public const int PlaneBytes = 0x5000, PlanesStart = 0xFF0, PlanesFirstRow = PlanesStart / (Width / 4), PlanesRows = PlaneBytes / (Width / 4);

        /// <summary>A command of any type with any data (an unknown type, a broken command).</summary>
        public static AnmCommandData Raw(int type, params byte[] data) => new AnmCommandData(type, data);

        /// <summary>Command 0: <paramref name="six"/>, 768 bytes of 6-bit components.</summary>
        public static AnmCommandData Palette(byte[] six) => new AnmCommandData((int)AnmCommand.Palette, six);

        /// <summary>Command 0 with every entry n's components (n + <paramref name="shift"/>) &amp; 63: a palette each entry of which is told apart.</summary>
        public static AnmCommandData PaletteRamp(int shift = 0)
        {
            var six = new byte[AnmFile.PaletteBytes];
            for (int i = 0; i < six.Length; i++) six[i] = (byte)((i / 3 + shift) & 63);
            return Palette(six);
        }

        /// <summary>Command 1: the picture cleared, the palette black.</summary>
        public static AnmCommandData Clear() => new AnmCommandData((int)AnmCommand.Clear, Array.Empty<byte>());

        /// <summary>Command 2 with <paramref name="runs"/> as written: control bytes and their data.</summary>
        public static AnmCommandData Screen(params byte[] runs) => new AnmCommandData((int)AnmCommand.Screen, runs);

        /// <summary>
        /// Command 2 of <paramref name="pixels"/> (<see cref="Width"/> x <see cref="Height"/>, row by row): per row, two or
        /// more equal bytes as a repeat of up to 129 (control 0x101 - n), the others as literals of up to 128 (control n - 1);
        /// no run passes the row's end.
        /// </summary>
        public static AnmCommandData ScreenOf(byte[] pixels)
        {
            Check(pixels);
            var o = new List<byte>();
            for (int y = 0; y < Height; y++)
            {
                int row = y * Width, x = 0;
                while (x < Width)
                {
                    int same = 1;
                    while (x + same < Width && same < 129 && pixels[row + x + same] == pixels[row + x]) same++;
                    if (same >= 2)
                    {
                        o.Add((byte)(0x101 - same));
                        o.Add(pixels[row + x]);
                        x += same;
                        continue;
                    }
                    int n = 1;
                    while (x + n < Width && n < 128 && (x + n + 1 >= Width || pixels[row + x + n] != pixels[row + x + n + 1])) n++;
                    o.Add((byte)(n - 1));
                    for (int i = 0; i < n; i++) o.Add(pixels[row + x + i]);
                    x += n;
                }
            }
            return Screen(o.ToArray());
        }

        /// <summary>A run of a delta group: the rows to step down (from the row the run before ended on, 0 at the group's start) and the colours written downwards.</summary>
        public readonly struct Run
        {
            public Run(int skip, params byte[] colours)
            {
                Skip = skip;
                Colours = colours ?? Array.Empty<byte>();
            }

            public int Skip { get; }
            public byte[] Colours { get; }
        }

        /// <summary>A group of a delta: the columns to step right (from the group before's column, 0 at the start) and its runs.</summary>
        public readonly struct Group
        {
            public Group(int skip, params Run[] runs)
            {
                Skip = skip;
                Runs = runs ?? Array.Empty<Run>();
            }

            public int Skip { get; }
            public Run[] Runs { get; }
        }

        /// <summary>Command 3: u16 groups; per group u16 columns to step, u16 runs; per run u16 rows to step, u16 length, the colours.</summary>
        public static AnmCommandData Columns(params Group[] groups)
        {
            var o = new MemoryStream();
            var w = new BinaryWriter(o);
            w.Write((ushort)groups.Length);
            foreach (var g in groups)
            {
                w.Write((ushort)g.Skip);
                w.Write((ushort)g.Runs.Length);
                foreach (var r in g.Runs)
                {
                    w.Write((ushort)r.Skip);
                    w.Write((ushort)r.Colours.Length);
                    w.Write(r.Colours);
                }
            }
            w.Flush();
            return new AnmCommandData((int)AnmCommand.Columns, o.ToArray());
        }

        /// <summary>Command 4: u16 frames, u32 offset from the file's start (in no film).</summary>
        public static AnmCommandData Sequence(int frames, uint offset)
        {
            var d = new byte[6];
            BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(0, 2), (ushort)frames);
            BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(2, 4), offset);
            return new AnmCommandData((int)AnmCommand.Sequence, d);
        }

        /// <summary>Command 5: u16 group, u16 song.</summary>
        public static AnmCommandData Music(int group, int song) => Words(AnmCommand.Music, group, song);

        /// <summary>Command 6: u16 sound.</summary>
        public static AnmCommandData Sound(int sound) => Words(AnmCommand.Sound, sound);

        /// <summary>Command 7: u16 text (0: no caption), u16 font.</summary>
        public static AnmCommandData Caption(int text, int font) => Words(AnmCommand.Caption, text, font);

        /// <summary>Command 8 with <paramref name="planes"/> as written (4 x <see cref="PlaneBytes"/>).</summary>
        public static AnmCommandData Planes(byte[] planes) => new AnmCommandData((int)AnmCommand.Planes, planes);

        /// <summary>
        /// Command 8 of rows <see cref="PlanesFirstRow"/> to <see cref="PlanesFirstRow"/> + <see cref="PlanesRows"/> - 1 of
        /// <paramref name="pixels"/> (<see cref="Width"/> x <see cref="Height"/>): byte k of plane p is pixel
        /// x = ((0xFF0 + k) % 80) * 4 + p, y = (0xFF0 + k) / 80.
        /// </summary>
        public static AnmCommandData PlanesOf(byte[] pixels)
        {
            Check(pixels);
            var d = new byte[4 * PlaneBytes];
            for (int p = 0; p < 4; p++)
                for (int k = 0; k < PlaneBytes; k++)
                    d[p * PlaneBytes + k] = pixels[(PlanesStart + k) / 80 * Width + (PlanesStart + k) % 80 * 4 + p];
            return Planes(d);
        }

        /// <summary>Command 9: u16 voice (a RES10 entry).</summary>
        public static AnmCommandData Voice(int voice) => Words(AnmCommand.Voice, voice);

        static AnmCommandData Words(AnmCommand type, params int[] words)
        {
            var d = new byte[words.Length * 2];
            for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(i * 2, 2), (ushort)words[i]);
            return new AnmCommandData((int)type, d);
        }

        static void Check(byte[] pixels)
        {
            if (pixels == null || pixels.Length != Width * Height) throw new ArgumentException($"a picture is {Width} x {Height} bytes", nameof(pixels));
        }
    }
}
