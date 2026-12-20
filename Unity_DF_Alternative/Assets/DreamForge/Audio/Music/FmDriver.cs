// SPDX-License-Identifier: GPL-3.0-only
// The Ad Lib-class synthesizer model of the AIL FM drivers, after revenloft-re's src/platform/audio/pfa_fm.c (itself written
// from the behaviour of AIL 2.14's YAMAHA.INC, as the YM3812 and YMF262 drivers use it). Names follow pfa_fm.c and AIL, so the
// two can be read side by side.
using System;
using DreamForge.Core;

namespace DreamForge.Audio.Music
{
    /// <summary>
    /// The FM driver model behind the sequencer's MIDI messages (revenloft-re pfa_fm.c). A note gets a free virtual
    /// voice slot (16 on the OPL2, 20 on the OPL3) and a hardware voice by a circular search; when none is free,
    /// voices move by priority. Only MIDI channels 2..10 sound; channel 10 is the rhythm channel. Levels come from
    /// volume, expression and velocity; the pitch wheel spans 12 semitones each way in 1/16-semitone steps. Timbres
    /// live in a 3584-byte cache of at most 192 entries with least-recently-used replacement. It writes registers to
    /// <see cref="IOplChip"/> only and never reads the chip. Not modelled, as in revenloft-re: TVFX timbres (such a
    /// note holds a slot and plays nothing) and the dual-OPL2 stereo of the Sound Blaster Pro 1 and PAS drivers, which
    /// play as one OPL2 in mono here. Kept from the original as it is: with a 4-operator timbre on the OPL3, voice
    /// stealing can take a stale slot when no voiced slot sits on a 4-operator base voice and then indexes past the voice
    /// tables (an exception here, memory damage in the original); 2-operator timbres never reach that path.
    /// </summary>
    [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "struct pfa_fm")]
    public sealed class FmDriver
    {
        const int MaxTimbs = 192, CacheSize = 3584, MaxSlots = 20, MaxVoices = 18, NChans = 16;
        const int Free = 0, KeyOn = 1;
        const int BnkInst = 0, TvInst = 1, Opl3Inst = 3;
        const byte UAllRegs = 0xF9, UAvekm = 0x80, UKsltl = 0x40, UAdsr = 0x20, UWs = 0x10, UFbc = 0x08, UFreq = 0x01;
        const int RPanThresh = 27, LPanThresh = 100, LeftMask = 0xDF, RightMask = 0xEF;
        const int Num4OpVoices = 6, DefPitchRange = 12;
        const int CcModulation = 1, CcPartVolume = 7, CcPanpot = 10, CcExpression = 11, CcSustain = 64,
                  CcVoiceProtect = 112, CcTimbreProtect = 113, CcPatchBankSel = 114, CcResetAll = 121, CcAllNotesOff = 123;

        // the tables, as in YAMAHA.INC
        static readonly ushort[] FreqTable =
        {
            0x02b2,0x02b4,0x02b7,0x02b9,0x02bc,0x02be,0x02c1,0x02c3,0x02c6,0x02c9,0x02cb,0x02ce,0x02d0,0x02d3,0x02d6,0x02d8,
            0x02db,0x02dd,0x02e0,0x02e3,0x02e5,0x02e8,0x02eb,0x02ed,0x02f0,0x02f3,0x02f6,0x02f8,0x02fb,0x02fe,0x0301,0x0303,
            0x0306,0x0309,0x030c,0x030f,0x0311,0x0314,0x0317,0x031a,0x031d,0x0320,0x0323,0x0326,0x0329,0x032b,0x032e,0x0331,
            0x0334,0x0337,0x033a,0x033d,0x0340,0x0343,0x0346,0x0349,0x034c,0x034f,0x0352,0x0356,0x0359,0x035c,0x035f,0x0362,
            0x0365,0x0368,0x036b,0x036f,0x0372,0x0375,0x0378,0x037b,0x037f,0x0382,0x0385,0x0388,0x038c,0x038f,0x0392,0x0395,
            0x0399,0x039c,0x039f,0x03a3,0x03a6,0x03a9,0x03ad,0x03b0,0x03b4,0x03b7,0x03bb,0x03be,0x03c1,0x03c5,0x03c8,0x03cc,
            0x03cf,0x03d3,0x03d7,0x03da,0x03de,0x03e1,0x03e5,0x03e8,0x03ec,0x03f0,0x03f3,0x03f7,0x03fb,0x03fe,0xfe01,0xfe03,
            0xfe05,0xfe07,0xfe08,0xfe0a,0xfe0c,0xfe0e,0xfe10,0xfe12,0xfe14,0xfe16,0xfe18,0xfe1a,0xfe1c,0xfe1e,0xfe20,0xfe21,
            0xfe23,0xfe25,0xfe27,0xfe29,0xfe2b,0xfe2d,0xfe2f,0xfe31,0xfe34,0xfe36,0xfe38,0xfe3a,0xfe3c,0xfe3e,0xfe40,0xfe42,
            0xfe44,0xfe46,0xfe48,0xfe4a,0xfe4c,0xfe4f,0xfe51,0xfe53,0xfe55,0xfe57,0xfe59,0xfe5c,0xfe5e,0xfe60,0xfe62,0xfe64,
            0xfe67,0xfe69,0xfe6b,0xfe6d,0xfe6f,0xfe72,0xfe74,0xfe76,0xfe79,0xfe7b,0xfe7d,0xfe7f,0xfe82,0xfe84,0xfe86,0xfe89,
            0xfe8b,0xfe8d,0xfe90,0xfe92,0xfe95,0xfe97,0xfe99,0xfe9c,0xfe9e,0xfea1,0xfea3,0xfea5,0xfea8,0xfeaa,0xfead,0xfeaf,
        };
        static readonly byte[] VelGraph = { 82, 85, 88, 91, 94, 97, 100, 103, 106, 109, 112, 115, 118, 121, 124, 127 };
        static readonly byte[] Op0 = { 0, 1, 2, 6, 7, 8, 12, 13, 14, 18, 19, 20, 24, 25, 26, 30, 31, 32 };
        static readonly byte[] Op1 = { 3, 4, 5, 9, 10, 11, 15, 16, 17, 21, 22, 23, 27, 28, 29, 33, 34, 35 };
        static readonly byte[] OpIndex = { 0, 1, 2, 3, 4, 5, 8, 9, 10, 11, 12, 13, 16, 17, 18, 19, 20, 21 };
        static readonly byte[] Op4Base = { 1, 1, 1, 0, 0, 0, 0, 0, 0, 1, 1, 1, 0, 0, 0, 0, 0, 0 };
        static readonly sbyte[] AltVoice = { 3, 4, 5, 0, 1, 2, -1, -1, -1, 12, 13, 14, 9, 10, 11, -1, -1, -1 };
        static readonly sbyte[] AltOp0 = { 6, 7, 8, 0, 1, 2, -1, -1, -1, 24, 25, 26, 18, 19, 20, -1, -1, -1 };
        static readonly sbyte[] AltOp1 = { 9, 10, 11, 3, 4, 5, -1, -1, -1, 27, 28, 29, 21, 22, 23, -1, -1, -1 };
        static readonly byte[] ConnSel = { 1, 2, 4, 1, 2, 4, 0, 0, 0, 8, 16, 32, 8, 16, 32, 0, 0, 0 };
        static readonly byte[] Op4Voice = { 0, 1, 2, 9, 10, 11 };
        static readonly byte[] Carrier01 = { 0, 1, 2, 1 }, Carrier23 = { 2, 2, 2, 3 };

        readonly IOplChip chip;
        readonly bool opl3;
        readonly int nvoices, nslots;
        uint noteEvent;
        readonly uint[] timbHist = new uint[MaxTimbs];
        readonly ushort[] timbOffsets = new ushort[MaxTimbs];
        readonly byte[] timbBank = new byte[MaxTimbs], timbNum = new byte[MaxTimbs], timbAttribs = new byte[MaxTimbs];
        readonly byte[] cache = new byte[CacheSize];
        int cacheEnd;
        int rover2Op, rover4Op;
        byte connShadow;
        // slots (virtual voices)
        readonly int[] sTimbre = new int[MaxSlots], sDuration = new int[MaxSlots];
        readonly byte[] sStatus = new byte[MaxSlots], sType = new byte[MaxSlots], sVoice = new byte[MaxSlots], sChannel = new byte[MaxSlots];
        readonly byte[] sNote = new byte[MaxSlots], sKeynum = new byte[MaxSlots], sTranspose = new byte[MaxSlots], sVelocity = new byte[MaxSlots];
        readonly byte[] sSustain = new byte[MaxSlots], sUpdate = new byte[MaxSlots], sKbfShadow = new byte[MaxSlots], sBlock = new byte[MaxSlots];
        readonly byte[] sFbc = new byte[MaxSlots], sScale01 = new byte[MaxSlots], sScale23 = new byte[MaxSlots];
        readonly byte[,] sKsltl = new byte[4, MaxSlots], sAvekm = new byte[4, MaxSlots], sAd = new byte[4, MaxSlots], sSr = new byte[4, MaxSlots];
        readonly ushort[,] sWsVal = new ushort[2, MaxSlots], sMVal = new ushort[4, MaxSlots], sVVal = new ushort[4, MaxSlots];
        readonly ushort[] sFbVal = new ushort[MaxSlots], sPVal = new ushort[MaxSlots], sVPriority = new ushort[MaxSlots];
        // MIDI channels
        readonly byte[] midiVol = new byte[NChans], midiPan = new byte[NChans], midiPitchL = new byte[NChans], midiPitchH = new byte[NChans];
        readonly byte[] midiExpress = new byte[NChans], midiMod = new byte[NChans], midiSus = new byte[NChans], midiVprot = new byte[NChans];
        readonly byte[] midiTimbre = new byte[NChans], midiBank = new byte[NChans], midiProgram = new byte[NChans], midiVoices = new byte[NChans];
        readonly byte[] rbsTimbres = new byte[128];
        readonly byte[] vChannel = new byte[MaxVoices];

        /// <summary>
        /// The driver's start on <paramref name="chip"/>: the chip's registers to their initial values (both register
        /// arrays and the OPL3 mode on an OPL3), an empty timbre cache, no voices. With no chip nothing is written.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "pfa_fm_init")]
        public FmDriver(IOplChip chip)
        {
            this.chip = chip;
            opl3 = chip != null && chip.Kind == OplKind.Opl3;
            nvoices = opl3 ? 18 : 9;
            nslots = opl3 ? 20 : 16;
            if (chip != null) ResetSynth();
            for (int k = 0; k < NChans; k++) { midiTimbre[k] = 0xFF; midiProgram[k] = 0xFF; }
            for (int k = 0; k < MaxVoices; k++) vChannel[k] = 0xFF;
            for (int k = 0; k < 128; k++) rbsTimbres[k] = 0xFF;
            for (int k = 0; k < MaxSlots; k++) sVoice[k] = 0xFF;
            rover2Op = -1; rover4Op = -1;
        }

        // ------------------------------------------------------------------ register writes

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "opl_write")]
        void OplWrite(int reg, int val) => chip?.Write(reg, val & 0xFF);

        /// <summary>Writes a register of operator cell <paramref name="op"/> (0..35).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "write_register")]
        void WriteRegister(int op, int @base, int val) => OplWrite((op >= 18 ? 0x100 : 0) | (OpIndex[op % 18] + @base), val);

        /// <summary>Writes a register of voice <paramref name="voice"/> (0..17).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "send_byte")]
        void SendByte(int voice, int @base, int val) => OplWrite((voice >= 9 ? 0x100 : 0) | (voice % 9 + @base), val);

        /// <summary>The initial value of register <paramref name="reg"/> (array0_init, array1_init).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "array_init")]
        static int ArrayInit(int reg)
        {
            int lo = reg & 0xFF, hi = reg >> 8;
            if (lo == 0x01) return hi != 0 ? 0 : 0x20;              // waveform select enable (OPL2 array)
            if (lo == 0x04) return hi != 0 ? 0 : 0x60;              // timer masks
            if (lo == 0x05) return hi != 0 ? 1 : 0;                 // OPL3 NEW
            if (lo >= 0x20 && lo <= 0x35) return 1;                 // multiplier 1
            if (lo >= 0x40 && lo <= 0x55) return 63;                // silent
            if (lo >= 0x60 && lo <= 0x75) return 255;               // fastest attack and decay
            if (lo >= 0x80 && lo <= 0x95) return 15;                // fastest release
            if (lo == 0xBD) return hi != 0 ? 0 : 0xC0;              // AM and vibrato depth
            return 0;
        }

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "reset_synth")]
        void ResetSynth()
        {
            if (opl3) { OplWrite(0x105, 1); OplWrite(0x104, 0); connShadow = 0; }
            for (int reg = 0x01; reg <= 0xF5; reg++) OplWrite(reg, ArrayInit(reg));
            if (opl3) for (int reg = 0x101; reg <= 0x1F5; reg++) OplWrite(reg, ArrayInit(reg));
        }

        // ------------------------------------------------------------------ timbre cache

        /// <summary>The cache index of timbre (<paramref name="bank"/>, <paramref name="num"/>), or -1 when it is not resident.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "pfa_fm_index_timbre")]
        public int IndexTimbre(int bank, int num)
        {
            for (int k = 0; k < MaxTimbs; k++)
                if ((timbAttribs[k] & 0x80) != 0 && timbBank[k] == (byte)bank && timbNum[k] == (byte)num) return k;
            return -1;
        }

        static int TimbreSize(byte[] t, int at) => t[at] | t[at + 1] << 8;

        /// <summary>Deletes the least recently used unprotected timbre; slots playing it lose their voice. False when everything is protected.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "delete_lru")]
        bool DeleteLru()
        {
            int index = -1; uint best = 0xFFFFFFFF;
            for (int k = 0; k < MaxTimbs; k++)
            {
                if ((timbAttribs[k] & 0x80) == 0 || (timbAttribs[k] & 0x40) != 0) continue;
                if (timbHist[k] <= best) { best = timbHist[k]; index = k; }
            }
            if (index < 0) return false;
            int toff = timbOffsets[index], tsize = TimbreSize(cache, toff);
            Array.Copy(cache, toff + tsize, cache, toff, cacheEnd - (toff + tsize));
            timbAttribs[index] = 0;
            cacheEnd -= tsize;
            for (int k = 0; k < NChans; k++) if (midiTimbre[k] == index) midiTimbre[k] = 0xFF;
            for (int k = 0; k < 128; k++) if (rbsTimbres[k] == index) rbsTimbres[k] = 0xFF;
            for (int k = 0; k < MaxTimbs; k++)
                if ((timbAttribs[k] & 0x80) != 0 && timbOffsets[k] > toff) timbOffsets[k] = (ushort)(timbOffsets[k] - tsize);
            for (int k = 0; k < nslots; k++)
            {
                if (sStatus[k] == Free || sTimbre[k] < toff) continue;
                if (sTimbre[k] == toff) { ReleaseVoice(k); sStatus[k] = Free; }
                else sTimbre[k] -= tsize;
            }
            return true;
        }

        /// <summary>
        /// Installs timbre (<paramref name="bank"/>, <paramref name="patch"/>) from <paramref name="source"/> at
        /// <paramref name="at"/> (its first u16 is its size) into the cache, by copy, evicting the least recently used
        /// ones as needed; the channels whose program asks for it get it. A timbre already resident is not copied again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "pfa_timbre_install")]
        public void InstallTimbre(int bank, int patch, byte[] source, int at)
        {
            int index = IndexTimbre(bank, patch);
            if (index < 0)
            {
                if (source == null || at < 0 || at + 2 > source.Length) return;
                int size = TimbreSize(source, at);
                if (size < 2 || size > CacheSize || at + size > source.Length) return;  // the driver loops for ever on one bigger than the cache
                for (;;)
                {
                    for (index = 0; index < MaxTimbs && (timbAttribs[index] & 0x80) != 0; index++) { }
                    if (index < MaxTimbs && cacheEnd + size <= CacheSize) break;
                    if (!DeleteLru()) return;                       // everything protected: the driver loops for ever here
                }
                timbNum[index] = (byte)patch; timbBank[index] = (byte)bank; timbAttribs[index] = 0x80;
                timbHist[index] = noteEvent++;
                timbOffsets[index] = (ushort)cacheEnd;
                Array.Copy(source, at, cache, cacheEnd, size);
                cacheEnd += size;
            }
            for (int k = 0; k < NChans; k++)
                if (midiProgram[k] == (byte)patch && midiBank[k] == (byte)bank) midiTimbre[k] = (byte)index;
        }

        /// <summary>0 when timbre (<paramref name="bank"/>, <paramref name="patch"/>) is not resident, else its cache offset + 1.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "pfa_timbre_status")]
        public int TimbreStatus(int bank, int patch)
        {
            int k = IndexTimbre(bank, patch);
            return k < 0 ? 0 : timbOffsets[k] + 1;
        }

        // ------------------------------------------------------------------ update_voice

        /// <summary>(ax · 2) >> 8, rounded up as the driver does; 0 stays 0 and 256 wraps to 0.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "round_hi")]
        static int RoundHi(int ax)
        {
            int al = ((ax << 1) >> 8) & 0xFF;
            return al != 0 ? (al + 1 > 255 ? 0 : al + 1) : 0;
        }

        /// <summary>Writes the registers of slot <paramref name="si"/>'s voice that its update flags name: levels, envelopes, waveforms, feedback and pan, frequency and key.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "update_voice")]
        void UpdateVoice(int si)
        {
            int vol = 0, ch = sChannel[si] & 0x0F;
            byte updateSave = 0;
            if (sVoice[si] == 0xFF) return;
            if ((sUpdate[si] & UKsltl) != 0)
            {                                                       // composite level: (vol · expr) and velocity, /127 rounded up
                vol = RoundHi(midiVol[ch] * midiExpress[ch]);
                vol = RoundHi(vol * sVelocity[si]);
            }
            int array = sType[si] == Opl3Inst ? 1 : 0;
            if (opl3)
            {                                                       // the OPL3 connection select register
                int v = sVoice[si]; byte cl = connShadow;
                if (array != 0) cl |= ConnSel[v]; else cl &= (byte)~ConnSel[v];
                if (cl != connShadow)
                {
                    connShadow = cl;
                    OplWrite(0x104, cl);
                    if (array == 0)
                    {                                               // silence the other half of the old 4-operator voice
                        WriteRegister(AltOp0[v], 0x80, 0x0F);
                        WriteRegister(AltOp1[v], 0x80, 0x0F);
                        SendByte(AltVoice[v], 0xB0, 0);
                    }
                }
            }
            for (int pass = array; pass >= 0; pass--)
            {                                                       // the second operator pair first
                int voice = sVoice[si] + (pass != 0 ? 3 : 0), voice0 = Op0[voice], voice1 = Op1[voice];
                int i0 = pass != 0 ? 2 : 0, i1 = pass != 0 ? 3 : 1;
                int fbVal = pass != 0 ? 0 : sFbVal[si], wsVal = sWsVal[pass, si];
                int fbc = pass != 0 ? sFbc[si] >> 1 : sFbc[si], scale = pass != 0 ? sScale23[si] : sScale01[si];
                if (pass != 0) updateSave = sUpdate[si];
                else if (array != 0) sUpdate[si] = updateSave;
                if ((sUpdate[si] & UAvekm) != 0)
                {
                    int vib = midiMod[ch] >= 64 ? 0x40 : 0;
                    WriteRegister(voice0, 0x20, ((sMVal[i0, si] >> 12) & 0xFF) | vib | sAvekm[i0, si]);
                    WriteRegister(voice1, 0x20, ((sMVal[i1, si] >> 12) & 0xFF) | vib | sAvekm[i1, si]);
                    sUpdate[si] &= unchecked((byte)~UAvekm);
                }
                if ((sUpdate[si] & UKsltl) != 0)
                {
                    int x = sVVal[i0, si] >> 10 & 0xFF;
                    if ((scale & 1) != 0) x = x * vol / 127;
                    WriteRegister(voice0, 0x40, (~x & 0x3F) | sKsltl[i0, si]);
                    x = sVVal[i1, si] >> 10 & 0xFF;
                    if ((scale & 2) != 0) x = x * vol / 127;
                    WriteRegister(voice1, 0x40, (~x & 0x3F) | sKsltl[i1, si]);
                    sUpdate[si] &= unchecked((byte)~UKsltl);
                }
                if ((sUpdate[si] & UAdsr) != 0)
                {
                    WriteRegister(voice0, 0x60, sAd[i0, si]);
                    WriteRegister(voice1, 0x60, sAd[i1, si]);
                    WriteRegister(voice0, 0x80, sSr[i0, si]);
                    WriteRegister(voice1, 0x80, sSr[i1, si]);
                    sUpdate[si] &= unchecked((byte)~UAdsr);
                }
                if ((sUpdate[si] & UWs) != 0)
                {
                    WriteRegister(voice1, 0xE0, wsVal & 0xFF);
                    WriteRegister(voice0, 0xE0, wsVal >> 8);
                    sUpdate[si] &= unchecked((byte)~UWs);
                }
                if ((sUpdate[si] & UFbc) != 0)
                {
                    int v = ((fbVal >> 4) >> 8 & 0x0E) | (fbc & 1);
                    if (opl3)
                    {
                        v |= 0x30;
                        if (midiPan[ch] <= RPanThresh) v &= RightMask;
                        else if (midiPan[ch] >= LPanThresh) v &= LeftMask;
                    }
                    SendByte(voice, 0xC0, v);
                    sUpdate[si] &= unchecked((byte)~UFbc);
                }
                if ((sUpdate[si] & UFreq) != 0)
                {
                    if (pass == 0)
                    {
                        if ((sBlock[si] & 0x20) == 0) SendByte(voice, 0xB0, sKbfShadow[si] & 0xDF);
                        else SendFrequency(si, ch, voice);
                    }
                    sUpdate[si] &= unchecked((byte)~UFreq);
                }
            }
        }

        /// <summary>
        /// The F-number and block of slot <paramref name="si"/> from its note, transpose and its channel's pitch wheel,
        /// in the driver's 16-bit register arithmetic, and the key-on write (part of update_voice).
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "update_voice")]
        void SendFrequency(int si, int ch, int voice)
        {
            unchecked
            {
                short ax = (short)(((midiPitchH[ch] << 7) | midiPitchL[ch]) - 0x2000);
                ax = (short)(ax >> 5);                              // -0x100 .. +0xff
                ax = (short)(ax * DefPitchRange);
                int bx = sNote[si] + (sbyte)sTranspose[si] - 24;
                do bx += 12; while (bx < 0);
                bx += 12;
                do bx -= 12; while (bx > 95);
                ax = (short)((ax & 0xFF) | ((((ax >> 8) + bx) & 0xFF) << 8));   // add ah, bl
                ax = (short)(ax + 8);
                ax = (short)(ax >> 4);                              // 1/16 semitones
                ax = (short)(ax - 192);
                do ax = (short)(ax + 192); while (ax < 0);
                ax = (short)(ax + 192);
                do ax = (short)(ax - 192); while (ax > 96 * 16 - 1);
                int di = ax >> 4;
                int fnum = (short)FreqTable[NoteHalftone(di) * 16 + (ax & 15)];
                int bl = NoteOctave(di) - 1;
                if (fnum < 0) bl++;
                if (bl < 0) { bl++; fnum >>= 1; }
                fnum = (fnum & 0xFF) | ((((fnum >> 8) & 3) | bl << 2) & 0xFF) << 8;
                SendByte(voice, 0xA0, fnum & 0xFF);
                sKbfShadow[si] = (byte)((fnum >> 8) | sBlock[si]);
                SendByte(voice, 0xB0, sKbfShadow[si]);
            }
        }

        static int NoteOctave(int n) => n / 12 > 7 ? 7 : n / 12;
        static int NoteHalftone(int n) => n % 12;

        // ------------------------------------------------------------------ voices

        /// <summary>Gives slot <paramref name="si"/> a free hardware voice by the circular search, or re-assigns voices by priority when none is free.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "assign_voice")]
        void AssignVoice(int si)
        {
            int dx, bx;
            if (opl3 && sType[si] == Opl3Inst)
            {
                for (dx = 0, bx = rover4Op; dx < Num4OpVoices; dx++)
                {
                    if (++bx == Num4OpVoices) bx = 0;
                    rover4Op = bx;
                    int v = Op4Voice[bx];
                    if (vChannel[v] != 0xFF || vChannel[v + 3] != 0xFF) continue;
                    sVoice[si] = (byte)v;
                    midiVoices[sChannel[si]]++;
                    vChannel[v] = vChannel[v + 3] = sChannel[si];
                    sUpdate[si] = UAllRegs; UpdateVoice(si);
                    return;
                }
                UpdatePriority();
                return;
            }
            for (dx = 0, bx = rover2Op; dx < nvoices; dx++)
            {
                if (++bx == nvoices) bx = 0;
                rover2Op = bx;
                if (vChannel[bx] != 0xFF) continue;
                sVoice[si] = (byte)bx;
                midiVoices[sChannel[si]]++;
                vChannel[bx] = sChannel[si];
                sUpdate[si] = UAllRegs; UpdateVoice(si);
                return;
            }
            UpdatePriority();                                       // more active slots than voices
        }

        /// <summary>Keys slot <paramref name="si"/>'s voice off and frees the voice; a .BNK or OPL3 slot becomes free.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "release_voice")]
        void ReleaseVoice(int si)
        {
            if (sVoice[si] == 0xFF) return;
            sBlock[si] &= 0xDF;                                     // KON = 0
            sUpdate[si] |= UFreq;
            UpdateVoice(si);
            midiVoices[sChannel[si]]--;
            int v = sVoice[si];
            if (sType[si] == Opl3Inst) vChannel[v + 3] = 0xFF;
            vChannel[v] = 0xFF;
            sVoice[si] = 0xFF;
            if (sType[si] == Opl3Inst || sType[si] == BnkInst) sStatus[si] = Free;
        }

        /// <summary>
        /// Voice stealing: each active slot's priority is its timbre's (0xFFFF with voice protection) minus the voices
        /// its channel holds; while the highest unvoiced slot is above the lowest voiced one, the voice moves over.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "update_priority")]
        void UpdatePriority()
        {
            int slotCnt = 0, highP = 0, lowP = 0, low4P = 0;
            for (int si = 0; si < nslots; si++)
            {
                if (sStatus[si] == Free) continue;
                slotCnt++;
                int ch = sChannel[si] & 0x0F;
                int p = (sbyte)midiVprot[ch] >= 64 ? 0xFFFF : sPVal[si];
                p = p >= midiVoices[ch] ? p - midiVoices[ch] : 0;
                sVPriority[si] = (ushort)p;
            }
            while (slotCnt != 0)
            {
                int ax = 0, dx = 0xFFFF, cx = 0xFFFF;
                for (int s = 0; s < nslots; s++)
                {
                    if (sStatus[s] == Free) continue;
                    int di = sVPriority[s];
                    if (sVoice[s] == 0xFF)
                    {                                               // highest-priority unvoiced slot
                        if (di < ax) continue;
                        ax = di; highP = s;
                        continue;
                    }
                    if (Op4Base[sVoice[s]] != 0 && di <= cx) { cx = di; low4P = s; }
                    if (di <= dx) { dx = di; lowP = s; }            // lowest-priority voiced slot
                }
                if (ax < dx || ax == 0) return;
                int si = lowP;
                if (opl3 && sType[highP] == Opl3Inst)
                {
                    si = low4P;
                    if (sType[si] != Opl3Inst)
                    {                                               // a 4-op voice seizes two 2-op voices; the driver indexes alt_voice by the slot number here (kept)
                        int alt = AltVoice[si % 18];
                        for (int d = 0; d < nslots; d++)
                            if (sStatus[d] != Free && sVoice[d] == (byte)alt) { ReleaseVoice(d); break; }
                    }
                }
                int bl = sVoice[si];
                ReleaseVoice(si);
                si = highP;
                int chan = sChannel[si];
                sVoice[si] = (byte)bl;
                midiVoices[chan]++;
                vChannel[bl] = (byte)chan;
                if (sType[si] == Opl3Inst) vChannel[bl + 3] = (byte)chan;
                sUpdate[si] = UAllRegs; UpdateVoice(si);
                slotCnt--;
            }
        }

        // ------------------------------------------------------------------ BNK_phase / OPL_phase

        /// <summary>Takes slot <paramref name="si"/>'s parameters from its 14-byte two-operator timbre (.AD and .BNK layout).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "bnk_phase")]
        void BnkPhase(int si)
        {
            int t = sTimbre[si];
            sBlock[si] = 0x20; sType[si] = BnkInst; sDuration[si] = -1; sPVal[si] = 32767;
            sFbc[si] = (byte)(cache[t + 8] & 1); sFbVal[si] = (ushort)(cache[t + 8] << 12);
            sKsltl[0, si] = (byte)(cache[t + 4] & 0xC0); sVVal[0, si] = (ushort)((~cache[t + 4] & 0x3F) << 10);
            sKsltl[1, si] = (byte)(cache[t + 10] & 0xC0); sVVal[1, si] = (ushort)((~cache[t + 10] & 0x3F) << 10);
            sAvekm[0, si] = (byte)(cache[t + 3] & 0xF0); sMVal[0, si] = (ushort)(cache[t + 3] << 12);
            sAvekm[1, si] = (byte)(cache[t + 9] & 0xF0); sMVal[1, si] = (ushort)(cache[t + 9] << 12);
            sAd[0, si] = cache[t + 5]; sSr[0, si] = cache[t + 6]; sAd[1, si] = cache[t + 11]; sSr[1, si] = cache[t + 12];
            sWsVal[0, si] = (ushort)(cache[t + 13] | cache[t + 7] << 8);
            sScale01[si] = (byte)(sFbc[si] | 2);                    // carrier always scaled, modulator when additive
            sUpdate[si] = UAllRegs;
        }

        /// <summary>Takes slot <paramref name="si"/>'s parameters from its 25-byte four-operator timbre (OPL3 only).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "opl_phase")]
        void OplPhase(int si)
        {
            BnkPhase(si);
            int t = sTimbre[si];
            sType[si] = Opl3Inst;
            sFbc[si] |= (byte)((cache[t + 8] & 0x80) >> 6);         // the second connection bit
            sScale01[si] = Carrier01[sFbc[si] & 3]; sScale23[si] = Carrier23[sFbc[si] & 3];
            sKsltl[2, si] = (byte)(cache[t + 15] & 0xC0); sVVal[2, si] = (ushort)((~cache[t + 15] & 0x3F) << 10);
            sKsltl[3, si] = (byte)(cache[t + 21] & 0xC0); sVVal[3, si] = (ushort)((~cache[t + 21] & 0x3F) << 10);
            sAvekm[2, si] = (byte)(cache[t + 14] & 0xF0); sMVal[2, si] = (ushort)(cache[t + 14] << 12);
            sAvekm[3, si] = (byte)(cache[t + 20] & 0xF0); sMVal[3, si] = (ushort)(cache[t + 20] << 12);
            sAd[2, si] = cache[t + 16]; sSr[2, si] = cache[t + 17]; sAd[3, si] = cache[t + 22]; sSr[3, si] = cache[t + 23];
            sWsVal[1, si] = (ushort)(cache[t + 24] | cache[t + 18] << 8);
        }

        // ------------------------------------------------------------------ note_off / note_on

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "note_off")]
        void NoteOff(int chan, int note)
        {
            for (int si = 0; si < nslots; si++)
            {
                if (sStatus[si] != KeyOn || sKeynum[si] != (byte)note || sChannel[si] != (byte)chan) continue;
                if ((sbyte)midiSus[chan] >= 64) { sSustain[si] = 1; continue; }
                if (sType[si] == Opl3Inst || sType[si] == BnkInst) { ReleaseVoice(si); sStatus[si] = Free; }
                else sDuration[si] = 1;
            }
        }

        /// <summary>A note on <paramref name="chan"/>: its channel's timbre (on the rhythm channel bank 127, patch = key, sounding at the timbre's transpose byte), a free slot, a voice.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "note_on")]
        void NoteOn(int chan, int note, int velocity)
        {
            int bl = midiTimbre[chan];
            if (chan == 9)
            {                                                       // rhythm: bank 127, patch = key
                bl = rbsTimbres[note & 0x7F];
                if (bl == 0xFF) { bl = IndexTimbre(127, note) & 0xFF; rbsTimbres[note & 0x7F] = (byte)bl; }
            }
            if (bl == 0xFF) return;                                 // timbre not loaded
            timbHist[bl] = ++noteEvent;
            int si;
            for (si = 0; si < nslots && sStatus[si] != Free; si++) { }
            if (si == nslots) return;                               // no virtual voice
            int t = timbOffsets[bl];
            sChannel[si] = (byte)chan;
            sKeynum[si] = (byte)note;
            if (chan == 9) { sNote[si] = cache[t + 2]; sTranspose[si] = 0; }
            else { sNote[si] = (byte)note; sTranspose[si] = cache[t + 2]; }
            sVelocity[si] = VelGraph[(velocity & 0xFF) >> 3 & 15];
            sTimbre[si] = t;
            sStatus[si] = KeyOn;
            sSustain[si] = 0;
            int size = TimbreSize(cache, t);
            if (size == 25 && opl3) OplPhase(si);
            else if (size == 14 || size == 25) BnkPhase(si);       // a 4-op timbre on an OPL2: its 2-op half
            else { sType[si] = TvInst; sVoice[si] = 0xFF; return; } // TVFX: the slot is held, nothing sounds
            sVoice[si] = 0xFF;
            AssignVoice(si);
        }

        /// <summary>Releases the sustained notes of <paramref name="chan"/> (the driver passes the slot's note, not its key: on the rhythm channel a sustained note is not found again; kept).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "release_sustain")]
        void ReleaseSustain(int chan)
        {
            for (int si = 0; si < nslots; si++)
                if (sStatus[si] != Free && sChannel[si] == (byte)chan && sSustain[si] != 0) NoteOff(chan, sNote[si]);
        }

        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "flag_updates")]
        void FlagUpdates(int chan, int flags)
        {
            for (int si = 0; si < nslots; si++)
                if (sStatus[si] != Free && sChannel[si] == (byte)chan) { sUpdate[si] |= (byte)flags; UpdateVoice(si); }
        }

        // ------------------------------------------------------------------ send_MIDI_message

        /// <summary>
        /// One MIDI channel message: note on and off, program change, pitch wheel and the controllers the driver knows
        /// (bank select, voice and timbre protection, modulation, volume, expression, pan, sustain, all notes off,
        /// reset all); pressure and every other controller are ignored.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_fm.c", "pfa_fm_midi")]
        public void Midi(int status, int d1, int d2)
        {
            int ch = status & 0x0F, st = status & 0xF0;
            d1 &= 0xFF; d2 &= 0xFF;
            switch (st)
            {
                case 0x90:
                    if (ch < 1 || ch > 9) return;                   // MIDI channels 2..10 only
                    if (d2 == 0) NoteOff(ch, d1); else NoteOn(ch, d1, d2);
                    return;
                case 0x80: NoteOff(ch, d1); return;
                case 0xC0:
                    midiProgram[ch] = (byte)d1;
                    midiTimbre[ch] = (byte)(IndexTimbre(midiBank[ch], d1) & 0xFF);
                    return;
                case 0xE0:
                    midiPitchL[ch] = (byte)d1; midiPitchH[ch] = (byte)d2;
                    FlagUpdates(ch, UFreq);
                    return;
                case 0xB0: break;
                default: return;                                    // polyphonic and channel pressure: ignored
            }
            switch (d1)
            {
                case CcPatchBankSel: midiBank[ch] = (byte)d2; return;
                case CcVoiceProtect: midiVprot[ch] = (byte)d2; return;
                case CcTimbreProtect:
                    if (midiTimbre[ch] == 0xFF) return;
                    timbAttribs[midiTimbre[ch]] = (byte)((timbAttribs[midiTimbre[ch]] & 0xBF) | ((sbyte)d2 >= 64 ? 0x40 : 0));
                    return;
                case CcModulation: midiMod[ch] = (byte)d2; FlagUpdates(ch, UAvekm); return;
                case CcPartVolume: midiVol[ch] = (byte)d2; FlagUpdates(ch, UKsltl); return;
                case CcExpression: midiExpress[ch] = (byte)d2; FlagUpdates(ch, UKsltl); return;
                case CcPanpot: midiPan[ch] = (byte)d2; FlagUpdates(ch, opl3 ? UFbc : UKsltl); return;
                case CcSustain:
                    midiSus[ch] = (byte)d2;
                    if ((sbyte)d2 < 64) ReleaseSustain(ch);
                    return;
                case CcAllNotesOff:
                    for (int si = 0; si < nslots; si++)
                        if (sStatus[si] == KeyOn && sChannel[si] == (byte)ch) NoteOff(ch, sNote[si]);
                    return;
                case CcResetAll:
                    midiSus[ch] = 0;
                    ReleaseSustain(ch);
                    midiMod[ch] = 0; midiExpress[ch] = 127; midiPitchL[ch] = 0x00; midiPitchH[ch] = 0x40;
                    FlagUpdates(ch, UAvekm | UKsltl | UFreq);
                    return;
                default: return;                                    // every other controller: ignored
            }
        }
    }
}
