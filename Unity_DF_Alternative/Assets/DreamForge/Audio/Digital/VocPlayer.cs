// SPDX-License-Identifier: GPL-3.0-only
// The digital driver's Creative Voice File player, after revenloft-re's src/platform/audio/pfa_voc.c (AIL 2's DMASOUND.ASM).
using System;
using DreamForge.Core;

namespace DreamForge.Audio
{
    /// <summary>
    /// The one digital channel of the game (revenloft-re pfa_voc.c, after AIL 2's DMASOUND.ASM in its VOC mode, as the
    /// game's drivers A32SBDG, A32SBPDG, A32PASDG and A32ALGDG dispatch the blocks): block 1 starts a voice block at
    /// 1,000,000 / (256 − time constant) Hz, 8-bit unsigned; block 2 continues at that rate; block 3 is a silence; block 4
    /// (a marker) ends the playback; blocks 6 and 7 repeat the blocks between them count + 1 times (0xFFFF: for ever);
    /// block 8 sets the next voice block's rate and packing; text (5), the 1.20 voice block (9) and unknown types are
    /// skipped. Packed and stereo voice blocks are not played (none in the game). The source samples are resampled
    /// linearly to the output rate; the output is mono on both sides, as the Sound Blaster's DAC (revenloft-re's SDL
    /// set-up: digital_stereo 0, voc_block9 0), so the game's never set volume and pan are left out.
    /// </summary>
    public sealed class VocPlayer : IDigitalChannel
    {
        readonly int rate;
        byte[] file;
        int start, size;                 // the file: data[start .. start + size)
        DigitalStatus status = DigitalStatus.Stopped;
        int block;                       // offset of the current block in the file
        int pcm = -1, pcmLen, pcmPos;    // the current block's samples (pcm -1: a silence), their count, the next one
        uint rateNum = 1, rateDen = 1;
        int loopCount, loopAt;
        bool extended;                   // block 8 seen: its time constant and packing replace the next block 1's
        int extendedTc, extendedPack;
        ulong phase;                     // between s0 and s1 as a 32-bit fraction
        int s0, s1;
        bool hasS1;                      // false: s0 is the last sample of the chain
        bool givenSinceRepeat;           // a block gave samples or a silence since the last block 6

        /// <summary>A channel that plays at <paramref name="outputRate"/> frames per second.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "pfa_dac_init")]
        public VocPlayer(int outputRate)
        {
            if (outputRate < AudioContext.MinRate || outputRate > AudioContext.MaxRate) throw new ArgumentOutOfRangeException(nameof(outputRate));
            rate = outputRate;
        }

        /// <inheritdoc/>
        public DigitalStatus Status => status;

        /// <summary>
        /// The level of the sample, 0 to 255 (255 full): the volume of the game's request, which only the doors set below
        /// 255 (by their distance). The original's mono DAC plays every sample at full level.
        /// </summary>
        [OriginalBug("B087", "the volume of a sound request is stored and never used: every door sounds as loud as the nearest one, up to 7 cells away",
            "the sample plays at the request's volume, so a door sounds quieter with distance (the owner's decision, 20.12.2026); every other request asks for 255",
            "src/engine/audio/sfx.c:371-382")]
        public int Volume { get => volume; set => volume = Math.Max(0, Math.Min(255, value)); }
        int volume = 255;

        /// <summary>A u16 at <paramref name="at"/> of the file.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "le16")]
        int Le16(int at) => file[start + at] | file[start + at + 1] << 8;

        /// <summary>A block's 24-bit length at <paramref name="at"/> of the file.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "len24")]
        int Len24(int at) => file[start + at] | file[start + at + 1] << 8 | file[start + at + 2] << 16;

        /// <summary>Whether <paramref name="need"/> bytes from offset <paramref name="b"/> lie inside the file.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "block_ok")]
        bool BlockOk(int b, int need) => file != null && b < size && size - b >= need;

        /// <summary>Moves to the block after the current one; past the end when its header doesn't fit.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "next_block")]
        void NextBlock()
        {
            if (!BlockOk(block, 4)) { block = size; return; }
            block += 4 + Len24(block + 1);
        }

        /// <summary>The source rate as the fraction <paramref name="num"/> / <paramref name="den"/> Hz (a denominator 0 counts as 1).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "set_rate")]
        void SetRate(uint num, uint den)
        {
            rateNum = num;
            rateDen = den == 0 ? 1 : den;
        }

