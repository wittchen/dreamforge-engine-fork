// SPDX-License-Identifier: GPL-3.0-only
// The films' reader and decoder (Formats/AnmFile.cs) against made-up films (AnmWriter): the original's runs with 0x80 as
// 129, the column delta with its column going on and its row starting again, cut at the picture's edges (B121, DF-E142),
// the raw picture's place, the palette's version, the events' words as the original reads them, and the format errors;
// with the CD folder, all 13 films read to their last byte with their frames and commands as counted
// (docs/formats/cutscenes.md, ".ANM"). The RLE case follows the assembler routine (cine_unpack_rle_frame), not
// revenloft-re's test of the dead C one, where 0x80 does nothing.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests.Films
{
    public class AnmFileTests
    {
        const int W = AnmFile.Width, H = AnmFile.Height;

        static AnmPlayback Play(AnmWriter film, int frames, List<AnmEvent> events = null)
        {
            var p = AnmFile.Open(film.ToStream(), "test").Start();
            for (int i = 0; i < frames; i++) Assert.That(p.Next(events), Is.True, $"frame {i}");
            return p;
        }

        static byte At(AnmPlayback p, int row, int col) => p.Pixels[row * W + col];

        [Test]
        public void RunsAreLiteralsOrRepeatsWith0x80As129AndWhatPasses320IsDropped()
        {
            var runs = new List<byte> { 0x02, 1, 2, 3,     // three literals
                                        0x80, 9,           // 129 nines (the assembler's 0x101 - c)
                                        0x81, 8,           // 128 eights, up to column 259
                                        0x81, 7 };         // 128 sevens: 60 shown, 68 past the row dropped
            for (int y = 1; y < H; y++) runs.AddRange(new byte[] { 0x81, 5, 0x81, 5, 0x81, 5 });
            var p = Play(new AnmWriter().Frame(Anm.Screen(runs.ToArray())), 1);

            Assert.That(Enumerable.Range(0, 3).Select(x => At(p, 0, x)), Is.EqualTo(new byte[] { 1, 2, 3 }), "literals");
            Assert.That((At(p, 0, 3), At(p, 0, 131), At(p, 0, 132)), Is.EqualTo(((byte)9, (byte)9, (byte)8)), "0x80 repeats 129 times");
            Assert.That((At(p, 0, 259), At(p, 0, 260), At(p, 0, 319)), Is.EqualTo(((byte)8, (byte)7, (byte)7)), "the last run fills the row");
            Assert.That((At(p, 1, 0), At(p, H - 1, W - 1)), Is.EqualTo(((byte)5, (byte)5)), "the next row starts with its own runs: the excess is gone");
            Assert.That(p.Timed, Is.False, "a whole picture does not make the frame timed");
        }

        [Test]
        public void TheDeltaColumnGoesOnTheRowStartsAgainAndNothingOutsideThePictureIsWritten()
        {
            var film = new AnmWriter().Frame(Anm.Columns(
                new Anm.Group(5, new Anm.Run(2, 1, 2), new Anm.Run(1, 3), new Anm.Run(0)),   // column 5: rows 2, 3, then 5 (from where the run before ended); a run of 0
                new Anm.Group(3, new Anm.Run(0, 4)),                                          // column 8: row 0 again
                new Anm.Group(311, new Anm.Run(398, 5, 6, 7)),                               // column 319: rows 398, 399; row 400 dropped (DF-E142)
                new Anm.Group(1, new Anm.Run(0, 9))));                                        // column 320: dropped (B121), not row 1's first pixel
            var p = Play(film, 1);

            var written = Enumerable.Range(0, W * H).Where(i => p.Pixels[i] != 0).Select(i => (i / W, i % W, p.Pixels[i])).ToArray();
            Assert.That(written, Is.EqualTo(new[] { (0, 8, (byte)4), (2, 5, (byte)1), (3, 5, (byte)2), (5, 5, (byte)3), (398, 319, (byte)5), (399, 319, (byte)6) }));
            Assert.That(p.Timed, Is.True, "a delta makes the frame timed");
        }

        [Test]
        public void ARawPictureFillsRows51To306PlaneByPlaneAndLeavesTheRest()
        {
            var planes = new byte[4 * Anm.PlaneBytes];
            planes[1 * Anm.PlaneBytes + 0] = 0xAA;                       // plane 1, byte 0: page byte 0xFF0, row 51, column 1
            planes[3 * Anm.PlaneBytes + Anm.PlaneBytes - 1] = 0xBB;      // plane 3, last byte: page byte 0x5FEF, row 306, column 319
            planes[0 * Anm.PlaneBytes + 81] = 0xCC;                      // plane 0, byte 81: row 52, column 4
            var all3 = Enumerable.Repeat((byte)3, W * H).ToArray();
            var p = Play(new AnmWriter().Frame(Anm.ScreenOf(all3)).Frame(Anm.Planes(planes)), 2);

            Assert.That((At(p, 51, 1), At(p, 306, 319), At(p, 52, 4)), Is.EqualTo(((byte)0xAA, (byte)0xBB, (byte)0xCC)));
            Assert.That((At(p, 51, 0), At(p, 306, 318)), Is.EqualTo(((byte)0, (byte)0)), "the planes' other bytes");
            Assert.That((At(p, 50, 319), At(p, 307, 0), At(p, 0, 0), At(p, H - 1, W - 1)), Is.EqualTo(((byte)3, (byte)3, (byte)3, (byte)3)), "rows above 51 and below 306 stay");
            Assert.That(p.Timed, Is.True, "a raw picture makes the frame timed");
        }

        [Test]
        public void ThePaletteCountsEveryChangeAndAClearMakesItBlackWithThePicture()
        {
            var some = Enumerable.Repeat((byte)7, W * H).ToArray();
            var film = new AnmWriter()
                .Frame(Anm.PaletteRamp(1), Anm.ScreenOf(some))
                .Frame(Anm.Caption(0, 5))
                .Frame(Anm.Clear())
                .Frame(Anm.Clear(), Anm.PaletteRamp(2));
            var p = AnmFile.Open(film.ToStream()).Start();
            Assert.That((p.PaletteVersion, p.Palette.Any(b => b != 0)), Is.EqualTo((0, false)), "black before the first frame");

            p.Next(null);
            Assert.That((p.PaletteVersion, p.Palette[0], p.Palette[3 * 62 + 2]), Is.EqualTo((1, (byte)1, (byte)63)), "the file's palette");
            p.Next(null);
            Assert.That(p.PaletteVersion, Is.EqualTo(1), "a frame without palette commands leaves it");
            p.Next(null);
            Assert.That((p.PaletteVersion, p.Palette.Any(b => b != 0), p.Pixels.Any(b => b != 0)), Is.EqualTo((2, false, false)), "a clear: black palette, picture 0");
            p.Next(null);
            Assert.That((p.PaletteVersion, p.Palette[0]), Is.EqualTo((4, (byte)2)), "two changes in one frame count twice, the last stands");
        }

        [Test]
        public void EventsComeInTheFilesOrderWithTheOriginalsWordsAndUnknownTypesArePassedOver()
        {
            var film = new AnmWriter()
                .Frame(Anm.Voice(17), Anm.Raw(10, 1, 2, 3), Anm.Music(0x15, -1), Anm.Raw(0xFFFF), Anm.Sound(0x88), Anm.Caption(4, 0x8005))
                .Frame();
            var events = new List<AnmEvent> { new AnmEvent(AnmCommand.Voice, 99) };
            var p = Play(film, 1, events);

            Assert.That(events, Is.EqualTo(new[]
            {
                new AnmEvent(AnmCommand.Voice, 17),
                new AnmEvent(AnmCommand.Music, 0x15, -1),       // a song word of 0xFFFF is -1: the original plays song 0
                new AnmEvent(AnmCommand.Sound, 0x88),           // skipping it is the player's
                new AnmEvent(AnmCommand.Caption, 4, 0x8005),    // the font is read unsigned
            }));
            Assert.That(p.Next(events), Is.True);
            Assert.That((events.Count, p.Next(events), p.Frame), Is.EqualTo((0, false, 2)), "the events cleared each frame; no frame after the last");
        }

        [Test]
        public void CaptionOffClearsTheBandAtOnceInTheCommandsOrder()
        {
            var all7 = Enumerable.Repeat((byte)7, W * H).ToArray();
            var film = new AnmWriter()
                .Frame(Anm.ScreenOf(all7), Anm.Caption(0, 5))      // player.c:238-240: rows 320 to 399 to colour 0 at once
                .Frame(Anm.Caption(0, 5), Anm.ScreenOf(all7))      // the picture after it fills them again
                .Frame(Anm.Caption(3, 5));                         // a caption on leaves the band to the player
            var p = Play(film, 1);
            Assert.That((At(p, 319, 319), At(p, 320, 0), At(p, H - 1, W - 1)), Is.EqualTo(((byte)7, (byte)0, (byte)0)), "the band cleared, the picture above kept");
            p.Next(null);
            Assert.That(At(p, 320, 0), Is.EqualTo((byte)7), "the commands' order");
            p.Next(null);
            Assert.That(At(p, H - 1, 0), Is.EqualTo((byte)7), "a caption with text does not clear");
        }

        static IEnumerable<TestCaseData> Broken()
        {
            yield return new TestCaseData(new AnmWriter().Frame(Anm.Sequence(2, 4))).SetName("command 4");
            yield return new TestCaseData(new AnmWriter().Frame(Anm.Raw(10, new byte[AnmFile.MaxCommand + 1]))).SetName("a command longer than the player's buffer");
            yield return new TestCaseData(new AnmWriter { FramesInHeader = 2 }.Frame(Anm.Voice(1))).SetName("the file ends before a frame");
            yield return new TestCaseData(new AnmWriter { FramesInHeader = 2, Tail = new byte[] { 1, 0, 9, 0, 2, 0, 0, 0, 5 } }.Frame()).SetName("the file ends inside a command");
            yield return new TestCaseData(new AnmWriter().Frame(Anm.Raw(0, new byte[767]))).SetName("a palette of 767 bytes");
            yield return new TestCaseData(new AnmWriter().Frame(Anm.Screen(0x81, 1, 0x81, 1, 0x81))).SetName("runs that end before 400 rows");
            yield return new TestCaseData(new AnmWriter().Frame(Anm.Raw(3, 1, 0, 0, 0, 1, 0, 0, 0, 3, 0, 1))).SetName("a delta run longer than its data");
            yield return new TestCaseData(new AnmWriter().Frame(Anm.Raw(8, new byte[4 * Anm.PlaneBytes - 1]))).SetName("a raw picture a byte short");
            yield return new TestCaseData(new AnmWriter().Frame(Anm.Raw(5, 0x15, 0))).SetName("music without its song");
        }

        [TestCaseSource(nameof(Broken))]
        public void ABrokenFileIsAFormatError(AnmWriter film)
        {
            var p = AnmFile.Open(film.ToStream(), "CINE99.ANM").Start();
            var e = Assert.Throws<InvalidDataException>(() => { while (p.Next(null)) { } });
            Assert.That(e.Message, Does.StartWith("CINE99.ANM: frame "));
        }

        [Test]
        public void AHeaderCutShortIsAFormatError()
        {
            Assert.Throws<InvalidDataException>(() => AnmFile.Open(new MemoryStream(new byte[] { 1, 0, 1 })));
        }

        /// <summary>
        /// The 13 films of S in the CD folder, each read to its last byte: frames, header ticks, timed frames (commands 3 and
        /// 8, at most one a frame), palette changes (commands 0 and 1) and the events, as counted in docs/formats/cutscenes.md
        /// with tools/anm_dump.py. Music songs are the data word (0), played as song + 1.
        /// </summary>
        [TestCase(0, 405, 1, 159 + 167, 57 + 1, "23", 2, 11, 12)]
        [TestCase(1, 453, 1, 215 + 195, 31 + 1, "18", 2, 8, 8)]
        [TestCase(2, 128, 1, 9 + 91, 24 + 1, "19", 0, 2, 2)]
        [TestCase(3, 128, 1, 9 + 91, 24 + 1, "19", 0, 2, 2)]
        [TestCase(4, 128, 1, 9 + 91, 24 + 1, "19", 0, 2, 2)]
        [TestCase(5, 128, 1, 9 + 91, 24 + 1, "19", 0, 2, 2)]
        [TestCase(6, 181, 1, 59 + 89, 24 + 1, "19", 2, 3, 4)]
        [TestCase(7, 551, 1, 70 + 421, 36 + 1, "20", 0, 9, 16)]
        [TestCase(8, 182, 1, 49 + 112, 11 + 1, "", 1, 4, 5)]
        [TestCase(9, 112, 1, 30 + 66, 12 + 1, "", 1, 1, 2)]
        [TestCase(10, 826, 0, 86 + 686, 36 + 1, "21 22", 1 + 4, 6, 12)]
        [TestCase(11, 836, 0, 86 + 696, 36 + 1, "21 22", 1 + 4, 6, 12)]
        [TestCase(12, 91, 1, 19 + 0, 12 + 1, "", 0, 0, 0)]
        public void EveryFilmOfTheGameReadsToItsLastByte(int film, int frames, int ticks, int timed, int palettes, string music, int sounds, int voices, int captions)
        {
            string name = $"CINE{film:D2}.ANM";
            using var stream = File.OpenRead(GameData.Require(StrahdsPossession.Profile.Key, name));
            using var anm = AnmFile.Open(stream, name);
            Assert.That((anm.Frames, anm.TicksPerFrame), Is.EqualTo((frames, ticks)), "header");
            var p = anm.Start();
            var events = new List<AnmEvent>();
            var all = new List<AnmEvent>();
            int timedFrames = 0;
            while (p.Next(events))
            {
                if (p.Timed) timedFrames++;
                all.AddRange(events);
            }
            Assert.That(stream.Position, Is.EqualTo(stream.Length), "no byte left after the last frame");
            Assert.That((p.Frame, timedFrames, p.PaletteVersion), Is.EqualTo((frames, timed, palettes)), "frames, timed frames, palette changes");
            var songs = all.Where(e => e.Command == AnmCommand.Music).ToArray();
            Assert.That(string.Join(" ", songs.Select(e => e.First)), Is.EqualTo(music), "music groups");
            Assert.That(songs.Select(e => e.Second), Is.All.EqualTo(0), "music songs");
            Assert.That(new[] { AnmCommand.Sound, AnmCommand.Voice, AnmCommand.Caption }.Select(c => all.Count(e => e.Command == c)),
                        Is.EqualTo(new[] { sounds, voices, captions }), "sounds (skipped ones too), voices, captions");
        }
    }
}
