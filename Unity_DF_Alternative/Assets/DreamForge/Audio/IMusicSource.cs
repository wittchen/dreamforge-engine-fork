// SPDX-License-Identifier: GPL-3.0-only
// The music side of the audio engine as the audio context and the game see it, after revenloft-re's
// src/platform/audio/pfa.h ("music: the XMIDI driver").

namespace DreamForge.Audio
{
    /// <summary>A sequence's state (revenloft-re pfa.h, PFA_SEQ_STOPPED, PFA_SEQ_PLAYING, PFA_SEQ_DONE; AIL's sequence_status).</summary>
    public enum SequenceStatus
    {
        /// <summary>Registered and not started, stopped, or not registered at all.</summary>
        Stopped = 0,
        /// <summary>Started and not yet at its end.</summary>
        Playing = 1,
        /// <summary>Played to its end-of-track event.</summary>
        Done = 2,
    }

    /// <summary>
    /// The XMIDI sequencer with the FM driver model behind it (revenloft-re pfa_seq.c and pfa_fm.c, after AIL's XMIDI.ASM
    /// and YAMAHA.INC). It is driven one 1/120 s service at a time by the audio context and sounds through
    /// <see cref="Chip"/>, whose samples the context resamples and mixes. Songs are counted inside the loaded group
    /// (a RES5 entry: up to eight "FORM XMID"); the song number takes the place of AIL's sequence handle, as the game
    /// registers song k of a group as one sequence. Percentages and milliseconds as in AIL. Timbres missing for a song
    /// come from the implementation's timbre library (SAMPLE.AD), as revenloft-re music.c requests and installs them
    /// after each registration.
    /// </summary>
    public interface IMusicSource
    {
        /// <summary>The chip the FM model writes to; null when no music device is set: sequences run, nothing sounds (PFA_MUSIC_NONE).</summary>
        IOplChip Chip { get; }

        /// <summary>One 120 Hz driver service, what AIL's timer interrupt called: tempo, events, note queue, loops, fades (pfa_service).</summary>
        void Service();

        /// <summary>
        /// Registers every song of an XMIDI group (<paramref name="count"/> bytes from <paramref name="offset"/>; the
        /// payload of a RES type 3 entry after its u32 length) and installs the timbres they need. The bytes are
        /// referenced, not copied, as AIL does. Releases the group loaded before. Returns the number of songs, -1 when
        /// the bytes are no XMIDI (pfa_seq_register, pfa_timbre_request, pfa_timbre_install).
        /// </summary>
        int LoadGroup(byte[] data, int offset, int count);

        /// <summary>Stops and releases every song of the loaded group (pfa_seq_release).</summary>
        void ReleaseGroup();

        /// <summary>Starts <paramref name="song"/> from its beginning (pfa_seq_start).</summary>
        void Start(int song);

        /// <summary>Stops <paramref name="song"/>: its notes off, the controls it owned given back (pfa_seq_stop).</summary>
        void Stop(int song);

        /// <summary>Resumes <paramref name="song"/> after a stop, its controls asserted again (pfa_seq_resume).</summary>
        void Resume(int song);

        /// <summary>The state of <paramref name="song"/>; a song not loaded is Stopped (pfa_seq_status).</summary>
        SequenceStatus Status(int song);

        /// <summary>The volume of <paramref name="song"/> in percent as it stands now, during a fade its current step (pfa_seq_volume).</summary>
        int Volume(int song);

        /// <summary>The tempo of <paramref name="song"/> in percent as it stands now (pfa_seq_tempo).</summary>
        int Tempo(int song);

        /// <summary>Sets the volume of <paramref name="song"/> to <paramref name="percent"/>: at once when <paramref name="ms"/> is 0, else as a ramp over about that many milliseconds (pfa_seq_set_volume).</summary>
        void SetVolume(int song, int percent, int ms);

        /// <summary>Sets the tempo of <paramref name="song"/> to <paramref name="percent"/>: at once when <paramref name="ms"/> is 0, else as a ramp (pfa_seq_set_tempo).</summary>
        void SetTempo(int song, int percent, int ms);
    }
}
