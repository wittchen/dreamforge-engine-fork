// SPDX-License-Identifier: GPL-3.0-only AND BSD-3-Clause
// The OPL2 and OPL3 register array, LFOs, noise and the operator cache.
// A C# translation of ymfm by Aaron Giles (https://github.com/aaronsgiles/ymfm, commit
// 30a28718b39e9de98632a1b985ebdff4a1fd8196, the copy revenloft-re keeps unchanged in src/thirdparty/ymfm): src/ymfm_fm.h, src/ymfm_opl.h, src/ymfm_opl.cpp.
//
// The translation is the fork's work. ymfm's notice, which applies to the code it is translated from:
//
// BSD 3-Clause License
//
// Copyright (c) 2021, Aaron Giles
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// 1. Redistributions of source code must retain the above copyright notice, this
//    list of conditions and the following disclaimer.
//
// 2. Redistributions in binary form must reproduce the above copyright notice,
//    this list of conditions and the following disclaimer in the documentation
//    and/or other materials provided with the distribution.
//
// 3. Neither the name of the copyright holder nor the names of its
//    contributors may be used to endorse or promote products derived from
//    this software without specific prior written permission.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
// DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
// FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
// DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
// SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
// CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
// OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
// OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

using DreamForge.Core;
using static DreamForge.Audio.Opl.OplMath;

namespace DreamForge.Audio.Opl
{
    /// <summary>
    /// What ymfm caches per operator between register writes (ymfm_fm.h, opdata_cache), the fields the OPL uses:
    /// the waveform, the phase step, total level with key scaling, the frequency, the multiple, the sustain level and
    /// the four envelope rates. Detune and the envelope shift are always 0 on the OPL and are left out.
    /// </summary>
    [PortedFrom("ymfm", "src/ymfm_fm.h", "opdata_cache")]
    internal sealed class OplOperatorCache
    {
        /// <summary>The phase step that means "compute it each sample", because vibrato is on (PHASE_STEP_DYNAMIC).</summary>
        internal const uint PhaseStepDynamic = 1;

        internal ushort[] Waveform;
        internal uint PhaseStep;
        internal uint TotalLevel;
        internal uint BlockFreq;
        internal uint Multiple;
        internal uint EgSustain;
        internal readonly byte[] EgRate = new byte[OplEnvelope.States];
    }

    /// <summary>The envelope states of ymfm (ymfm.h, envelope_state); the OPL uses attack to release.</summary>
    internal static class OplEnvelope
    {
        internal const int Depress = 0;
        internal const int Attack = 1;
        internal const int Decay = 2;
        internal const int Sustain = 3;
        internal const int Release = 4;
        internal const int States = 6;
    }

    /// <summary>
    /// The register array of an OPL2 or OPL3 and everything read from it (ymfm_opl.h and ymfm_opl.cpp,
    /// opl_registers_base&lt;Revision&gt;). ymfm's template over the revision is resolved into the two variants the
    /// engine needs, chosen at construction: revision 2 (YM3812) and revision 3 (YMF262); the revision's constants are
    /// fields here. The LFOs and the rhythm noise generator live here as in ymfm.
    /// </summary>
    [PortedFrom("ymfm", "src/ymfm_opl.h", "opl_registers_base")]
    internal sealed class OplRegisters
    {
        /// <summary>The channel number of a write to the rhythm key-ons (fm_registers_base::RHYTHM_CHANNEL).</summary>
        internal const uint RhythmChannel = 0xff;
        /// <summary>Entries of one waveform (fm_registers_base::WAVEFORM_LENGTH).</summary>
        internal const uint WaveformLength = 0x400;
        /// <summary>The mode register, which the engine treats apart (REG_MODE).</summary>
        internal const uint RegMode = 0x04;

