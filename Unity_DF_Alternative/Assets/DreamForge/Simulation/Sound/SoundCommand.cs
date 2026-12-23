// SPDX-License-Identifier: GPL-3.0-only
// What a sound event tells the presentation (docs/architecture.md, "Simulation and Presentation"): the sample or the
// music and the values revenloft-re's sound modules hand to the sound library (src/engine/audio/sfx.c, music.c; the
// library's calls in include/pf_audio.h). The simulation decides what plays; the presentation only plays it.

namespace DreamForge.Simulation
{
    /// <summary>
    /// The values of a sound event (<see cref="GameEventKind.PlaySample"/> to <see cref="GameEventKind.SetMusicTempo"/>,
    /// <see cref="GameEvent.Sound"/>); which of them count depends on the event's kind, as each field says. Made by the
    /// <c>For…</c> methods; the fields a kind does not use are 0.
    /// </summary>
    public readonly struct SoundCommand
    {
        /// <summary><see cref="GameEventKind.PlaySample"/>: the sample's entry in its RES file.</summary>
        public int Sample { get; }
        /// <summary>
        /// <see cref="GameEventKind.PlaySample"/>: the RES file the sample is in, <see cref="SoundQueue.EffectsFile"/> (6,
        /// the effects) or <see cref="SoundQueue.VoicesFile"/> (10, the voices; snd_play_voice).
        /// </summary>
        public int File { get; }
        /// <summary>
        /// <see cref="GameEventKind.PlaySample"/>: 0 to 255, 255 full (<see cref="SoundQueue.FullVolume"/>; B087, SoundQueue.Flush);
        /// <see cref="GameEventKind.PlayMusic"/> and <see cref="GameEventKind.SetMusicVolume"/>: the music's volume, 0 to 100.
        /// </summary>
        public int Volume { get; }
        /// <summary><see cref="GameEventKind.PlayMusic"/>: the song group, an entry of the music's RES file (5).</summary>
        public int Group { get; }
        /// <summary>
        /// <see cref="GameEventKind.PlayMusic"/>: the song in the group: 0 the silent song, 1 a level's or a scene's music,
        /// 2 the music when an enemy is near, n + 1 a film's song n (revenloft-re music.c:678, src/app/code2/main.c:77-88,
        /// src/game/level/load.c:285, src/engine/cine/player.c:217).
        /// </summary>
        public int Song { get; }
        /// <summary>
        /// <see cref="GameEventKind.PlayMusic"/>: the time over which the song fades in from silence, 0 for at once;
        /// <see cref="GameEventKind.FadeOutMusic"/>: the time over which the song fades out to silence. In milliseconds
        /// (revenloft-re include/pf_audio.h); the original's usual value is 2500 (MUSIC_FADE_TIME).
        /// </summary>
        public int Fade { get; }
        /// <summary>
        /// <see cref="GameEventKind.PlayMusic"/> and <see cref="GameEventKind.SetMusicTempo"/>: the tempo in percent, 100 as
        /// composed; for <see cref="GameEventKind.PlayMusic"/> <see cref="KeepTempo"/> leaves the song's own tempo, as
        /// snd_music_switch does when it resumes a song with a fade (music.c:597-608: no tempo call).
        /// </summary>
        public int Tempo { get; }

        /// <summary><see cref="Tempo"/> of a <see cref="GameEventKind.PlayMusic"/> that leaves the song's tempo as it was when it was halted.</summary>
        public const int KeepTempo = -1;
        /// <summary>
        /// <see cref="GameEventKind.PlayMusic"/>: the song goes on from where it was halted (snd_music_switch to a song
        /// still loaded: resume_sequence) instead of from its start.
        /// </summary>
        public bool Resume { get; }
        /// <summary><see cref="GameEventKind.SetMusicVolume"/>: the song takes the volume whatever it plays at (<see cref="MusicState.VolumeHolds"/>), not only at the driver's full volume.</summary>
        public bool Always { get; }

        SoundCommand(int sample, int file, int volume, int group, int song, int fade, int tempo, bool resume, bool always = false)
        {
            Sample = sample;
            File = file;
            Volume = volume;
            Group = group;
            Song = song;
            Fade = fade;
            Tempo = tempo;
            Resume = resume;
            Always = always;
        }

        /// <summary>For <see cref="GameEventKind.PlaySample"/>: sample <paramref name="sample"/> of RES file <paramref name="file"/> at <paramref name="volume"/> (0 to 255).</summary>
        public static SoundCommand ForSample(int sample, int file, int volume) => new SoundCommand(sample, file, volume, 0, 0, 0, 0, false);

        /// <summary>
        /// For <see cref="GameEventKind.PlayMusic"/>: song <paramref name="song"/> of group <paramref name="group"/> at
        /// <paramref name="volume"/> (0 to 100) and <paramref name="tempo"/> percent (<see cref="KeepTempo"/>: the song's own), faded in over <paramref name="fade"/>
        /// milliseconds (0: at once), from where it was halted when <paramref name="resume"/>.
        /// </summary>
        public static SoundCommand ForMusic(int group, int song, int fade, int volume, int tempo, bool resume = false) =>
            new SoundCommand(0, 0, volume, group, song, fade, tempo, resume);

        /// <summary>For <see cref="GameEventKind.FadeOutMusic"/>: the song fades out over <paramref name="fade"/> milliseconds.</summary>
        public static SoundCommand ForFade(int fade) => new SoundCommand(0, 0, 0, 0, 0, fade, 0, false);

        /// <summary>For <see cref="GameEventKind.SetMusicVolume"/>: the music's volume <paramref name="volume"/> (0 to 100), <paramref name="always"/> or only for a song at the driver's full volume.</summary>
        public static SoundCommand ForVolume(int volume, bool always = false) => new SoundCommand(0, 0, volume, 0, 0, 0, 0, false, always);

        /// <summary>For <see cref="GameEventKind.SetMusicTempo"/>: the music's tempo <paramref name="tempo"/> percent.</summary>
        public static SoundCommand ForTempo(int tempo) => new SoundCommand(0, 0, 0, 0, 0, 0, tempo, false);

        /// <summary>The event in words for a log: what <paramref name="kind"/> asks of the presentation with these values.</summary>
        public string Describe(GameEventKind kind)
        {
            switch (kind)
            {
                case GameEventKind.PlaySample: return $"sample {Sample} of RES{File} at volume {Volume}";
                case GameEventKind.StopSample: return "the sample stops";
                case GameEventKind.PlayMusic:
                    return $"music group {Group} song {Song}{(Resume ? " resumed" : "")} at volume {Volume}, {(Tempo == KeepTempo ? "its tempo kept" : $"tempo {Tempo}")}" +
                           (Fade != 0 ? $", faded in over {Fade} ms" : "");
                case GameEventKind.FadeOutMusic: return $"the music fades out over {Fade} ms";
                case GameEventKind.StopMusic: return "the music stops";
                case GameEventKind.SetMusicVolume: return $"music volume {Volume}";
                case GameEventKind.SetMusicTempo: return $"music tempo {Tempo}";
                case GameEventKind.Beep: return "the beep";
                default: return kind.ToString();
            }
        }
    }
}
