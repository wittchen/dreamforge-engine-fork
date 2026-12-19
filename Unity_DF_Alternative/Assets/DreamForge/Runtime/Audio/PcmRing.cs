// SPDX-License-Identifier: GPL-3.0-only
// The buffer between the main thread, which renders the sound, and Unity's audio thread, which plays it.
using System;
using System.Threading;
using DreamForge.Core;

namespace DreamForge.Audio
{
    /// <summary>
    /// A ring of stereo frames with one writer and one reader: the main thread renders the audio context's frames and
    /// writes them (<see cref="Write"/>), Unity's audio thread reads them in OnAudioFilterRead (<see cref="Read"/>). When
    /// the reader finds too few, it plays silence for the rest and counts the frames it missed (<see cref="Missed"/>).
    /// The counts are read and written as whole 64-bit values (Interlocked), so neither side needs a lock.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the hand-over to Unity's audio thread; revenloft-re's SDL program renders on SDL's audio thread under a lock (audio.c feed)")]
    public sealed class PcmRing
    {
        readonly float[] frames;     // left, right, left, right ...
        readonly int capacity;       // in frames
        long written, read, missed;

        /// <summary>A ring of <paramref name="capacityFrames"/> stereo frames.</summary>
        public PcmRing(int capacityFrames)
        {
            if (capacityFrames < 1) throw new ArgumentOutOfRangeException(nameof(capacityFrames));
            capacity = capacityFrames;
            frames = new float[2 * capacityFrames];
        }

        /// <summary>The frames the ring holds.</summary>
        public int Capacity => capacity;

        /// <summary>Frames written and not yet read.</summary>
        public int Buffered => (int)(Interlocked.Read(ref written) - Interlocked.Read(ref read));

        /// <summary>Frames the reader wanted and found no frame for, since the start.</summary>
        public long Missed => Interlocked.Read(ref missed);

        /// <summary>Frames the reader has taken since the start.</summary>
        public long Played => Interlocked.Read(ref read);

        /// <summary>
        /// Writes <paramref name="count"/> stereo frames of 16-bit samples from <paramref name="pcm"/> (left, right, from
        /// <paramref name="offset"/>) as floats of −1 to 1; as many as there is room for. Returns the frames written.
        /// </summary>
        public int Write(short[] pcm, int offset, int count)
        {
            long w = Interlocked.Read(ref written);
            int room = capacity - (int)(w - Interlocked.Read(ref read));
            int n = Math.Min(count, room);
            for (int k = 0; k < n; k++)
            {
                int at = (int)((w + k) % capacity) * 2;
                frames[at] = pcm[offset + 2 * k] / 32768f;
                frames[at + 1] = pcm[offset + 2 * k + 1] / 32768f;
            }
            Interlocked.Exchange(ref written, w + n);
            return n;
        }

        /// <summary>
        /// Fills Unity's interleaved buffer <paramref name="data"/> of <paramref name="channels"/> channels: the first two
        /// channels get left and right (one channel gets their mean), further channels nothing. Frames the ring doesn't
        /// hold play as silence and count as missed.
        /// </summary>
        public void Read(float[] data, int channels)
        {
            if (data == null || channels < 1) return;
            int want = data.Length / channels;
            long r = Interlocked.Read(ref read);
            int n = Math.Min(want, (int)(Interlocked.Read(ref written) - r));
            for (int k = 0; k < want; k++)
            {
                float l = 0, rt = 0;
                if (k < n)
                {
                    int at = (int)((r + k) % capacity) * 2;
                    l = frames[at];
                    rt = frames[at + 1];
                }
                int o = k * channels;
                if (channels == 1) data[o] = (l + rt) / 2;
                else
                {
                    data[o] = l;
                    data[o + 1] = rt;
                    for (int c = 2; c < channels; c++) data[o + c] = 0;
                }
            }
            Interlocked.Exchange(ref read, r + n);
            if (n < want) Interlocked.Add(ref missed, want - n);
        }
    }
}