        /// <summary>Revision 3 or higher: the YMF262 (IsOpl3Plus).</summary>
        internal readonly bool IsOpl3;
        /// <summary>Outputs per sample: 1 on the OPL2, 4 on the OPL3 (OUTPUTS).</summary>
        internal readonly int Outputs;
        /// <summary>9 on the OPL2, 18 on the OPL3 (CHANNELS).</summary>
        internal readonly int Channels;
        /// <summary>A mask with a bit for each channel (ALL_CHANNELS).</summary>
        internal readonly uint AllChannels;
        /// <summary>Two per channel (OPERATORS).</summary>
        internal readonly int Operators;
        /// <summary>4 on the OPL2, 8 on the OPL3 (WAVEFORMS).</summary>
        internal readonly int Waveforms;
        /// <summary>0x100 on the OPL2, 0x200 on the OPL3 (REGISTERS).</summary>
        internal readonly int RegisterCount;
        /// <summary>The OPL3 links pairs of channels into 4-operator channels (DYNAMIC_OPS).</summary>
        internal readonly bool DynamicOps;
        /// <summary>The OPL2 feeds the modulator's output of the previous sample to the carrier (MODULATOR_DELAY).</summary>
        internal readonly bool ModulatorDelay;

        ushort _lfoAmCounter;
        ushort _lfoPmCounter;
        uint _noiseLfsr;
        byte _lfoAm;
        readonly byte[] _regdata;
        readonly ushort[][] _waveform;

        /// <summary>The registers of an OPL2 (<paramref name="opl3"/> false) or OPL3, with the waveforms built (opl_registers_base constructor).</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "opl_registers_base::opl_registers_base")]
        internal OplRegisters(bool opl3)
        {
            IsOpl3 = opl3;
            Outputs = opl3 ? 4 : 1;
            Channels = opl3 ? 18 : 9;
            AllChannels = (1u << Channels) - 1;
            Operators = Channels * 2;
            Waveforms = opl3 ? 8 : 4;
            RegisterCount = opl3 ? 0x200 : 0x100;
            DynamicOps = opl3;
            ModulatorDelay = !opl3;

            _noiseLfsr = 1;
            _regdata = new byte[RegisterCount];
            _waveform = new ushort[Waveforms][];
            for (int w = 0; w < Waveforms; w++)
                _waveform[w] = new ushort[WaveformLength];

            ushort[] wf0 = _waveform[0];
            for (uint index = 0; index < WaveformLength; index++)
                wf0[index] = (ushort)(AbsSinAttenuation(index) | (Bitfield(index, 9) << 15));

            ushort zeroval = wf0[0];
            for (uint index = 0; index < WaveformLength; index++)
            {
                _waveform[1][index] = Bitfield(index, 9) != 0 ? zeroval : wf0[index];
                _waveform[2][index] = (ushort)(wf0[index] & 0x7fff);
                _waveform[3][index] = Bitfield(index, 8) != 0 ? zeroval : (ushort)(wf0[index] & 0x7fff);
                if (Waveforms >= 8)
                {
                    _waveform[4][index] = Bitfield(index, 9) != 0 ? zeroval : wf0[index * 2];
                    _waveform[5][index] = Bitfield(index, 9) != 0 ? zeroval : wf0[(index * 2) & 0x1ff];
                    _waveform[6][index] = (ushort)(Bitfield(index, 9) << 15);
                    _waveform[7][index] = (ushort)((Bitfield(index, 9) != 0 ? (index ^ 0x13ff) : index) << 3);
                }
            }
        }

        /// <summary>Clears the register array; the LFOs and the noise generator keep running (opl_registers_base::reset).</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "opl_registers_base::reset")]
        internal void Reset()
        {
            System.Array.Clear(_regdata, 0, _regdata.Length);
        }

        /// <summary>The register offset of channel <paramref name="chnum"/>: 0..8, on the OPL3 then 0x100..0x108 (channel_offset).</summary>
        internal uint ChannelOffset(uint chnum) => !IsOpl3 ? chnum : (chnum % 9) + 0x100 * (chnum / 9);

        /// <summary>The register offset of operator <paramref name="opnum"/>: six offsets used and two skipped in each group of eight (operator_offset).</summary>
        internal uint OperatorOffset(uint opnum) => !IsOpl3
            ? opnum + 2 * (opnum / 6)
            : (opnum % 18) + 2 * ((opnum % 18) / 6) + 0x100 * (opnum / 18);

        static uint OperatorList(uint o1 = 0xff, uint o2 = 0xff, uint o3 = 0xff, uint o4 = 0xff) => o1 | (o2 << 8) | (o3 << 16) | (o4 << 24);

