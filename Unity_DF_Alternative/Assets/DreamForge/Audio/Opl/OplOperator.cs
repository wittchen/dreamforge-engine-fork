// SPDX-License-Identifier: GPL-3.0-only AND BSD-3-Clause
// One FM operator of the OPL core: phase, envelope, waveform.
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
    /// One FM operator of the OPL: phase accumulator, envelope generator and the sine lookup (ymfm_fm.h and
    /// ymfm_fm.ipp, fm_operator&lt;RegisterType&gt;, for the OPL register types). The OPL has no SSG-EG, no "depress"
    /// and no reverb state; those branches of ymfm are constant false here and left out.
    /// </summary>
    [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator")]
    internal sealed class OplOperator
    {
        // The attenuation above which the operator is silent (EG_QUIET).
        const uint EgQuiet = 0x380;

        // Bits of the live key-on state (keyon_type): direct, rhythm, CSM.
        internal const int KeyOnNormal = 0;
        internal const int KeyOnRhythm = 1;
        internal const int KeyOnCsm = 2;

        readonly OplRegisters _regs;
        readonly OplOperatorCache _cache = new OplOperatorCache();
        uint _choffs;
        readonly uint _opoffs;
        uint _phase;
        ushort _envAttenuation;
        int _envState;
        byte _keyState;
        byte _keyOnLive;

        /// <summary>An operator at register offset <paramref name="opoffs"/>, released and silent (fm_operator constructor).</summary>
        internal OplOperator(OplRegisters regs, uint opoffs)
        {
            _regs = regs;
            _opoffs = opoffs;
            _envAttenuation = 0x3ff;
            _envState = OplEnvelope.Release;
        }

        internal uint OpOffs => _opoffs;
        internal uint ChOffs { get => _choffs; set => _choffs = value; }

        /// <summary>The phase's top bits, 10 bits of a sine period plus the turns above (phase).</summary>
        internal uint Phase => _phase >> 10;

        /// <summary>Back to released and silent at phase 0 (fm_operator::reset).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::reset")]
        internal void Reset()
        {
            _phase = 0;
            _envAttenuation = 0x3ff;
            _envState = OplEnvelope.Release;
            _keyState = 0;
            _keyOnLive = 0;
        }

        /// <summary>
        /// Refreshes the cache from the registers and applies a changed key state; true while the operator can still
        /// be heard (fm_operator::prepare).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::prepare")]
        internal bool Prepare()
        {
            _regs.CacheOperatorData(_choffs, _opoffs, _cache);
            ClockKeystate(_keyOnLive != 0 ? 1u : 0u);
            _keyOnLive &= unchecked((byte)~(1 << KeyOnCsm));
            return _envState != OplEnvelope.Release || _envAttenuation < EgQuiet;
        }

        /// <summary>One sample: the envelope when its counter's low two bits are 0, then the phase (fm_operator::clock).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::clock")]
        internal void Clock(uint envCounter, int lfoRawPm)
        {
            if (Bitfield(envCounter, 0, 2) == 0)
                ClockEnvelope(envCounter >> 2);
            ClockPhase(lfoRawPm);
        }

        /// <summary>
        /// The operator's signed 14-bit output (13-bit magnitude) at <paramref name="phase"/>: waveform attenuation plus envelope, turned
        /// into a volume; 0 when the envelope is quiet (fm_operator::compute_volume).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::compute_volume")]
        internal int ComputeVolume(uint phase, uint amOffset)
        {
            if (_envAttenuation > EgQuiet)
                return 0;
            uint sinAttenuation = _cache.Waveform[phase & (OplRegisters.WaveformLength - 1)];
            uint envAttenuation = EnvelopeAttenuation(amOffset) << 2;
            int result = (int)AttenuationToVolume((sinAttenuation & 0x7fff) + envAttenuation);
            return Bitfield(sinAttenuation, 15) != 0 ? -result : result;
        }

        /// <summary>Sets or clears one source of key-on (fm_operator::keyonoff); it takes effect at the next prepare.</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::keyonoff")]
        internal void KeyOnOff(uint on, int type)
        {
            _keyOnLive = (byte)((_keyOnLive & ~(1 << type)) | (int)(Bitfield(on, 0) << type));
        }

        /// <summary>Starts the attack: phase back to 0, and at rate 62 or more full volume at once (fm_operator::start_attack).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::start_attack")]
        void StartAttack(bool isRestart = false)
        {
            if (_envState == OplEnvelope.Attack)
                return;
            _envState = OplEnvelope.Attack;
            if (!isRestart)
                _phase = 0;
            if (_cache.EgRate[OplEnvelope.Attack] >= 62)
                _envAttenuation = 0;
        }

        /// <summary>Starts the release unless already there (fm_operator::start_release).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::start_release")]
        void StartRelease()
        {
            if (_envState >= OplEnvelope.Release)
                return;
            _envState = OplEnvelope.Release;
        }

        /// <summary>Attack on a rising key, release on a falling one (fm_operator::clock_keystate).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::clock_keystate")]
        void ClockKeystate(uint keystate)
        {
            if ((keystate ^ _keyState) != 0)
            {
                _keyState = (byte)keystate;
                if (keystate != 0)
                    StartAttack();
                else
                    StartRelease();
            }
        }

        /// <summary>
        /// One envelope step: attack to decay at 0, decay to sustain at the sustain level, then the rate's increment at
        /// the moments the global counter allows (fm_operator::clock_envelope).
        /// </summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::clock_envelope")]
        void ClockEnvelope(uint envCounter)
        {
            if (_envState == OplEnvelope.Attack && _envAttenuation == 0)
                _envState = OplEnvelope.Decay;

            if (_envState == OplEnvelope.Decay && _envAttenuation >= _cache.EgSustain)
                _envState = OplEnvelope.Sustain;

            uint rate = _cache.EgRate[_envState];
            int rateShift = (int)(rate >> 2);
            envCounter <<= rateShift;

            if (Bitfield(envCounter, 0, 11) != 0)
                return;

            uint relevantBits = Bitfield(envCounter, rateShift <= 11 ? 11 : rateShift, 3);
            uint increment = AttenuationIncrement(rate, relevantBits);

            if (_envState == OplEnvelope.Attack)
            {
                // attack falls exponentially: C++ takes ~attenuation as an int and multiplies it as unsigned
                if (rate < 62)
                    _envAttenuation = unchecked((ushort)(_envAttenuation + (((uint)~(int)_envAttenuation * increment) >> 4)));
            }
            else
            {
                _envAttenuation = (ushort)(_envAttenuation + increment);
                if (_envAttenuation >= 0x400)
                    _envAttenuation = 0x3ff;
            }
        }

        /// <summary>Advances the phase by the cached step, or the step with vibrato (fm_operator::clock_phase).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::clock_phase")]
        void ClockPhase(int lfoRawPm)
        {
            uint phaseStep = _cache.PhaseStep;
            if (phaseStep == OplOperatorCache.PhaseStepDynamic)
                phaseStep = _regs.ComputePhaseStep(_choffs, _opoffs, _cache, lfoRawPm);
            _phase = unchecked(_phase + phaseStep);
        }

        /// <summary>The envelope's attenuation plus tremolo and total level, at most 0x3ff (fm_operator::envelope_attenuation).</summary>
        [PortedFrom("ymfm", "src/ymfm_fm.ipp", "fm_operator::envelope_attenuation")]
        uint EnvelopeAttenuation(uint amOffset)
        {
            uint result = _envAttenuation;
            if (_regs.OpLfoAmEnable(_opoffs) != 0)
                result += amOffset;
            result += _cache.TotalLevel;
            return System.Math.Min(result, 0x3ffu);
        }
    }
}
