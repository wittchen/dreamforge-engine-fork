// SPDX-License-Identifier: GPL-3.0-only AND BSD-3-Clause
// The OPL2 chip behind IOplChip; the wrapper part is ported from revenloft-re src/platform/audio/pfa_opl.cpp (MIT, see NOTICE).
// A C# translation of ymfm by Aaron Giles (https://github.com/aaronsgiles/ymfm, commit
// 30a28718b39e9de98632a1b985ebdff4a1fd8196, the copy revenloft-re keeps unchanged in src/thirdparty/ymfm): src/ymfm_opl.h, src/ymfm_opl.cpp.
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

namespace DreamForge.Audio.Opl
{
    /// <summary>
    /// The YM3812 (OPL2), the Ad Lib and Sound Blaster FM chip, as the audio engine drives it: ymfm's ym3812 (address
    /// and data port, one sample per call through the YM3014 DAC's floating-point format) behind revenloft-re's thin
    /// wrapper (src/platform/audio/pfa_opl.cpp), which ignores writes to a second register array and gives the one
    /// output to both sides.
    /// </summary>
    [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ym3812")]
    [PortedFrom("revenloft-re", "src/platform/audio/pfa_opl.cpp", "pfa_opl_create, pfa_opl_clock, pfa_opl_divider")]
    public sealed class Ym3812 : IOplChip
    {
        readonly OplEngine _fm = new OplEngine(new OplRegisters(opl3: false));
        readonly int[] _output = new int[1];
        byte _address;

        /// <summary>A chip in its power-on state, as pfa_opl_create makes one and resets it.</summary>
        public Ym3812()
        {
            Reset();
        }

        public OplKind Kind => OplKind.Opl2;

        /// <summary>The Ad Lib's clock, 3579545 Hz (pfa_opl_clock).</summary>
        public uint Clock => 3579545u;

        /// <summary>72 clocks per sample: 49716 Hz (pfa_opl_divider; ymfm sample_rate with prescale 4 times 18 operators).</summary>
        public uint Divider => 72u;

        /// <summary>The engine's reset (ym3812::reset, pfa_opl_reset); the address latch keeps its value as in ymfm.</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ym3812::reset")]
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_opl.cpp", "pfa_opl_reset")]
        public void Reset()
        {
            _fm.Reset();
        }

        /// <summary>Address then data, as pfa_opl_write does; a register at 0x100 or above does not exist on the OPL2 and is ignored.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_opl.cpp", "pfa_opl_write")]
        public void Write(int register, int value)
        {
            if ((register & 0x100) != 0)
                return;
            WriteAddress(unchecked((byte)register));
            WriteData(unchecked((byte)value));
        }

        /// <summary>The next sample at 49716 Hz, the chip's one output on both sides (pfa_opl_sample).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_opl.cpp", "pfa_opl_sample")]
        public void Sample(out int left, out int right)
        {
            Generate();
            left = right = _output[0];
        }

        /// <summary>Latches the register number (ym3812::write_address; the busy time ymfm reports is not modelled, see <see cref="OplEngine"/>).</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ym3812::write_address")]
        void WriteAddress(byte data)
        {
            _address = data;
        }

        /// <summary>Writes to the latched register (ym3812::write_data).</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ym3812::write_data")]
        void WriteData(byte data)
        {
            _fm.Write(_address, data);
        }

        /// <summary>
        /// One sample: clock, each operator's output shifted right by one and the channels summed, then limited to 16 bits
        /// and truncated to the YM3014 DAC's 10-bit mantissa (ym3812::generate).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ym3812::generate")]
        void Generate()
        {
            uint all = _fm.Regs.AllChannels;
            _fm.Clock(all);
            _output[0] = 0;
            _fm.Output(_output, 1, 32767, all);
            _output[0] = OplMath.RoundtripFp(_output[0]);
        }
    }
}
