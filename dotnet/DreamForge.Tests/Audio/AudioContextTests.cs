// SPDX-License-Identifier: GPL-3.0-only
// The audio context's clock and mixer (revenloft-re pfa.c, pfa_render; t_audio.c test_pcm's service count) and the beep.
using DreamForge.Audio;
using NUnit.Framework;

namespace DreamForge.Tests.Audio
{
    public class AudioContextTests
    {
        /// <summary>A chip whose left side counts up by <see cref="Step"/> per native sample and whose right side counts down.</summary>
        sealed class RampChip : IOplChip
        {
            public int Step = 1000, Next;
            public OplKind Kind => OplKind.Opl2;
            public uint Clock { get; set; }
            public uint Divider { get; set; } = 1;
            public void Reset() { }
            public void Write(int register, int value) { }
            public void Sample(out int left, out int right) { left = Next; right = -Next; Next += Step; }
        }

        /// <summary>A music source that only counts its services.</summary>
        sealed class CountingMusic : IMusicSource
        {
            public int Services;
            public IOplChip Chip { get; set; }
            public void Service() => Services++;
            public int LoadGroup(byte[] data, int offset, int count) => 0;
            public void ReleaseGroup() { }
            public void Start(int song) { }
            public void Stop(int song) { }
            public void Resume(int song) { }
            public SequenceStatus Status(int song) => SequenceStatus.Stopped;
            public int Volume(int song) => 100;
            public int Tempo(int song) => 100;
            public void SetVolume(int song, int percent, int ms) { }
            public void SetTempo(int song, int percent, int ms) { }
        }

        /// <summary>A digital channel that gives the same frame forever.</summary>
        sealed class SteadyChannel : IDigitalChannel
        {
            public int Value;
            public bool Load(byte[] data, int offset, int count, int block) => true;
            public void Start() { }
            public void Stop() { }
            public DigitalStatus Status => DigitalStatus.Playing;
            public void Frame(out int left, out int right) { left = Value; right = -Value; }
        }

        /// <summary>t_audio.c test_pcm: one second of output is 120 services at 22050, 44100 and 48000 Hz, with or without a chip.</summary>
        [TestCase(22050, false)]
        [TestCase(44100, false)]
        [TestCase(48000, false)]
        [TestCase(44100, true)]
        public void OneSecondIs120Services(int rate, bool withChip)
        {
            var music = new CountingMusic { Chip = withChip ? new RampChip { Clock = 3579545, Divider = 72, Step = 0 } : null };
            var a = new AudioContext(rate, music, new VocPlayer(rate));
            var buf = new short[2 * 1000];
            for (int left = rate; left > 0; left -= 1000) a.Render(buf, 0, System.Math.Min(1000, left));
            Assert.That(music.Services, Is.EqualTo(120));
            Assert.That(a.Services, Is.EqualTo(120u));
            if (!withChip) Assert.That(buf, Is.All.EqualTo((short)0), "no chip, no sample: silence");
        }

        /// <summary>
        /// The chip's samples resampled linearly: a chip at half the output rate (clock rate / 2, divider 1) gives a frame on
        /// each of its samples and the mean between them, so left = 500 k and right = −500 k for frame k.
        /// </summary>
        [Test]
        public void ResamplesTheChipLinearly()
        {
            const int rate = 8000;
            var chip = new RampChip { Clock = rate / 2 };
            var a = new AudioContext(rate, new CountingMusic { Chip = chip }, new VocPlayer(rate));
            var buf = new short[2 * 9];
            a.Render(buf, 0, 9);
            for (int k = 0; k < 9; k++)
                Assert.That((buf[2 * k], buf[2 * k + 1]), Is.EqualTo(((short)(500 * k), (short)(-500 * k))), $"frame {k}");
        }

        [Test]
        public void SumsMusicAndDigitalSaturatedTo16Bits()
        {
            const int rate = 8000;
            var chip = new RampChip { Clock = rate, Step = 0, Next = 30000 };
            var a = new AudioContext(rate, new CountingMusic { Chip = chip }, new SteadyChannel { Value = 5000 });
            var buf = new short[4];
            a.Render(buf, 0, 2);
            Assert.That(buf, Is.EqualTo(new short[] { 32767, -32768, 32767, -32768 }), "30000 + 5000 and −30000 − 5000");
            a.MusicPercent = 50;
            a.DigitalPercent = 200;
            a.Render(buf, 0, 1);
            Assert.That((buf[0], buf[1]), Is.EqualTo(((short)25000, (short)-25000)), "15000 + 10000 with the levels set");
        }

        /// <summary>The beep: 1046 Hz for 6 ticks of the 18.2 Hz clock, a square wave of ±Level added to what is there.</summary>
        [Test]
        public void TheBeepIsASquareWaveOfSixTicks()
        {
            const int rate = 44100;
            Assert.That(SquareTone.BeepHertz, Is.EqualTo(1046), "sys_beep: pf_speaker_on(0x416)");
            var tone = new SquareTone(rate);
            tone.Beep();
            long frames = 6L * 65536 * rate / 1193182;   // 14533
            var buf = new short[2 * (frames + 10)];
            buf[0] = 30000;
            tone.Mix(buf, 0, (int)frames + 10);
            Assert.That(buf[0], Is.EqualTo((short)32767), "added and saturated");
            Assert.That(buf[1], Is.EqualTo((short)SquareTone.Level));
            int flips = 0;
            for (int k = 1; k < frames; k++) if (buf[2 * k + 1] != buf[2 * k - 1]) flips++;
            Assert.That(flips, Is.EqualTo((int)(2L * SquareTone.BeepHertz * (frames - 1) / rate)), "two flips per cycle of 1046 Hz");
            Assert.That(buf[2 * frames - 2], Is.Not.EqualTo((short)0), "the last frame of the beep sounds");
            Assert.That(buf[2 * frames], Is.EqualTo((short)0), "silent after 6 ticks");
            Assert.That(tone.Sounding, Is.False);
        }
    }
}
