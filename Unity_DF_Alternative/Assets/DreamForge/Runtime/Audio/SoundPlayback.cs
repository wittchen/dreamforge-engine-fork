// SPDX-License-Identifier: GPL-3.0-only
// The presentation's sound: the simulation's sound commands on the audio engine (DreamForge.Audio), Unity-free.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Audio
{
    /// <summary>
    /// Plays the simulation's sound commands on the audio engine and renders its frames: a sample on the one digital
    /// channel (effects and speech share it, a new one cuts the one that plays, as revenloft-re's snd_sfx_play stops,
    /// loads and starts), the beep on the PC speaker's square wave. The main thread calls everything, the commands as the
    /// simulation posts them and <see cref="Fill"/> once a frame, so no lock is needed. Each command writes one log line
    /// (what, which, volume, length), also when <see cref="Mute"/> keeps it from sounding.
    /// </summary>
    public sealed class SoundPlayback
    {
        readonly Func<int, int, byte[]> readEntry;
        readonly Action<string> log;
        readonly VocPlayer voc;
        readonly SquareTone tone;
        readonly short[] chunk = new short[2 * ChunkFrames];

        /// <summary>The frames rendered in one go.</summary>
        public const int ChunkFrames = 512;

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

        /// <summary>The audio engine's context: the clock and the mixer.</summary>
        public AudioContext Context { get; }

        /// <summary>The digital channel's state.</summary>
        public DigitalStatus SampleStatus => voc.Status;

        /// <summary>Nothing sounds; the commands are logged all the same.</summary>
        public bool Mute { get; }

        string Muted => Mute ? " (muted)" : "";

        /// <summary>
        /// Plays sample <paramref name="sample"/> of RES file <paramref name="file"/> (6 the effects, 10 the speech) at
        /// <paramref name="volume"/> (0 to 255), cutting the one that plays (snd_sfx_play). An entry that isn't there or no
        /// sound entry stops the channel and is logged as such. Muted, the sample is logged and not started, as the
        /// original plays nothing with its sound off, so the channel never reads as playing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_play")]
        public void PlaySample(int sample, int file, int volume)
        {
            voc.Stop();
            byte[] entry = readEntry(file, sample);
            if (entry == null || !VocFile.SoundPayload(entry, out int at, out int n))
            {
                log($"[SOUND] sample {sample} of RES{file}: no such sound entry{Muted}");
                return;
            }
            if (!voc.Load(entry, at, n, -1))
            {
                log($"[SOUND] sample {sample} of RES{file}: not a playable voice file{Muted}");
                return;
            }
            voc.Volume = volume;
            if (!Mute) voc.Start();
            log($"[SOUND] sample {sample} of RES{file} at volume {volume}, {Describe(entry, at, n)}{Muted}");
        }

        /// <summary>Stops the sample that plays (snd_sfx_stop).</summary>
        [PortedFrom("revenloft-re", "src/engine/audio/sfx.c", "snd_sfx_stop")]
        public void StopSample()
        {
            bool playing = voc.Status == DigitalStatus.Playing;
            voc.Stop();
            log($"[SOUND] sample stopped{(playing ? "" : " (none played)")}{Muted}");
        }

        /// <summary>The PC speaker's beep (sys_beep), whatever the option "Sound" says.</summary>
        public void Beep()
        {
            tone.Beep();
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

        /// <summary>Renders <paramref name="frames"/> frames into <paramref name="output"/> from <paramref name="offset"/>: the engine's mix and the beep.</summary>
        public void Render(short[] output, int offset, int frames)
        {
            Context.Render(output, offset, frames);
            tone.Mix(output, offset, frames);
        }

        /// <summary>
        /// Renders until <paramref name="ring"/> holds <paramref name="target"/> frames (at most its capacity), in chunks
        /// of <see cref="ChunkFrames"/>; nothing when muted. Returns the frames rendered.
        /// </summary>
        public int Fill(PcmRing ring, int target)
        {
            if (Mute || ring == null) return 0;
            target = Math.Min(target, ring.Capacity);
            int done = 0;
            for (int need = target - ring.Buffered; need > 0; need = target - ring.Buffered)
            {
                int n = Math.Min(need, ChunkFrames);
                Render(chunk, 0, n);
                ring.Write(chunk, 0, n);
                done += n;
            }
            return done;
        }
    }
}
