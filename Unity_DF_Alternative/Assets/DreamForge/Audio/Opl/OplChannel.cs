// SPDX-License-Identifier: GPL-3.0-only AND BSD-3-Clause
// One channel of the OPL core: feedback, 2- and 4-operator algorithms, rhythm.
// A C# translation of ymfm by Aaron Giles (https://github.com/aaronsgiles/ymfm, commit
// 30a28718b39e9de98632a1b985ebdff4a1fd8196, the copy revenloft-re keeps unchanged in src/thirdparty/ymfm): src/ymfm_fm.h, src/ymfm_fm.ipp.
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
    /// One channel of the OPL: its two (OPL3: up to four) operators, the feedback memory of the first and the
    /// algorithms that combine them into the outputs (ymfm_fm.h and ymfm_fm.ipp, fm_channel&lt;RegisterType&gt;, for the
    /// OPL register types), including the rhythm section's bass drum, hi-hat, snare, tom and cymbal on channels 6..8.
    /// </summary>
    [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel")]
    internal sealed class OplChannel
    {
        // Which operator outputs feed the next one and which go to the output, per 4-operator algorithm (s_algorithm_ops).
        static readonly ushort[] AlgorithmOps =
        {
            Algorithm(1, 2, 3, 0, 0, 0),    //  0  O1 -> O2 -> O3 -> O4 -> out (O4)
            Algorithm(0, 5, 3, 0, 0, 0),    //  1  (O1 + O2) -> O3 -> O4 -> out (O4)
            Algorithm(0, 2, 6, 0, 0, 0),    //  2  (O1 + (O2 -> O3)) -> O4 -> out (O4)
            Algorithm(1, 0, 7, 0, 0, 0),    //  3  ((O1 -> O2) + O3) -> O4 -> out (O4)
            Algorithm(1, 0, 3, 0, 1, 0),    //  4  ((O1 -> O2) + (O3 -> O4)) -> out (O2+O4)
            Algorithm(1, 1, 1, 0, 1, 1),    //  5  ((O1 -> O2) + (O1 -> O3) + (O1 -> O4)) -> out (O2+O3+O4)
            Algorithm(1, 0, 0, 0, 1, 1),    //  6  ((O1 -> O2) + O3 + O4) -> out (O2+O3+O4)
            Algorithm(0, 0, 0, 1, 1, 1),    //  7  (O1 + O2 + O3 + O4) -> out (O1+O2+O3+O4)
            Algorithm(1, 2, 3, 0, 0, 0),    //  8  O1 -> O2 -> O3 -> O4 -> out (O4)         [same as 0]
            Algorithm(0, 2, 3, 1, 0, 0),    //  9  (O1 + (O2 -> O3 -> O4)) -> out (O1+O4)   [unique]
            Algorithm(1, 0, 3, 0, 1, 0),    // 10  ((O1 -> O2) + (O3 -> O4)) -> out (O2+O4) [same as 4]
            Algorithm(0, 2, 0, 1, 0, 1),    // 11  (O1 + (O2 -> O3) + O4) -> out (O1+O3+O4) [unique]
        };

        static ushort Algorithm(int op2in, int op3in, int op4in, int op1out, int op2out, int op3out) =>
            (ushort)(op2in | (op3in << 1) | (op4in << 4) | (op1out << 7) | (op2out << 8) | (op3out << 9));

        readonly OplRegisters _regs;
        readonly uint _choffs;
        short _feedback0;
        short _feedback1;
        short _feedbackIn;
        readonly OplOperator[] _op = new OplOperator[4];
        readonly short[] _opout = new short[8];

        /// <summary>A channel at register offset <paramref name="choffs"/> without operators yet (fm_channel constructor).</summary>
        internal OplChannel(OplRegisters regs, uint choffs)
        {
            _regs = regs;
            _choffs = choffs;
        }

        /// <summary>Clears the feedback memory (fm_channel::reset).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::reset")]
        internal void Reset()
        {
            _feedback0 = _feedback1 = 0;
            _feedbackIn = 0;
        }

        /// <summary>Gives the channel operator <paramref name="op"/> in place <paramref name="index"/>, or none (fm_channel::assign).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.h", "fm_channel::assign")]
        internal void Assign(int index, OplOperator op)
        {
            _op[index] = op;
            if (op != null)
                op.ChOffs = _choffs;
        }

        /// <summary>Keys each operator on or off by its bit in <paramref name="states"/>, for one key-on source (fm_channel::keyonoff).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::keyonoff")]
        internal void KeyOnOff(uint states, int type)
        {
            for (int opnum = 0; opnum < _op.Length; opnum++)
                if (_op[opnum] != null)
                    _op[opnum].KeyOnOff(Bitfield(states, opnum), type);
        }

        /// <summary>Prepares every operator; true if any of them can be heard (fm_channel::prepare).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::prepare")]
        internal bool Prepare()
        {
            uint activeMask = 0;
            for (int opnum = 0; opnum < _op.Length; opnum++)
                if (_op[opnum] != null)
                    if (_op[opnum].Prepare())
                        activeMask |= 1u << opnum;
            return activeMask != 0;
        }

        /// <summary>One sample: shifts the feedback memory and clocks every operator (fm_channel::clock).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::clock")]
        internal void Clock(uint envCounter, int lfoRawPm)
        {
            _feedback0 = _feedback1;
            _feedback1 = _feedbackIn;
            for (int opnum = 0; opnum < _op.Length; opnum++)
                if (_op[opnum] != null)
                    _op[opnum].Clock(envCounter, lfoRawPm);
        }

        /// <summary>True for an OPL3 channel that has four operators (fm_channel::is4op).</summary>
        internal bool Is4Op => _regs.DynamicOps && _op[2] != null;

        /// <summary>
        /// The output of a 2-operator channel: operator 1 with feedback, then FM (operator 1 into 2) or additive, added
        /// to the outputs the channel is routed to (fm_channel::output_2op).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::output_2op")]
        internal void Output2Op(int[] output, int rshift, int clipmax)
        {
            uint amOffset = _regs.LfoAmOffset(_choffs);

            int opmod = 0;
            uint feedback = _regs.ChFeedback(_choffs);
            if (feedback != 0)
                opmod = (_feedback0 + _feedback1) >> (int)(10 - feedback);

            _feedbackIn = (short)_op[0].ComputeVolume(unchecked(_op[0].Phase + (uint)opmod), amOffset);
            int op1value = _feedbackIn;

            if (_regs.ChOutputAny(_choffs) == 0)
                return;

            int result;
            if (Bitfield(_regs.ChAlgorithm(_choffs), 0) == 0)
            {
                // the OPL2 feeds the modulator's previous output to the carrier
                opmod = (_regs.ModulatorDelay ? _feedback1 : op1value) >> 1;
                result = _op[1].ComputeVolume(unchecked(_op[1].Phase + (uint)opmod), amOffset) >> rshift;
            }
            else
            {
                result = (_regs.ModulatorDelay ? _feedback1 : op1value) >> rshift;
                result += _op[1].ComputeVolume(_op[1].Phase, amOffset) >> rshift;
                int clipmin = -clipmax - 1;
                result = Clamp(result, clipmin, clipmax);
            }

            AddToOutput(output, result);
        }

        /// <summary>The output of an OPL3 4-operator channel, by the algorithm table (fm_channel::output_4op).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::output_4op")]
        internal void Output4Op(int[] output, int rshift, int clipmax)
        {
            uint amOffset = _regs.LfoAmOffset(_choffs);

            int opmod = 0;
            uint feedback = _regs.ChFeedback(_choffs);
            if (feedback != 0)
                opmod = (_feedback0 + _feedback1) >> (int)(10 - feedback);

            _feedbackIn = (short)_op[0].ComputeVolume(unchecked(_op[0].Phase + (uint)opmod), amOffset);
            int op1value = _feedbackIn;

            if (_regs.ChOutputAny(_choffs) == 0)
                return;

            uint algorithmOps = AlgorithmOps[_regs.ChAlgorithm(_choffs)];

            short[] opout = _opout;
            opout[0] = 0;
            opout[1] = (short)op1value;

            opmod = opout[Bitfield(algorithmOps, 0, 1)] >> 1;
            opout[2] = (short)_op[1].ComputeVolume(unchecked(_op[1].Phase + (uint)opmod), amOffset);
            opout[5] = (short)(opout[1] + opout[2]);

            opmod = opout[Bitfield(algorithmOps, 1, 3)] >> 1;
            opout[3] = (short)_op[2].ComputeVolume(unchecked(_op[2].Phase + (uint)opmod), amOffset);
            opout[6] = (short)(opout[1] + opout[3]);
            opout[7] = (short)(opout[2] + opout[3]);

            // the OPL has no noise operator, so operator 4 is always a normal one
            opmod = opout[Bitfield(algorithmOps, 4, 3)] >> 1;
            int result = _op[3].ComputeVolume(unchecked(_op[3].Phase + (uint)opmod), amOffset);
            result >>= rshift;

            int clipmin = -clipmax - 1;
            if (Bitfield(algorithmOps, 7) != 0)
                result = Clamp(result + (opout[1] >> rshift), clipmin, clipmax);
            if (Bitfield(algorithmOps, 8) != 0)
                result = Clamp(result + (opout[2] >> rshift), clipmin, clipmax);
            if (Bitfield(algorithmOps, 9) != 0)
                result = Clamp(result + (opout[3] >> rshift), clipmin, clipmax);

            AddToOutput(output, result);
        }

        /// <summary>Channel 6 in rhythm mode, the bass drum: like 2 operators, but additive drops operator 1 (fm_channel::output_rhythm_ch6).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::output_rhythm_ch6")]
        internal void OutputRhythmCh6(int[] output, int rshift, int clipmax)
        {
            uint amOffset = _regs.LfoAmOffset(_choffs);

            int opmod = 0;
            uint feedback = _regs.ChFeedback(_choffs);
            if (feedback != 0)
                opmod = (_feedback0 + _feedback1) >> (int)(10 - feedback);

            _feedbackIn = (short)_op[0].ComputeVolume(unchecked(_op[0].Phase + (uint)opmod), amOffset);
            int opout1 = _feedbackIn;

            opmod = Bitfield(_regs.ChAlgorithm(_choffs), 0) != 0 ? 0 : (opout1 >> 1);
            int result = _op[1].ComputeVolume(unchecked(_op[1].Phase + (uint)opmod), amOffset) >> rshift;

            AddToOutput(output, result * 2);
        }

        /// <summary>
        /// Channel 7 in rhythm mode: hi-hat (operator 13, phase from noise and the select bits) plus snare drum
        /// (operator 16, phase from operator 13 and noise) (fm_channel::output_rhythm_ch7).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::output_rhythm_ch7")]
        internal void OutputRhythmCh7(uint phaseSelect, int[] output, int rshift, int clipmax)
        {
            uint amOffset = _regs.LfoAmOffset(_choffs);
            uint noiseState = Bitfield(_regs.NoiseState(), 0);

            uint phase = (phaseSelect << 9) | (0xd0u >> (int)(2 * (noiseState ^ phaseSelect)));
            int result = _op[0].ComputeVolume(phase, amOffset) >> rshift;

            uint op13phase = _op[0].Phase;
            phase = (0x100u << (int)Bitfield(op13phase, 8)) ^ (noiseState << 8);
            result += _op[1].ComputeVolume(phase, amOffset) >> rshift;
            result = Clamp(result, -clipmax - 1, clipmax);

            AddToOutput(output, result * 2);
        }

        /// <summary>
        /// Channel 8 in rhythm mode: tom-tom (operator 14, its own phase) plus top cymbal (operator 17, phase from the
        /// select bits) (fm_channel::output_rhythm_ch8).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_channel::output_rhythm_ch8")]
        internal void OutputRhythmCh8(uint phaseSelect, int[] output, int rshift, int clipmax)
        {
            uint amOffset = _regs.LfoAmOffset(_choffs);

            int result = _op[0].ComputeVolume(_op[0].Phase, amOffset) >> rshift;

            uint phase = 0x100 | (phaseSelect << 9);
            result += _op[1].ComputeVolume(phase, amOffset) >> rshift;
            result = Clamp(result, -clipmax - 1, clipmax);

            AddToOutput(output, result * 2);
        }

        /// <summary>
        /// Adds <paramref name="value"/> to each output the channel is routed to: the OPL2's one output; on the OPL3
        /// the bits of register C0 (all four with the NEW flag, else A and B) (fm_channel::add_to_output).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.h", "fm_channel::add_to_output")]
        void AddToOutput(int[] output, int value)
        {
            int outputs = _regs.Outputs;
            if (outputs == 1 || _regs.ChOutput0(_choffs) != 0)
                output[0] += value;
            if (outputs >= 2 && _regs.ChOutput1(_choffs) != 0)
                output[1 % outputs] += value;
            if (outputs >= 3 && _regs.ChOutput2(_choffs) != 0)
                output[2 % outputs] += value;
            if (outputs >= 4 && _regs.ChOutput3(_choffs) != 0)
                output[3 % outputs] += value;
        }
    }
}
