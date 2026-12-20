// SPDX-License-Identifier: GPL-3.0-only
// The Unity-free half of the sound output: the ring between the threads, the command-line options and the playback of
// the commands (Runtime/Audio, compiled into the tests like SceneInBetween.cs).
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DreamForge.Audio;
using NUnit.Framework;

namespace DreamForge.Tests.Audio
{
    public class SoundOutputTests
    {
        /// <summary>Frames go round the ring in order; a reader that finds too few plays silence and counts the frames it missed.</summary>
        [Test]
        public void TheRingHandsOverFramesInOrderAndCountsWhatIsMissing()
        {
            var ring = new PcmRing(5);
            var pcm = Enumerable.Range(1, 16).Select(k => (short)(k * 1024)).ToArray();   // 8 frames
            Assert.That(ring.Write(pcm, 0, 3), Is.EqualTo(3));
            var data = new float[2 * 2];
            ring.Read(data, 2);
            Assert.That(data, Is.EqualTo(new[] { 1 / 32f, 2 / 32f, 3 / 32f, 4 / 32f }), "frames 1 and 2 as floats of −1 to 1");
            Assert.That(ring.Write(pcm, 6, 5), Is.EqualTo(4), "room for 4 of 5: one frame is still there");
            data = new float[3 * 6];
            ring.Read(data, 3);
            Assert.That(data.Take(15), Is.EqualTo(new[] { 5 / 32f, 6 / 32f, 0, 7 / 32f, 8 / 32f, 0, 9 / 32f, 10 / 32f, 0, 11 / 32f, 12 / 32f, 0, 13 / 32f, 14 / 32f, 0 }),
                "five frames across the ring's end; a third channel gets nothing");
            Assert.That(data.Skip(15), Is.All.EqualTo(0f), "the sixth frame wasn't there: silence");
            Assert.That(ring.Missed, Is.EqualTo(1));
            Assert.That(ring.Played, Is.EqualTo(7));
            Assert.That(ring.Buffered, Is.EqualTo(0));
        }

        /// <summary>One writer and one reader on two threads: every frame arrives once and in order.</summary>
        [Test]
        public void TheRingKeepsOrderAcrossTwoThreads()
        {
            const int total = 200000;
            var ring = new PcmRing(64);
            var got = new List<float>(total);
            var reader = Task.Run(() =>
            {
                while (got.Count < total)
                {
                    int n = System.Math.Min(7, ring.Buffered);
                    if (n == 0) { Thread.Yield(); continue; }
                    var data = new float[2 * n];
                    ring.Read(data, 2);
                    for (int k = 0; k < n; k++) got.Add(data[2 * k]);
                }
            });
            var pcm = new short[2 * 16];
            var deadline = System.DateTime.UtcNow.AddSeconds(20);
            for (int next = 0; next < total && !reader.IsCompleted && System.DateTime.UtcNow < deadline;)
            {
                int n = 0;
                for (; n < 16; n++) { pcm[2 * n] = (short)((next + n) % 30000); pcm[2 * n + 1] = 0; }
                next += ring.Write(pcm, 0, 16);
                if (ring.Buffered > 48) Thread.Yield();
            }
            Assert.That(reader.Wait(20000), Is.True, "the reader got every frame");
            for (int k = 0; k < total; k++)
                if (got[k] != (k % 30000) / 32768f) Assert.Fail($"frame {k}: {got[k] * 32768} instead of {k % 30000}");
            Assert.That(ring.Missed, Is.EqualTo(0));
        }

        [Test]
        public void ReadsTheOptionsAndKeepsTheDefaultsOnBadValues()
        {
            var o = AudioOptions.FromArguments(new[] { "game", "-MUTE", "-sound-volume", "150", "-music-volume", "x", "-audio-latency", "5" });
            Assert.That(o.Mute, Is.True);
            Assert.That(o.SoundPercent, Is.EqualTo(150));
            Assert.That(o.MusicPercent, Is.EqualTo(100), "no number: the default");
            Assert.That(o.LatencyMs, Is.EqualTo(AudioOptions.DefaultLatencyMs), "below the bound: the default");
            Assert.That(o.Errors, Has.Count.EqualTo(2));
            Assert.That(o.Given, Has.Count.EqualTo(2));
            var none = AudioOptions.FromArguments(new string[0]);
            Assert.That((none.Mute, none.SoundPercent, none.MusicPercent, none.LatencyMs), Is.EqualTo((false, 100, 100, AudioOptions.DefaultLatencyMs)));
        }

        /// <summary>
        /// A sample request loads the entry's voice file and plays it at the request's volume, a new one cuts the one that
        /// plays, a missing entry stops it; the ring gets what the engine renders; muted, nothing is rendered and every
        /// command is still logged.
        /// </summary>
        [Test]
        public void PlaysTheCommandsAndLogsEachOne()
        {
            var voc = DigitalChannelTests.MakeVoc();
            var entry = new byte[] { (byte)'E', (byte)'H', 4, 0, 0, (byte)voc.Length, 0, 0, 0 }.Concat(voc).ToArray();
            var log = new List<string>();
            var p = new SoundPlayback(20000, new AudioOptions(), (file, sample) => file == 6 && sample == 3 ? entry : null, log.Add);
            var ring = new PcmRing(64);
            p.PlaySample(3, 6, 255);
            Assert.That(p.SampleStatus, Is.EqualTo(DigitalStatus.Playing));
            Assert.That(p.Fill(ring, 4), Is.EqualTo(4));
            var data = new float[2 * 4];
            ring.Read(data, 2);
            Assert.That(data.Where((_, i) => i % 2 == 0).Select(f => (int)(f * 32768)), Is.EqualTo(new[] { 2560, 3840, 5120, -1280 }), "the first frames of the file");
            p.PlaySample(3, 6, 51);
            p.Fill(ring, 1);
            ring.Read(data, 2);
            Assert.That((int)(data[0] * 32768), Is.EqualTo(2560 * 51 / 255), "a new request starts the file again, at a fifth of the level (B087: the door's volume)");
            p.PlaySample(9, 10, 255);
            Assert.That(p.SampleStatus, Is.Not.EqualTo(DigitalStatus.Playing), "a missing entry stops the channel");
            p.Beep();
            p.Fill(ring, 2);
            ring.Read(data, 2);
            Assert.That((data[0], data[1]), Is.EqualTo((SquareTone.Level / 32768f, SquareTone.Level / 32768f)), "the beep sounds in the frames rendered");
            p.StopSample();
            Assert.That(log, Has.Count.EqualTo(5));
            Assert.That(log[0], Does.StartWith("[SOUND] sample 3 of RES6 at volume 255, 10000 Hz, 0.00 s"));
            Assert.That(log[2], Does.Contain("no such sound entry"));

            var muted = new SoundPlayback(20000, AudioOptions.FromArguments(new[] { "-mute" }), (f, s) => entry, log.Add);
            muted.PlaySample(3, 6, 255);
            Assert.That(muted.SampleStatus, Is.Not.EqualTo(DigitalStatus.Playing), "muted: the channel doesn't play, as with the original's sound off");
            Assert.That(muted.Fill(ring, 10), Is.EqualTo(0), "muted: nothing rendered");
            Assert.That(log.Last(), Does.EndWith("(muted)"));
        }
    }
}
