// SPDX-License-Identifier: GPL-3.0-only
// The presentation's sound: the simulation's sound commands on the audio engine (DreamForge.Audio), Unity-free.
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Audio
{
    /// <summary>
    /// Plays the simulation's sound commands on the audio engine: a sample on the one digital channel (effects and speech
    /// share it, a new one cuts the one that plays, as revenloft-re's snd_sfx_play stops, loads and starts), the beep on
    /// the PC speaker's square wave. Two threads share it, as revenloft-re's SDL program renders in SDL's audio callback
    /// under a lock (audio.c feed): the main thread reads the sample's entry, writes the log line and queues the command;
    /// the audio thread takes the queued commands in order before each block (<see cref="Render"/>), so the engine,
    /// its 120 Hz clock and the mixer run on the audio thread alone and a halt of the main thread leaves no gap. What the
    /// main thread reads back is a snapshot the audio thread leaves after each block (<see cref="SampleStatus"/>).
    /// Muted, nothing is queued that would sound, and every command is logged all the same.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the hand-over between the game's thread and Unity's audio thread; revenloft-re's SDL program takes a lock around each AIL call and each rendered block instead (pfaudio_core.c, audio.c)")]
    public sealed class SoundPlayback
    {
        enum Kind { Play, Stop, Beep }

        /// <summary>A command for the audio thread: what, and for a sample its voice file and level.</summary>
        sealed class Command
        {
            public Kind Kind;
            public byte[] Data;
            public int Offset, Count, Volume;
        }

        readonly Func<int, int, byte[]> readEntry;
        readonly Action<string> log;
        readonly ConcurrentQueue<Command> commands = new ConcurrentQueue<Command>();
        readonly VocPlayer voc;          // the audio thread's alone once the commands flow
        readonly SquareTone tone;        // likewise
        short[] pcm = new short[0];      // the audio thread's block buffer
        int status = (int)DigitalStatus.Stopped;
        long renderedFrames, renderTicks, applied;

        /// <summary>
        /// Sound at <paramref name="rate"/> frames per second. <paramref name="readEntry"/> gives the whole entry
        /// <c>sample</c> of RES file <c>file</c> (null when there is none); <paramref name="log"/> takes the log lines.
        /// </summary>
        public SoundPlayback(int rate, AudioOptions options, Func<int, int, byte[]> readEntry, Action<string> log)
        {
            this.readEntry = readEntry ?? throw new ArgumentNullException(nameof(readEntry));
            this.log = log ?? (_ => { });
            options ??= new AudioOptions();
            Mute = options.Mute;
            voc = new VocPlayer(rate);
            tone = new SquareTone(rate);
            Context = new AudioContext(rate, null, voc) { DigitalPercent = options.SoundPercent, MusicPercent = options.MusicPercent };
        }

        /// <summary>The audio engine's context: the clock and the mixer (used by the audio thread).</summary>
        public AudioContext Context { get; }

        /// <summary>The digital channel's state after the last block the audio thread rendered.</summary>
        public DigitalStatus SampleStatus => (DigitalStatus)Volatile.Read(ref status);

        /// <summary>Frames the audio thread has rendered.</summary>
        public long RenderedFrames => Interlocked.Read(ref renderedFrames);

        /// <summary>The audio thread's time spent rendering, commands included.</summary>
        public TimeSpan RenderTime => TimeSpan.FromTicks(Interlocked.Read(ref renderTicks) * TimeSpan.TicksPerSecond / Stopwatch.Frequency);

        /// <summary>Commands the audio thread has taken.</summary>
        public long Applied => Interlocked.Read(ref applied);

        /// <summary>Nothing sounds; the commands are logged all the same.</summary>
        public bool Mute { get; }

        string Muted => Mute ? " (muted)" : "";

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
            if (entry == null || !VocFile.SoundPayload(entry, out int at, out int n) || n < 0x16)
            {
                if (!Mute) commands.Enqueue(new Command { Kind = Kind.Stop });
                log($"[SOUND] sample {sample} of RES{file}: no such sound entry{Muted}");
                return;
            }
            if (!Mute) commands.Enqueue(new Command { Kind = Kind.Play, Data = entry, Offset = at, Count = n, Volume = volume });
            log($"[SOUND] sample {sample} of RES{file} at volume {volume}, {Describe(entry, at, n)}{Muted}");
        }

        /// <summary>Stops the sample that plays (snd_sfx_stop).</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_stop")]
        public void StopSample()
        {
            bool playing = SampleStatus == DigitalStatus.Playing;
            if (!Mute) commands.Enqueue(new Command { Kind = Kind.Stop });
            log($"[SOUND] sample stopped{(playing ? "" : " (none played)")}{Muted}");
        }

        /// <summary>The PC speaker's beep (sys_beep), whatever the option "Sound" says.</summary>
        public void Beep()
        {
            if (!Mute) commands.Enqueue(new Command { Kind = Kind.Beep });
            log($"[SOUND] beep, {SquareTone.BeepHertz} Hz for {SquareTone.BeepTicks} ticks{Muted}");
        }

        /// <summary>A music command, logged only: the music's engine comes with the stage's music.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the music is not played yet; its commands are logged (the stage's music part)")]
        public void Music(string what) => log($"[SOUND] music {what} (not played yet){Muted}");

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
            }
        }

        /// <summary>
        /// The audio thread's block: takes the queued commands in order, renders as many frames as Unity's interleaved
        /// buffer <paramref name="data"/> of <paramref name="channels"/> channels holds and writes them as floats of −1 to
        /// 1 (left and right on the first two channels, their mean on one channel, nothing on further ones), then leaves
        /// the channel's state for the main thread.
        /// </summary>
        public void Render(float[] data, int channels)
        {
            if (data == null || channels < 1) return;
            long t0 = Stopwatch.GetTimestamp();
            while (commands.TryDequeue(out var c))
            {
                Apply(c);
                Interlocked.Increment(ref applied);
            }
            int frames = data.Length / channels;
            if (pcm.Length < 2 * frames) pcm = new short[2 * frames];
            Context.Render(pcm, 0, frames);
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
            Interlocked.Add(ref renderedFrames, frames);
            Interlocked.Add(ref renderTicks, Stopwatch.GetTimestamp() - t0);
        }
    }
}
