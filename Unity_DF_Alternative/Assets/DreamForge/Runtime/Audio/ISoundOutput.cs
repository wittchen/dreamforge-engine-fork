// SPDX-License-Identifier: GPL-3.0-only
// The presentation's sound output (docs/architecture.md, "Presentation"): SimulationHost hands it the simulation's sound
// commands (GameEventKind.PlaySample to SetMusicTempo, and Beep) in the order they were posted. What it plays them on is
// its own; without one the commands are only logged (SilentSoundOutput).

namespace DreamForge.Audio
{
    /// <summary>
    /// Plays the simulation's sound commands: one channel for samples (effects and voices share it, a new sample cuts
    /// the one that plays, as the original's), one song of music at a time, the PC speaker's beep. The values are those
    /// of DreamForge.Simulation.SoundCommand; the presentation decides nothing the game's rules decide.
    /// </summary>
    public interface ISoundOutput
    {
        /// <summary>GameEventKind.PlaySample: sample <paramref name="sample"/> of RES file <paramref name="file"/> (6 the effects, 10 the voices) at <paramref name="volume"/> (0 to 255), cutting the one that plays.</summary>
        void PlaySample(int sample, int file, int volume);
        /// <summary>GameEventKind.StopSample: the sample that plays stops; nothing when none does.</summary>
        void StopSample();
        /// <summary>GameEventKind.Beep: the PC speaker's short beep, whatever the sound option.</summary>
        void Beep();
        /// <summary>
        /// GameEventKind.PlayMusic: song <paramref name="song"/> of group <paramref name="group"/> (an entry of RES file 5)
        /// at <paramref name="volume"/> (0 to 100) and <paramref name="tempo"/> percent (-1, SoundCommand.KeepTempo: the
        /// song's own tempo) in place of the song that plays, faded in from silence over <paramref name="fade"/> ms (0: at
        /// once), from where it was halted when <paramref name="resume"/>. Each one makes the driver calls of revenloft-re's music.c
        /// in their order, the stop with the silent song 0 first; the music's state (which songs are still loaded, so may be
        /// resumed) is the simulation's.
        /// </summary>
        void PlayMusic(int group, int song, int fade, int volume, int tempo, bool resume);
        /// <summary>GameEventKind.FadeOutMusic: the song fades out to silence over <paramref name="fade"/> ms and plays on silently.</summary>
        void FadeOutMusic(int fade);
        /// <summary>GameEventKind.StopMusic: the song stops at once; its place is kept for a later PlayMusic that resumes it.</summary>
        void StopMusic();
        /// <summary>GameEventKind.SetMusicVolume: the song's volume, 0 to 100, at once, when the song plays at full sequence volume (100) as snd_music_set_volume checks it on the driver, or <paramref name="always"/>; else nothing.</summary>
        void SetMusicVolume(int volume, bool always);
        /// <summary>GameEventKind.SetMusicTempo: the song's tempo in percent, at once.</summary>
        void SetMusicTempo(int tempo);
    }

    /// <summary>The output that plays nothing: SimulationHost's own until the presentation gives it another; the commands are still logged.</summary>
    public sealed class SilentSoundOutput : ISoundOutput
    {
        public static readonly SilentSoundOutput Instance = new SilentSoundOutput();

        public void PlaySample(int sample, int file, int volume) { }
        public void StopSample() { }
        public void Beep() { }
        public void PlayMusic(int group, int song, int fade, int volume, int tempo, bool resume) { }
        public void FadeOutMusic(int fade) { }
        public void StopMusic() { }
        public void SetMusicVolume(int volume, bool always) { }
        public void SetMusicTempo(int tempo) { }
    }
}
