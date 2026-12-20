// SPDX-License-Identifier: GPL-3.0-only
// The FM driver model's register writes and timbre cache, on the cases of revenloft-re tests/audio/t_audio.c (test_timbres,
// test_opl_writes, test_stealing), against a chip that records its writes.
using DreamForge.Audio;
using DreamForge.Audio.Music;
using DreamForge.Formats;
using NUnit.Framework;
using static DreamForge.Tests.Music.MusicFixtures;

namespace DreamForge.Tests.Music
{
    public class FmDriverTests
    {
        static readonly byte[] E1 = { 0xc1, 0x05, 0xb1, 0x07, 0x64, 0x91, 0x3c, 0x64, 0x03, 0x02, 0x91, 0x40, 0x5a, 0x81, 0x01, 0x7f, 0x7f, 0x05, 0xff, 0x2f, 0x00 };
        static readonly byte[] TimbA = { 2, 0, 5, 0, 36, 127 };    // (patch 5, bank 0), (patch 36, bank 127)

        [Test]
        public void ASongsMissingTimbresAreRequestedAndInstalledFromTheLibrary()
        {
            byte[] x = MakeXmidi(new SeqDef(E1, TimbA));
            var seq = new XmidiSequencer(new RecordingChip(OplKind.Opl2), null);
            seq.LoadGroup(x, 0, x.Length);
            Assert.That(seq.TimbreRequest(0), Is.EqualTo(0x0005), "first bank 0 patch 5");
            seq.Fm.InstallTimbre(0, 5, T1, 0);
            Assert.That(seq.TimbreRequest(0), Is.EqualTo(0x7f24), "then bank 127 patch 36");
            seq.Fm.InstallTimbre(127, 36, T2, 0);
            Assert.That(seq.TimbreRequest(0), Is.EqualTo(0xffff), "then none");
            Assert.That((seq.Fm.TimbreStatus(0, 5), seq.Fm.TimbreStatus(127, 36), seq.Fm.TimbreStatus(1, 1)), Is.EqualTo((1, 15, 0)), "cache offsets + 1");

            var withLibrary = new XmidiSequencer(new RecordingChip(OplKind.Opl2), new TimbreLibrary(MakeLibrary((127, 36, T2), (0, 5, T1))));
            withLibrary.LoadGroup(x, 0, x.Length);
            Assert.That((withLibrary.TimbreRequest(0), withLibrary.Fm.TimbreStatus(0, 5), withLibrary.Fm.TimbreStatus(127, 36)),
                        Is.EqualTo((0xffff, 1, 15)), "LoadGroup installs them in the TIMB order");
        }

        [Test]
        public void ATimbreTheCacheCannotHoldDoesNotStopTheGroupLoading()
        {
            var big = new byte[3600];                               // bigger than the 3584-byte cache
            big[0] = 3600 & 0xff; big[1] = 3600 >> 8;
            byte[] x = MakeXmidi(new SeqDef(E1, TimbA));
            var seq = new XmidiSequencer(new RecordingChip(OplKind.Opl2), new TimbreLibrary(MakeLibrary((0, 5, big), (127, 36, T2))));
            var load = System.Threading.Tasks.Task.Run(() => seq.LoadGroup(x, 0, x.Length));
            Assert.That(load.Wait(10000), Is.True, "the loading ends");
            Assert.That((load.Result, seq.TimbreRequest(0)), Is.EqualTo((1, 0x0005)), "the song stays with its timbre missing");
        }

        [Test]
        public void TheCacheEvictsTheLeastRecentlyUsedUnprotectedTimbre()
        {
            var fm = new FmDriver(new RecordingChip(OplKind.Opl2));
            for (int k = 0; k < 192; k++) fm.InstallTimbre(2, k, T1, 0);
            Assert.That((fm.TimbreStatus(2, 0), fm.TimbreStatus(2, 191)), Is.EqualTo((1, 191 * 14 + 1)), "192 resident");
            fm.Midi(0xb1, 114, 2); fm.Midi(0xc1, 1, 0); fm.Midi(0xb1, 113, 127);   // channel 2 plays (2, 1) and protects it
            fm.InstallTimbre(3, 0, T1, 0);                          // evicts (2, 0): the oldest
            fm.InstallTimbre(3, 1, T1, 0);                          // (2, 1) protected: evicts (2, 2)
            Assert.That(fm.TimbreStatus(2, 0), Is.EqualTo(0));
            Assert.That(fm.TimbreStatus(2, 2), Is.EqualTo(0));
            Assert.That(fm.TimbreStatus(3, 0) != 0 && fm.TimbreStatus(3, 1) != 0, Is.True);
            Assert.That(fm.TimbreStatus(2, 1), Is.EqualTo(1), "(2, 1) moved down to offset 0 when (2, 0) left");
        }

