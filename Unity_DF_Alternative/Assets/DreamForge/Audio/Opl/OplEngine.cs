// SPDX-License-Identifier: GPL-3.0-only AND BSD-3-Clause
// The FM engine of the OPL core: clock, output, register writes.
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
    /// The FM engine of an OPL2 or OPL3: registers, channels and operators, one clock and one output per sample
    /// (ymfm_fm.h and ymfm_fm.ipp, fm_engine_base&lt;RegisterType&gt;, for opl2_registers and opl3_registers). Timers,
    /// status, busy flag and IRQ are left out: the audio engine's chip interface never reads the chip, and revenloft-re's
    /// quiet ymfm interface never runs a timer (revenloft-re src/platform/audio/pfa_opl.cpp), so they never touch the
    /// samples. A mode register write keeps its effect on the register array and the caches.
    /// </summary>
    [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_engine_base")]
    internal sealed class OplEngine
    {
        readonly OplRegisters _regs;
        readonly OplChannel[] _channel;
        readonly OplOperator[] _operator;
        readonly uint[] _map;
        uint _envCounter;
        uint _activeChannels;
        uint _modifiedChannels;
        uint _prepareCount;

        /// <summary>An engine on <paramref name="regs"/> with its channels and operators and the operators assigned (fm_engine_base constructor).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_engine_base::fm_engine_base")]
        internal OplEngine(OplRegisters regs)
        {
            _regs = regs;
            _activeChannels = regs.AllChannels;
            _modifiedChannels = regs.AllChannels;
            _channel = new OplChannel[regs.Channels];
            for (uint chnum = 0; chnum < regs.Channels; chnum++)
                _channel[chnum] = new OplChannel(regs, regs.ChannelOffset(chnum));
            _operator = new OplOperator[regs.Operators];
            for (uint opnum = 0; opnum < regs.Operators; opnum++)
                _operator[opnum] = new OplOperator(regs, regs.OperatorOffset(opnum));
            _map = new uint[regs.Channels];
            AssignOperators();
        }

        internal OplRegisters Regs => _regs;

        /// <summary>
        /// Clears the registers, writes 0 to the mode register and resets channels and operators; the envelope
        /// counter, the LFOs and the noise generator keep running (fm_engine_base::reset).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_engine_base::reset")]
        internal void Reset()
        {
            _regs.Reset();
            Write(OplRegisters.RegMode, 0);
            foreach (var chan in _channel)
                chan.Reset();
            foreach (var op in _operator)
                op.Reset();
        }

        /// <summary>
        /// One sample's clock: after register writes (or after 4096 clocks without one) re-prepares the channels, then the
        /// envelope counter, the LFOs and every channel in <paramref name="chanmask"/> step (fm_engine_base::clock).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_engine_base::clock")]
        internal uint Clock(uint chanmask)
        {
            if (_modifiedChannels != 0 || _prepareCount++ >= 4096)
            {
                if (_regs.DynamicOps)
                    AssignOperators();

                _activeChannels = 0;
                for (int chnum = 0; chnum < _channel.Length; chnum++)
                    if (Bitfield(chanmask, chnum) != 0)
                        if (_channel[chnum].Prepare())
                            _activeChannels |= 1u << chnum;

                _modifiedChannels = _prepareCount = 0;
            }

            // the OPL clocks its envelopes every sample (EG_CLOCK_DIVIDER 1)
            _envCounter = unchecked(_envCounter + 4);

            int lfoRawPm = _regs.ClockNoiseAndLfo();

            for (int chnum = 0; chnum < _channel.Length; chnum++)
                if (Bitfield(chanmask, chnum) != 0)
                    _channel[chnum].Clock(_envCounter, lfoRawPm);

            return _envCounter;
        }

        /// <summary>
        /// Adds the outputs of the active channels in <paramref name="chanmask"/> to <paramref name="output"/>, with the
        /// rhythm section on channels 6..8 when it is on (fm_engine_base::output).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_engine_base::output")]
        internal void Output(int[] output, int rshift, int clipmax, uint chanmask)
        {
            chanmask &= _activeChannels;

            if (_regs.RhythmEnable() != 0)
            {
                // the hi-hat and cymbal phases come from operators 13 and 17
                uint op13phase = _operator[13].Phase;
                uint op17phase = _operator[17].Phase;
                uint phaseSelect = (Bitfield(op13phase, 2) ^ Bitfield(op13phase, 7)) | Bitfield(op13phase, 3) | (Bitfield(op17phase, 5) ^ Bitfield(op17phase, 3));

                for (int chnum = 0; chnum < _channel.Length; chnum++)
                    if (Bitfield(chanmask, chnum) != 0)
                    {
                        if (chnum == 6)
                            _channel[chnum].OutputRhythmCh6(output, rshift, clipmax);
                        else if (chnum == 7)
                            _channel[chnum].OutputRhythmCh7(phaseSelect, output, rshift, clipmax);
                        else if (chnum == 8)
                            _channel[chnum].OutputRhythmCh8(phaseSelect, output, rshift, clipmax);
                        else if (_channel[chnum].Is4Op)
                            _channel[chnum].Output4Op(output, rshift, clipmax);
                        else
                            _channel[chnum].Output2Op(output, rshift, clipmax);
                    }
            }
            else
            {
                for (int chnum = 0; chnum < _channel.Length; chnum++)
                    if (Bitfield(chanmask, chnum) != 0)
                    {
                        if (_channel[chnum].Is4Op)
                            _channel[chnum].Output4Op(output, rshift, clipmax);
                        else
                            _channel[chnum].Output2Op(output, rshift, clipmax);
                    }
            }
        }

        /// <summary>
        /// A register write: the mode register goes to <see cref="ModeWrite"/>; any other marks all channels for a new
        /// prepare and passes key-on writes to the channels (fm_engine_base::write).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_engine_base::write")]
        internal void Write(uint regnum, byte data)
        {
            if (regnum == OplRegisters.RegMode)
            {
                ModeWrite(data);
                return;
            }

            _modifiedChannels = _regs.AllChannels;

            if (_regs.Write(regnum, data, out uint keyonChannel, out uint keyonOpmask))
            {
                if (keyonChannel < _channel.Length)
                {
                    _channel[keyonChannel].KeyOnOff(keyonOpmask, OplOperator.KeyOnNormal);
                }
                else if (_channel.Length >= 9 && keyonChannel == OplRegisters.RhythmChannel)
                {
                    _channel[6].KeyOnOff(Bitfield(keyonOpmask, 4) != 0 ? 3u : 0u, OplOperator.KeyOnRhythm);
                    _channel[7].KeyOnOff(Bitfield(keyonOpmask, 0) | (Bitfield(keyonOpmask, 3) << 1), OplOperator.KeyOnRhythm);
                    _channel[8].KeyOnOff(Bitfield(keyonOpmask, 2) | (Bitfield(keyonOpmask, 1) << 1), OplOperator.KeyOnRhythm);
                }
            }
        }

        /// <summary>
        /// The mode register (timer control): marks all channels for a new prepare and stores the value; the timer and
        /// IRQ handling that follows in ymfm is left out (see the class) (fm_engine_base::engine_mode_write).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_engine_base::engine_mode_write")]
        void ModeWrite(byte data)
        {
            _modifiedChannels = _regs.AllChannels;
            _regs.Write(OplRegisters.RegMode, data, out _, out _);
        }

        /// <summary>Gives each channel the operators the register map names (fm_engine_base::assign_operators).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_engine_base::assign_operators")]
        void AssignOperators()
        {
            _regs.OperatorMap(_map);
            for (int chnum = 0; chnum < _channel.Length; chnum++)
                for (int index = 0; index < 4; index++)
                {
                    uint opnum = Bitfield(_map[chnum], 8 * index, 8);
                    _channel[chnum].Assign(index, opnum == 0xff ? null : _operator[opnum]);
                }
        }
    }
}