        /// <summary>Sets up the output of the current block, skipping and looping as the driver does; false when the chain has ended.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "process_block")]
        [NotOriginal(NotOriginalKind.Addition, "a repeat whose body gives nothing (block 6, then block 7 at once or after blocks without samples) is passed over; with the count 0xFFFF the original's driver and revenloft-re loop there for ever, which would stop the engine's main thread; no file of S has blocks 6 or 7")]
        bool ProcessBlock()
        {
            for (;;)
            {
                if (!BlockOk(block, 1) || file[start + block] == 0) return false;   // terminator, or the data's end
                int t = file[start + block];
                if (!BlockOk(block, 4)) return false;
                int len = Len24(block + 1);
                if (len > size - block - 4) return false;
                int b = start + block;
                switch (t)
                {
                    case 1:
                    {
                        int tc = len >= 1 ? file[b + 4] : 0, pack = len >= 2 ? file[b + 5] : 0;
                        if (extended) { tc = extendedTc; pack = extendedPack; extended = false; }
                        SetRate(1000000u, (uint)(256 - tc));
                        if (pack != 0 || len <= 2) break;            // packed or stereo: not played; empty: the next block
                        pcm = b + 6; pcmLen = len - 2; pcmPos = 0;
                        givenSinceRepeat = true;
                        return true;
                    }
                    case 2:
                        if (len == 0) break;
                        pcm = b + 4; pcmLen = len; pcmPos = 0;
                        givenSinceRepeat = true;
                        return true;
                    case 3:
                        if (len < 3) break;
                        SetRate(1000000u, (uint)(256 - file[b + 6]));
                        pcm = -1; pcmLen = (file[b + 4] | file[b + 5] << 8) + 1; pcmPos = 0;
                        givenSinceRepeat = true;
                        return true;
                    case 4:
                        return false;                                // a marker ends the playback
                    case 6:
                        loopCount = len >= 2 ? Le16(block + 4) : 0;
                        NextBlock();
                        loopAt = block;
                        givenSinceRepeat = false;
                        continue;
                    case 7:
                        if (loopCount == 0) break;
                        if (!givenSinceRepeat) break;            // an empty body: passed over, as its passes would give nothing
                        givenSinceRepeat = false;
                        block = loopAt;
                        if (loopCount != 0xFFFF) loopCount--;
                        continue;
                    case 8:
                        if (len >= 4)
                        {
                            extendedTc = file[b + 5];                // the high byte of the 16-bit time constant
                            extendedPack = file[b + 7] == 1 ? file[b + 6] | 0x80 : file[b + 6];
                            extended = true;
                        }
                        break;
                }
                NextBlock();                                         // skip_block
            }
        }

        /// <summary>The next source sample as 16 bits, (b − 128) × 256, a silence 0; false at the end of the chain.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "fetch")]
        bool Fetch(out int v)
        {
            for (;;)
            {
                if (pcmPos < pcmLen)
                {
                    v = pcm >= 0 ? (file[pcm + pcmPos] - 128) * 256 : 0;
                    pcmPos++;
                    return true;
                }
                if (pcmLen != 0) NextBlock();                        // the block is done: the end-of-block interrupt
                pcmLen = 0; pcmPos = 0;
                if (!ProcessBlock()) { v = 0; return false; }
            }
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "pfa_voc_load")]
        public bool Load(byte[] data, int offset, int count, int marker)
        {
            Stop();
            extended = false;
            status = DigitalStatus.Done;
            if (data == null || count < 0x16 || offset < 0 || offset > data.Length - count) { file = null; size = 0; return false; }
            file = data; start = offset; size = count;
            block = Le16(0x14);
            if (marker != -1)
            {
                for (;;)                                             // to the block after the marker
                {
                    int found = -1;
                    if (!BlockOk(block, 1) || file[start + block] == 0) return false;
                    int t = file[start + block];
                    if (t == 8 && BlockOk(block, 8))
                    {
                        extendedTc = file[start + block + 5];
                        extendedPack = file[start + block + 7] == 1 ? file[start + block + 6] | 0x80 : file[start + block + 6];
                        extended = true;
                    }
                    if (t == 4 && BlockOk(block, 6)) found = Le16(block + 4);
                    NextBlock();
                    if (found == (marker & 0xFFFF)) break;
                }
            }
            status = DigitalStatus.Stopped;
            return true;
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "pfa_voc_start")]
        public void Start()
        {
            if (status != DigitalStatus.Stopped || file == null) return;
            status = DigitalStatus.Playing;
            pcmLen = 0; pcmPos = 0;                                  // process_block of the current block
            phase = 0;
            if (!Fetch(out s0)) { status = DigitalStatus.Done; return; }
            hasS1 = Fetch(out s1);
            if (!hasS1) s1 = s0;
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "pfa_voc_stop")]
        public void Stop()
        {
            status = DigitalStatus.Stopped;
            pcmLen = 0; pcmPos = 0;                                  // a start processes the current block again
        }

        /// <inheritdoc/>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_voc.c", "pfa_dac_frame")]
        public void Frame(out int left, out int right)
        {
            left = right = 0;
            if (status != DigitalStatus.Playing) return;
            while (phase >= 1UL << 32)                               // to the next source sample
            {
                phase -= 1UL << 32;
                if (!hasS1) { status = DigitalStatus.Done; pcmLen = 0; pcmPos = 0; return; }   // s0 was the last
                s0 = s1;
                hasS1 = Fetch(out s1);
                if (!hasS1) s1 = s0;
            }
            int v = s0 + (int)((long)(s1 - s0) * (long)phase / (1L << 32));
            phase += ((ulong)rateNum << 32) / ((ulong)rateDen * (ulong)rate);
            if (volume != 255) v = v * volume / 255;
            left = right = v;
        }
    }
}
