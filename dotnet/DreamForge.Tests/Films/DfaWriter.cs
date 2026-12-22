// SPDX-License-Identifier: GPL-3.0-only
// Writes made-up films in the .DFA format (docs/formats/cutscenes.md, ".DFA"; Formats/DfaFile.cs) for the films' tests.
// No value of the games' data is written here.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Formats;

namespace DreamForge.Tests.Films
{
    /// <summary>A made-up film: <see cref="Frame"/> adds a frame of chunks.</summary>
    public sealed class DfaWriter
    {
        readonly List<(DfaChunk Type, byte[] Data)[]> frames = new List<(DfaChunk, byte[])[]>();

        public DfaWriter(int width = 8, int height = 4) { Width = width; Height = height; }

        public int Width, Height;
        public int? FramesInHeader;
        public int FirstChunk = 128;

        public DfaWriter Frame(params (DfaChunk Type, byte[] Data)[] chunks)
        {
            frames.Add(chunks);
            return this;
        }

        public byte[] ToArray()
        {
            var o = new MemoryStream();
            var w = new BinaryWriter(o);
            w.Write(Encoding.ASCII.GetBytes("DFIA"));
            w.Write((byte)0);
            w.Write((byte)1);
            w.Write((ushort)(FramesInHeader ?? frames.Count));
            w.Write((ushort)Width);
            w.Write((ushort)Height);
            w.Write(100u);
            w.Write((uint)FirstChunk);
            w.Write(new byte[FirstChunk - (int)o.Length]);
            foreach (var frame in frames)
                foreach (var (type, data) in frame.Append((DfaChunk.End, new byte[0])))
                {
                    w.Write(Encoding.ASCII.GetBytes("NAME"));      // only the type counts
                    w.Write((uint)data.Length);
                    w.Write((uint)type);
                    w.Write(data);
                }
            return o.ToArray();
        }

        public Stream ToStream() => new MemoryStream(ToArray());

        /// <summary>A picture chunk from rows of pixels: plane p holds the pixels with x mod 4 = p.</summary>
        public static (DfaChunk, byte[]) Picture(byte[] rows) =>
            (DfaChunk.Copy, Enumerable.Range(0, 4).SelectMany(p => rows.Where((_, x) => x % 4 == p)).ToArray());

        /// <summary>A palette of 256 times the same colour.</summary>
        public static (DfaChunk, byte[]) Palette(byte component) => (DfaChunk.Palette, Enumerable.Repeat(component, DfaFile.PaletteBytes).ToArray());
    }
}
