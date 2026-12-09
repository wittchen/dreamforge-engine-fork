// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession through the shared readers with its own profile (DreamForge.Games.StrahdsPossession):
// levels, wall and tile textures, column shapes. Each test checks the data's own structure, so a wrong size or
// type in the profile turns it red; no goldens needed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        /// <summary>
        /// Every level reads to its last byte: the size repeated after the trigger lists matches the header's and
        /// nothing is left over after the automap notes. docs/formats/levels.md gives 32 levels.
        /// </summary>
        [Test]
        public void AllLevelsReadToTheEnd()
        {
            var file = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            Assert.That(file.Count, Is.EqualTo(32), "level count");
            var problems = new List<string>();
            for (int i = 0; i < file.Count; i++)
            {
                try
                {
                    var lv = file.ReadLevel(i, Strahd.Levels);
                    problems.AddRange(lv.Warnings.Where(w => w.Contains("repeated size") || w.Contains("left over"))
                        .Select(w => $"level {i}: {w}"));
                }
                catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is ArgumentException)
                {
                    problems.Add($"level {i}: {ex.GetType().Name}: {ex.Message}");
                }
            }
            Assert.That(problems, Is.Empty);
        }

        /// <summary>The first level, which the engine opens with: a map with cells.</summary>
        [Test]
        public void FirstLevelLoads()
        {
            var lv = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT")).ReadLevel(0, Strahd.Levels);
            Assert.That(lv.Header.Width, Is.Positive);
            Assert.That(lv.Header.Height, Is.Positive);
            Assert.That(lv.Cells, Has.Length.EqualTo(lv.Header.Width * lv.Header.Height));
            Assert.That(lv.BytesLeftOver, Is.Zero);
        }

        /// <summary>RES4 texture entries (type 6 in S) are walls of 64 x 128 or tiles of 64 x 64, and all decode.</summary>
        [Test]
        public void TexturesDecodeAsWallsAndTiles()
        {
            var res = ResFile.Open(GameData.Require(Strahd.Key, "RES4"));
            int walls = 0, tiles = 0;
            var problems = new List<string>();
            foreach (var e in res.Entries.Where(Strahd.Textures.IsTexture))
            {
                try
                {
                    var t = WallTexture.Decode(res, e, Strahd.Textures);
                    var expected = t.Kind == WallTextureKind.Wall ? (64, 128) : (64, 64);
                    if ((t.Image.Width, t.Image.Height) != expected)
                        problems.Add($"entry {e.Index}: {t.Kind} {t.Image.Width}x{t.Image.Height}");
                    if (t.Kind == WallTextureKind.Wall) walls++; else tiles++;
                }
                catch (Exception ex) when (ex is InvalidDataException || ex is IOException)
                {
                    problems.Add($"entry {e.Index}: {ex.Message}");
                }
            }
            Assert.That(problems, Is.Empty);
            Assert.That(walls, Is.Positive, "walls");
            Assert.That(tiles, Is.Positive, "tiles");
        }

        /// <summary>Column shapes (type 7 in S): creatures and objects in RES3, overlays in RES4. All decode.</summary>
        [TestCase("RES3")]
        [TestCase("RES4")]
        public void ShapesDecode(string fileName)
        {
            var res = ResFile.Open(GameData.Require(Strahd.Key, fileName));
            int shapes = 0;
            var problems = new List<string>();
            foreach (var e in res.Entries.Where(Strahd.Textures.IsShape))
            {
                try
                {
                    var r = ResCompression.Decode(res.ReadPayload(e), e.Compression, (int)e.DecodedSize, out byte[] data);
                    if (!r.Ok) throw new InvalidDataException(r.Message);
                    if (!ColumnShape.IsStub(data)) ColumnShape.Decode(data);
                    shapes++;
                }
                catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is IndexOutOfRangeException)
                {
                    problems.Add($"entry {e.Index}: {ex.GetType().Name}: {ex.Message}");
                }
            }
            Assert.That(problems, Is.Empty);
            if (fileName == "RES3") Assert.That(shapes, Is.Positive, "RES3 has no column shapes");
        }
    }
}