        /// <summary>
        /// Which operators each channel has, four bytes per channel, 0xff for none: fixed pairs on the OPL2; on the OPL3
        /// channels 0..2 and 9..11 take the operators of 3..5 and 12..14 when register 0x104 links them (operator_map).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "opl_registers_base::operator_map")]
        internal void OperatorMap(uint[] dest)
        {
            if (!IsOpl3)
            {
                dest[0] = OperatorList(0, 3);
                dest[1] = OperatorList(1, 4);
                dest[2] = OperatorList(2, 5);
                dest[3] = OperatorList(6, 9);
                dest[4] = OperatorList(7, 10);
                dest[5] = OperatorList(8, 11);
                dest[6] = OperatorList(12, 15);
                dest[7] = OperatorList(13, 16);
                dest[8] = OperatorList(14, 17);
                return;
            }
            uint fourop = FourOpEnable();
            dest[0] = Bitfield(fourop, 0) != 0 ? OperatorList(0, 3, 6, 9) : OperatorList(0, 3);
            dest[1] = Bitfield(fourop, 1) != 0 ? OperatorList(1, 4, 7, 10) : OperatorList(1, 4);
            dest[2] = Bitfield(fourop, 2) != 0 ? OperatorList(2, 5, 8, 11) : OperatorList(2, 5);
            dest[3] = Bitfield(fourop, 0) != 0 ? OperatorList() : OperatorList(6, 9);
            dest[4] = Bitfield(fourop, 1) != 0 ? OperatorList() : OperatorList(7, 10);
            dest[5] = Bitfield(fourop, 2) != 0 ? OperatorList() : OperatorList(8, 11);
            dest[6] = OperatorList(12, 15);
            dest[7] = OperatorList(13, 16);
            dest[8] = OperatorList(14, 17);
            dest[9] = Bitfield(fourop, 3) != 0 ? OperatorList(18, 21, 24, 27) : OperatorList(18, 21);
            dest[10] = Bitfield(fourop, 4) != 0 ? OperatorList(19, 22, 25, 28) : OperatorList(19, 22);
            dest[11] = Bitfield(fourop, 5) != 0 ? OperatorList(20, 23, 26, 29) : OperatorList(20, 23);
            dest[12] = Bitfield(fourop, 3) != 0 ? OperatorList() : OperatorList(24, 27);
            dest[13] = Bitfield(fourop, 4) != 0 ? OperatorList() : OperatorList(25, 28);
            dest[14] = Bitfield(fourop, 5) != 0 ? OperatorList() : OperatorList(26, 29);
            dest[15] = OperatorList(30, 33);
            dest[16] = OperatorList(31, 34);
            dest[17] = OperatorList(32, 35);
        }

