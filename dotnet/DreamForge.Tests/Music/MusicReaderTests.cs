// SPDX-License-Identifier: GPL-3.0-only
// The XMIDI reader and the timbre library's reader, on the cases of revenloft-re tests/audio/t_audio.c (test_parsers, test_gtl).
using System.Collections.Generic;
using DreamForge.Formats;
using NUnit.Framework;
using static DreamForge.Tests.Music.MusicFixtures;

namespace DreamForge.Tests.Music
{
    public class MusicReaderTests
    {
        static readonly byte[] E1 = { 0xc1, 0x05, 0xb1, 0x07, 0x64, 0x91, 0x3c, 0x64, 0x03, 0x02, 0x91, 0x40, 0x5a, 0x81, 0x01, 0x7f, 0x7f, 0x05, 0xff, 0x2f, 0x00 };
        static readonly byte[] E2 = { 0xb2, 0x73, 0x00, 0x92, 0x32, 0x50, 0x0a, 0x05, 0xff, 0x2f, 0x00 };
        static readonly byte[] TimbA = { 2, 0, 5, 0, 36, 127 };    // count 2: (patch 5, bank 0), (patch 36, bank 127)

        [Test]
        public void XmidiSequencesAreFoundAsTheDriverCountsThem()
        {
            byte[] x = MakeXmidi(new SeqDef(E1, TimbA), new SeqDef(E2));
            Assert.That(XmidiFile.Count(x, 0, x.Length), Is.EqualTo(2), "XDIR + CAT with two sequences");

            Assert.That(XmidiFile.Find(x, 0, x.Length, 0, out var s0), Is.True);
            Assert.That(s0.TimbSize, Is.EqualTo(6));
            Assert.That(x[s0.TimbAt + 2], Is.EqualTo(5), "sequence 0: its TIMB");
            Assert.That(x[s0.EvntAt..(s0.EvntAt + s0.EvntSize)], Is.EqualTo(E1), "sequence 0: its EVNT");
            Assert.That(s0.RbrnAt, Is.EqualTo(-1));

            Assert.That(XmidiFile.Find(x, 0, x.Length, 1, out var s1), Is.True);
            Assert.That((s1.TimbAt, s1.EvntSize), Is.EqualTo((-1, E2.Length)), "sequence 1: EVNT only");
            Assert.That(XmidiFile.Find(x, 0, x.Length, 2, out _) || XmidiFile.Find(x, 0, x.Length, -1, out _), Is.False, "no sequence 2, no -1");
            Assert.That(XmidiFile.Find(x, 0, x.Length - 10, 1, out _), Is.False, "a truncated file: the last sequence is not found");

            var lone = new List<byte>();
            PutFormXmid(lone, new SeqDef(E2));
            byte[] y = lone.ToArray();
            Assert.That(XmidiFile.Count(y, 0, y.Length), Is.EqualTo(1));
            Assert.That(XmidiFile.Find(y, 0, y.Length, 1, out _), Is.False, "a lone FORM XMID is sequence 0 only");
            byte[] riff = System.Text.Encoding.ASCII.GetBytes("RIFF\0\0\0\0WAVEfmt ");
            Assert.That(XmidiFile.Count(riff, 0, riff.Length), Is.EqualTo(-1), "not IFF");
        }

        [Test]
        public void XmidiOffsetsCountFromTheArrayWhenTheFileStartsInside()
        {
            byte[] x = MakeXmidi(new SeqDef(E1, TimbA), new SeqDef(E2));
            var shifted = new byte[x.Length + 4];
            x.CopyTo(shifted, 4);                                   // as in a RES entry: u32 length, then the file
            Assert.That(XmidiFile.Count(shifted, 4, x.Length), Is.EqualTo(2));
            Assert.That(XmidiFile.Find(shifted, 4, x.Length, 1, out var s), Is.True);
            Assert.That(shifted[s.EvntAt..(s.EvntAt + s.EvntSize)], Is.EqualTo(E2));
            Assert.That((XmidiFile.Count(shifted, 4, x.Length + 1), XmidiFile.Find(shifted, -1, x.Length, 0, out _)), Is.EqualTo((-1, false)),
                        "a range past the array: no XMIDI, no exception");
        }

        /// <summary>
        /// A song's length for the simulation (MusicState.SongIntervals): its delay bytes summed up to the end of track, a delay
        /// of 0 holding one interval, the other events stepped over by their sizes; -1 for a loop (FOR) or events that run past
        /// their chunk without an end of track.
        /// </summary>
        [Test]
        public void ASongsIntervalsAreItsDelaysUpToTheEndOfTrackAndALoopHasNone()
        {
            byte[] tempoAndSysex = { 0x00, 0xff, 0x51, 0x03, 0x07, 0xa1, 0x20, 0x03, 0xf0, 0x02, 0x01, 0x02, 0xd1, 0x40, 0xff, 0x2f, 0x00, 0x7f };
            byte[] loop = { 0xb0, 0x74, 0x00, 0x05, 0xb0, 0x75, 0x7f, 0xff, 0x2f, 0x00 };
            byte[] cut = { 0x05, 0x90, 0x3c, 0x64 };
            byte[] x = MakeXmidi(new SeqDef(E1, TimbA), new SeqDef(E2), new SeqDef(tempoAndSysex), new SeqDef(loop), new SeqDef(cut));
            int Intervals(int k) => XmidiFile.Find(x, 0, x.Length, k, out var s) ? XmidiFile.Intervals(x, s) : -2;
            Assert.That(Intervals(0), Is.EqualTo(2 + 127 + 127 + 5), "the notes' durations are no delays");
            Assert.That(Intervals(1), Is.EqualTo(5), "an indirect controller stepped over");
            Assert.That(Intervals(2), Is.EqualTo(1 + 3), "a delay 0 holds one interval; a meta event, a sysex and a pressure stepped over; nothing after the end counts");
            Assert.That(Intervals(3), Is.EqualTo(-1), "a loop: no end to count");
            Assert.That(Intervals(4), Is.EqualTo(-1), "a note cut off without an end of track");
        }

        [Test]
        public void TimbreLibraryFindsTheFirstMatchAndRejectsBadOffsets()
        {
            byte[] g = MakeLibrary((0, 5, T1), (127, 36, T2));
            var lib = new TimbreLibrary(g);
            Assert.That(lib.Count, Is.EqualTo(2));
            Assert.That((lib.Find(0, 5), lib.Find(127, 36)), Is.EqualTo((14, 28)), "find both");
            Assert.That((lib.Find(0, 6), lib.Find(5, 0)), Is.EqualTo((-1, -1)), "absent (bank and patch not swapped)");
            Assert.That(lib.Entry(1, out int bank, out int patch, out int at), Is.True);
            Assert.That((bank, patch, g[at + 2]), Is.EqualTo((127, 36, 48)), "entry 1");
            g[2] = 200;                                             // an offset past the end
            Assert.That(lib.Count, Is.EqualTo(-1), "a bad offset: malformed");
        }
    }
}
