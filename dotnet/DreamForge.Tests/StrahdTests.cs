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
using DreamForge.Simulation;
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

        /// <summary>
        /// Every texture number a used wall type carries (four header tables, see LevelHeader.TextureTables) lands on a
        /// wall texture or a column shape in RES4, read as the entry with that index. 0x93 means "nothing" (revenloft-re
        /// include/records.h, struct view_column). Red when the tables are read from the wrong offset or the numbers are
        /// not RES4 indexes.
        /// </summary>
        [Test]
        public void WallTextureNumbersLandOnWallsOrShapes()
        {
            var file = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var res = ResFile.Open(GameData.Require(Strahd.Key, "RES4"));
            var problems = new List<string>();
            for (int i = 0; i < file.Count; i++)
            {
                var lv = file.ReadLevel(i, Strahd.Levels);
                Assert.That(lv.Header.TextureTables, Has.Length.EqualTo(4), $"level {i}");
                var used = lv.Cells.Select(c => c.WallType).Where(t => t != 0).Distinct();
                foreach (int type in used)
                for (int table = 0; table < 4; table++)
                {
                    int n = lv.Header.TextureTables[table][type];
                    string kind = n == 0x93 ? "nothing"
                        : n < 0 || n >= res.Entries.Count ? "outside"
                        : Strahd.Textures.IsWall(res.Entries[n]) ? "wall"
                        : Strahd.Textures.IsShape(res.Entries[n]) ? "shape"
                        : "other";
                    if (kind == "outside" || kind == "other") problems.Add($"level {i} type {type} table {table}: {n} is {kind}");
                }
            }
            Assert.That(problems, Is.Empty);
        }

        /// <summary>
        /// LevelTextures draws Strahd from the header's tables without INIT: one row, one texture across a face, every
        /// face of every used wall type and every upper band of a cell with map bit 0x200 a RES4 wall (or 0x93,
        /// nothing), floor and ceiling as plain colours, no warnings. Red when S falls back to M's wall sets, two rows
        /// or two halves, or when a face takes the wrong table (revenloft-re src/engine/view/raycast.c:90, 112).
        /// </summary>
        [Test]
        public void LevelTexturesResolveEveryUsedWallFromTheTables()
        {
            var file = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var res = ResFile.Open(GameData.Require(Strahd.Key, "RES4"));
            var problems = new List<string>();
            var kinds = new SortedDictionary<string, int>();
            void Count(string what) { kinds.TryGetValue(what, out int n); kinds[what] = n + 1; }
            for (int i = 0; i < file.Count; i++)
            {
                var lv = file.ReadLevel(i, Strahd.Levels);
                var textures = new LevelTextures(res, lv.Header, null, Strahd.Textures);
                Assert.That(LevelTextures.Rows(lv.Header), Is.EqualTo(1), $"level {i} rows");
                Assert.That(textures.TexturesAcrossFace, Is.EqualTo(1), "textures across a face");
                Assert.That(textures.PlainFloorAndCeiling, Is.True, "plain floor and ceiling");
                var bandTypes = new HashSet<int>(lv.Cells.Where(c => !c.IsOpen && c.UpperBand).Select(c => c.WallType));
                foreach (int type in lv.Cells.Select(c => c.WallType).Where(t => t != 0).Distinct())
                for (int face = 0; face < 4; face++)
                {
                    var r = textures.Resolve(type, face, 0, 0);
                    Count($"base {r.Kind}");
                    int expected = lv.Header.TextureTables[face == 0 || face == 2 ? 2 : 0][type];
                    if (r.Number != expected) problems.Add($"level {i} type {type} face {face}: number {r.Number}, table says {expected}");
                    if (r.Kind != FaceTextureKind.Wall && r.Kind != FaceTextureKind.Nothing)
                        problems.Add($"level {i} type {type} face {face}: {r.Kind} {r.Problem}");
                    textures.WallEntry(type, face, 0, 0);
                    if (textures.BandTexels == 0 || !bandTypes.Contains(type)) continue;
                    var b = textures.ResolveBand(type, face);
                    Count($"band {b.Kind}");
                    if (b.Kind != FaceTextureKind.Wall && b.Kind != FaceTextureKind.Nothing)
                        problems.Add($"level {i} type {type} face {face} band: {b.Kind} {b.Problem}");
                    textures.BandEntry(type, face);
                }
                problems.AddRange(textures.Warnings.Select(w => $"level {i}: {w}"));
                TestContext.WriteLine($"level {i}: band {textures.BandTexels} texels on {lv.Cells.Count(c => !c.IsOpen && c.UpperBand)} cells, " +
                                      $"sky {lv.Header.Sky}, ceiling colour {lv.Header.CeilingColour}, floor colour {lv.Header.FloorColour}");
            }
            TestContext.WriteLine(string.Join(", ", kinds.Select(kv => $"{kv.Key} {kv.Value}")));
            Assert.That(problems, Is.Empty);
        }

        /// <summary>
        /// Wall faces with texture number 0x93 (draw nothing; the cell still ends the view and blocks) as the level
        /// geometry places them, through the profile's EmptyFaces rule: 101 faces on 9 levels, counted with a probe that
        /// walks the same faces (issue #3). The engine shows open ground to the horizon there (a floor plane under the
        /// level) and puts an invisible blocker on each face, which is right only while nothing can be seen behind the
        /// face: every one has the map edge right behind its wall cell, and all lie on levels with a sky (no ceiling
        /// plane). Red when the profile leaves the faces out (no levels instead of 9) or the face rule drifts from the
        /// geometry's.
        /// </summary>
        [Test]
        public void EmptyFacesShowGroundToTheHorizon()
        {
            var file = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var res = ResFile.Open(GameData.Require(Strahd.Key, "RES4"));
            var perLevel = new SortedDictionary<int, int>();
            var problems = new List<string>();
            int leftOutOn22 = -1;
            for (int i = 0; i < file.Count; i++)
            {
                var lv = file.ReadLevel(i, Strahd.Levels);
                var textures = new LevelTextures(res, lv.Header, null, Strahd.Textures);
                var objects = new CellObjects(lv);
                var doorCells = DoorLeaves.Leaves(objects).Keys.ToList();
                var faces = EmptyFaces.Find(objects, textures, doorCells, Strahd.Levels.EmptyFaces);
                if (i == 22) leftOutOn22 = EmptyFaces.Find(objects, textures, doorCells, EmptyFaceFill.LeftOut).Count;
                if (faces.Count == 0) continue;
                perLevel[i] = faces.Count;
                if (!LevelTextures.HasSky(lv.Header)) problems.Add($"level {i}: {faces.Count} faces on a level with a ceiling");
                foreach (var f in faces)
                {
                    int bx = f.X + 2 * f.Dx, by = f.Y + 2 * f.Dy;
                    if (bx >= 0 && by >= 0 && bx < lv.Width && by < lv.Height)
                        problems.Add($"level {i}: face of ({f.X + f.Dx}, {f.Y + f.Dy}) seen from ({f.X}, {f.Y}) has cell ({bx}, {by}) behind it");
                }
            }
            TestContext.WriteLine(string.Join(", ", perLevel.Select(kv => $"L{kv.Key}: {kv.Value}")));
            Assert.That(perLevel, Is.EqualTo(new SortedDictionary<int, int>
            {
                [8] = 2, [11] = 4, [18] = 3, [22] = 82, [23] = 2, [24] = 1, [25] = 2, [26] = 2, [31] = 3,
            }), "faces per level");
            Assert.That(perLevel.Values.Sum(), Is.EqualTo(101));
            Assert.That(problems, Is.Empty);
            Assert.That(leftOutOn22, Is.Zero, "LeftOut (the other games' default) finds no faces");
        }
    }
}
