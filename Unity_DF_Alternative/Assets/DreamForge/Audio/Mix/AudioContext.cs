// SPDX-License-Identifier: GPL-3.0-only
// The audio engine's context: the 120 Hz service clock and the mixer, after revenloft-re's src/platform/audio/pfa.c.
using System;
using DreamForge.Core;

namespace DreamForge.Audio
{
    /// <summary>
    /// Renders signed 16-bit interleaved stereo frames at <see cref="Rate"/> from the music source and the digital channel
    /// (revenloft-re pfa.c, pfa_render). Per output frame: the service counter gains 120, and when it reaches the rate one
    /// driver service runs (<see cref="IMusicSource.Service"/>; at 44100 Hz alternately after 367 and 368 frames), so the
    /// music's clock follows the frames rendered; the chip's samples are resampled linearly from its own rate; the
    /// digital channel adds its frame; the sum is saturated to 16 bits. All in integers, no filter.
    /// </summary>
    public sealed class AudioContext
    {
        /// <summary>Driver services per second of output, AIL's time base.</summary>
        public const int ServicesPerSecond = 120;

        /// <summary>The lowest and highest output rate the context takes (pfa_create).</summary>
        public const int MinRate = 4000, MaxRate = 192000;

        readonly IOplChip chip;          // the music source's chip when the context was made (pfa.c: a->chip)
        readonly ulong chipSample;       // one chip sample in units of the resampling phase: divider x rate
        readonly uint chipClock;         // one output frame in the same units
        uint serviceCounter;
        ulong fmPos;
        int fmL0, fmR0, fmL1, fmR1;

        /// <summary>
        /// A context at <paramref name="rate"/> frames per second (<see cref="MinRate"/> to <see cref="MaxRate"/>);
        /// <paramref name="music"/> may be null (no music at all), its chip may be null (sequences run, nothing sounds);
        /// the chip it has now is the context's for good.
        /// The music source is set up already, so the chip's first two samples are read here, as pfa_create does after
        /// the driver's initialisation.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_create")]
        public AudioContext(int rate, IMusicSource music, IDigitalChannel digital)
        {
            if (rate < MinRate || rate > MaxRate) throw new ArgumentOutOfRangeException(nameof(rate), $"an output rate of {MinRate} to {MaxRate} Hz");
            Rate = rate;
            Music = music;
            Digital = digital ?? throw new ArgumentNullException(nameof(digital));
            chip = music?.Chip;
            if (chip != null)
            {
                chipSample = (ulong)chip.Divider * (ulong)rate;
                chipClock = chip.Clock;
                chip.Sample(out fmL0, out fmR0);
                chip.Sample(out fmL1, out fmR1);
            }
        }

        /// <summary>Output frames per second.</summary>
        public int Rate { get; }

        /// <summary>The music source, or null.</summary>
        public IMusicSource Music { get; }

        /// <summary>The digital channel.</summary>
        public IDigitalChannel Digital { get; }

        /// <summary>Driver services run so far (pfa_service_count).</summary>
        public uint Services { get; private set; }

        /// <summary>The music's level in percent before the sum, 100 as in the original; 0 to 400.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the level of music against effects, set on the command line for the owner's acceptance; the original had no weighting, the sound card's mixer set it (pfa.c)")]
        public int MusicPercent { get => musicPercent; set => musicPercent = Math.Max(0, Math.Min(400, value)); }
        int musicPercent = 100;

        /// <summary>The digital channel's level in percent before the sum, 100 as in the original; 0 to 400.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the level of effects and speech against music, set on the command line for the owner's acceptance; the original had no weighting, the sound card's mixer set it (pfa.c)")]
        public int DigitalPercent { get => digitalPercent; set => digitalPercent = Math.Max(0, Math.Min(400, value)); }
        int digitalPercent = 100;

        /// <summary>One driver service without producing samples (pfa_service): for tests and tools.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_service")]
        public void Service()
        {
            Services++;
            Music?.Service();
        }

        /// <summary>Writes <paramref name="frames"/> stereo frames (left, right) to <paramref name="output"/> from <paramref name="offset"/>, advancing music and sample.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa.c", "pfa_render, sat16")]
        public void Render(short[] output, int offset, int frames)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (frames < 0 || offset < 0 || offset > output.Length - 2 * frames) throw new ArgumentOutOfRangeException(nameof(frames));
            for (int k = 0; k < frames; k++)
            {
                int l = 0, r = 0;
                serviceCounter += ServicesPerSecond;
                if (serviceCounter >= (uint)Rate) { serviceCounter -= (uint)Rate; Service(); }
                if (chip != null && chipSample != 0)
                {
                    while (fmPos >= chipSample)
                    {
                        fmPos -= chipSample;
                        fmL0 = fmL1; fmR0 = fmR1;
                        chip.Sample(out fmL1, out fmR1);
                    }
                    long f = (long)fmPos;
                    l = fmL0 + (int)((long)(fmL1 - fmL0) * f / (long)chipSample);
                    r = fmR0 + (int)((long)(fmR1 - fmR0) * f / (long)chipSample);
                    fmPos += chipClock;
                }
                Digital.Frame(out int dl, out int dr);
                if (musicPercent != 100) { l = l * musicPercent / 100; r = r * musicPercent / 100; }
                if (digitalPercent != 100) { dl = dl * digitalPercent / 100; dr = dr * digitalPercent / 100; }
                output[offset + 2 * k] = Saturate(l + dl);
                output[offset + 2 * k + 1] = Saturate(r + dr);
            }
        }

        static short Saturate(int v) => (short)(v > 32767 ? 32767 : v < -32768 ? -32768 : v);
    }
}
