// SPDX-License-Identifier: GPL-3.0-only
// The OPL core (DreamForge.Audio.Opl, a C# translation of ymfm) checked without ears: register scripts made here, byte
// by byte, rendered at the chip's rate and hashed as revenloft-re's tests/audio/t_audio.c hashes PCM (FNV-1a 64 over
// the 16-bit samples, low byte first, left then right). Nothing here comes from game data.
//
// The expected hashes are ymfm's own output for the same scripts (see ScriptHashes). revenloft-re's own PCM hashes
// (tests/audio/expected/t_audio.txt, "hash") are taken behind its sequencer, FM driver model and resampler, so they
// cannot be compared at the chip alone.
using System;
using System.Collections.Generic;
using DreamForge.Audio;
using DreamForge.Audio.Opl;
using NUnit.Framework;

namespace DreamForge.Tests.Audio
{
    public class OplChipTests
    {
        /// <summary>One register write before sample <see cref="At"/> is generated; register -1 means a reset of the chip.</summary>
        public readonly struct OplWrite
        {
            public readonly int At;
            public readonly int Register;
            public readonly int Value;
            public OplWrite(int at, int register, int value) { At = at; Register = register; Value = value; }
        }

        /// <summary>A register script: which chip, the writes in time order and how many samples to render.</summary>
        public sealed class OplScript
        {
            public readonly string Name;
            public readonly bool Opl3;
            public readonly int Samples;
            public readonly List<OplWrite> Writes = new List<OplWrite>();
            int _at;

            public OplScript(string name, bool opl3, int samples) { Name = name; Opl3 = opl3; Samples = samples; }

            /// <summary>The following writes happen before sample <paramref name="at"/>.</summary>
            public OplScript At(int at) { _at = at; return this; }

            public OplScript W(int register, int value) { Writes.Add(new OplWrite(_at, register, value)); return this; }

            /// <summary>A reset of the chip (<see cref="IOplChip.Reset"/>) at this point.</summary>
            public OplScript Reset() { Writes.Add(new OplWrite(_at, -1, 0)); return this; }

            /// <summary>
            /// An operator's five registers at offset <paramref name="o"/>: AM/VIB/EG/KSR/MULT, KSL/TL, AR/DR, SL/RR, waveform.
            /// </summary>
            public OplScript Op(int o, int avekm, int ksltl, int ardr, int slrr, int ws) =>
                W(0x20 + o, avekm).W(0x40 + o, ksltl).W(0x60 + o, ardr).W(0x80 + o, slrr).W(0xe0 + o, ws);

            /// <summary>A channel's frequency and key-on: register A0 (fnum low) and B0 (key-on, block, fnum high).</summary>
            public OplScript Note(int ch, int fnumLow, int b0) => W(0xa0 + ch, fnumLow).W(0xb0 + ch, b0);

            public override string ToString() => Name;
        }

        /// <summary>Renders <paramref name="script"/> on a fresh chip and returns the FNV-1a 64 hash and the summed energy.</summary>
        public static (ulong Hash, double Energy) Render(OplScript script)
        {
            IOplChip chip = script.Opl3 ? new Ymf262() : (IOplChip)new Ym3812();
            ulong hash = 0xcbf29ce484222325UL;
            double energy = 0;
            int next = 0;
            for (int s = 0; s < script.Samples; s++)
            {
                while (next < script.Writes.Count && script.Writes[next].At == s)
                {
                    if (script.Writes[next].Register < 0)
                        chip.Reset();
                    else
                        chip.Write(script.Writes[next].Register, script.Writes[next].Value);
                    next++;
                }
                chip.Sample(out int left, out int right);
                hash = Fnv(hash, (short)left);
                hash = Fnv(hash, (short)right);
                energy += (double)left * left + (double)right * right;
            }
            return (hash, energy);
        }

        static ulong Fnv(ulong h, short sample)
        {
            h = (h ^ (byte)(sample & 0xff)) * 0x100000001b3UL;
            h = (h ^ (byte)((ushort)sample >> 8)) * 0x100000001b3UL;
            return h;
        }

        const int Len = 16384;      // a third of a second at 49716 Hz; one full period of both LFOs (13440 and 8192 samples)