        [Test]
        public void Opl2NotesWriteTheDriversRegisters()
        {
            var chip = new RecordingChip(OplKind.Opl2);
            var seq = new XmidiSequencer(chip, null);
            // reset_synth: registers 01..f5 once each; the driver's defaults touch no voice
            Assert.That(chip.Writes, Is.EqualTo(245));
            string init = chip.Log.ToString();
            Assert.That(init, Does.StartWith("001=20\n002=00\n003=00\n004=60\n"));
            foreach (string w in new[] { "020=01\n", "040=3f\n", "060=ff\n", "080=0f\n", "0bd=c0\n", "0f5=00\n" }) Assert.That(init, Does.Contain(w));

            seq.Fm.InstallTimbre(0, 5, T1, 0);
            seq.Fm.Midi(0xc1, 5, 0);                                // channel 2: program 5 = T1
            chip.Clear();
            seq.Fm.Midi(0x91, 60, 127);
            // slot 0, voice 0 (operators 0 and 3); level 127: 20 = 21, 23 = 01; 40: modulator not scaled (FM) 8f; 43: carrier
            // 63 x 127 / 127 -> 00; envelopes; e3 carrier wave 00, e0 modulator 01; c0 feedback 5 FM 0a; key 60 - 12 = 48:
            // octave 4, half-tone 0: F-number 0x2b2 block 3 + key on: a0 = b2, b0 = 2e
            Assert.That(chip.Log.ToString(), Is.EqualTo("020=21\n023=01\n040=8f\n043=00\n060=f2\n063=f4\n080=74\n083=56\n0e3=00\n0e0=01\n0c0=0a\n0a0=b2\n0b0=2e\n"));
            chip.Clear();
            seq.Fm.Midi(0x81, 60, 0);
            Assert.That(chip.Log.ToString(), Is.EqualTo("0b0=0e\n"), "note off: b0 with key on cleared");
            seq.Fm.Midi(0xe1, 0x00, 0x60);                          // pitch wheel 0x3000: +6 semitones
            chip.Clear();
            seq.Fm.Midi(0x91, 60, 64);
            // the circular search: voice 1; velocity 64 -> 106; carrier 63 x 106 / 127 = 52 -> 0b; key 66: F-number 0x3cf block 3
            Assert.That(chip.Log.ToString(), Is.EqualTo("021=21\n024=01\n041=8f\n044=0b\n061=f2\n064=f4\n081=74\n084=56\n0e4=00\n0e1=01\n0c1=0a\n0a1=cf\n0b1=2f\n"));
            chip.Clear();
            seq.Fm.Midi(0xb1, 7, 64);                               // volume 64: level 64 x 127 -> 64, x 106 -> 54; carrier 26 -> 25
            Assert.That(chip.Log.ToString(), Is.EqualTo("041=8f\n044=25\n"));
        }