        /// <summary>
        /// Stores a register write. True when it is a key-on write: <paramref name="channel"/> is then the channel (or
        /// <see cref="RhythmChannel"/>) and <paramref name="opmask"/> which operators are keyed (opl_registers_base::write).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "opl_registers_base::write")]
        internal bool Write(uint index, byte data, out uint channel, out uint opmask)
        {
            channel = 0;
            opmask = 0;

            // writes to the mode register with the high bit set ignore the low bits
            if (index == RegMode && Bitfield(data, 7) != 0)
                _regdata[index] |= 0x80;
            else
                _regdata[index] = data;

            if (index == 0xbd)
            {
                channel = RhythmChannel;
                opmask = Bitfield(data, 5) != 0 ? Bitfield(data, 0, 5) : 0;
                return true;
            }

            if ((index & 0xf0) == 0xb0)
            {
                channel = index & 0x0f;
                if (channel < 9)
                {
                    if (IsOpl3)
                        channel += 9 * Bitfield(index, 8);
                    opmask = Bitfield(data, 5) != 0 ? 15u : 0u;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// One step of the rhythm noise generator and the two LFOs: stores the tremolo value and returns the vibrato
        /// value, a signed 1.3 fraction (opl_clock_noise_and_lfo).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "opl_clock_noise_and_lfo, opl_registers_base::clock_noise_and_lfo")]
        internal int ClockNoiseAndLfo()
        {
            unchecked
            {
                _noiseLfsr <<= 1;
                _noiseLfsr |= Bitfield(_noiseLfsr, 23) ^ Bitfield(_noiseLfsr, 9) ^ Bitfield(_noiseLfsr, 8) ^ Bitfield(_noiseLfsr, 1);

                uint amCounter = _lfoAmCounter++;
                if (amCounter >= 210 * 64 - 1)
                    _lfoAmCounter = 0;
                int shift = 9 - 2 * (int)LfoAmDepth();
                _lfoAm = (byte)(((amCounter < 105 * 64) ? amCounter : (210 * 64 + 63 - amCounter)) >> shift);

                uint pmCounter = _lfoPmCounter++;
                return PmScale[Bitfield(pmCounter, 10, 3)] >> (int)(LfoPmDepth() ^ 1);
            }
        }

        static readonly sbyte[] PmScale = { 8, 4, 0, -4, -8, -4, 0, 4 };

        /// <summary>The tremolo offset, the same for every channel (lfo_am_offset).</summary>
        internal uint LfoAmOffset(uint choffs) => _lfoAm;

        /// <summary>The noise generator's output bit and the bits above it (noise_state).</summary>
        internal uint NoiseState() => _noiseLfsr >> 23;

        /// <summary>
        /// Fills an operator's cache from the registers of its channel and its own: waveform, phase step (or dynamic
        /// with vibrato), total level plus key scaling, sustain level and the rates with key scale rate (cache_operator_data).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "opl_registers_base::cache_operator_data")]
        internal void CacheOperatorData(uint choffs, uint opoffs, OplOperatorCache cache)
        {
            cache.Waveform = _waveform[OpWaveform(opoffs) % (uint)Waveforms];

            uint blockFreq = cache.BlockFreq = ChBlockFreq(choffs);

            // the 4-bit key code is the block and one of the next two bits, chosen by note select (reversed from the manual)
            uint keycode = Bitfield(blockFreq, 10, 3) << 1;
            keycode |= Bitfield(blockFreq, 9 - (int)NoteSelect(), 1);

            // the multiple as an x.1 value, with the table 0,1,2,...,10,10,12,12,15,15 (0 means 0.5)
            uint multiple = OpMultiple(opoffs);
            cache.Multiple = ((multiple & 0xe) | Bitfield(0xc2aa, (int)multiple)) * 2;
            if (cache.Multiple == 0)
                cache.Multiple = 1;

            if (OpLfoPmEnable(opoffs) == 0)
                cache.PhaseStep = ComputePhaseStep(choffs, opoffs, cache, 0);
            else
                cache.PhaseStep = OplOperatorCache.PhaseStepDynamic;

            cache.TotalLevel = OpTotalLevel(opoffs) << 3;
            uint ksl = OpKsl(opoffs);
            if (ksl != 0)
                cache.TotalLevel += KeyScaleAtten(Bitfield(blockFreq, 10, 3), Bitfield(blockFreq, 6, 4)) << (int)ksl;

            // 4-bit sustain level, but 15 means 31
            cache.EgSustain = OpSustainLevel(opoffs);
            cache.EgSustain |= (cache.EgSustain + 1) & 0x10;
            cache.EgSustain <<= 5;

            uint ksrval = keycode >> (int)(2 * (OpKsr(opoffs) ^ 1));
            cache.EgRate[OplEnvelope.Attack] = (byte)EffectiveRate(OpAttackRate(opoffs) * 4, ksrval);
            cache.EgRate[OplEnvelope.Decay] = (byte)EffectiveRate(OpDecayRate(opoffs) * 4, ksrval);
            cache.EgRate[OplEnvelope.Sustain] = OpEgSustain(opoffs) != 0 ? (byte)0 : (byte)EffectiveRate(OpReleaseRate(opoffs) * 4, ksrval);
            cache.EgRate[OplEnvelope.Release] = (byte)EffectiveRate(OpReleaseRate(opoffs) * 4, ksrval);
            cache.EgRate[OplEnvelope.Depress] = 0x3f;
        }

        /// <summary>A rate plus key scaling, at most 63; rate 0 stays 0 (fm_registers_base::effective_rate).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.h", "fm_registers_base::effective_rate")]
        static uint EffectiveRate(uint rawrate, uint ksr) => rawrate == 0 ? 0 : System.Math.Min(rawrate + ksr, 63u);

        /// <summary>
        /// The phase step from frequency number, block and multiple, with vibrato <paramref name="lfoRawPm"/> when the
        /// operator has it on (opl_compute_phase_step, opl_registers_base::compute_phase_step).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "opl_compute_phase_step, opl_registers_base::compute_phase_step")]
        internal uint ComputePhaseStep(uint choffs, uint opoffs, OplOperatorCache cache, int lfoRawPm)
        {
            if (OpLfoPmEnable(opoffs) == 0)
                lfoRawPm = 0;
            uint blockFreq = cache.BlockFreq;

            // the frequency number as a 12-bit fraction, moved by vibrato by its top three bits
            uint fnum = Bitfield(blockFreq, 0, 10) << 2;
            fnum += unchecked((uint)lfoRawPm * Bitfield(blockFreq, 7, 3)) >> 1;
            fnum &= 0xfff;

            uint block = Bitfield(blockFreq, 10, 3);
            uint phaseStep = (fnum << (int)block) >> 2;
            return (phaseStep * cache.Multiple) >> 1;
        }

        // ---- register fields (ymfm_opl.h, the accessors of opl_registers_base)

        internal uint WaveformEnable() => !IsOpl3 ? Byte(0x01, 5, 1) : 1;
        internal uint NoteSelect() => Byte(0x08, 6, 1);
        internal uint LfoAmDepth() => Byte(0xbd, 7, 1);
        internal uint LfoPmDepth() => Byte(0xbd, 6, 1);
        internal uint RhythmEnable() => Byte(0xbd, 5, 1);
        internal uint NewFlag() => IsOpl3 ? Byte(0x105, 0, 1) : 0;
        internal uint FourOpEnable() => IsOpl3 ? Byte(0x104, 0, 6) : 0;

        internal uint ChBlockFreq(uint choffs) => (Byte(0xb0, 0, 5, choffs) << 8) | Byte(0xa0, 0, 8, choffs);
        internal uint ChFeedback(uint choffs) => Byte(0xc0, 1, 3, choffs);
        internal uint ChAlgorithm(uint choffs) => Byte(0xc0, 0, 1, choffs) | (IsOpl3 ? (8 | (Byte(0xc3, 0, 1, choffs) << 1)) : 0);
        internal uint ChOutputAny(uint choffs) => NewFlag() != 0 ? Byte(0xc0 + choffs, 4, 4) : 1;
        internal uint ChOutput0(uint choffs) => NewFlag() != 0 ? Byte(0xc0 + choffs, 4, 1) : 1;
        internal uint ChOutput1(uint choffs) => NewFlag() != 0 ? Byte(0xc0 + choffs, 5, 1) : (IsOpl3 ? 1u : 0u);
        internal uint ChOutput2(uint choffs) => NewFlag() != 0 ? Byte(0xc0 + choffs, 6, 1) : 0;
        internal uint ChOutput3(uint choffs) => NewFlag() != 0 ? Byte(0xc0 + choffs, 7, 1) : 0;

        internal uint OpLfoAmEnable(uint opoffs) => Byte(0x20, 7, 1, opoffs);
        internal uint OpLfoPmEnable(uint opoffs) => Byte(0x20, 6, 1, opoffs);
        internal uint OpEgSustain(uint opoffs) => Byte(0x20, 5, 1, opoffs);
        internal uint OpKsr(uint opoffs) => Byte(0x20, 4, 1, opoffs);
        internal uint OpMultiple(uint opoffs) => Byte(0x20, 0, 4, opoffs);
        internal uint OpKsl(uint opoffs)
        {
            uint temp = Byte(0x40, 6, 2, opoffs);
            return Bitfield(temp, 1) | (Bitfield(temp, 0) << 1);
        }
        internal uint OpTotalLevel(uint opoffs) => Byte(0x40, 0, 6, opoffs);
        internal uint OpAttackRate(uint opoffs) => Byte(0x60, 4, 4, opoffs);
        internal uint OpDecayRate(uint opoffs) => Byte(0x60, 0, 4, opoffs);
        internal uint OpSustainLevel(uint opoffs) => Byte(0x80, 4, 4, opoffs);
        internal uint OpReleaseRate(uint opoffs) => Byte(0x80, 0, 4, opoffs);
        internal uint OpWaveform(uint opoffs) => WaveformEnable() != 0 ? Byte(0xe0, 0, NewFlag() != 0 ? 3 : 2, opoffs) : 0;

        uint Byte(uint offset, int start, int count, uint extraOffset = 0) => Bitfield(_regdata[offset + extraOffset], start, count);
    }
}
