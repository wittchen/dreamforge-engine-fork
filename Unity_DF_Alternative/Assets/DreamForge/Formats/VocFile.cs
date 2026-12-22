// SPDX-License-Identifier: GPL-3.0-only
// Creative Voice Files and the sound entries of RES5, RES6 and RES10: docs/formats/sound.md.
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>What a Creative Voice File holds, by one walk of its block chain (revenloft-re pfa.h, struct pfa_voc_stats).</summary>
    public sealed class VocStats
    {
        /// <summary>Blocks of the types 0 to 9.</summary>
        public long[] Blocks { get; } = new long[10];
        /// <summary>Blocks of a type above 9.</summary>
        public long UnknownBlocks { get; set; }
        /// <summary>Sample bytes of the voice blocks 1, 2 and 9.</summary>
        public long PcmBytes { get; set; }
        /// <summary>Samples of the silence blocks (type 3).</summary>
        public long SilenceSamples { get; set; }
        /// <summary>The first four distinct sample rates in Hz; <see cref="RateCount"/> counts all.</summary>
        public long[] Rates { get; } = new long[4];
        /// <summary>Distinct sample rates.</summary>
        public long RateCount { get; set; }
        /// <summary>Blocks with a packing other than 0 (ADPCM) or stereo.</summary>
        public long Packed { get; set; }
        /// <summary>Bytes after the terminator.</summary>
        public long TailBytes { get; set; }
        /// <summary>A terminator block lies inside the data.</summary>
        public bool Terminated { get; set; }
    }

    /// <summary>
    /// The Creative Voice File of the game's effects (RES6) and speech (RES10), and the sound entries of the RES files
    /// that hold it (docs/formats/sound.md). Reads only within the bytes given.
    /// </summary>
    public static class VocFile
    {
        /// <summary>The first 20 bytes of every Creative Voice File.</summary>
        public const string Signature = "Creative Voice File\x1a";

        /// <summary>
        /// Where the file of a sound entry lies in <paramref name="entry"/> (a whole RES entry, as ResFile.ReadEntry gives
        /// it): after the "EH" header with its type header, a u32 length, then that many bytes; the game reads the length
        /// and plays the bytes after it (snd_sfx_play: <c>size = *block; data = block + 1</c>). False when the entry is no
        /// "EH" entry or the length runs past its end.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_play")]
        public static bool SoundPayload(byte[] entry, out int offset, out int count)
        {
            offset = count = 0;
            if (entry == null || entry.Length < 5 || entry[0] != (byte)'E' || entry[1] != (byte)'H') return false;
            int header = (short)(entry[3] | entry[4] << 8);
            long at = 5L + header;
            if (header < 0 || at + 4 > entry.Length) return false;
            long length = (uint)(entry[at] | entry[at + 1] << 8 | entry[at + 2] << 16 | entry[at + 3] << 24);
            if (length > entry.Length - at - 4) return false;
            offset = (int)at + 4;
            count = (int)length;
            return true;
        }

        /// <summary>The time constant M and P play their samples with, 1000000 / (256 - 166) = 11111 Hz: their sound entries hold the samples alone.</summary>
        public const int RawTimeConstant = 0xA6;

        /// <summary>
        /// The Creative Voice File of a sound entry (<see cref="SoundPayload"/>): the entry itself where it holds one (S), else
        /// its bare 8-bit samples (M, P) as one voice block of a new file in <paramref name="data"/>. An entry shorter than 22
        /// bytes stays as it is.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0003fcac, 0x0003f9b0")]
        [PortedFrom("prophet-code2", "0x0004b110, 0x0004ae10")]
        public static bool SoundData(byte[] entry, out byte[] data, out int offset, out int count)
        {
            data = entry;
            if (!SoundPayload(entry, out offset, out count)) return false;
            if (count < 22 || HasSignature(entry, offset)) return true;
            const int head = 26, block = head + 6;
            data = new byte[block + count + 1];                                    // the last byte 0 is the terminator
            for (int k = 0; k < Signature.Length; k++) data[k] = (byte)Signature[k];
            data[20] = head;
            data[head] = 1;                                                        // a voice block: u24 length, time constant, packing 0
            for (int k = 0; k < 3; k++) data[head + 1 + k] = (byte)((count + 2) >> 8 * k);
            data[head + 4] = RawTimeConstant;
            System.Buffer.BlockCopy(entry, offset, data, block, count);
            offset = 0;
            count = data.Length;
            return true;
        }

        static bool HasSignature(byte[] data, int offset)
        {
            for (int k = 0; k < Signature.Length; k++)
                if (data[offset + k] != (byte)Signature[k]) return false;
            return true;
        }

        /// <summary>
        /// Walks the block chain of the Creative Voice File in <paramref name="count"/> bytes of <paramref name="data"/>
        /// from <paramref name="offset"/> once and counts what it holds; null when the bytes are no Creative Voice File.
        /// The walk stops at the terminator or where a block runs past the end (then <see cref="VocStats.Terminated"/>
        /// stays false).
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_parse.c", "pfa_voc_scan, add_rate")]
        public static VocStats Scan(byte[] data, int offset, int count)
        {
            if (data == null || count < 26 || offset < 0 || offset > data.Length - count) return null;
            if (!HasSignature(data, offset)) return null;
            var st = new VocStats();
            long size = count;
            for (long p = data[offset + 20] | data[offset + 21] << 8; p < size;)
            {
                int b = offset + (int)p;
                int t = data[b];
                if (t == 0) { st.Blocks[0]++; st.Terminated = true; st.TailBytes = size - p - 1; return st; }
                if (p + 4 > size) break;
                long len = data[b + 1] | data[b + 2] << 8 | data[b + 3] << 16;
                if (len > size - p - 4) break;
                if (t > 9) st.UnknownBlocks++; else st.Blocks[t]++;
                if (t == 1 && len >= 2)
                {
                    AddRate(st, 1000000L / (256 - data[b + 4]));
                    st.PcmBytes += len - 2;
                    if (data[b + 5] != 0) st.Packed++;
                }
                else if (t == 2) st.PcmBytes += len;
                else if (t == 3 && len >= 3) st.SilenceSamples += (data[b + 4] | data[b + 5] << 8) + 1;
                else if (t == 8 && len >= 4) { if (data[b + 6] != 0 || data[b + 7] != 0) st.Packed++; }
                else if (t == 9 && len >= 12)
                {
                    AddRate(st, (uint)(data[b + 4] | data[b + 5] << 8 | data[b + 6] << 16 | data[b + 7] << 24));
                    st.PcmBytes += len - 12;
                    if (data[b + 8] != 8 || data[b + 9] != 1 || (data[b + 10] | data[b + 11] << 8) != 0) st.Packed++;
                }
                p += len + 4;
            }
            return st;
        }

        /// <summary>
        /// How long the file of <paramref name="st"/> plays in seconds: its sample bytes and silence samples at its first
        /// sample rate (8-bit mono, as the game's files are); 0 without a rate or without stats.
        /// </summary>
        public static double Seconds(VocStats st) =>
            st == null || st.RateCount == 0 || st.Rates[0] <= 0 ? 0 : (st.PcmBytes + st.SilenceSamples) / (double)st.Rates[0];

        static void AddRate(VocStats st, long hz)
        {
            for (long k = 0; k < st.RateCount && k < 4; k++) if (st.Rates[k] == hz) return;
            if (st.RateCount < 4) st.Rates[st.RateCount] = hz;
            st.RateCount++;
        }
    }
}
