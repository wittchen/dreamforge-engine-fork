// SPDX-License-Identifier: GPL-3.0-only
// The XMIDI sequencer's message log, on the cases of revenloft-re tests/audio/t_audio.c (test_sequencer, test_volume_ramp,
// test_stop_resume) and an endless loop as the game's music has them.
using System.Text;
using DreamForge.Audio;
using NUnit.Framework;
using static DreamForge.Tests.Music.MusicFixtures;

namespace DreamForge.Tests.Music
{
    public class XmidiSequencerTests
    {
        internal static readonly byte[] S1 =
        {
            0xc1, 0x05,                         //  0 program 5 on channel 2 (index 1)
            0xb1, 0x07, 0x64,                   //  2 volume 100
            0x91, 0x3c, 0x64, 0x03,             //  5 key 60, velocity 100, 3 intervals
            0x02,                               //  9 wait 2
            0x91, 0x40, 0x5a, 0x01,             // 10 key 64, 1 interval
            0xb1, 0x74, 0x02,                   // 14 FOR, count 2
            0x91, 0x43, 0x50, 0x01,             // 17 key 67, 1 interval
            0x01,                               // 21 wait 1
            0xb1, 0x75, 0x7f,                   // 22 NEXT
            0x03,                               // 25 wait 3
            0xff, 0x2f, 0x00,                   // 26 end; 29 after it
        };

        [Test]
        public void TheNoteQueueLoopsAndEndOfTrackFollowTheDriver()
        {
            var log = new StringBuilder();
            var seq = Traced(log);
            byte[] x = MakeXmidi(new SeqDef(S1));
            Assert.That(seq.LoadGroup(x, 0, x.Length), Is.EqualTo(1));
            Assert.That(seq.Status(0), Is.EqualTo(SequenceStatus.Stopped), "registered: Stopped");
            seq.Start(0);
            for (int k = 0; k < 10; k++) seq.Service();
            // service 1: program, volume, key 60 (queue entry 0, off 3 intervals later) and the delay 2; services 2, 3 count it
            // down; service 3: key 64, FOR (count 2, at offset 14), key 67, delay 1; service 4: the queue first: 60, 64 and 67
            // off; then NEXT: count 2 -> 1, back to the FOR: key 67 again, delay 1; service 5: 67 off; NEXT: 1 -> 0, the loop
            // ends; delay 3; service 8: the end event (offset 26, 29 after it)
            Assert.That(log.ToString(), Is.EqualTo(
                "t=1 c1 05 00\nt=1 b1 07 64\nt=1 91 3c 64\nt=3 91 40 5a\nt=3 91 43 50\nt=4 81 3c 00\nt=4 81 40 00\n" +
                "t=4 81 43 00\nt=4 h=0 loop 14\nt=4 91 43 50\nt=5 81 43 00\nt=8 h=0 end 29\n"));
            Assert.That(seq.Status(0), Is.EqualTo(SequenceStatus.Done));

            // tempo 50 %: one interval every second service: interval i at service 2i, the end (interval 8) at 16
            log.Clear();
            seq.Start(0); seq.SetTempo(0, 50, 0);
            for (int k = 0; k < 20; k++) seq.Service();
            Assert.That(log.ToString(), Does.StartWith("t=12 c1 05 00\n"), "first interval at service 10 + 2");
            Assert.That(log.ToString(), Does.Contain("t=26 h=0 end 29\n"), "the end at 10 + 16");
            Assert.That(seq.Tempo(0), Is.EqualTo(50));
        }

        [Test]
        public void AVolumeRampStepsEveryTenTimesItsMillisecondsPerPercent()
        {
            byte[] s3 = { 0xb1, 0x07, 0x64, 0x7f, 0x7f, 0x7f, 0xff, 0x2f, 0x00 };
            var log = new StringBuilder();
            var seq = Traced(log);
            byte[] x = MakeXmidi(new SeqDef(s3));
            seq.LoadGroup(x, 0, x.Length);
            seq.Start(0); seq.Service();
            seq.SetVolume(0, 50, 0);                                // at once: 100 x 50 % = 50 (0x32)
            seq.SetVolume(0, 100, 1000);                            // a ramp: period 10 x 1000 / 50 = 200 units of 100 us, 83
                                                                    // per service: steps at services 4, 6, 9: 51, 52, 53 % of 100
            for (int k = 2; k <= 9; k++) seq.Service();
            Assert.That(log.ToString(), Is.EqualTo("t=1 b1 07 64\nt=1 b1 07 32\nt=4 b1 07 33\nt=6 b1 07 34\nt=9 b1 07 35\n"));
            Assert.That(seq.Volume(0), Is.EqualTo(53));
            for (int k = 0; k < 120; k++) seq.Service();            // 50 steps of 200 / 83 services: 121 services in all
            Assert.That(seq.Volume(0), Is.EqualTo(100));
        }