        [Test]
        public void RhythmTheUpperTableHalfAndSustainWriteAsTheDriverDoes()
        {
            var chip = new RecordingChip(OplKind.Opl2);
            var fm = new FmDriver(chip);
            fm.Midi(0xb1, 7, 127); fm.Midi(0xb1, 11, 127); fm.Midi(0xb9, 7, 127); fm.Midi(0xb9, 11, 127);
            fm.Midi(0xe1, 0x00, 0x40); fm.Midi(0xe9, 0x00, 0x40);  // wheels centred, as the sequencer's start sends them
            fm.InstallTimbre(0, 5, T1, 0); fm.InstallTimbre(127, 36, T2, 0);
            fm.Midi(0xc1, 5, 0);
            chip.Clear();
            fm.Midi(0x91, 67, 127);                                 // half-tone 7: table entry 0xfe05, negative: block 3 + 1, F-number 0x205
            Assert.That(chip.Log.ToString(), Does.EndWith("0a0=05\n0b0=32\n"));
            fm.Midi(0x81, 67, 0);
            chip.Clear();
            fm.Midi(0x99, 36, 127);                                 // rhythm: timbre (127, 36), sounding at its transpose byte 48; additive, both scaled
            Assert.That(chip.Log.ToString(), Is.EqualTo("021=01\n024=01\n041=10\n044=00\n061=f8\n064=f8\n081=77\n084=77\n0e4=00\n0e1=00\n0c1=01\n0a1=b2\n0b1=2a\n"));
            fm.Midi(0x89, 36, 0);
            fm.Midi(0xb1, 64, 127);                                 // sustain on: the key off writes nothing
            fm.Midi(0x91, 60, 127);
            chip.Clear();
            fm.Midi(0x81, 60, 0);
            Assert.That(chip.Log.ToString(), Is.Empty, "held by the pedal");
            fm.Midi(0xb1, 64, 0);                                   // pedal released: now the key off
            Assert.That(chip.Log.ToString(), Is.EqualTo("0b2=0e\n"));
        }

        [Test]
        public void ASongNeedingMoreTimbresThanTheCacheHoldsDoesNotStopTheGroupLoading()
        {
            var timb = new byte[2 + 2 * 193];
            timb[0] = 193;
            var entries = new (int, int, byte[])[193];
            for (int k = 0; k < 193; k++) { timb[2 + 2 * k] = (byte)(k % 128); timb[3 + 2 * k] = (byte)(k / 128 + 2); entries[k] = (k / 128 + 2, k % 128, T1); }
            byte[] x = MakeXmidi(new SeqDef(E1, timb));
            var seq = new XmidiSequencer(new RecordingChip(OplKind.Opl2), new TimbreLibrary(MakeLibrary(entries)));
            var load = System.Threading.Tasks.Task.Run(() => seq.LoadGroup(x, 0, x.Length));
            Assert.That(load.Wait(10000), Is.True, "the loading ends after as many installs as the TIMB chunk has entries");
            Assert.That(load.Result, Is.EqualTo(1));
        }

        [Test]
        public void Opl3InitialisesBothArraysAndPansWithTheConnectionRegister()
        {
            var chip = new RecordingChip(OplKind.Opl3);
            var seq = new XmidiSequencer(chip, null);
            string init = chip.Log.ToString();
            Assert.That(chip.Writes, Is.EqualTo(2 + 245 + 245));
            Assert.That(init, Does.StartWith("105=01\n104=00\n001=20\n"));
            Assert.That(init, Does.Contain("1bd=00\n").And.Contain("0bd=c0\n"));
            seq.Fm.InstallTimbre(0, 5, T1, 0);
            seq.Fm.Midi(0xc1, 5, 0);
            seq.Fm.Midi(0xb1, 10, 20);                              // pan 20 <= 27: right only
            chip.Clear();
            seq.Fm.Midi(0x91, 60, 127);
            Assert.That(chip.Log.ToString(), Does.Contain("0c0=2a\n"), "pan 20: c0 = 0a | 30 & ef");
            seq.Fm.Midi(0xb1, 10, 110);                             // >= 100: left only
            Assert.That(chip.Log.ToString(), Does.Contain("0c0=1a\n"), "pan 110: c0 = 1a");
        }

        [Test]
        public void ANoteOfAnEmptierChannelStealsTheLowestVoice()
        {
            // 9 notes of channel 2 hold the OPL2's 9 voices; a note of channel 3: priority 32767 - 0 above the voiced slots'
            // 32767 - 9, so the lowest voiced slot (the last of equals: slot 8, voice 8) is keyed off and its voice re-assigned
            var chip = new RecordingChip(OplKind.Opl2);
            var fm = new FmDriver(chip);
            fm.InstallTimbre(0, 5, T1, 0);
            fm.Midi(0xc1, 5, 0); fm.Midi(0xc2, 5, 0);
            for (int k = 0; k < 9; k++) fm.Midi(0x91, 40 + k, 100);
            chip.Clear();
            fm.Midi(0x92, 70, 100);
            string w = chip.Log.ToString();
            Assert.That(w, Does.StartWith("0b8=").And.Contain("0a8="), "voice 8 keyed off, then set to the new note");
            Assert.That(w, Does.Not.Contain("0b7="));
        }
    }
}
