// SPDX-License-Identifier: GPL-3.0-only
// The presentation's sound: the simulation's sound commands on the audio engine (DreamForge.Audio), Unity-free.
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using DreamForge.Audio.Music;
using DreamForge.Audio.Opl;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Audio
{
    /// <summary>
    /// Plays the simulation's sound commands on the audio engine: a sample on the one digital channel (effects and speech
    /// share it, a new one cuts the one that plays, as revenloft-re's snd_sfx_play stops, loads and starts), the beep on
    /// the PC speaker's square wave, the music on the XMIDI sequencer with the FM driver model and an OPL2 chip, as with an
    /// Ad Lib card. Two threads share it, as revenloft-re's SDL program renders in SDL's audio callback under a lock
    /// (audio.c feed): the main thread reads the sample's entry or the music's group, writes the log line and queues the
    /// command; the audio thread takes the queued commands in order before each block (<see cref="Render"/>), so the
    /// engine, its 120 Hz clock, the sequencer and the mixer run on the audio thread alone and a halt of the main thread
    /// leaves no gap. What the main thread reads back is a snapshot the audio thread leaves after each block
    /// (<see cref="SampleStatus"/>, <see cref="MusicSong"/>). Muted, nothing is queued that would sound, and every command
    /// is logged all the same.
    /// </summary>
    /// <remarks>
    /// The music's state (song, volume, tempo, on or off) is the simulation's, as revenloft-re's music.c keeps it; each
    /// music command here makes the calls music.c makes to the driver, in its order. So the driver's own effects come
    /// out as in the original: a start rewinds the song's volume and tempo to 100 (pfa_seq_start), and before every new
    /// song the music stops with the silent song 0, whose end the commands after it wait for (snd_music_stop).
    /// </remarks>
    [NotOriginal(NotOriginalKind.Addition, "the hand-over between the game's thread and Unity's audio thread; revenloft-re's SDL program takes a lock around each AIL call and each rendered block instead (pfaudio_core.c, audio.c)")]
    public sealed class SoundPlayback
    {
        enum Kind { Play, Stop, Beep, MusicStop, MusicStart, MusicFadeOut, MusicVolume, MusicTempo }

        /// <summary>A command for the audio thread: what, and its values.</summary>
        sealed class Command
        {
            public Kind Kind;
            public byte[] Data;                 // a sample's voice file, a group's XMIDI file
            public int Offset, Count, Volume;
            public int Song, Fade, Tempo;
            public bool Resume, SameGroup, Always;
            public TimbreLibrary Timbres;
        }

        /// <summary>
        /// Driver services the commands after the silent song 0 wait for its end at most; song 0 of the original's groups
        /// ends after one.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "a bound on the wait for the silent song's end; snd_music_stop waits for ever, so a song 0 that never ends would hang the original")]
        public const int SilentSongServices = AudioContext.ServicesPerSecond;

        readonly Func<int, int, byte[]> readEntry;
        readonly Func<int, byte[]> readMusic;
        readonly Func<TimbreLibrary> readTimbres;
        readonly Action<string> log;
        readonly ConcurrentQueue<Command> commands = new ConcurrentQueue<Command>();
        readonly VocPlayer voc;          // the audio thread's alone once the commands flow
        readonly SquareTone tone;        // likewise
        readonly XmidiSequencer music;   // likewise
        short[] pcm = new short[0];      // the audio thread's block buffer
        int status = (int)DigitalStatus.Stopped;
        int snapSong = -1, snapState, snapVolume, snapTempo;
        long renderedFrames, renderTicks, applied;

        // the audio thread's: the song the music commands address (g_snd_cur_song), the tempo last sent
        // (g_snd_music_tempo), the wait for the silent song
        int curSong = -1, musicTempo = 100, silentLeft;
        bool silent, songZeroSounds;

        // the main thread's: the group last queued, to load a group only when it changes; the song that sounds, for another device
        byte[] sentGroup;
        (int group, int song, int volume, int tempo)? sounding, fading;       // fading: the one on its way to silence
        int heard = 100;                                                        // the volume the sequence was last sent to

        /// <summary>
        /// Sound at <paramref name="rate"/> frames per second. <paramref name="readEntry"/> gives the whole entry
        /// <c>sample</c> of RES file <c>file</c> (null when there is none); <paramref name="readMusic"/> the XMIDI file of
        /// a song group, the same array for the same group (null when there is none); <paramref name="readTimbres"/> the
        /// game's timbre library (null: none); <paramref name="log"/> takes the log lines. Without the two music readers
        /// every group is missing and the music stays silent.
        /// </summary>
        public SoundPlayback(int rate, AudioOptions options, Func<int, int, byte[]> readEntry, Action<string> log,
            Func<int, byte[]> readMusic = null, Func<TimbreLibrary> readTimbres = null)
        {
            this.readEntry = readEntry ?? throw new ArgumentNullException(nameof(readEntry));
            this.readMusic = readMusic ?? (_ => null);
            this.readTimbres = readTimbres ?? (() => null);
            this.log = log ?? (_ => { });
            options ??= new AudioOptions();
            Mute = options.Mute;
            voc = new VocPlayer(rate);
            tone = new SquareTone(rate);
            music = new XmidiSequencer(new Ym3812(), null);   // set up before the context, which reads the chip's first samples
            Context = new AudioContext(rate, music, voc) { DigitalPercent = options.SoundPercent, MusicPercent = options.MusicPercent };
        }

        /// <summary>The audio engine's context: the clock and the mixer (used by the audio thread).</summary>
        public AudioContext Context { get; }

        /// <summary>The digital channel's state after the last block the audio thread rendered.</summary>
        public DigitalStatus SampleStatus => (DigitalStatus)Volatile.Read(ref status);

        /// <summary>The song the music plays after the last block (-1: none; music.c's g_snd_cur_song as the driver side sees it).</summary>
        public int MusicSong => Volatile.Read(ref snapSong);

        /// <summary>The state of <see cref="MusicSong"/> after the last block.</summary>
        public SequenceStatus MusicState => (SequenceStatus)Volatile.Read(ref snapState);

        /// <summary>The volume of <see cref="MusicSong"/> in percent after the last block, during a fade its step (pfa_seq_volume); -1 for a song the group doesn't have.</summary>
        public int MusicVolume => Volatile.Read(ref snapVolume);

        /// <summary>The tempo of <see cref="MusicSong"/> in percent after the last block (pfa_seq_tempo); -1 for a song the group doesn't have.</summary>
        public int MusicTempo => Volatile.Read(ref snapTempo);

        /// <summary>Frames the audio thread has rendered.</summary>
        public long RenderedFrames => Interlocked.Read(ref renderedFrames);

        /// <summary>The audio thread's time spent rendering, commands included.</summary>
        public TimeSpan RenderTime => TimeSpan.FromTicks(Interlocked.Read(ref renderTicks) * TimeSpan.TicksPerSecond / Stopwatch.Frequency);

        /// <summary>Commands the audio thread has taken; a music command that starts a song counts as two (the stop before it, the start).</summary>
        public long Applied => Interlocked.Read(ref applied);

        /// <summary>Nothing sounds; the commands are logged all the same.</summary>
        public bool Mute { get; }

        string Muted => Mute ? " (muted)" : "";

        void Queue(Command c)
        {
            if (!Mute) commands.Enqueue(c);
        }

        /// <summary>
        /// Plays sample <paramref name="sample"/> of RES file <paramref name="file"/> (6 the effects, 10 the speech) at
        /// <paramref name="volume"/> (0 to 255), cutting the one that plays (snd_sfx_play). An entry that isn't there or no
        /// voice file stops the channel and is logged as such. Muted, the sample is logged and not started, as the
        /// original plays nothing with its sound off, so the channel never reads as playing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_play")]
        public void PlaySample(int sample, int file, int volume)
        {
            byte[] entry = readEntry(file, sample);
            if (entry == null || !VocFile.SoundData(entry, out byte[] voice, out int at, out int n) || n < 0x16)
            {
                Queue(new Command { Kind = Kind.Stop });
                log($"[SOUND] sample {sample} of RES{file}: no such sound entry{Muted}");
                return;
            }
            Queue(new Command { Kind = Kind.Play, Data = voice, Offset = at, Count = n, Volume = volume });
            log($"[SOUND] sample {sample} of RES{file} at volume {volume}, {Describe(voice, at, n)}{Muted}");
        }

        /// <summary>Stops the sample that plays (snd_sfx_stop).</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_stop")]
        public void StopSample()
        {
            bool playing = SampleStatus == DigitalStatus.Playing;
            Queue(new Command { Kind = Kind.Stop });
            log($"[SOUND] sample stopped{(playing ? "" : " (none played)")}{Muted}");
        }

        /// <summary>The PC speaker's beep (sys_beep), whatever the option "Sound" says.</summary>
        public void Beep()
        {
            Queue(new Command { Kind = Kind.Beep });
            log($"[SOUND] beep, {SquareTone.BeepHertz} Hz for {SquareTone.BeepTicks} ticks{Muted}");
        }

        /// <summary>
        /// Song <paramref name="song"/> of group <paramref name="group"/> in place of the one that plays: the music stops
        /// with the silent song 0 (snd_music_stop), a group other than the loaded one is loaded with the game's timbres
        /// (snd_music_play), then the song starts at <paramref name="volume"/> and <paramref name="tempo"/>
        /// (snd_music_start; a negative tempo, SoundCommand.KeepTempo, sends none), fading in from silence over
        /// <paramref name="fade"/> ms (snd_music_start_fade_in), or goes on from where it was halted when
        /// <paramref name="resume"/> (snd_music_switch). The group is read here, on the main thread.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_play, snd_music_play_fade, snd_music_fade_to_song")]
        public void PlayMusic(int group, int song, int fade, int volume, int tempo, bool resume)
        {
            byte[] xmidi = readMusic(group);
            bool same = xmidi != null && ReferenceEquals(xmidi, sentGroup);
            string what = $"[SOUND] music group {group} song {song}{(resume ? " resumed" : "")} at volume {volume}, " +
                          $"{(tempo < 0 ? "its tempo kept" : $"tempo {tempo}")}{(fade != 0 ? $", faded in over {fade} ms" : "")}";
            if (xmidi == null) what += $"; group {group}: no such music entry";
            else if (!same) what += $"; group {group} loaded, {XmidiFile.Count(xmidi, 0, xmidi.Length)} songs";
            Queue(new Command { Kind = Kind.MusicStop });
            Queue(new Command
            {
                Kind = Kind.MusicStart, Data = xmidi, SameGroup = same, Timbres = same ? null : readTimbres(),
                Song = song, Fade = fade, Volume = volume, Tempo = tempo, Resume = resume,
            });
            if (!Mute) sentGroup = xmidi;
            sounding = (group, song, volume, tempo >= 0 ? tempo : sounding?.tempo ?? -1);
            heard = fade != 0 || resume ? volume : 100;       // a start rewinds the sequence to 100
            fading = null;
            log(what + Muted);
        }

        /// <summary>
        /// The song the music of <paramref name="old"/> plays, started here from its beginning: after another output device
        /// has made a new engine (SoundOutput), the music goes on at once instead of when the simulation starts the next song.
        /// A song on its way to silence, or there already, goes on silently, so a volume sent to it makes it heard again.
        /// Nothing when none plays there (none started, or stopped since).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the music across a change of output device, which the original never met; the song starts again, its place is lost")]
        public void ContinueMusicFrom(SoundPlayback old)
        {
            if (old?.sounding is (int group, int song, int volume, int tempo)) 
            {
                PlayMusic(group, song, 0, volume, tempo, false);
                if (old.heard != 100) SetMusicVolume(old.heard, always: true);
            }
            else if (old?.fading is (int g, int k, int v, int t))
            {
                PlayMusic(g, k, 0, v, t, false);
                SetMusicVolume(0, always: true);
                (sounding, fading) = (null, sounding);
            }
        }

        /// <summary>The song fades out to silence over <paramref name="fade"/> ms and plays on silently (snd_music_fade_out).</summary>
        public void FadeOutMusic(int fade)
        {
            Queue(new Command { Kind = Kind.MusicFadeOut, Fade = fade });
            fading = sounding ?? fading;
            sounding = null;
            log($"[SOUND] music fades out over {fade} ms{Muted}");
        }

        /// <summary>The song stops at once, its place kept for a later resume; the silent song 0 runs (snd_music_stop).</summary>
        public void StopMusic()
        {
            Queue(new Command { Kind = Kind.MusicStop });
            sounding = fading = null;
            log($"[SOUND] music stops{Muted}");
        }

        /// <summary>The music's volume, 0 to 100, at once, when the song plays at full sequence volume (snd_music_set_volume) or <paramref name="always"/>.</summary>
        public void SetMusicVolume(int volume, bool always = false)
        {
            Queue(new Command { Kind = Kind.MusicVolume, Volume = volume, Always = always });
            if (always) sounding = sounding ?? fading;       // a song on its way to silence is heard again
            if (always || heard == 100) heard = volume;
            log($"[SOUND] music volume {volume}{Muted}");
        }

        /// <summary>The music's tempo in percent, at once (snd_music_set_tempo).</summary>
        public void SetMusicTempo(int tempo)
        {
            Queue(new Command { Kind = Kind.MusicTempo, Tempo = tempo });
            if (sounding is (int g, int k, int v, int _)) sounding = (g, k, v, tempo);
            log($"[SOUND] music tempo {tempo}{Muted}");
        }

        /// <summary>Length and rate of a voice file, for the log.</summary>
        static string Describe(byte[] entry, int at, int n)
        {
            var st = VocFile.Scan(entry, at, n);
            if (st == null || st.RateCount == 0 || st.Blocks[1] + st.Blocks[2] + st.Blocks[3] == 0) return "no playable voice data";
            double seconds = (st.PcmBytes + st.SilenceSamples) / (double)st.Rates[0];
            return FormattableString.Invariant($"{st.Rates[0]} Hz, {seconds:0.00} s");
        }

        /// <summary>A queued command on the engine, on the audio thread.</summary>
        void Apply(Command c)
        {
            switch (c.Kind)
            {
                case Kind.Play:
                    voc.Stop();
                    if (voc.Load(c.Data, c.Offset, c.Count, -1))
                    {
                        voc.Volume = c.Volume;
                        voc.Start();
                    }
                    break;
                case Kind.Stop:
                    voc.Stop();
                    break;
                case Kind.Beep:
                    tone.Beep();
                    break;
                case Kind.MusicStop:
                    StopSong();
                    break;
                case Kind.MusicStart:
                    StartSong(c);
                    break;
                case Kind.MusicFadeOut:
                    FadeOut(c.Fade);
                    break;
                case Kind.MusicVolume:
                    if (curSong != -1 && (c.Always || music.Volume(curSong) == 100)) music.SetVolume(curSong, c.Volume, 0);
                    break;
                case Kind.MusicTempo:
                    musicTempo = c.Tempo;
                    if (curSong != -1) music.SetTempo(curSong, c.Tempo, 0);
                    break;
            }
        }

        /// <summary>
        /// The driver's half of snd_music_stop: the song halted if it plays, then the silent song 0 at volume 0 started;
        /// the commands after it wait until it has ended (<see cref="Waiting"/>). M halts the song and no more: the song 0 of
        /// some of its groups is music, which its TIMB chunk tells (every song 0 of S lacks one).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_stop")]
        void StopSong()
        {
            if (curSong == -1) return;
            if (music.Status(curSong) == SequenceStatus.Playing) music.Stop(curSong);
            if (songZeroSounds)
            {
                curSong = -1;
                return;
            }
            music.SetVolume(0, 0, 0);
            music.SetTempo(0, musicTempo, 0);
            music.Start(0);
            silent = true;
            silentLeft = SilentSongServices;
            curSong = -1;
        }

        /// <summary>The driver's half of snd_music_play, snd_music_start, snd_music_start_fade_in and snd_music_switch, in their order of calls.</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_start, snd_music_start_fade_in, snd_music_switch")]
        void StartSong(Command c)
        {
            if (!c.SameGroup)
            {
                songZeroSounds = c.Data != null && XmidiFile.Find(c.Data, 0, c.Data.Length, 0, out var zero) && zero.TimbSize > 0;
                music.Library = c.Timbres;
                music.LoadGroup(c.Data, 0, c.Data?.Length ?? 0);            // no data: the group loaded before is released
            }
            int k = c.Song;
            curSong = k;
            bool tempo = c.Tempo >= 0;
            if (tempo) musicTempo = c.Tempo;
            if (c.Resume)
            {                                                               // snd_music_switch to a song still loaded
                music.SetVolume(k, c.Volume, 0);
                music.Resume(k);
                if (music.Status(k) == SequenceStatus.Stopped)
                {                                                           // never started here: this engine is a new one (ContinueMusicFrom)
                    music.Start(k);
                    music.SetVolume(k, c.Volume, 0);
                }
                if (c.Fade != 0)
                {
                    music.SetVolume(k, 0, 0);
                    music.SetVolume(k, c.Volume, c.Fade);
                }
                else if (tempo) music.SetTempo(k, c.Tempo, 0);
            }
            else if (c.Fade == 0)
            {                                                               // snd_music_start: the start rewinds both to 100
                music.SetVolume(k, c.Volume, 0);
                if (tempo) music.SetTempo(k, c.Tempo, 0);
                music.Start(k);
            }
            else
            {                                                               // snd_music_start_fade_in
                if (tempo) music.SetTempo(k, c.Tempo, 0);
                music.Start(k);
                music.SetVolume(k, 0, 0);
                music.SetVolume(k, c.Volume, c.Fade);
            }
        }

        /// <summary>The driver's half of snd_music_fade_out: a song that no longer plays is forgotten, else it fades to silence.</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/music.c", "snd_music_fade_out")]
        void FadeOut(int fade)
        {
            if (curSong == -1) return;
            if (music.Volume(curSong) < 0) return;                         // not in the group: pfa_seq_status answers -1, the song is kept
            if (music.Status(curSong) != SequenceStatus.Playing) curSong = -1;
            else music.SetVolume(curSong, 0, fade);
        }

        /// <summary>The silent song 0 still plays, so the commands after the stop wait, as snd_music_stop waits for its end.</summary>
        bool Waiting()
        {
            if (silent && (music.Status(0) != SequenceStatus.Playing || silentLeft <= 0)) silent = false;
            return silent;
        }

        /// <summary>Takes the queued commands in order until one makes the rest wait for the silent song.</summary>
        void TakeCommands()
        {
            while (!Waiting() && commands.TryDequeue(out var c))
            {
                Apply(c);
                Interlocked.Increment(ref applied);
            }
        }

        /// <summary>
        /// The audio thread's block: takes the queued commands in order, renders as many frames as Unity's interleaved
        /// buffer <paramref name="data"/> of <paramref name="channels"/> channels holds and writes them as floats of −1 to
        /// 1 (left and right on the first two channels, their mean on one channel, nothing on further ones), then leaves
        /// the channels' state for the main thread. While the silent song 0 plays, the frames go one at a time until it
        /// has ended, then the commands after it are taken.
        /// </summary>
        public void Render(float[] data, int channels)
        {
            if (data == null || channels < 1) return;
            long t0 = Stopwatch.GetTimestamp();
            int frames = data.Length / channels;
            if (pcm.Length < 2 * frames) pcm = new short[2 * frames];
            TakeCommands();
            int at = 0;
            while (at < frames && Waiting())
            {
                uint services = Context.Services;
                Context.Render(pcm, 2 * at, 1);
                at++;
                if (Context.Services != services) silentLeft--;
                TakeCommands();
            }
            Context.Render(pcm, 2 * at, frames - at);
            tone.Mix(pcm, 0, frames);
            for (int k = 0; k < frames; k++)
            {
                float l = pcm[2 * k] / 32768f, r = pcm[2 * k + 1] / 32768f;
                int o = k * channels;
                if (channels == 1) data[o] = (l + r) / 2;
                else
                {
                    data[o] = l;
                    data[o + 1] = r;
                    for (int ch = 2; ch < channels; ch++) data[o + ch] = 0;
                }
            }
            Volatile.Write(ref status, (int)voc.Status);
            Volatile.Write(ref snapState, curSong == -1 ? (int)SequenceStatus.Stopped : (int)music.Status(curSong));
            Volatile.Write(ref snapVolume, curSong == -1 ? 0 : music.Volume(curSong));
            Volatile.Write(ref snapTempo, curSong == -1 ? 0 : music.Tempo(curSong));
            Volatile.Write(ref snapSong, curSong);
            Interlocked.Add(ref renderedFrames, frames);
            Interlocked.Add(ref renderTicks, Stopwatch.GetTimestamp() - t0);
        }
    }
}
