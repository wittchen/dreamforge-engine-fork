// SPDX-License-Identifier: GPL-3.0-only
// The whole music path, sequencer, FM model, OPL chip and the audio context's resampling and mixing, against the PCM checksums
// revenloft-re prints for its render_song (tests/audio/t_audio.c test_pcm, tests/audio/expected/t_audio.txt). The inputs are
// built by the test; nothing comes from game data.
using DreamForge.Audio;
using DreamForge.Audio.Music;
using DreamForge.Audio.Opl;
using NUnit.Framework;
using static DreamForge.Tests.Music.MusicFixtures;

namespace DreamForge.Tests.Music
{
    public class RenderedMusicTests
    {
        static readonly byte[] TimbA = { 2, 0, 5, 0, 36, 127 };    // (patch 5, bank 0), (patch 36, bank 127)

        /// <summary>render_song: S1 with T1 and T2, tempo 25 %, one second; FNV-1a 64 over the frames' bytes, low byte first.</summary>
        static ulong RenderSong(IOplChip chip, int rate, out double energy, out uint services)
        {
            var seq = new XmidiSequencer(chip, null);
            byte[] x = MakeXmidi(new SeqDef(XmidiSequencerTests.S1, TimbA));
            seq.LoadGroup(x, 0, x.Length);
            seq.Fm.InstallTimbre(0, 5, T1, 0); seq.Fm.InstallTimbre(127, 36, T2, 0);
            seq.SetTempo(0, 25, 0);                                 // slow: S1 lasts 32 services
            seq.Start(0);
            var ctx = new AudioContext(rate, seq, new VocPlayer(rate));
            ulong hash = 0xcbf29ce484222325UL;
            var buf = new short[2 * 4800];
            int left = rate; double e = 0;
            while (left > 0)
            {
                int n = left < 4800 ? left : 4800;
                ctx.Render(buf, 0, n);
                for (int k = 0; k < 2 * n; k++)
                {
                    hash = (hash ^ (byte)(buf[k] & 0xff)) * 0x100000001b3UL;
                    hash = (hash ^ (byte)((ushort)buf[k] >> 8)) * 0x100000001b3UL;
                    e += (double)buf[k] * buf[k];
                }
                left -= n;
            }
            energy = e / (2.0 * rate);
            services = ctx.Services;
            return hash;
        }

        [TestCase(2, 44100, 0x8bcef36f33d19865UL)]
        [TestCase(2, 22050, 0x169070096f055f5dUL)]
        [TestCase(2, 48000, 0x37e0bb86834722e1UL)]
        [TestCase(3, 44100, 0x34c90cabce762ac5UL)]
        public void OneSecondOfMusicHashesAsRevenloftRePrintsIt(int opl, int rate, ulong expected)
        {
            IOplChip chip = opl == 3 ? new Ymf262() : (IOplChip)new Ym3812();
            ulong hash = RenderSong(chip, rate, out double energy, out uint services);
            Assert.That(services, Is.EqualTo(120u), "1 s = 120 services");
            Assert.That(energy, Is.GreaterThan(1e4), "not silent");
            Assert.That(hash.ToString("x16"), Is.EqualTo(expected.ToString("x16")));
        }

        [Test]
        public void WithoutAChipTheSequenceRunsInSilence()
        {
            RenderSong(null, 44100, out double energy, out uint services);
            Assert.That((energy, services), Is.EqualTo((0.0, 120u)));
        }
    }
}
