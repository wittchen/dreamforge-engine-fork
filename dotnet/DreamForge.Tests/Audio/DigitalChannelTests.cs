// SPDX-License-Identifier: GPL-3.0-only
// The VOC reader and the digital channel, after revenloft-re tests/audio/t_audio.c (test_voc_scan, test_mixer) and
// tests/audio/t_audio_data.c (every sample plays to its end in the frames its blocks give).
using System.Collections.Generic;
using System.IO;
using DreamForge.Audio;
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests.Audio
{
    public class DigitalChannelTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        /// <summary>
        /// t_audio.c's make_voc, byte for byte: version 1.10; block 1 (tc 156 = 10000 Hz) 138 148 98 128; a repeat (count 1)
        /// of block 2 with 192 64; a silence of 2 + 1 samples; a block 9 (10000 Hz) 200 56; marker 1; block 1 with 255; the end.
        /// </summary>
        internal static byte[] MakeVoc()
        {
            var v = new List<byte>();
            void Put(params int[] b) { foreach (int x in b) v.Add((byte)x); }
            foreach (char c in VocFile.Signature) v.Add((byte)c);
            Put(26, 0, 0x0A, 0x01, 0x29, 0x11);
            Put(1, 6, 0, 0, 156, 0, 138, 148, 98, 128);
            Put(6, 2, 0, 0, 1, 0);
            Put(2, 2, 0, 0, 192, 64);
            Put(7, 0, 0, 0);
            Put(3, 3, 0, 0, 2, 0, 156);
            Put(9, 14, 0, 0, 0x10, 0x27, 0, 0, 8, 1, 0, 0, 0, 0, 0, 0, 200, 56);
            Put(4, 2, 0, 0, 1, 0);
            Put(1, 3, 0, 0, 156, 0, 255);
            Put(0);
            return v.ToArray();
        }

        [Test]
        public void ScanCountsTheBlocks()
        {
            var voc = MakeVoc();
            var st = VocFile.Scan(voc, 0, voc.Length);
            Assert.That(st, Is.Not.Null, "voc scan");
            Assert.That(st.Blocks, Is.EqualTo(new long[] { 1, 2, 1, 1, 1, 0, 1, 1, 0, 1 }), "block counts");
            Assert.That(st.UnknownBlocks, Is.EqualTo(0));
            Assert.That(st.PcmBytes, Is.EqualTo(4 + 2 + 2 + 1), "PCM bytes of blocks 1, 2 and 9");
            Assert.That(st.SilenceSamples, Is.EqualTo(3), "silence 2 + 1 samples");
            Assert.That(st.RateCount, Is.EqualTo(1));
            Assert.That(st.Rates[0], Is.EqualTo(10000), "one rate, 10000 Hz");
            Assert.That(st.Packed, Is.EqualTo(0));
            Assert.That(st.Terminated, Is.True);
            Assert.That(st.TailBytes, Is.EqualTo(0));
            var shortFile = System.Text.Encoding.ASCII.GetBytes("Creative Voice Fil");
            Assert.That(VocFile.Scan(shortFile, 0, shortFile.Length), Is.Null, "not a VOC file");
        }

        [Test]
        public void SoundPayloadSkipsTheHeaderAndTheLength()
        {
            var entry = new byte[] { (byte)'E', (byte)'H', 4, 0, 0, 3, 0, 0, 0, 7, 8, 9, 0xEE };
            Assert.That(VocFile.SoundPayload(entry, out int at, out int n), Is.True);
            Assert.That((at, n), Is.EqualTo((9, 3)));
            entry[5] = 5;
            Assert.That(VocFile.SoundPayload(entry, out _, out _), Is.False, "a length past the entry's end");
        }

        static AudioContext Make(int rate, out VocPlayer voc)
        {
            voc = new VocPlayer(rate);
            return new AudioContext(rate, null, voc);
        }

        static short[] Render(AudioContext a, int frames)
        {
            var out_ = new short[2 * frames];
            a.Render(out_, 0, frames);
            return out_;
        }

        /// <summary>
        /// t_audio.c test_mixer: the source at 10000 Hz, the output at 20000 Hz, so frame 2k is sample k and frame 2k + 1 the
        /// mean of samples k and k + 1 (towards zero). Block 1: 10 20 −30 0 (× 256); the repeat body twice: 64 −64 64 −64;
        /// the silence: 0 0 0; block 9 skipped; the marker ends. The last sample is held, then Done.
        /// </summary>
        [Test]
        public void PlaysTheBlocksSampleBySample()
        {
            var v = MakeVoc();
            var a = Make(20000, out var voc);
            short[] want = { 2560, 3840, 5120, -1280, -7680, -3840, 0, 8192, 16384, 0, -16384, 0, 16384, 0, -16384, -8192, 0, 0, 0, 0, 0, 0 };
            Assert.That(voc.Load(v, 0, v.Length, -1), Is.True);
            Assert.That(voc.Status, Is.EqualTo(DigitalStatus.Stopped), "loaded: Stopped");
            voc.Start();
            Assert.That(voc.Status, Is.EqualTo(DigitalStatus.Playing), "started: Playing");
            var o = Render(a, 22);
            for (int k = 0; k < 22; k++)
                Assert.That((o[2 * k], o[2 * k + 1]), Is.EqualTo((want[k], want[k])), $"frame {k}, left = right (mono DAC)");
            Assert.That(voc.Status, Is.EqualTo(DigitalStatus.Playing), "still Playing after the last sample's frames");
            o = Render(a, 1);
            Assert.That(o[0], Is.EqualTo(0));
            Assert.That(voc.Status, Is.EqualTo(DigitalStatus.Done), "then Done");
            voc.Start();
            Assert.That(voc.Status, Is.EqualTo(DigitalStatus.Done), "a start is ignored when Done");
        }

        [Test]
        public void StopAndStartPlaysTheCurrentBlockFromItsBeginning()
        {
            var v = MakeVoc();
            var a = Make(20000, out var voc);
            voc.Load(v, 0, v.Length, -1);
            voc.Start();
            Render(a, 3);
            voc.Stop();
            var o = Render(a, 2);
            Assert.That(voc.Status, Is.EqualTo(DigitalStatus.Stopped));
            Assert.That((o[0], o[2]), Is.EqualTo(((short)0, (short)0)), "stopped: silent");
            voc.Start();
            o = Render(a, 2);
            Assert.That((o[0], o[2]), Is.EqualTo(((short)2560, (short)3840)), "a start after a stop begins the block again");
        }

        [Test]
        public void LoadsFromAMarker()
        {
            var v = MakeVoc();
            var a = Make(20000, out var voc);
            Assert.That(voc.Load(v, 0, v.Length, 1), Is.True, "from marker 1");
            voc.Start();
            var o = Render(a, 3);
            Assert.That((o[0], o[2], o[4]), Is.EqualTo(((short)32512, (short)32512, (short)0)), "marker 1: one sample (255), held one frame");
            Assert.That(voc.Status, Is.EqualTo(DigitalStatus.Done));
            Assert.That(voc.Load(v, 0, v.Length, 7), Is.False, "marker 7 absent");
            Assert.That(voc.Status, Is.EqualTo(DigitalStatus.Done));
        }

        /// <summary>
        /// A repeat for ever (block 6 with 0xFFFF) whose body gives nothing is passed over, and the chain plays on: the
        /// original would loop there for ever and stop the engine's main thread.
        /// </summary>
        [Test]
        public void AnEmptyEndlessRepeatIsPassedOver()
        {
            var v = new List<byte>();
            foreach (char c in VocFile.Signature) v.Add((byte)c);
            v.AddRange(new byte[] { 26, 0, 0x0A, 0x01, 0x29, 0x11 });
            v.AddRange(new byte[] { 6, 2, 0, 0, 0xFF, 0xFF, 5, 1, 0, 0, 0, 7, 0, 0, 0 });   // repeat for ever: a text block only
            v.AddRange(new byte[] { 1, 3, 0, 0, 156, 0, 255, 0 });                           // then one sample
            var voc = v.ToArray();
            var a = Make(20000, out var ch);
            Assert.That(ch.Load(voc, 0, voc.Length, -1), Is.True);
            var task = System.Threading.Tasks.Task.Run(() =>
            {
                ch.Start();
                var o = Render(a, 3);
                return (o[0], o[2], ch.Status);
            });
            Assert.That(task.Wait(10000), Is.True, "the channel comes back");
            Assert.That(task.Result, Is.EqualTo(((short)32512, (short)32512, DigitalStatus.Done)), "the sample after the repeat plays, then Done");
        }

        /// <summary>
        /// M's sound entries hold the samples alone: as a voice file they play whole at 11111 Hz. All of its entries but those
        /// too short for a sound give one.
        /// </summary>
        [TestCase("RES6"), TestCase("RES10")]
        public void TheBareSamplesOfMenzoberranzanPlayAsAVoiceFile(string name)
        {
            var res = ResFile.Open(GameData.Require("menzo", name));
            int played = 0;
            foreach (var e in res.Entries)
            {
                if (e.Kind != ResEntryKind.Eh || e.Type != 4) continue;
                var entry = res.ReadEntry(e);
                if (!VocFile.SoundPayload(entry, out int bare, out int samples) || samples < 22) continue;
                Assert.That(VocFile.SoundData(entry, out var data, out int at, out int n), Is.True);
                var st = VocFile.Scan(data, at, n);
                Assert.That((st.PcmBytes, st.Rates[0], st.Terminated, st.TailBytes), Is.EqualTo((samples, 11111L, true, 0L)), $"{name} {e.Index}");
                Assert.That(data[32 + samples - 1], Is.EqualTo(entry[bare + samples - 1]), $"{name} {e.Index}: the last sample");
                Assert.That(new VocPlayer(22050).Load(data, at, n, -1), Is.True, $"{name} {e.Index}: loads");
                played++;
            }
            Assert.That(played, Is.GreaterThan(200));
        }

        /// <summary>
        /// t_audio_data.c with the game's own samples: every entry of RES6 and RES10 is a terminated Creative Voice File and
        /// plays to Done in the frames its blocks give, src × 22050 × (256 − tc) / 10^6, within the chunk after them (a block
        /// 9 alone plays nothing). Nothing derived from the data is kept.
        /// </summary>
        [TestCase("RES6")]
        [TestCase("RES10")]
        public void EverySampleOfTheGamePlaysToItsEnd(string name)
        {
            const int rate = 22050, chunk = 256;
            var res = ResFile.Open(GameData.Require(Strahd.Key, name));
            int played = 0;
            var buf = new short[2 * chunk];
            foreach (var e in res.Entries)
            {
                var entry = res.ReadEntry(e);
                Assert.That(VocFile.SoundPayload(entry, out int at, out int n), Is.True, $"{name} {e.Index}: a sound entry");
                var st = VocFile.Scan(entry, at, n);
                Assert.That(st, Is.Not.Null, $"{name} {e.Index}: a Creative Voice File");
                Assert.That(st.Terminated, Is.True, $"{name} {e.Index}: terminated");
                var voc = new VocPlayer(rate);
                var a = new AudioContext(rate, null, voc);
                Assert.That(voc.Load(entry, at, n, -1), Is.True, $"{name} {e.Index}: loads");
                voc.Start();
                long frames = 0;
                while (voc.Status == DigitalStatus.Playing && frames < rate * 600L)
                {
                    a.Render(buf, 0, chunk);
                    frames += chunk;
                }
                long src = st.Blocks[9] != 0 ? st.SilenceSamples : st.PcmBytes + st.SilenceSamples;
                int first = entry[at + 20] | entry[at + 21] << 8;
                int tc = first + 5 < n && entry[at + first] == 1 ? entry[at + first + 4] : -1;
                long want = tc >= 0 ? (long)((double)src * rate * (256 - tc) / 1e6) : 0;
                Assert.That(frames, Is.InRange(want, want + chunk + 2), $"{name} {e.Index}: playing time");
                played++;
            }
            Assert.That(played, Is.GreaterThan(0));
        }
    }
}
