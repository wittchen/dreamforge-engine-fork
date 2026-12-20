// SPDX-License-Identifier: GPL-3.0-only
// The PC speaker's beep as a square wave, added to the frames the audio context renders.
using System;
using DreamForge.Core;

namespace DreamForge.Audio
{
    /// <summary>
    /// The PC speaker of the original's beep (revenloft-re src/engine/core/sys.c, sys_beep: pf_speaker_on(0x416) for 6
    /// ticks; Watcom's sound() takes Hertz): a square wave added to the frames of the audio context. The speaker was a
    /// device of its own beside the sound card, so it sounds whatever the switch "Sound" says. revenloft-re's SDL program
    /// has no speaker; the level here is the port's choice.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the PC speaker rebuilt as a square wave: revenloft-re's SDL program leaves it silent; its level (Level) is the port's choice")]
    public sealed class SquareTone
    {
        /// <summary>The beep's pitch in Hz (sys_beep: 0x416).</summary>
        public const int BeepHertz = 0x416;
        /// <summary>
        /// The beep's length in ticks of the game clock (sys_beep: clock_wait_ticks(6)); in the original up to 6, since the
        /// wait counts from the tick under way (or from the frame's mark), here always the full 6.
        /// </summary>
        public const int BeepTicks = 6;
        /// <summary>The wave's height either side of 0, a quarter of the 16-bit range.</summary>
        public const int Level = 8192;

        readonly int rate;
        int hertz;
        long framesLeft;
        long phase;          // in units of 1 / (2 x rate) of a cycle: the wave flips each time it passes the rate
        bool high;

        /// <summary>A tone for output at <paramref name="outputRate"/> frames per second.</summary>
        public SquareTone(int outputRate)
        {
            if (outputRate < AudioContext.MinRate || outputRate > AudioContext.MaxRate) throw new ArgumentOutOfRangeException(nameof(outputRate));
            rate = outputRate;
        }

        /// <summary>Whether the tone still sounds.</summary>
        public bool Sounding => framesLeft > 0;

        /// <summary>
        /// Starts the beep: <see cref="BeepHertz"/> for <see cref="BeepTicks"/> ticks of the 1193182 / 65536 Hz clock,
        /// from the start of a cycle; a beep that still sounds begins anew.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/core/sys.c", "sys_beep")]
        public void Beep() => Start(BeepHertz, (long)BeepTicks * 65536 * rate / 1193182);

        /// <summary>Starts a square wave of <paramref name="hz"/> Hz for <paramref name="frames"/> output frames.</summary>
        public void Start(int hz, long frames)
        {
            hertz = Math.Max(1, Math.Min(rate / 2, hz));
            framesLeft = Math.Max(0, frames);
            phase = 0;
            high = true;
        }

        /// <summary>Adds the tone to <paramref name="frames"/> stereo frames of <paramref name="buffer"/> from <paramref name="offset"/>, saturated to 16 bits.</summary>
        public void Mix(short[] buffer, int offset, int frames)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (frames < 0 || offset < 0 || offset > buffer.Length - 2 * frames) throw new ArgumentOutOfRangeException(nameof(frames));
            for (int k = 0; k < frames && framesLeft > 0; k++, framesLeft--)
            {
                int v = high ? Level : -Level;
                for (int side = 0; side < 2; side++)
                {
                    int i = offset + 2 * k + side;
                    int sum = buffer[i] + v;
                    buffer[i] = (short)(sum > 32767 ? 32767 : sum < -32768 ? -32768 : sum);
                }
                phase += 2L * hertz;
                while (phase >= rate) { phase -= rate; high = !high; }
            }
        }
    }
}
