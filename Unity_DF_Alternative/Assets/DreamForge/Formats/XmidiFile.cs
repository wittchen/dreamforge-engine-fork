// SPDX-License-Identifier: GPL-3.0-only
// XMIDI music (RES type 3): docs/formats/sound.md. After revenloft-re's src/platform/audio/pfa_parse.c, which walks the file
// as the Audio Interface Library's find_seq and register_seq do; every read is checked against the size given.
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>
    /// Where one sequence of an XMIDI file keeps its chunks: offsets into the array the file was read from (the data
    /// is referenced, not copied) and sizes in bytes. A chunk the sequence lacks has offset -1 and size 0.
    /// </summary>
    public readonly struct XmidiSequence
    {
        /// <summary>TIMB: u16 count, then count pairs of (patch, bank), the timbres the sequence plays.</summary>
        public readonly int TimbAt, TimbSize;
        /// <summary>RBRN: u16 count, then count records of (u16 marker, u32 offset into EVNT), the branch points.</summary>
        public readonly int RbrnAt, RbrnSize;
        /// <summary>EVNT: the events, always present in a sequence that was found.</summary>
        public readonly int EvntAt, EvntSize;

        public XmidiSequence(int timbAt, int timbSize, int rbrnAt, int rbrnSize, int evntAt, int evntSize)
        {
            TimbAt = timbAt; TimbSize = timbSize; RbrnAt = rbrnAt; RbrnSize = rbrnSize; EvntAt = evntAt; EvntSize = evntSize;
        }
    }

    /// <summary>
    /// The XMIDI reader: an optional "FORM XDIR", then "CAT XMID" holding one "FORM XMID" per sequence, or a single
    /// "FORM XMID"; inside a sequence the chunks TIMB, RBRN and EVNT, EVNT last. Chunk lengths are big-endian, and no
    /// IFF pad byte is skipped. Where the original driver would read past its data the reader answers "not found".
    /// </summary>
    public static class XmidiFile
    {
        /// <summary>
        /// The number of sequences in the <paramref name="count"/> bytes of <paramref name="data"/> from
        /// <paramref name="offset"/>; -1 when they are no XMIDI.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_parse.c", "pfa_xmidi_count")]
        public static int Count(byte[] data, int offset, int count)
        {
            if (!InRange(data, offset, count)) return -1;
            if (!Find(data, offset, count, 0, out _)) return FindForm(data, offset, count, 0) < 0 ? -1 : 0;
            int n = 0;
            while (n < 4096 && Find(data, offset, count, n, out _)) n++;
            return n;
        }

        /// <summary>
        /// Finds sequence <paramref name="num"/> (counted as the original driver's find_seq counts) and its TIMB, RBRN
        /// and EVNT chunks; false when there is no such sequence or a chunk runs past the data.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_parse.c", "pfa_xmidi_find")]
        public static bool Find(byte[] data, int offset, int count, int num, out XmidiSequence sequence)
        {
            sequence = default;
            if (!InRange(data, offset, count)) return false;
            long form = FindForm(data, offset, count, num);
            if (form < 0) return false;
            int timbAt = -1, timbSize = 0, rbrnAt = -1, rbrnSize = 0;
            for (long c = form + 12; c + 8 <= count;)
            {
                long len = Be32(data, offset + c + 4);
                if (len > count - c - 8) return false;
                int at = (int)(offset + c + 8);
                if (IsId(data, offset + c, "TIMB")) { timbAt = at; timbSize = (int)len; }
                else if (IsId(data, offset + c, "RBRN")) { rbrnAt = at; rbrnSize = (int)len; }
                else if (IsId(data, offset + c, "EVNT"))
                {
                    sequence = new XmidiSequence(timbAt, timbSize, rbrnAt, rbrnSize, at, (int)len);
                    return true;
                }
                c += len + 8;
            }
            return false;
        }

        /// <summary>The offset (from the start of the file) of sequence <paramref name="num"/>'s FORM XMID, or -1.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_parse.c", "find_form")]
        static long FindForm(byte[] d, int offset, int size, int num)
        {
            if (num < 0) return -1;
            long cx = (long)num + 1, pos = 0;
            for (;;)
            {
                if (pos + 12 > size) return -1;
                if (!IsId(d, offset + pos, "CAT ") && !IsId(d, offset + pos, "FORM")) return -1;
                if (IsId(d, offset + pos + 8, "XMID")) break;
                pos += Be32(d, offset + pos + 4) + 8;
            }
            long end = Be32(d, offset + pos + 4) - 5;               // the driver's "last byte of all FORMs"
            if (IsId(d, offset + pos, "FORM")) return cx == 1 ? pos : -1;
            for (long p = pos + 12;;)
            {
                if (p + 12 > size) return -1;
                if (IsId(d, offset + p + 8, "XMID") && --cx == 0) return p;
                long len = Be32(d, offset + p + 4) + 8;            // in 64 bits: revenloft-re's u32 wraps at 0xFFFFFFF8 and can loop
                end -= len;
                if (end < 0) return -1;
                p += len;
            }
        }

        /// <summary>
        /// How long <paramref name="sequence"/> of <paramref name="data"/> plays at tempo 100, in the driver's intervals (1/120 s):
        /// the sum of its delay bytes, each holding max(d, 1) intervals, up to the end of track (meta 0x2F). -1 when it does
        /// not end that way: it has a loop (FOR, controller 116; a count of 0 loops for ever, a counted loop is not counted
        /// out), or its events run past the chunk (the driver then ended it as an overrun). A NEXT without its FOR is ignored,
        /// as by the driver. The driver services the first events at once, so the end of track comes one service later.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "run_events")]
        [NotOriginal(NotOriginalKind.Addition, "the driver learns a song's end by playing it (its status DONE, pfa_seq.c end_sequence); the simulation, which plays no sequence, counts it ahead from the events")]
        public static int Intervals(byte[] data, XmidiSequence sequence)
        {
            int at = sequence.EvntAt, n = sequence.EvntSize;
            if (data == null || at < 0 || n <= 0 || n > data.Length - at) return -1;
            long intervals = 0;
            for (int p = 0; p < n;)
            {
                int b = data[at + p];
                if (b < 0x80) { intervals += b == 0 ? 1 : b; p++; continue; }
                int st = b & 0xF0, size;
                if (b == 0xFF)
                {
                    if (p + 2 > n) return -1;
                    int type = data[at + p + 1], q = p + 2;
                    if (!ReadVln(data, at, n, ref q, out long len) || len > n - q) return -1;
                    if (type == 0x2F) return intervals > int.MaxValue ? -1 : (int)intervals;
                    size = q - p + (int)len;
                }
                else if (st == 0xF0)
                {
                    int q = p + 1;
                    if (!ReadVln(data, at, n, ref q, out long len) || len > n - q) return -1;
                    size = q - p + (int)len;
                }
                else if (st == 0xB0)
                {
                    if (p + 3 > n) return -1;
                    if (data[at + p + 1] == 116) return -1;            // FOR: a loop
                    size = 3;
                }
                else if (st == 0xC0 || st == 0xD0) size = 2;
                else if (st == 0xA0 || st == 0xE0) size = 3;
                else
                {                                                       // a note (0x80 and 0x90 alike): key, velocity, its duration
                    int q = p + 3;
                    if (q > n || !ReadVln(data, at, n, ref q, out _)) return -1;
                    size = q - p;
                }
                if (p + size > n) return -1;
                p += size;
            }
            return -1;
        }

        // A variable-length number of up to five bytes at p (from the chunk's start at), as the driver reads it.
        static bool ReadVln(byte[] d, int at, int n, ref int p, out long v)
        {
            long x = 0; v = 0;
            for (int k = 0; k < 5 && p < n; k++)
            {
                byte b = d[at + p++];
                x = x << 7 | (long)(b & 0x7F);
                if ((b & 0x80) == 0) { v = x; return true; }
            }
            return false;
        }

        static bool InRange(byte[] data, int offset, int count) => data != null && offset >= 0 && count >= 0 && count <= data.Length - offset;

        static long Be32(byte[] d, long at) => (long)d[at] << 24 | (long)d[at + 1] << 16 | (long)d[at + 2] << 8 | d[at + 3];

        static bool IsId(byte[] d, long at, string id) =>
            d[at] == id[0] && d[at + 1] == id[1] && d[at + 2] == id[2] && d[at + 3] == id[3];
    }
}
