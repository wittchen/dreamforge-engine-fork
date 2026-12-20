// SPDX-License-Identifier: GPL-3.0-only
// Fixtures of the music tests, after revenloft-re tests/audio/t_audio.c: XMIDI files and timbres the tests build themselves, and a
// chip that records its register writes. Nothing here comes from game data.
using System.Collections.Generic;
using System.Text;
using DreamForge.Audio;
using DreamForge.Audio.Music;

namespace DreamForge.Tests.Music
{
    /// <summary>An OPL chip that only records what is written to it, one line "rrr=vv" per write (t_audio.c's on_opl).</summary>
    sealed class RecordingChip : IOplChip
    {
        public readonly StringBuilder Log = new StringBuilder();
        public int Writes;
        public RecordingChip(OplKind kind) => Kind = kind;
        public OplKind Kind { get; }
        public uint Clock => Kind == OplKind.Opl3 ? 14318181u : 3579545u;
        public uint Divider => Kind == OplKind.Opl3 ? 288u : 72u;
        public void Reset() { }
        public void Write(int register, int value) { Writes++; Log.Append($"{register:x3}={value:x2}\n"); }
        public void Sample(out int left, out int right) { left = right = 0; }
        public void Clear() { Log.Clear(); Writes = 0; }
    }

    /// <summary>A sequence of an XMIDI fixture: its TIMB, RBRN (or null) and EVNT bytes.</summary>
    sealed class SeqDef
    {
        public byte[] Timb, Rbrn, Evnt;
        public SeqDef(byte[] evnt, byte[] timb = null, byte[] rbrn = null) { Evnt = evnt; Timb = timb; Rbrn = rbrn; }
    }

    static class MusicFixtures
    {
        /// <summary>The 2-operator timbre T1 (.AD layout): size 14, transpose 0, modulator 21 8f f2 74 01, feedback 5 FM (0a), carrier 01 00 f4 56 00.</summary>
        public static readonly byte[] T1 = { 14, 0, 0, 0x21, 0x8f, 0xf2, 0x74, 0x01, 0x0a, 0x01, 0x00, 0xf4, 0x56, 0x00 };
        /// <summary>T2: a rhythm timbre (bank 127), transpose byte 48 = the key it sounds at; additive.</summary>
        public static readonly byte[] T2 = { 14, 0, 48, 0x01, 0x10, 0xf8, 0x77, 0x00, 0x01, 0x01, 0x00, 0xf8, 0x77, 0x00 };

        static void PutBe32(List<byte> b, int v) { b.Add((byte)(v >> 24)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 8)); b.Add((byte)v); }
        static void PutId(List<byte> b, string id) { foreach (char c in id) b.Add((byte)c); }
        static void PutChunk(List<byte> b, string id, byte[] data) { PutId(b, id); PutBe32(b, data.Length); b.AddRange(data); }
        static void Patch(List<byte> b, int at, int len) { b[at] = (byte)(len >> 24); b[at + 1] = (byte)(len >> 16); b[at + 2] = (byte)(len >> 8); b[at + 3] = (byte)len; }

        /// <summary>One "FORM XMID" with the sequence's chunks.</summary>
        public static void PutFormXmid(List<byte> b, SeqDef s)
        {
            int at = b.Count;
            PutId(b, "FORM"); PutBe32(b, 0); PutId(b, "XMID");
            if (s.Timb != null) PutChunk(b, "TIMB", s.Timb);
            if (s.Rbrn != null) PutChunk(b, "RBRN", s.Rbrn);
            PutChunk(b, "EVNT", s.Evnt);
            Patch(b, at + 4, b.Count - at - 8);
        }

        /// <summary>"FORM XDIR" (INFO: count) and "CAT XMID" of the sequences, as the game's music resources are laid out.</summary>
        public static byte[] MakeXmidi(params SeqDef[] seqs)
        {
            var b = new List<byte>();
            PutId(b, "FORM"); PutBe32(b, 14); PutId(b, "XDIR"); PutChunk(b, "INFO", new[] { (byte)seqs.Length, (byte)0 });
            int cat = b.Count;
            PutId(b, "CAT "); PutBe32(b, 0); PutId(b, "XMID");
            foreach (var s in seqs) PutFormXmid(b, s);
            Patch(b, cat + 4, b.Count - cat - 8);
            return b.ToArray();
        }

        /// <summary>A timbre library of (bank, patch, timbre) entries: the directory, its end mark, then the timbres.</summary>
        public static byte[] MakeLibrary(params (int bank, int patch, byte[] timbre)[] entries)
        {
            var b = new List<byte>();
            int off = entries.Length * 6 + 2;
            foreach (var e in entries)
            {
                b.Add((byte)e.patch); b.Add((byte)e.bank);
                b.Add((byte)off); b.Add((byte)(off >> 8)); b.Add((byte)(off >> 16)); b.Add((byte)(off >> 24));
                off += e.timbre.Length;
            }
            b.Add(0xff); b.Add(0xff);
            foreach (var e in entries) b.AddRange(e.timbre);
            return b.ToArray();
        }

        /// <summary>A sequencer whose MIDI messages and events go to <paramref name="log"/> as t_audio.c prints them ("t=1 91 3c 64", "t=8 h=0 end 29").</summary>
        public static XmidiSequencer Traced(StringBuilder log, IOplChip chip = null, Formats.TimbreLibrary library = null)
        {
            var seq = new XmidiSequencer(chip, library);
            seq.MidiTrace = (t, st, d1, d2) => log.Append($"t={t} {st:x2} {d1:x2} {d2:x2}\n");
            seq.EventTrace = (t, h, what, v) => log.Append($"t={t} h={h} {what} {v}\n");
            return seq;
        }
    }
}