        /// <summary>The register scripts; each reaches other branches of the core (named in its comment).</summary>
        public static IEnumerable<OplScript> Scripts()
        {
            // OPL2, a 2-operator FM note with revenloft-re's timbre T1 (tests/audio/t_audio.c), key-on and release;
            // the waveform registers are written without the waveform enable bit, so they must not count; a write to
            // 0x1A0 while the note sounds, which the OPL2 ignores (taken as 0xA0 it would change the note's frequency)
            yield return new OplScript("opl2-fm-note", false, Len)
                .Op(0, 0x21, 0x8f, 0xf2, 0x74, 0x01).W(0xc0, 0x0a).Op(3, 0x01, 0x00, 0xf4, 0x56, 0x00)
                .Note(0, 0x41, 0x32)
                .At(4000).W(0x1a0, 0xff)
                .At(8000).W(0xb0, 0x12);

            // OPL2, waveforms 1-3, an additive channel, feedback 7 with multiple 15, a frequency change while keyed
            yield return new OplScript("opl2-additive-waveforms", false, Len)
                .W(0x01, 0x20)
                .Op(1, 0x01, 0x10, 0xf0, 0x07, 0x02).Op(4, 0x02, 0x00, 0xc3, 0x17, 0x03).W(0xc1, 0x01).Note(1, 0x98, 0x31)
                .Op(2, 0x0f, 0x05, 0xa5, 0x22, 0x01).Op(5, 0x2a, 0x40, 0xb4, 0x35, 0x01).W(0xc2, 0x0e).Note(2, 0x20, 0x2d)
                .At(6000).W(0xb1, 0x11)
                .At(9000).Note(2, 0x80, 0x35)
                .At(12000).W(0xb2, 0x15);

            // OPL2, deep tremolo and vibrato over both halves of their periods, note select, key scale level 3 and key
            // scale rate at block 7, a modulator with a decaying (non-sustained) envelope, a low note at block 0 with
            // vibrato only; then shallow depths; the carriers are sustained, so all of it is heard
            yield return new OplScript("opl2-lfo-ksl-ksr", false, Len)
                .W(0x01, 0x20).W(0xbd, 0xc0).W(0x08, 0x40)
                .Op(0x08, 0xf1, 0xc8, 0xa4, 0x46, 0x00).Op(0x0b, 0xf2, 0x80, 0x86, 0x9a, 0x00).W(0xc3, 0x04).Note(3, 0xff, 0x3f)
                .Op(0x09, 0x41, 0x3f, 0xff, 0x0f, 0x00).Op(0x0c, 0x61, 0x00, 0xff, 0x0f, 0x00).W(0xc4, 0x01).Note(4, 0x50, 0x21)
                .At(5000).W(0xbd, 0x00)
                .At(14000).W(0xb3, 0x1f).W(0xb4, 0x01);

            // OPL2 rhythm mode: bass drum, snare, tom, cymbal, hi-hat with the noise generator; mode register writes,
            // which no sample depends on; a write to 0x1BD while the drums sound, which the OPL2 ignores (taken as 0xBD it
            // would end the rhythm mode)
            yield return new OplScript("opl2-rhythm", false, Len)
                .W(0x01, 0x20)
                .Op(0x10, 0x01, 0x00, 0xf8, 0x77, 0x00).Op(0x13, 0x01, 0x00, 0xf6, 0x57, 0x00).W(0xc6, 0x0c)
                .Op(0x11, 0x01, 0x00, 0xf9, 0x77, 0x00).Op(0x14, 0x01, 0x00, 0xf7, 0x66, 0x00).W(0xc7, 0x00)
                .Op(0x12, 0x05, 0x00, 0xf8, 0x55, 0x00).Op(0x15, 0x01, 0x00, 0xf5, 0x55, 0x00).W(0xc8, 0x00)
                .Note(6, 0x57, 0x09).Note(7, 0x03, 0x0a).Note(8, 0x41, 0x0e)
                .W(0xbd, 0x3f)
                .At(3000).W(0xbd, 0x20)
                .At(4000).W(0xbd, 0x35)
                .At(5000).W(0x1bd, 0x00)
                .At(8000).W(0x04, 0x60).W(0x04, 0x80).W(0xbd, 0x2a)
                .At(12000).W(0xbd, 0x00);

            // OPL2, all nine channels additive at full level: the DAC's 16-bit limit and its truncation (a channel's own
            // clip cannot be reached on the OPL: one operator gives at most 8168); channel 4 released later
            var loud2 = new OplScript("opl2-loud", false, Len);
            for (int ch = 0; ch < 9; ch++)
            {
                int o = ch % 3 + 8 * (ch / 3);
                loud2.Op(o, 0x21, 0x00, 0xf0, 0x05, 0x00).Op(o + 3, 0x21, 0x00, 0xf0, 0x05, 0x00).W(0xc0 + ch, 0x01).Note(ch, 0x81, 0x32);
            }
            loud2.At(9000).W(0xb4, 0x12);
            yield return loud2;

            // OPL2 edge cases: key scale level clipped at 0 (low block), multiples 0, 11, 13 and 14, sustain level 15,
            // an attack rate raised to 15 during the attack; rhythm mode with the bass drum's connection bit set, a melodic
            // channel sounding beside the drums and a normal key-on on a drum channel; then a reset of the sounding chip
            // (envelope counter, LFOs and noise run on) and a new note with tremolo and vibrato beside the hi-hat
            yield return new OplScript("opl2-edges", false, Len)
                .W(0x01, 0x20)
                .Op(0x00, 0x20, 0xc0, 0x6f, 0xf2, 0x00).Op(0x03, 0x2b, 0x80, 0x5f, 0xf3, 0x01).W(0xc0, 0x02).Note(0, 0x10, 0x25)
                .Op(0x01, 0x2d, 0x40, 0xf2, 0x14, 0x02).Op(0x04, 0x3e, 0x00, 0x3f, 0x24, 0x00).W(0xc1, 0x01).Note(1, 0x60, 0x2a)
                .At(200).W(0x64, 0xf0)
                .At(2000)
                .Op(0x10, 0x01, 0x00, 0xf8, 0x77, 0x00).Op(0x13, 0x01, 0x00, 0xf6, 0x57, 0x00).W(0xc6, 0x0d)
                .Op(0x11, 0x01, 0x00, 0xf9, 0x77, 0x00).Op(0x14, 0x01, 0x00, 0xf7, 0x66, 0x00).W(0xc7, 0x00)
                .Op(0x12, 0x05, 0x00, 0xf8, 0x55, 0x00).Op(0x15, 0x01, 0x00, 0xf5, 0x55, 0x00).W(0xc8, 0x00)
                .Note(6, 0x57, 0x09).Note(7, 0x03, 0x2a).Note(8, 0x41, 0x0e)
                .W(0xbd, 0x3f)
                .At(7000).Reset()
                .At(7500).W(0x01, 0x20).W(0xbd, 0xe1)
                .Op(0x02, 0xe1, 0x10, 0xf4, 0x44, 0x01).Op(0x05, 0xe1, 0x00, 0xf4, 0x44, 0x00).W(0xc2, 0x08).Note(2, 0x81, 0x32)
                .Op(0x11, 0x21, 0x00, 0xf9, 0x07, 0x00).Note(7, 0x03, 0x0a);

            // OPL3 with the NEW flag: waveforms 4-7, channels on both register arrays, output bits A, B, C, D and none,
            // a muted channel with feedback 7 that is routed later
            yield return new OplScript("opl3-2op-pan-waveforms", true, Len)
                .W(0x105, 0x01)
                .Op(0x000, 0x01, 0x10, 0xf2, 0x54, 0x04).Op(0x003, 0x01, 0x00, 0xf2, 0x54, 0x05).W(0xc0, 0x16).Note(0, 0x44, 0x32)
                .Op(0x100, 0x02, 0x08, 0xe3, 0x35, 0x06).Op(0x103, 0x01, 0x04, 0xe3, 0x35, 0x07).W(0x1c0, 0x21).Note(0x100, 0x8a, 0x2e)
                .Op(0x101, 0x03, 0x1a, 0xf1, 0x13, 0x03).Op(0x104, 0x01, 0x00, 0xf1, 0x13, 0x01).W(0x1c1, 0xf4).Note(0x101, 0x30, 0x36)
                .Op(0x001, 0x01, 0x00, 0xf0, 0x00, 0x00).Op(0x004, 0x01, 0x00, 0xf0, 0x00, 0x00).W(0xc1, 0x0e).Note(1, 0x10, 0x31)
                .At(6000).W(0xc1, 0x3e)
                .At(11000).W(0xb0, 0x12).W(0x1b0, 0x0e).W(0x1b1, 0x16);

            // OPL3 4-operator channels: algorithms 8, 9, 10 and 11 (C0 and C3 connection bits), one of them without
            // output bits for a while, then the pairs unlinked again while the notes sound
            var four = new OplScript("opl3-4op", true, Len).W(0x105, 0x01).W(0x104, 0x3f);
            int[][] ops = { new[] { 0x00, 0x03, 0x08, 0x0b }, new[] { 0x01, 0x04, 0x09, 0x0c }, new[] { 0x02, 0x05, 0x0a, 0x0d }, new[] { 0x100, 0x103, 0x108, 0x10b } };
            int[] chans = { 0x000, 0x001, 0x002, 0x100 };
            int[][] connections = { new[] { 0x30, 0x00 }, new[] { 0x31, 0x00 }, new[] { 0x30, 0x01 }, new[] { 0x31, 0x01 } };
            for (int c = 0; c < 4; c++)
            {
                for (int k = 0; k < 4; k++)
                    four.Op(ops[c][k], 0x01 + k, 0x08 * k, 0xf3 - k, 0x45, k);
                four.W(0xc0 + chans[c], connections[c][0] | (c << 1)).W(0xc3 + chans[c], connections[c][1]).Note(chans[c], 0x40 + 0x20 * c, 0x31);
            }
            four.At(4000).W(0xc2, 0x04).At(6000).W(0xc2, 0x34);
            four.At(8000).W(0x104, 0x00).At(12000).W(0xb0, 0x11).W(0x1b0, 0x11);
            yield return four;

            // OPL3 rhythm mode with the NEW flag and output bits on channels 6-8
            yield return new OplScript("opl3-rhythm", true, Len)
                .W(0x105, 0x01)
                .Op(0x10, 0x01, 0x00, 0xf8, 0x77, 0x00).Op(0x13, 0x01, 0x00, 0xf6, 0x57, 0x00).W(0xc6, 0x1c)
                .Op(0x11, 0x01, 0x00, 0xf9, 0x77, 0x00).Op(0x14, 0x01, 0x00, 0xf7, 0x66, 0x02).W(0xc7, 0x20)
                .Op(0x12, 0x05, 0x00, 0xf8, 0x55, 0x06).Op(0x15, 0x01, 0x00, 0xf5, 0x55, 0x00).W(0xc8, 0x30)
                .Note(6, 0x57, 0x09).Note(7, 0x03, 0x0a).Note(8, 0x41, 0x0e)
                .W(0xbd, 0xff)
                .At(6000).W(0xbd, 0x2f)
                .At(10000).W(0xbd, 0x20);

            // OPL3 before the NEW flag: a high-port write falls back to the first array (except 0x105), both outputs
            // carry every channel, waveform 6 is read with two bits (2); then NEW on and the second array reached
            yield return new OplScript("opl3-before-new", true, Len)
                .Op(0x000, 0x21, 0x8f, 0xf2, 0x74, 0x01).Op(0x003, 0x01, 0x00, 0xf4, 0x56, 0x06).W(0xc0, 0x0a)
                .W(0x1a0, 0x41).W(0x1b0, 0x32)
                .At(6000).W(0x105, 0x01)
                .Op(0x100, 0x01, 0x00, 0xf4, 0x56, 0x00).Op(0x103, 0x01, 0x00, 0xf4, 0x56, 0x00).W(0x1c0, 0x31).Note(0x100, 0x41, 0x2e);

            // OPL3, all 18 channels additive at full level: the 16-bit limit after the sum; 70000 samples, past the
            // wrap of the vibrato counter (65536) and of the phase accumulators, with vibrato and tremolo on
            var loud3 = new OplScript("opl3-loud", true, 70000).W(0x105, 0x01).W(0xbd, 0xc0);
            for (int ch = 0; ch < 18; ch++)
            {
                int hi = ch / 9 * 0x100, c = ch % 9, o = hi + c % 3 + 8 * (c / 3);
                loud3.Op(o, 0xc1, 0x00, 0xf0, 0x00, 0x00).Op(o + 3, 0xcf, 0x00, 0xf0, 0x00, 0x00).W(0xc0 + hi + c, 0x31).Note(hi + c, 0x81, 0x32);
            }
            yield return loud3;
        }

