// SPDX-License-Identifier: GPL-3.0-only AND BSD-3-Clause
// The OPL3 chip behind IOplChip; the wrapper part is ported from revenloft-re src/platform/audio/pfa_opl.cpp (MIT, see NOTICE).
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
    /// The YMF262 (OPL3), the Sound Blaster Pro 2 FM chip, as the audio engine drives it: ymfm's ymf262 (two register
    /// arrays, four outputs, one sample per call, limited to 16 bits) behind revenloft-re's thin wrapper
    /// (src/platform/audio/pfa_opl.cpp), which reaches the second array through the high address port and gives
    /// channel A to the left and channel B to the right, each halved.
    /// </summary>
    [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ymf262")]
    [PortedFrom("revenloft-re", "src/platform/audio/pfa_opl.cpp", "pfa_opl_create, pfa_opl_clock, pfa_opl_divider")]
    public sealed class Ymf262 : IOplChip
    {
        readonly OplEngine _fm = new OplEngine(new OplRegisters(opl3: true));
        readonly int[] _output = new int[4];
        ushort _address;

        /// <summary>A chip in its power-on state, as pfa_opl_create makes one and resets it.</summary>
        public Ymf262()
        {
            Reset();
        }

        public OplKind Kind => OplKind.Opl3;

        /// <summary>Four times the Ad Lib's clock, 14318181 Hz (pfa_opl_clock).</summary>
        public uint Clock => 14318181u;

        /// <summary>288 clocks per sample: 49716 Hz (pfa_opl_divider; ymfm sample_rate with prescale 8 times 36 operators).</summary>
        public uint Divider => 288u;

        /// <summary>The engine's reset (ymf262::reset, pfa_opl_reset); the address latch keeps its value as in ymfm.</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ymf262::reset")]
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_opl.cpp", "pfa_opl_reset")]
        public void Reset()
        {
            _fm.Reset();
        }

        /// <summary>Address (through the high port when bit 8 is set, 0x100..0x1FF) then data, as pfa_opl_write does.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_opl.cpp", "pfa_opl_write")]
        public void Write(int register, int value)
        {
            if ((register & 0x100) != 0)
                WriteAddressHi(unchecked((byte)register));
            else
                WriteAddress(unchecked((byte)register));
            WriteData(unchecked((byte)value));
        }

        /// <summary>The next sample at 49716 Hz: output A halved to the left, output B halved to the right (pfa_opl_sample).</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_opl.cpp", "pfa_opl_sample")]
        public void Sample(out int left, out int right)
        {
            Generate();
            left = _output[0] / 2;
            right = _output[1] / 2;
        }

        /// <summary>Latches a register number of the first array (ymf262::write_address).</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ymf262::write_address")]
        void WriteAddress(byte data)
        {
            _address = data;
        }

        /// <summary>Writes to the latched register (ymf262::write_data).</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ymf262::write_data")]
        void WriteData(byte data)
        {
            _fm.Write(_address, data);
        }

        /// <summary>
        /// Latches a register number of the second array; until the NEW flag (register 0x105) is set, only 0x105 itself
        /// is reached there and every other number falls back to the first array (ymf262::write_address_hi).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ymf262::write_address_hi")]
        void WriteAddressHi(byte data)
        {
            _address = (ushort)(data | 0x100);
            if (_fm.Regs.NewFlag() == 0 && _address != 0x105)
                _address &= 0xff;
        }

        /// <summary>One sample: clock, the channels' sum on four outputs, each limited to 16 bits (ymf262::generate).</summary>
        [PortedFrom("ymfm", "src/ymfm_opl.cpp", "ymf262::generate")]
        void Generate()
        {
            uint all = _fm.Regs.AllChannels;
            _fm.Clock(all);
            for (int i = 0; i < _output.Length; i++)
                _output[i] = 0;
            _fm.Output(_output, 0, 32767, all);
            for (int i = 0; i < _output.Length; i++)
                _output[i] = OplMath.Clamp(_output[i], -32768, 32767);
        }
    }
}
