// SPDX-License-Identifier: GPL-3.0-only
// The music module of the game (revenloft-re src/engine/audio/music.c, music_data.c): which song group is loaded, which
// song plays, the music's volume and tempo, the switch "Music", and the driver's volume of the playing song with its
// fades. The simulation keeps all of it, since the game's rules read it every frame (the ambience, a level's entry, the
// conversations, documents and films that remember and bring back the music) and wait for its fades; what plays becomes
// a sound command (GameEventKind.PlayMusic to SetMusicTempo), which the presentation plays on its music output.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>The music's state (revenloft-re music_data.c), with the driver's volume of the playing song as the simulation measures it.</summary>
    public sealed class MusicState
    {
        /// <summary>The song slots of a group (SND_SONG_SLOTS).</summary>
        public const int Songs = 8;
        /// <summary>No group, no song (-1).</summary>
        public const int None = -1;
        /// <summary>The original's fade time of a music change, in milliseconds (MUSIC_FADE_TIME, 0x9c4).</summary>
        public const int OriginalFadeTime = 0x9c4;
        /// <summary>The music's start values (music_data.c: 0x64 each).</summary>
        public const int StartVolume = 100, StartTempo = 100;

        /// <summary>g_snd_music_enabled: songs start only while it is on. The option byte in GAME.OPT is <see cref="GameOptions.Music"/>.</summary>
        public bool Enabled = true;
        /// <summary>g_snd_cur_group: the song group (an entry of RES5) loaded last, <see cref="None"/> before the first; switching the music off keeps it.</summary>
        public int Group = None;
        /// <summary>g_snd_cur_song: the song of <see cref="Group"/> that plays, <see cref="None"/> when none.</summary>
        public int Song = None;
        /// <summary>g_snd_music_volume (0 to 100) and g_snd_music_tempo (percent): what the next song starts with.</summary>
        public int Volume = StartVolume, Tempo = StartTempo;
        /// <summary>
        /// The player's own setting of the music's volume, 0 to 100, on top of <see cref="Volume"/> (the options' slider of
        /// Menzoberranzan; S has none and stays at 100).
        /// </summary>
        public int PlayerVolume = 100;
        /// <summary>What the driver gets: <see cref="PlayerVolume"/> percent of <see cref="Volume"/>, rounded.</summary>
        [PortedFrom("menzo-code2", "0x00040ad8, 0x00040bd4, 0x00041168")]
        public int DriverVolume => (Volume * PlayerVolume + 50) / 100;
        /// <summary>
        /// Every song plays at <see cref="DriverVolume"/> from its start, and a change always reaches it (Menzoberranzan, which
        /// sets the volume again after each start); false: as S, whose songs start at the driver's full volume.
        /// </summary>
        public bool VolumeHolds;
        /// <summary>g_snd_song_loaded: the songs of the group registered with the driver since the group was loaded or the music last played anew (snd_music_release_all).</summary>
        public readonly bool[] Loaded = new bool[Songs];
        /// <summary>g_snd_song_handle[k] != -1: the slots that got a driver handle since the program started; a released song keeps its handle.</summary>
        public readonly bool[] Registered = new bool[Songs];
        /// <summary>
        /// Whether <see cref="Song"/> really runs in the driver: false when it was set without a sequence behind it (a slot without
        /// a handle); a song that does not run is only forgotten by a fade.
        /// </summary>
        public bool Playing;

        /// <summary>
        /// The driver's volume of the playing song (pf_audio_sequence_volume) as a ramp on the clock: from <see cref="RampFrom"/>
        /// at tick <see cref="RampStart"/> to <see cref="RampTo"/> after <see cref="RampTicks"/> ticks (MusicPlayer.SequenceVolume).
        /// </summary>
        public int RampFrom, RampTo, RampTicks;
        public uint RampStart;

        /// <summary>
        /// The fade time every change of the original's takes (<see cref="OriginalFadeTime"/>), in milliseconds; the start option
        /// -music-fade sets another (WorldRules.MusicFade), and the waits for the fades follow it.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the fade's time is a start option for the acceptance (Thomas, 20.12.2026: the waits for the fades as the original's, their time settable)")]
        public int FadeTime = OriginalFadeTime;

        /// <summary>
        /// How long song k of group g plays, in the driver's intervals (1/120 s) at tempo 100 (XmidiFile.Intervals), or -1 when
        /// it loops or its data cannot be read; null: no data, every song counts as looping. Set by GameWorld.Create.
        /// </summary>
        public System.Func<int, int, int> SongIntervals;
        /// <summary>
        /// The BIOS tick (<see cref="ClockState.BootTicks"/>, which a load does not set back) at which the playing song started,
        /// and how many clock ticks it plays until it has surely ended by itself; -1: it plays until it is stopped.
        /// </summary>
        public uint SongStart;
        public int SongLength = -1;
    }

    public static class MusicPlayer
    {
        /// <summary>The song that plays a level's or a scene's music (snd_music_play_fade(…, 1, …)).</summary>
        public const int LevelSong = 1;
        /// <summary>The song of a level's group while a hostile figure is near (snd_update_ambient).</summary>
        public const int NearSong = 2;
        /// <summary>The silent song snd_music_stop runs to quieten the driver.</summary>
        public const int SilentSong = 0;
        /// <summary>The driver's volume of a sequence just started: its start rewinds it to 100 (revenloft-re pfa_seq.c, rewind_seq, DEF_SYNTH_VOL).</summary>
        public const int StartedVolume = 100;

        /// <summary>
        /// The driver's volume of the playing song now (pf_audio_sequence_volume): the ramp's end once its time has passed (or the
        /// clock was set back, as by a load), else the share of the way by the ticks passed, rounded toward the start.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the driver's volume is measured on the simulation's clock, as a straight ramp over the fade's time, so the waits for a fade do not depend on the presentation; " +
                                               "the original's driver moved the volume one step at a time in its timer interrupt (pfa_seq.c), reaching the end after the same time")]
        public static int SequenceVolume(GameState g)
        {
            var m = g.Music;
            uint passed = unchecked(g.Clock.Ticks - m.RampStart);
            if (m.RampTicks <= 0 || passed >= (uint)m.RampTicks) return m.RampTo;
            return m.RampFrom + (m.RampTo - m.RampFrom) * (int)passed / m.RampTicks;
        }

        /// <summary>
        /// The clock ticks until the driver's fade of <paramref name="ms"/> milliseconds over <paramref name="delta"/> volume steps
        /// has surely ended: the driver takes a step each 10 · ms / delta units of 100 µs and counts 83 units a service (1/120 s),
        /// so the last step comes after ceil(delta · period / 83) services; one service more for the first one's phase, rounded up to
        /// whole ticks. A wait that long never ends before the presentation's fade (2500 ms over 100 steps: 46 ticks).
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "set_ramp")]
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_seq.c", "ramp")]
        public static int FadeTicks(int ms, int delta = 100)
        {
            if (ms <= 0 || delta == 0) return 0;
            if (delta < 0) delta = -delta;
            long period = 10L * ms / delta;
            if (period == 0) period = 1;
            long services = (delta * period + 82) / 83;
            return ServiceTicks(services + 1);
        }

        // The clock ticks (18.2 a second) by which the driver's services (120 a second) have surely run, rounded up.
        static int ServiceTicks(long services) => (int)System.Math.Ceiling(services * 1193182.0 / (120 * 65536.0));

        // A song just started from its beginning (pfa_seq.c rewind_seq sets its tempo to 100): when it ends by itself. The
        // driver runs its first events at the first service and its end of track one service after its last interval; one
        // service more for the phase of the first.
        static void MeasureSong(GameState g, int k)
        {
            var m = g.Music;
            int intervals = m.SongIntervals?.Invoke(m.Group, k) ?? -1;
            m.SongStart = g.Clock.BootTicks;
            m.SongLength = intervals < 0 ? -1 : ServiceTicks(intervals + 2L);
        }

        /// <summary>
        /// Whether the playing song has played to its end by itself (the driver's status DONE, pfa_seq.c end_sequence): five of
        /// S's songs have no loop (the groups 16, 17, 25, 30 and 44, song 1 each).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the simulation plays no sequence: it counts the song's length ahead from its events (XmidiFile.Intervals) and measures it on the BIOS ticks, which run on through a load as the original's driver ran on its timer; " +
                                               "a change of tempo while a song that ends plays is not followed (in S only the levels' looping songs get the ambience's tempo, a conversation sets 100 before its song)")]
        public static bool SongEnded(GameState g)
        {
            var m = g.Music;
            if (!m.Playing || m.SongLength < 0) return false;
            uint passed = (g.Clock.BootTicks + ClockState.BootTicksPerDay - m.SongStart) % ClockState.BootTicksPerDay;
            return passed >= (uint)m.SongLength;
        }

        // pf_audio_set_sequence_volume(drv, handle, volume, ms) on the playing song: the ramp from its volume now.
        static void Ramp(GameState g, int volume, int ms)
        {
            var m = g.Music;
            m.RampFrom = ms > 0 ? SequenceVolume(g) : volume;
            m.RampTo = volume;
            m.RampStart = g.Clock.Ticks;
            m.RampTicks = FadeTicks(ms, volume - m.RampFrom);
        }

        /// <summary>
        /// Registers song <paramref name="k"/> of the loaded group with the driver, once: it counts as loaded and gets its handle.
        /// Nothing without a group (an empty sequence buffer registers nothing).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_load_song")]
        [NotOriginal(NotOriginalKind.Inferred, "every song slot S names is in its group (M's groups 0x12 and 0x14 have no song 2, and their levels no enemies) and every timbre it asks for is in SAMPLE.AD (the bank holds all of S's, docs/formats/sound.md, XMIDI); " +
                                               "loading the group and its timbres is the presentation's")]
        static void LoadSong(GameState g, int k)
        {
            var m = g.Music;
            if (k < 0 || k >= MusicState.Songs || m.Loaded[k] || m.Group == MusicState.None) return;
            m.Registered[k] = true;
            m.Loaded[k] = true;
        }

        /// <summary>Every loaded song is released and counts as not loaded; the handles stay (none plays here: the callers stopped the music before).</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_release_all")]
        static void ReleaseAll(GameState g)
        {
            var m = g.Music;
            for (int k = 0; k < MusicState.Songs; k++) m.Loaded[k] = false;
        }

        /// <summary>
        /// Starts song <paramref name="k"/> of the loaded group, unless the music is off or the song already plays; the song that
        /// plays is stopped first (<see cref="Stop"/>). The music's volume and tempo are sent, but the driver's start rewinds the
        /// sequence to volume and tempo 100, so the song plays at the driver's full volume (and a later <see cref="SetVolume"/>
        /// reaches it), as in the original; where <see cref="MusicState.VolumeHolds"/> the volume is sent again after the start.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_start")]
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_volume_scaled")]
        [NotOriginal(NotOriginalKind.Addition, "the music always counts as running (g_snd_music_ready) and its device as an FM card: the volume goes unscaled (snd_music_volume_scaled scales only for device 3, Thomas, 20.12.2026: FM as with AdLib)")]
        public static void Start(GameState g, int k)
        {
            var m = g.Music;
            if (!m.Enabled || k == m.Song) return;
            Stop(g);
            LoadSong(g, k);
            m.Song = k;
            m.Playing = false;
            if (!HasHandle(m, k)) return;
            m.Playing = true;
            MeasureSong(g, k);
            Ramp(g, StartedVolume, 0);         // set_sequence_volume(v), set_sequence_tempo(t), start_sequence: the start sets 100 (pfa_seq.c rewind_seq)
            g.Events.Post(GameEventKind.PlayMusic, SoundCommand.ForMusic(m.Group, k, 0, m.DriverVolume, m.Tempo));
            if (m.VolumeHolds) SendVolume(g);
        }

        /// <summary>The playing song takes the music's volume at once, whatever it plays at; a fade ends.</summary>
        [PortedFrom("menzo-code2", "0x000412bc")]
        public static void SendVolume(GameState g)
        {
            var m = g.Music;
            if (m.Song == MusicState.None || !m.Playing) return;
            Ramp(g, m.DriverVolume, 0);
            g.Events.Post(GameEventKind.SetMusicVolume, SoundCommand.ForVolume(m.DriverVolume, always: true));
        }

        /// <summary>Sets the player's own setting of the music's volume (0 to 100); the playing song takes it at once.</summary>
        [PortedFrom("menzo-code2", "0x00041210")]
        public static void SetPlayerVolume(GameState g, int volume)
        {
            if (g.Music.PlayerVolume == volume) return;
            g.Music.PlayerVolume = volume;
            SendVolume(g);
        }

        /// <summary>
        /// Starts song <paramref name="k"/> silently and fades it in to the music's volume over <paramref name="ms"/> milliseconds,
        /// unless the music is off or the song already plays; the song that plays is stopped first.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_start_fade_in")]
        public static void StartFadeIn(GameState g, int k, int ms)
        {
            var m = g.Music;
            if (!m.Enabled || k == m.Song) return;
            Stop(g);
            LoadSong(g, k);
            m.Song = k;
            m.Playing = false;
            if (!HasHandle(m, k)) return;
            m.Playing = true;
            MeasureSong(g, k);
            Ramp(g, 0, 0);
            Ramp(g, m.DriverVolume, ms);
            g.Events.Post(GameEventKind.PlayMusic, SoundCommand.ForMusic(m.Group, k, ms, m.DriverVolume, m.Tempo));
            // Without a fade (the start option -music-fade 0) the command reads as a plain start, which rewinds to 100; the
            // original then set the volume at once (set_sequence_volume(v, 0)), and the presentation takes it at 100.
            if (ms <= 0 && m.DriverVolume != StartedVolume) g.Events.Post(GameEventKind.SetMusicVolume, SoundCommand.ForVolume(m.DriverVolume));
        }

        /// <summary>
        /// Switches to song <paramref name="k"/>: the song that plays is stopped; a song still loaded goes on from where it was
        /// halted at the music's volume (with its tempo set again), or from silence fading in over <paramref name="ms"/>
        /// milliseconds (its own tempo kept); a song not loaded starts from its beginning, fading in over <paramref name="ms"/> milliseconds
        /// (DF-E140, fixed: the original stayed silent). Nothing when the music is off or the song plays already.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_switch")]
        [OriginalBug("DF-E140", "found in the fork's reading, not in revenloft-re's list: a song not loaded was handed to snd_music_start_fade_in after the current song had been set to it, " +
                                "so that function saw the song as playing and returned: the music stayed silent with the song counted as playing (revenloft-re's own test, music_switch case 16, shows it); " +
                                "in the game when a conversation, a film or a document brought back song 2 (a hostile figure was near) and the figure went away",
                     "the song not loaded fades in from its beginning (Thomas, 20.12.2026: \"Berichtigen\")", "src/engine/audio/music.c:590-596")]
        public static void Switch(GameState g, int k, int ms)
        {
            var m = g.Music;
            if (!m.Enabled || k == m.Song) return;
            Stop(g);
            m.Song = k;
            m.Playing = false;
            if (!HasHandle(m, k)) return;
            if (!m.Loaded[k])
            {
                m.Song = MusicState.None;   // DF-E140: the original kept k as the current song here, so start_fade_in returned at once
                StartFadeIn(g, k, ms);
                return;
            }
            m.Playing = true;
            m.SongLength = -1;                 // goes on from where it was halted: plays until it is stopped
            Ramp(g, m.DriverVolume, 0);
            if (ms != 0)
            {
                Ramp(g, 0, 0);
                Ramp(g, m.DriverVolume, ms);
                g.Events.Post(GameEventKind.PlayMusic, SoundCommand.ForMusic(m.Group, k, ms, m.DriverVolume, SoundCommand.KeepTempo, resume: true));
            }
            else g.Events.Post(GameEventKind.PlayMusic, SoundCommand.ForMusic(m.Group, k, 0, m.DriverVolume, m.Tempo, resume: true));
        }

        /// <summary>
        /// Plays song <paramref name="song"/> of group <paramref name="group"/> (an entry of RES5) from its start: the music stops,
        /// every song is released, the group becomes the loaded one, then <see cref="Start"/>. Nothing when the music is off.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_play")]
        [NotOriginal(NotOriginalKind.Addition, "the group's XMIDI data is read by the presentation, which takes the group with the command; the original's alternate groups of devices 3 and 4 (g_snd_music_alt_offset) do not apply to the FM card")]
        public static void Play(GameState g, int group, int song)
        {
            var m = g.Music;
            if (!m.Enabled) return;
            Stop(g);
            ReleaseAll(g);
            m.Group = group;
            Start(g, song);
        }

        /// <summary>As <see cref="Play"/>, but the song fades in over <paramref name="ms"/> milliseconds (<see cref="StartFadeIn"/>).</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_play_fade")]
        public static void PlayFade(GameState g, int group, int song, int ms)
        {
            var m = g.Music;
            if (!m.Enabled) return;
            Stop(g);
            ReleaseAll(g);
            m.Group = group;
            StartFadeIn(g, song, ms);
        }

        /// <summary>
        /// Stops the song that plays, if one does, and forgets it; the group stays loaded. The original then ran the silent song 0
        /// and waited for its end to quieten the driver.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_stop")]
        [NotOriginal(NotOriginalKind.Addition, "the silent song's wait is not waited: song 0 is empty in every group of Strahd's (Menzoberranzan's stop does not start it) and ends after one driver service (1/120 s), less than a clock tick; " +
                                               "the stop is a command to the presentation, which halts the song and keeps its place")]
        public static void Stop(GameState g)
        {
            var m = g.Music;
            if (m.Song == MusicState.None) return;
            if (m.Playing) g.Events.Post(GameEventKind.StopMusic, default(SoundCommand));
            LoadSong(g, SilentSong);
            m.Song = MusicState.None;
            m.Playing = false;
            Ramp(g, 0, 0);
        }

        /// <summary>
        /// Fades the song that plays out to silence over <paramref name="ms"/> milliseconds; it plays on silently. A song that
        /// does not run, or has played to its end by itself, is only forgotten (music.c:698, status DONE).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_fade_out")]
        public static void FadeOut(GameState g, int ms)
        {
            var m = g.Music;
            if (m.Song == MusicState.None) return;
            if (!m.Playing || SongEnded(g))
            {
                m.Song = MusicState.None;
                m.Playing = false;
                return;
            }
            Ramp(g, 0, ms);
            g.Events.Post(GameEventKind.FadeOutMusic, SoundCommand.ForFade(ms));
        }

        /// <summary>
        /// Whether the playing song is still on its way to silence (<see cref="FadeOut"/>); one that has got there is stopped,
        /// so the game can go on meanwhile and start the next song once this gives false.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original always stood until the fade was over (DF-E582)")]
        public static bool FadingOut(GameState g)
        {
            var m = g.Music;
            if (m.Song == MusicState.None || !m.Playing || m.RampTo != 0 || m.RampTicks <= 0) return false;
            if (unchecked(g.Clock.Ticks - m.RampStart) < (uint)m.RampTicks) return true;
            Stop(g);
            return false;
        }

        /// <summary>
        /// Waits until the playing song's fade out has reached silence, then stops it (<see cref="Stop"/>): the game stands
        /// meanwhile, as the original's did. A song that does not run, or has played to its end by itself, is only forgotten,
        /// without a wait (music.c:771, status DONE).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_wait_fade")]
        [OriginalBug("DF-E141", "found in the fork's reading, not in revenloft-re's list: the wait loops until the driver's volume is 0, so without a fade out running toward silence " +
                                "(a second music operation in a conversation after its song had begun to fade in, music in a conversation that keeps the music) the game would hang for good",
                     "without a fade toward silence there is nothing to wait for: the song stops at once", "src/engine/audio/music.c:789")]
        public static IEnumerable<Request> WaitFade(GameState g)
        {
            var m = g.Music;
            if (m.Song == MusicState.None) yield break;
            if (!m.Playing || SongEnded(g))
            {
                m.Song = MusicState.None;
                m.Playing = false;
                yield break;
            }
            if (m.RampTo == 0)
            {
                int left = unchecked((int)(m.RampStart + (uint)m.RampTicks - g.Clock.Ticks));
                if (left > m.RampTicks) left = 0;      // the clock was set back (a load): the fade is over
                if (left > 0)
                {
                    // the original's loop leaves the frame mark alone; the runner's wait counts from it and clears it
                    uint mark = g.Clock.FrameMark;
                    g.Clock.FrameMark = 0;
                    yield return Request.WaitInput(InputMask.None, left);
                    g.Clock.FrameMark = mark;
                }
            }
            Stop(g);
        }

        /// <summary>
        /// Sets the music's volume (0 to 100); the playing song takes it at once only when it plays at the driver's full volume
        /// (100), so not in the middle of a fade nor after a fade in to less than 100 (Thomas, 20.12.2026: as the original's).
        /// Where <see cref="MusicState.VolumeHolds"/> it always takes it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_set_volume")]
        [PortedFrom("menzo-code2", "0x00041168")]
        public static void SetVolume(GameState g, int volume)
        {
            var m = g.Music;
            if (m.Volume == volume) return;
            m.Volume = volume;
            if (m.VolumeHolds) SendVolume(g);
            else if (m.Song != MusicState.None && m.Playing && SequenceVolume(g) == 100)
            {
                Ramp(g, volume, 0);
                g.Events.Post(GameEventKind.SetMusicVolume, SoundCommand.ForVolume(volume));
            }
        }

        /// <summary>Sets the music's tempo in percent (100 as composed); the playing song takes it at once.</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_set_tempo")]
        public static void SetTempo(GameState g, int tempo)
        {
            var m = g.Music;
            if (m.Tempo == tempo) return;
            m.Tempo = tempo;
            if (m.Song != MusicState.None && m.Playing) g.Events.Post(GameEventKind.SetMusicTempo, SoundCommand.ForTempo(tempo));
        }

        /// <summary>Switches the music on or off; off stops the song that plays (without a fade).</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_set_enabled")]
        public static void SetEnabled(GameState g, bool on)
        {
            g.Music.Enabled = on;
            if (!on) Stop(g);
        }

        /// <summary>
        /// The music module as a program of the game starts it: what plays is cut (the program before ended, snd_music_shutdown)
        /// and the start values hold (music_data.c: no group, no song, volume and tempo 100, the music on). The creation was a
        /// program of its own (CODE.1), after which the starter ran the game's program (CODE.2) again (StrahdMainLoop.NextRunMusic).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_shutdown")]
        [NotOriginal(NotOriginalKind.Addition, "the creation runs in the game's program; entering it and leaving it begin the music module afresh, as the original's programs did")]
        public static void ProgramStart(GameState g)
        {
            Stop(g);
            var m = g.Music;
            m.Enabled = true;
            m.Group = MusicState.None;
            m.Volume = MusicState.StartVolume;
            m.Tempo = MusicState.StartTempo;
            for (int k = 0; k < MusicState.Songs; k++)
            {
                m.Loaded[k] = false;
                m.Registered[k] = false;
            }
        }

        // g_snd_song_handle[k] != -1 (snd_music_start and the others: "g_snd_cur_handle == -1 → nothing").
        static bool HasHandle(MusicState m, int k) => k >= 0 && k < MusicState.Songs && m.Registered[k];
    }
}
