// SPDX-License-Identifier: GPL-3.0-only
// The one interface of the audio engine to an OPL chip, after revenloft-re's src/platform/audio/pfa_opl.h and pfa_opl.cpp.

namespace DreamForge.Audio
{
    /// <summary>Which chip an <see cref="IOplChip"/> is (revenloft-re pfa.h, PFA_MUSIC_OPL2 and PFA_MUSIC_OPL3).</summary>
    public enum OplKind
    {
        /// <summary>YM3812, the Ad Lib and Sound Blaster FM chip: 9 voices, mono (the game's drivers A32ADLIB, A32SBFM).</summary>
        Opl2 = 2,
        /// <summary>YMF262, the Sound Blaster Pro 2 FM chip: 18 voices, two outputs (the game's driver A32SP2FM).</summary>
        Opl3 = 3,
    }

    /// <summary>
    /// An emulated OPL2 or OPL3 chip as the FM driver model drives it (revenloft-re src/platform/audio/pfa_opl.cpp):
    /// a reset, a register write and one sample at the chip's own rate per call. No timers, no IRQ, no busy flag: the
    /// AIL driver model never reads the chip. Both chips make one sample per <see cref="Divider"/> clocks of
    /// <see cref="Clock"/>, 49716 Hz; the audio context resamples that to the output rate.
    /// </summary>
    public interface IOplChip
    {
        /// <summary>OPL2 or OPL3.</summary>
        OplKind Kind { get; }

        /// <summary>The input clock in Hz: 3579545 for the OPL2, 14318181 for the OPL3 (pfa_opl_clock).</summary>
        uint Clock { get; }

        /// <summary>Clocks per native sample: 72 for the OPL2, 288 for the OPL3 (pfa_opl_divider).</summary>
        uint Divider { get; }

        /// <summary>Puts the chip into its power-on state (pfa_opl_reset).</summary>
        void Reset();

        /// <summary>
        /// Writes <paramref name="value"/> (0..0xFF) to register <paramref name="register"/>: 0x000..0x0FF the first
        /// register array; on the OPL3 0x100..0x1FF the second one, reached through the chip's high address port
        /// (write_address_hi), on the OPL2 such a write is ignored (pfa_opl_write).
        /// </summary>
        void Write(int register, int value);

        /// <summary>
        /// The next sample at the chip's rate (pfa_opl_sample). OPL2: both sides the chip's one output. OPL3: channel A
        /// left, channel B right, each halved so the same notes are as loud as on the OPL2 (pfa_opl.h).
        /// </summary>
        void Sample(out int left, out int right);
    }
}
