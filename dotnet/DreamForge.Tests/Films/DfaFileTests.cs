// SPDX-License-Identifier: GPL-3.0-only
// The .DFA reader (Formats/DfaFile.cs) against made-up films (DfaWriter), a chunk type each, and the format errors; with the
// game folders, all films of both games to their last byte with the counts of docs/formats/cutscenes.md, ".DFA".
using System;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Films
{
    public class DfaFileTests
    {
        // The planes' buffer of an 8 x 4 film: eight bytes a plane, plane after plane. Buffer byte b is pixel (b % 8) * 4 + b / 8.
        static byte[] Buffer(DfaFile f) => Enumerable.Range(0, f.Pixels.Length).Select(b => f.Pixels[b % (f.Pixels.Length / 4) * 4 + b / (f.Pixels.Length / 4)]).ToArray();

        static byte[] Bytes(params int[] v) => v.Select(x => (byte)x).ToArray();

        /// <summary>The buffer after a chunk on a picture whose byte b holds 100 + b.</summary>
        static byte[] After(DfaChunk type, params int[] data)
        {
            using var f = DfaFile.Open(new DfaWriter().Frame((DfaChunk.Copy, Before)).Frame((type, Bytes(data))).ToStream());
            Assert.That(f.Next() && f.Next(), Is.True);
            Assert.That(f.Next(), Is.False, "two frames");
            return Buffer(f);
        }

        static byte[] Before => Enumerable.Range(100, 32).Select(x => (byte)x).ToArray();

        static byte[] With(int at, params int[] values)
        {
            var b = Before;
            Bytes(values).CopyTo(b, at);
            return b;
        }

        [Test]
        public void ThePlanesHoldEveryFourthPixel()
        {
            var rows = Enumerable.Range(0, 32).Select(x => (byte)x).ToArray();
            using var f = DfaFile.Open(new DfaWriter { FirstChunk = 140 }.Frame(DfaWriter.Picture(rows), DfaWriter.Palette(63)).ToStream());
            Assert.That((f.Width, f.Height, f.Frames, f.Milliseconds, f.PaletteVersion), Is.EqualTo((8, 4, 1, 100, 0)));
            Assert.That(f.Next(), Is.True);
            Assert.That(f.Pixels, Is.EqualTo(rows));
            Assert.That((f.PaletteVersion, f.Palette[767]), Is.EqualTo((1, (byte)63)));
        }

        [Test]
        public void WordsAndMatchesStartWhereTheChunkSays() =>
            // three tokens from byte 4 on: a word; a match of 2 words from one word back (repeats it); a match of 3 words from 4 words back
            Assert.That(After(DfaChunk.Words, 3, 0, 0, 0, 4, 0, 0, 0, 0b110, 0, 1, 2, 0x01, 0x00, 0x04, 0x20),
                        Is.EqualTo(With(4, 1, 2, 1, 2, 1, 2, 102, 103, 1, 2, 1, 2)));

        [Test]
        public void WordsMatchesAndSkipsHaveTwoBitsEach() =>
            // a skip of 6 bytes, a word, a match of 2 words from one word back
            Assert.That(After(DfaChunk.WordsAndSkips, 3, 0, 0b010010, 0, 6, 0, 1, 2, 0x01, 0x00),
                        Is.EqualTo(With(6, 1, 2, 1, 2, 1, 2)));

        [Test]
        public void ByteLinesGoOverTheBufferInStepsOfTheWidth() =>
            // lines 1 and 2: one of two segments (skip 1, two bytes; skip 1, three times 9), one of none
            Assert.That(After(DfaChunk.ByteLines, 1, 0, 2, 0, 2, 1, 2, 7, 8, 1, 0x100 - 3, 9, 0), Is.EqualTo(With(9, 7, 8, 111, 9, 9, 9)));

        [Test]
        public void WordLinesLeaveLinesOutAndSetTheLastByte()
        {
            var expected = With(8 + 2, 5, 6, 5, 6);
            expected[8 + 7] = 0xAB;
            // one line: one left out, the line's last byte, a segment of skip 2 and the word 5 6 twice
            Assert.That(After(DfaChunk.WordLines, 1, 0, 0xFF, 0xFF, 0xAB, 0x80, 1, 0, 2, 0x100 - 2, 5, 6), Is.EqualTo(expected));
        }

        [Test]
        public void WordRunsCountAndSkipInWords() =>
            Assert.That(After(DfaChunk.WordRuns, 2, 0, 0, 0, 1, 1, 7, 8, 2, 1, 1, 2, 3, 4), Is.EqualTo(With(2, 7, 8, 104, 105, 1, 2, 3, 4)));

        [Test]
        public void ClearEmptiesThePicture() => Assert.That(After(DfaChunk.Clear), Is.All.Zero);

        [Test]
        public void ABrokenFilmIsAFormatError()
        {
            void Fails(byte[] film, string part)
            {
                var e = Assert.Throws<InvalidDataException>(() =>
                {
                    using var f = DfaFile.Open(new MemoryStream(film), "test");
                    while (f.Next()) { }
                });
                Assert.That(e.Message, Does.Contain(part));
            }
            var good = new DfaWriter().Frame((DfaChunk.Copy, Before)).ToArray();
            Fails(good.Take(60).ToArray(), "header");
            Fails(new byte[] { (byte)'X' }.Concat(good.Skip(1)).ToArray(), "no DFA film");
            Fails(good.Take(good.Length - 12).ToArray(), "ends inside the frame");
            Fails(good.Take(150).ToArray(), "ends inside a chunk");
            Fails(new DfaWriter { FramesInHeader = 2 }.Frame().ToArray(), "frame 1");
            Fails(new DfaWriter().Frame(((DfaChunk)9, new byte[0])).ToArray(), "unknown type 9");
            Fails(new DfaWriter().Frame((DfaChunk.Copy, new byte[33])).ToArray(), "runs past");
            Fails(new DfaWriter().Frame((DfaChunk.Palette, new byte[767])).ToArray(), "runs past");
            Fails(new DfaWriter().Frame((DfaChunk.Words, Bytes(1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0))).ToArray(), "runs past");      // a match from before the picture
            Fails(new DfaWriter().Frame((DfaChunk.WordRuns, Bytes(1, 0, 0, 0, 2, 0, 1))).ToArray(), "runs past");
        }

        [TestCase("menzo", 61, 5192), TestCase("prophet", 36, 11074)]
        public void EveryFilmOfTheGameReadsToItsLastByte(string game, int films, int frames)
        {
            string folder = Path.GetDirectoryName(GameData.Require(game, "RES10"));      // the films in CINE, M's creation in CGEN
            var files = Directory.GetDirectories(folder).SelectMany(Directory.GetFiles).Where(f => f.EndsWith(".DFA", StringComparison.OrdinalIgnoreCase)).ToArray();
            int read = 0;
            foreach (string path in files)
            {
                string name = (Path.GetFileName(Path.GetDirectoryName(path)) + "/" + Path.GetFileName(path)).ToLowerInvariant();
                Assert.That(FilmFiles.Resolve(game, name, null, out _), Is.EqualTo(path), "found whatever the case");
                var stream = File.OpenRead(path);
                using var film = DfaFile.Open(stream, Path.GetFileName(path));
                while (film.Next()) read++;
                Assert.That(stream.Position, Is.EqualTo(stream.Length), film.Name);
            }
            Assert.That((files.Length, read), Is.EqualTo((films, frames)));
            Assert.That(FilmFiles.Resolve(game, "CINE/NOFILM.DFA", null, out string error), Is.Null);
            Assert.That(error, Does.Not.Contain(folder));
        }
    }
}