        /// <summary>
        /// The hash of each script as ymfm itself renders it: an unchanged copy of ymfm (commit 30a28718, from
        /// revenloft-re src/thirdparty/ymfm) compiled with Apple clang 21 (-std=c++14 -O1) into a throw-away program
        /// that ran these scripts through revenloft-re's wrapper logic (pfa_opl.cpp) on 20.12.2026. Equal hashes mean
        /// the port gives the same bits as ymfm for every sample of these scripts.
        /// </summary>
        static readonly Dictionary<string, ulong> ScriptHashes = new Dictionary<string, ulong>
        {
            ["opl2-fm-note"] = 0xa0b4d13abc47a951,
            ["opl2-additive-waveforms"] = 0x48fa275ab7e68ba9,
            ["opl2-lfo-ksl-ksr"] = 0x4f2d47641f7cc611,
            ["opl2-rhythm"] = 0x1a381d73c6ceadb9,
            ["opl2-loud"] = 0x90ac5380de215a9d,
            ["opl2-edges"] = 0xad1ace7aa5d7bc71,
            ["opl3-2op-pan-waveforms"] = 0xdf42165f69ec94fd,
            ["opl3-4op"] = 0x1113e19c272affd9,
            ["opl3-rhythm"] = 0x2b4b5753de5647f9,
            ["opl3-before-new"] = 0xfaf19157cb6095c9,
            ["opl3-loud"] = 0x8ff8802424611459,
        };

