// SPDX-License-Identifier: GPL-3.0-only
// The digital side of the audio engine, after revenloft-re's src/platform/audio/pfa.h ("digital: the VOC player").

namespace DreamForge.Audio
{
    /// <summary>The digital channel's state (revenloft-re pfa.h, PFA_DAC_*; AIL's digital_status).</summary>
    public enum DigitalStatus
    {
        /// <summary>Loaded and not started, or stopped.</summary>
        Stopped = 0,
        /// <summary>Paused (AIL's state; nothing in the game pauses a sample).</summary>
        Paused = 1,
        /// <summary>Playing.</summary>
        Playing = 2,
        /// <summary>The block chain has ended, or a marker asked for was not found.</summary>
        Done = 3,
    }

    /// <summary>
    /// The one digital channel the sound effects and the speech share (revenloft-re pfa_voc.c, after AIL's DMASOUND.ASM in
    /// its VOC mode): a Creative Voice File played block by block and resampled to the output rate. A new sample stops
    /// the one playing; the game does that before it loads one (revenloft-re sfx.c snd_sfx_play).
    /// </summary>
    public interface IDigitalChannel
    {
        /// <summary>
        /// Loads a Creative Voice File (<paramref name="count"/> bytes from <paramref name="offset"/>; the payload of a
        /// RES type 4 entry after its u32 length), from the first block or from marker <paramref name="block"/> (-1: the
        /// first). The bytes are referenced, not copied. True: ready (Stopped); false: the marker was not found (Done)
        /// (pfa_voc_load, AIL's play_VOC_file).
        /// </summary>
        bool Load(byte[] data, int offset, int count, int block);

        /// <summary>Starts the loaded sample; only from Stopped, at the start of the current block (pfa_voc_start).</summary>
        void Start();

        /// <summary>Stops the sample (pfa_voc_stop).</summary>
        void Stop();

        /// <summary>The channel's state (pfa_voc_status).</summary>
        DigitalStatus Status { get; }

        /// <summary>The next output frame, left and right, at the output rate the channel was made for (pfa_dac_frame); 0 when nothing plays.</summary>
        void Frame(out int left, out int right);
    }
}
