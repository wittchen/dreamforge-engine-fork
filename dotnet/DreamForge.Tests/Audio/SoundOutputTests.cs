// SPDX-License-Identifier: GPL-3.0-only
// The Unity-free half of the sound output: the command-line options and the playback of the commands, which the main
// thread queues and Unity's audio thread takes before each block (Runtime/Audio, compiled into the tests like SceneInBetween.cs).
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
        /// <summary>t_audio.c's voice file as the sound entry of a RES file: "EH", type 4, header length 0, u32 length.</summary>
        static byte[] Entry()
        {
            var voc = DigitalChannelTests.MakeVoc();
            return new byte[] { (byte)'E', (byte)'H', 4, 0, 0, (byte)voc.Length, 0, 0, 0 }.Concat(voc).ToArray();
        }

        static SoundPlayback Make(List<string> log, params string[] args)
        {
            var entry = Entry();
            return new SoundPlayback(20000, AudioOptions.FromArguments(args), (file, sample) => file == 6 && sample == 3 ? entry : null, log.Add);
        }

        /// <summary>One block of the audio thread: <paramref name="frames"/> stereo frames, the left side as 16-bit values.</summary>
        static int[] Block(SoundPlayback p, int frames)
        {
            var data = new float[2 * frames];
            p.Render(data, 2);
            return Enumerable.Range(0, frames).Select(k => (int)(data[2 * k] * 32768)).ToArray();
        }

        /// <summary>
        /// A command reaches the engine only in the audio thread's next block, all queued ones in their order: a sample
        /// queued and stopped before the block stays silent; the state the main thread reads is the one after the block.
        /// </summary>
        [Test]
        public void CommandsWaitForTheAudioThreadAndRunInOrder()
        {
            var p = Make(new List<string>());
            p.PlaySample(3, 6, 255);
            Assert.That(p.Applied, Is.EqualTo(0), "queued, not yet taken");
            Assert.That(p.SampleStatus, Is.EqualTo(DigitalStatus.Stopped), "the main thread sees the state of the last block");
            Assert.That(Block(p, 4), Is.EqualTo(new[] { 2560, 3840, 5120, -1280 }), "the first frames of the file");
            Assert.That(p.Applied, Is.EqualTo(1));
            Assert.That(p.SampleStatus, Is.EqualTo(DigitalStatus.Playing));
            p.PlaySample(3, 6, 255);
            p.StopSample();
            Assert.That(Block(p, 4), Is.All.EqualTo(0), "play, then stop, in that order: silence");
            Assert.That(p.SampleStatus, Is.EqualTo(DigitalStatus.Stopped));
            Assert.That(p.Applied, Is.EqualTo(3));
        }

        /// <summary>The request's volume (B087, only the doors ask for less) and the beep reach the frames the audio thread renders.</summary>
        [Test]
        public void TheVolumeAndTheBeepReachTheFrames()
        {
            var p = Make(new List<string>());
            p.PlaySample(3, 6, 51);
            Assert.That(Block(p, 1)[0], Is.EqualTo(2560 * 51 / 255), "a fifth of the level");
            p.StopSample();
            p.Beep();
            Assert.That(Block(p, 2), Is.All.EqualTo(SquareTone.Level), "the beep alone");
        }

        /// <summary>Each command writes a log line on the main thread; a missing entry stops the channel; muted, nothing is queued and nothing sounds.</summary>
        [Test]
        public void LogsEachCommandAndQueuesNothingWhenMuted()
        {
            var log = new List<string>();
            var p = Make(log);
            p.PlaySample(3, 6, 255);
            Block(p, 1);
            p.PlaySample(9, 10, 255);
            Block(p, 1);
            Assert.That(p.SampleStatus, Is.EqualTo(DigitalStatus.Stopped), "a missing entry stops the channel");
            p.Beep();
            p.StopSample();
            Assert.That(log, Has.Count.EqualTo(4));
            Assert.That(log[0], Does.StartWith("[SOUND] sample 3 of RES6 at volume 255, 10000 Hz, 0.00 s"));
            Assert.That(log[1], Does.Contain("no such sound entry"));

            var muted = Make(log, "-mute");
            muted.PlaySample(3, 6, 255);
            muted.Beep();
            Assert.That(Block(muted, 3), Is.All.EqualTo(0), "muted: silence");
            Assert.That(muted.Applied, Is.EqualTo(0), "muted: nothing queued");
            Assert.That(muted.SampleStatus, Is.Not.EqualTo(DigitalStatus.Playing), "the channel doesn't play, as with the original's sound off");
            Assert.That(log.Last(), Does.EndWith("(muted)"));
        }

        /// <summary>Commands queued on one thread while another renders: every one is taken once, none is lost, and the last one decides the state.</summary>
        [Test]
        public void CommandsCrossFromTheMainThreadToTheAudioThread()
        {
            var p = Make(new List<string>());
            const int rounds = 3000;
            var done = new ManualResetEventSlim();
            var audio = Task.Run(() =>
            {
                var data = new float[2 * 64];
                while (!done.IsSet) p.Render(data, 2);
                p.Render(data, 2);
            });
            for (int k = 0; k < rounds; k++)
            {
                p.PlaySample(3, 6, 255);
                if (k % 3 == 0) p.Beep();
                p.StopSample();
            }
            done.Set();
            Assert.That(audio.Wait(20000), Is.True, "the audio thread ends");
            Assert.That(p.Applied, Is.EqualTo(rounds * 2 + (rounds + 2) / 3), "every command taken once");
            Assert.That(p.SampleStatus, Is.EqualTo(DigitalStatus.Stopped), "the last command was a stop");
        }

        [Test]
        public void ReadsTheOptionsAndKeepsTheDefaultsOnBadValues()
        {
            var o = AudioOptions.FromArguments(new[] { "game", "-MUTE", "-sound-volume", "150", "-music-volume", "x" });
            Assert.That(o.Mute, Is.True);
            Assert.That(o.SoundPercent, Is.EqualTo(150));
            Assert.That(o.MusicPercent, Is.EqualTo(100), "no number: the default");
            Assert.That(AudioOptions.FromArguments(new[] { "-sound-volume", "401" }).SoundPercent, Is.EqualTo(100), "above the bound: the default");
            Assert.That(AudioOptions.FromArguments(new[] { "-sound-volume", "-1" }).SoundPercent, Is.EqualTo(100), "below the bound: the default");
            Assert.That(o.Errors, Has.Count.EqualTo(1));
            Assert.That(o.Given, Has.Count.EqualTo(2));
            var none = AudioOptions.FromArguments(new string[0]);
            Assert.That((none.Mute, none.SoundPercent, none.MusicPercent), Is.EqualTo((false, 100, 100)));
        }
    }
}
