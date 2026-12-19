// SPDX-License-Identifier: GPL-3.0-only
// The audio engine's context: the 120 Hz service clock and the mixer, after revenloft-re's src/platform/audio/pfa.c.
using System;
using DreamForge.Core;

namespace DreamForge.Audio
{
    /// <summary>
    /// Renders signed 16-bit interleaved stereo frames at <see cref="Rate"/> from the music source and the digital channel
    /// (revenloft-re pfa.c, pfa_render). Per output frame: the service counter gains 120, and when it reaches the rate one
    /// driver service runs (<see cref="IMusicSource.Service"/>; at 44100 Hz alternately after 367 and 368 frames); the
    /// chip's samples are resampled linearly from its own rate; the digital channel adds its frame; the sum is saturated
    /// to 16 bits. All in integers, no filter and no weighting of FM against digital.
    /// </summary>
    public sealed class AudioContext
    {
        /// <summary>Driver services per second of output, AIL's time base.</summary>
        public const int ServicesPerSecond = 120;

        /// <summary>The lowest and highest output rate the context takes (pfa_create).</summary>
        public const int MinRate = 4000, MaxRate = 192000;

        /// <summary>A context at <paramref name="rate"/> frames per second; <paramref name="music"/> may be null (no music at all).</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the form of the audio context for the sessions that build against it; the stage's display area fills it in")]
        public AudioContext(int rate, IMusicSource music, IDigitalChannel digital) => throw new NotImplementedException();

        /// <summary>Output frames per second.</summary>
        public int Rate { get; }

        /// <summary>The music source, or null.</summary>
        public IMusicSource Music { get; }

        /// <summary>The digital channel.</summary>
        public IDigitalChannel Digital { get; }

        /// <summary>Driver services run so far (pfa_service_count).</summary>
        public uint Services { get; }

        /// <summary>Writes <paramref name="frames"/> stereo frames (left, right) to <paramref name="output"/> from <paramref name="offset"/>, advancing music and sample.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the form of the audio context for the sessions that build against it; the stage's display area fills it in")]
        public void Render(short[] output, int offset, int frames) => throw new NotImplementedException();
    }
}