        [TestCaseSource(nameof(Scripts))]
        public void AScriptRendersTheSameSamples(OplScript script)
        {
            var (hash, energy) = Render(script);
            Assert.That(energy, Is.GreaterThan(0), script.Name + " is silent");
            Assert.That(ScriptHashes.ContainsKey(script.Name), Is.True, $"{script.Name}: no hash yet, got 0x{hash:x16}");
            Assert.That(hash, Is.EqualTo(ScriptHashes[script.Name]), $"{script.Name}: got 0x{hash:x16}");
        }

        /// <summary>
        /// Smoke test of both chips as the audio engine uses them: a sustained note still sounds just before key-off,
        /// and after key-off with release rate 15 the output is exactly 0 again.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ANoteSoundsAndFallsSilentAfterKeyOff(bool opl3)
        {
            IOplChip chip = opl3 ? new Ymf262() : (IOplChip)new Ym3812();
            Assert.That(chip.Clock / chip.Divider, Is.EqualTo(49715u));     // 49715.9 Hz, the chip's rate
            if (opl3)
                chip.Write(0x105, 0x01);
            chip.Write(0x20, 0x21); chip.Write(0x40, 0x10); chip.Write(0x60, 0xf0); chip.Write(0x80, 0x0f);
            chip.Write(0x23, 0x21); chip.Write(0x43, 0x00); chip.Write(0x63, 0xf0); chip.Write(0x83, 0x0f);
            chip.Write(0xc0, 0x30);
            chip.Write(0xa0, 0x41); chip.Write(0xb0, 0x32);

            long late = 0;
            for (int s = 0; s < 2000; s++)
            {
                chip.Sample(out int l, out int r);
                if (s >= 1900)
                    late = Math.Max(late, Math.Abs((long)l) + Math.Abs((long)r));
            }
            Assert.That(late, Is.GreaterThan(1000), "the sustained note has fallen silent before key-off");

            chip.Write(0xb0, 0x12);
            for (int s = 0; s < 2000; s++)
                chip.Sample(out _, out _);
            chip.Sample(out int left, out int right);
            Assert.That((left, right), Is.EqualTo((0, 0)));
        }
    }
}