        [Test]
        public void StopAndResumeGiveBackAndReassertTheSequencesControllers()
        {
            byte[] s4 = { 0xc1, 0x05, 0xb1, 0x07, 0x64, 0xb1, 0x40, 0x7f, 0x91, 0x3c, 0x64, 0x81, 0x00, 0x10, 0xff, 0x2f, 0x00 };
            var log = new StringBuilder();
            var seq = Traced(log);
            seq.EventTrace = null;                                  // the template logs the MIDI messages only
            byte[] x = MakeXmidi(new SeqDef(s4));
            seq.LoadGroup(x, 0, x.Length);
            seq.Start(0); seq.Service();                            // program, volume, sustain on, key 60 for 128 intervals
            seq.Stop(0);                                            // the queue: key 60 off; sustain (127 >= 64) off
            seq.Resume(0);                                          // the logged controllers in the driver's order, then the program
            Assert.That(log.ToString(), Is.EqualTo(
                "t=1 c1 05 00\nt=1 b1 07 64\nt=1 b1 40 7f\nt=1 91 3c 64\nt=1 81 3c 00\nt=1 b1 40 00\nt=1 b1 07 64\n" +
                "t=1 b1 40 7f\nt=1 c1 05 00\n"));
            Assert.That(seq.Status(0), Is.EqualTo(SequenceStatus.Playing));
            log.Clear();
            for (int k = 2; k <= 17; k++) seq.Service();            // the delay 16 counted from service 1: the end at 17, sustain off again
            Assert.That(log.ToString(), Is.EqualTo("t=17 b1 40 00\n"));
            Assert.That(seq.Status(0), Is.EqualTo(SequenceStatus.Done));
        }

        [Test]
        public void AForWithCountZeroLoopsForEver()
        {
            byte[] s = { 0xb1, 0x74, 0x00, 0x91, 0x3c, 0x64, 0x01, 0x02, 0xb1, 0x75, 0x7f, 0xff, 0x2f, 0x00 };
            var log = new StringBuilder();
            var seq = Traced(log);
            byte[] x = MakeXmidi(new SeqDef(s));
            seq.LoadGroup(x, 0, x.Length);
            seq.Start(0);
            for (int k = 0; k < 20; k++) seq.Service();             // key 60 at services 1, 3, 5, ...; NEXT jumps back at 3, 5, ..., 19
            Assert.That(seq.Status(0), Is.EqualTo(SequenceStatus.Playing));
            Assert.That(System.Text.RegularExpressions.Regex.Matches(log.ToString(), "h=0 loop 0").Count, Is.EqualTo(9));
            Assert.That(log.ToString(), Does.Not.Contain(" end "));
        }

        [Test]
        public void ReleasingTheGroupStopsItsSongsAndForgetsThem()
        {
            var log = new StringBuilder();
            var seq = Traced(log);
            byte[] x = MakeXmidi(new SeqDef(S1), new SeqDef(new byte[] { 0xff, 0x2f, 0x00 }));
            Assert.That(seq.LoadGroup(x, 0, x.Length), Is.EqualTo(2));
            seq.Start(0); seq.Service();
            seq.ReleaseGroup();
            Assert.That(log.ToString(), Does.EndWith("t=1 81 3c 00\n"), "the queued note off");
            Assert.That((seq.Status(0), seq.Volume(0), seq.Volume(1)), Is.EqualTo((SequenceStatus.Stopped, -1, -1)));
            Assert.That(seq.LoadGroup(new byte[16], 0, 16), Is.EqualTo(-1), "no XMIDI");
        }
    }
}
