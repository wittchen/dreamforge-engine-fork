// SPDX-License-Identifier: GPL-3.0-only
// The export of every level's original pictures (Games.LevelArt, docs/hd-textures.md): what one level shows is in it, for
// all three games.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class LevelArtTests
    {
        static readonly GameProfile[] Games = { StrahdsPossession.Profile, Menzoberranzan.Profile, StoneProphet.Profile };
        static readonly Dictionary<string, LevelArt> Read = new Dictionary<string, LevelArt>();

        static byte[] Bytes(GameProfile p, string name) => File.ReadAllBytes(GameData.Require(p.Key, name));
        static LevelsFile Levels(GameProfile p) => LevelsFile.Open(GameData.Require(p.Key, "LEVELS.DAT"));

        static LevelArt Of(GameProfile p)
        {
            lock (Read) return Read.TryGetValue(p.Key, out var art) ? art : Read[p.Key] = LevelArt.Of(p, Levels(p), name => Bytes(p, name));
        }

        static IEnumerable<(int Entry, int Set)> SetsOf(ArtUses uses) => uses.PaletteSets.SelectMany(kv => kv.Value.Select(set => (kv.Key, set)));

        static bool Has(ArtUses all, int entry, int level) => all.TryGetValue(entry, out var uses) && uses.Any(u => u.StartsWith($"L{level}: "));

        static IEnumerable<(int Number, Level Level)> EveryLevel(GameProfile p, LevelsFile levels)
        {
            var placeholder = levels.Placeholders();
            for (int n = 0; n < levels.Count; n++)
                if (!placeholder[n]) yield return (n, levels.ReadLevel(n, p.Levels));
        }

        /// <summary>
        /// What "Export this level's textures" lists: its walls, tiles and overlays, and the faces and leaves the geometry is
        /// built with (LevelGeometryBuilder.Build, BuildLeaf, LevelLoader.BuildDoors).
        /// </summary>
        [TestCaseSource(nameof(Games))]
        public void EveryTextureOfALevelIsInTheExportOfAll(GameProfile p)
        {
            var levels = Levels(p);
            if (p.Levels.Regions != null) levels.RegionData ??= Bytes(p, p.Levels.Regions.File);
            var res4 = ResFile.Parse(Bytes(p, "RES4"), "RES4");
            var initBytes = Bytes(p, "INIT");
            var init = GameInit.Parse(initBytes, p.Init);
            var all = Of(p).Textures;
            var g = GameWorld.Create(p, Levels(p), name => Bytes(p, name));
            var missing = new List<string>();
            int checkedEntries = 0;
            foreach (var (n, lv) in EveryLevel(p, levels))
            {
                var textures = LevelTextures.Of(res4, lv, init, p.Textures);
                var objects = new CellObjects(lv);
                var leaves = DoorLeaves.Leaves(objects);
                var one = new ArtUses();
                LevelArt.Walls(one, g, lv, textures, WallOverlays.Find(lv, textures, leaves.Keys, null), "");
                void Built(LevelTextures own, Cell cell, int type, int face, int offset, string what)
                {
                    for (int row = 0; row < LevelTextures.Rows(own.Header); row++)
                    for (int half = 0; half < own.TexturesAcrossFace; half++)
                        one.UseNew(own.WallEntry(type, face, row, half, offset), what);
                    if (cell.UpperBand && own.BandTexels > 0) one.UseNew(own.BandEntry(type, face, offset), what + " band");
                }
                for (int y = 0; y < lv.Height; y++)
                for (int x = 0; x < lv.Width; x++)
                {
                    var cell = lv.At(x, y);
                    if (cell.IsOpen || leaves.ContainsKey((x, y))) continue;
                    for (int face = 0; face < 4; face++)
                    {
                        var (dx, dy) = DoorLeaves.Towards(face);
                        int fx = x + dx, fy = y + dy;
                        if (fx < 0 || fy < 0 || fx >= lv.Width || fy >= lv.Height) continue;
                        var from = lv.At(fx, fy);
                        if (!from.IsOpen && !leaves.ContainsKey((fx, fy)) && !(from.Illusion && !from.UpperBand)) continue;
                        var src = lv.Header.Format == LevelHeaderFormat.TextureTables ? DoorLeaves.Face(objects, x, y, face) : new FaceSource { WallType = cell.WallType };
                        var own = textures.At(x, y);
                        Built(own, cell, src.WallType, face, src.Offset, $"face {face} of ({x}, {y})");
                        one.UseNew(own.ThirdRowEntry(x, y), $"third row of ({x}, {y})");
                    }
                }
                foreach (var at in leaves.Keys)
                {
                    var axis = DoorLeaves.Axis(lv, at.x, at.y);
                    foreach (var a in axis == LeafAxis.Both ? new[] { LeafAxis.PassageX, LeafAxis.PassageY } : new[] { axis })
                        Built(textures.At(at.x, at.y), lv.At(at.x, at.y), lv.At(at.x, at.y).WallType, DoorLeaves.TextureFace(lv, a), 0, $"leaf ({at.x}, {at.y})");
                }
                checkedEntries += one.Count;
                missing.AddRange(one.Where(kv => kv.Key >= 0 && !Has(all, kv.Key, n)).Select(kv => $"level {n}: {kv.Key} {kv.Value.First()}"));
            }
            Assert.That(checkedEntries, Is.GreaterThan(100));
            Assert.That(missing, Is.Empty);
        }

        /// <summary>
        /// Both exports write a wall's picture in the colours the wall is shown in: M's and P's by the wall set it is from,
        /// also in the level of regions, and never the deep red ones of a party that sees in the dark; S's by the level.
        /// </summary>
        [TestCaseSource(nameof(Games))]
        public void EveryTextureIsWrittenInItsOwnColours(GameProfile p)
        {
            var g = GameWorld.Create(p, Levels(p), name => Bytes(p, name));
            var res4 = ResFile.Parse(Bytes(p, "RES4"), "RES4");
            var init = GameInit.Parse(Bytes(p, "INIT"), p.Init);
            int first = g.Numbers.WallSetPalette;
            var wrong = new List<string>();
            int fromSets = 0, regions = 0;
            foreach (var (n, _) in EveryLevel(p, Levels(p)))
            {
                var lv = g.LevelSource(n);
                g.Level = n;
                g.Here = new LevelState(n, lv, g.Numbers.Groups);
                if (p == Menzoberranzan.Profile)
                {
                    g.Party[0] = new Character { Race = 1 };
                    Assert.That(MenzoSight.Set(g), Is.Not.EqualTo(lv.Header.WallSet + first), "the party sees in the dark");
                }
                var textures = LevelTextures.Of(res4, lv, init, p.Textures);
                var one = new ArtUses();
                one.BeginLevel(LevelArt.PaletteSet(g, lv.Header, n));
                LevelArt.Walls(one, g, lv, textures, WallOverlays.Find(lv, textures, DoorLeaves.Leaves(g.Here.Objects).Keys, null), "");
                foreach (var (entry, set) in SetsOf(one)) Check(entry, set, $"level {n}", lv);
                regions = Math.Max(regions, SetsOf(one).Where(u => SetsWith(u.Entry).Any()).Select(u => u.Set).Distinct().Count());
            }
            foreach (var (entry, set) in SetsOf(Of(p).Textures)) Check(entry, set, "every level", null);
            Assert.That(wrong, Is.Empty);
            Assert.That(fromSets, first < 0 ? Is.EqualTo(0) : Is.GreaterThan(500));
            Assert.That(regions, p == StoneProphet.Profile ? Is.GreaterThan(1) : Is.LessThanOrEqualTo(1), "wall sets in one level");

            IEnumerable<int> SetsWith(int entry) =>
                first < 0 ? Enumerable.Empty<int>() : Enumerable.Range(0, init.WallSetCount).Where(s => init.WallSetRange(s, out int from, out int to) && entry >= from && entry < to);

            void Check(int entry, int set, string where, Level lv)
            {
                var own = SetsWith(entry).ToList();
                fromSets += own.Count > 0 ? 1 : 0;
                if (own.Count > 0 ? !own.Contains(set - first) : lv != null && set != (first < 0 ? p.Screen.PaletteSetByLevel[lv.Index] : lv.Header.WallSet + first))
                    wrong.Add($"{where}: {entry} in palette set {set}, of wall set {string.Join(" or ", own)}");
            }
        }

        /// <summary>
        /// What "Export this level's sprites" lists where fixtures and floor items are cards with all their views (S:
        /// LevelLoader.BuildSprites); and in every game all figures, fixtures and items of a level have a picture.
        /// </summary>
        [TestCaseSource(nameof(Games))]
        public void EverySpriteOfALevelIsInTheExportOfAll(GameProfile p)
        {
            var levels = Levels(p);
            if (p.Levels.Regions != null) levels.RegionData ??= Bytes(p, p.Levels.Regions.File);
            var g = GameWorld.Create(p, Levels(p), name => Bytes(p, name));
            var init = GameInit.Parse(Bytes(p, "INIT"), p.Init);
            var all = Of(p).Sprites;
            var res3 = ResFile.Parse(Bytes(p, "RES3"), "RES3");
            bool Drawn(int entry)
            {
                if (entry < 0 || entry >= res3.Entries.Count || !p.Textures.IsShape(res3.Entries[entry])) return false;
                var e = res3.Entries[entry];
                return ResCompression.Decode(res3.ReadPayload(e), e.Compression, e.DecodedSize, out byte[] data).Ok && !ColumnShape.IsStub(data);
            }
            bool cards = g.DrawTables.RaiseOf != null;      // FigureCards.HaveHeights
            var missing = new List<string>();
            var without = new SortedSet<string>();
            foreach (var (n, lv) in EveryLevel(p, levels))
            {
                void Check(int entry, string what)
                {
                    if (Drawn(entry) && !Has(all, entry, n)) missing.Add($"level {n}: {entry} {what}");
                }
                foreach (int t in lv.ObjectSpawns.Select(s => (int)(ushort)s.Type).Distinct())
                {
                    if (!Named(all, n, $"Object {t},")) without.Add($"Object {t}");
                    if (cards || t >= init.ObjectTypes.Length) continue;
                    var type = init.ObjectTypes[t];
                    int frames = Math.Max(p.Sprites.Animate ? type.Frames : 1, t == g.Numbers.SecretDoorFixture ? 2 : 1);
                    for (int f = 0; f < Math.Max(1, frames); f++)
                    for (int v = 0; v < SpriteFrames.PicturesPerFrame(type.Views); v++)
                    {
                        Check(SpriteFrames.ObjectPicture(type, init.ObjectShapeBase, f, v), $"object {t} frame {f} picture {v}");
                        if (p.Sprites.IsTwoLayer(t)) Check(SpriteFrames.ObjectPicture(type, init.ObjectShapeBase, f, v, upperLayer: true), $"object {t} upper layer frame {f} picture {v}");
                    }
                }
                foreach (int t in lv.ItemSpawns.Select(s => (int)(ushort)SpriteFrames.FloorItemType(s.Type, p.Sprites)).Distinct())
                {
                    if (!Named(all, n, $"Item {t} ")) without.Add($"Item {t}");
                    var type = t < g.ItemTypes.Count ? g.ItemTypes[t] : null;
                    if (cards || type == null) continue;
                    for (int v = 0; v < SpriteFrames.PicturesPerFrame(type.Views); v++)
                        Check(SpriteFrames.ItemPicture(type, init.ItemShapeBase, v), $"item {t} picture {v}");
                }
                foreach (int t in lv.NpcSpawns.Select(s => (int)(ushort)s.Type).Distinct())
                    if (!Named(all, n, $"Figure {t} ")) without.Add($"Figure {t}");
                foreach (int t in lv.TriggerLists.SelectMany(l => l.Actions).Where(a => a.Operation == 13).Select(a => (int)a.Argument).Distinct())
                    if (!Named(all, n, $"Figure {t} ")) without.Add($"Figure {t}, created by a trigger list");
            }
            Assert.That(missing, Is.Empty);
            Assert.That(without, Is.Empty, "types no picture was found for");
        }

        /// <summary>
        /// Every picture a switch of the game shows once it is used. In every level the trigger lists do their work on the
        /// records and walls, every switch is clicked where the game asks for it, twice, and what the story's items do to
        /// the walls is done; whatever records and walls show then is in the export. And the export has no switch's picture
        /// that didn't come up here: those of switches nobody can use.
        /// </summary>
        [TestCaseSource(nameof(Games))]
        public void EveryPictureOfAUsedSwitchIsInTheExportOfAll(GameProfile p)
        {
            var g = GameWorld.Create(p, Levels(p), name => Bytes(p, name));
            var res4 = ResFile.Parse(Bytes(p, "RES4"), "RES4");
            var init = GameInit.Parse(Bytes(p, "INIT"), p.Init);
            var all = Of(p).Textures;
            var missing = new List<string>();
            var reported = new HashSet<(int, int)>();
            var shown = new HashSet<int>();
            int clicks = 0;
            foreach (var (n, _) in EveryLevel(p, Levels(p)))
            {
                var lv = g.LevelSource(n);
                g.Level = g.Rays.Level = n;
                g.Here = new LevelState(n, lv, g.Numbers.Groups);
                var objects = g.Here.Objects;
                var textures = LevelTextures.Of(res4, lv, init, p.Textures);
                void Look(string when)
                {
                    var now = new ArtUses();
                    LevelArt.Walls(now, g, lv, textures, WallOverlays.Find(lv, textures, DoorLeaves.Leaves(objects).Keys, null), "");
                    if (textures.PlainFloorAndCeiling)      // S: a switch is its wall's own texture
                        foreach (var sw in lv.Records.Where(r => r.Kind == CellObjects.KindSwitch))
                            foreach (var (face, entry) in Sides(sw)) now.Use(entry, $"switch ({sw.X}, {sw.Y}) face {face}");
                    foreach (var kv in now)
                    {
                        shown.Add(kv.Key);
                        if (!Has(all, kv.Key, n) && reported.Add((n, kv.Key))) missing.Add($"level {n}: {kv.Key} {kv.Value.First()}, {when}");
                    }
                }
                IEnumerable<(int Face, int Entry)> Sides(CellRecord sw)
                {
                    for (int face = 0; face < 4; face++)
                    {
                        var (dx, dy) = DoorLeaves.Towards(face);
                        int x = sw.X + dx, y = sw.Y + dy;
                        if (x < 0 || y < 0 || x >= lv.Width || y >= lv.Height || !lv.At(x, y).IsOpen || lv.At(sw.X, sw.Y).IsOpen) continue;
                        var src = DoorLeaves.Face(objects, sw.X, sw.Y, face);
                        yield return (face, textures.WallEntry(src.WallType, face, 0, 0, src.Offset));
                        if (lv.At(sw.X, sw.Y).UpperBand && textures.BandTexels > 0) yield return (face, textures.BandEntry(src.WallType, face, src.Offset));
                    }
                }
                // The point of the wall the click is made at: the record's own rectangle (M, P), or the texture's (S).
                bool Click(CellRecord sw)
                {
                    int texture = -1, row = sw.ClickRow, col = sw.ClickColumn;
                    if (g.Clicks.ByRecord)
                    {
                        var f = lv.HeaderAt(sw.X, sw.Y).WallTypes[lv.At(sw.X, sw.Y).WallType].Faces[sw.Face & 3];
                        texture = sw.Row == 0 ? f.UpperLeft : sw.Row == 1 ? f.UpperRight : sw.Row == 2 ? f.LowerLeft : f.LowerRight;
                    }
                    else
                        foreach (var (_, entry) in Sides(sw))
                            foreach (var hit in g.Clicks.SwitchHits)
                                if (texture < 0 && (entry - textures.WallSetStart == hit.Texture || entry - textures.WallSetStart == hit.Texture + 1))
                                    (texture, row, col) = (entry - textures.WallSetStart, hit.Row0, hit.Col0);
                    var used = new Out<int>();
                    foreach (var _ in WorldClicks.ClickSwitch(g, row, col, texture, sw, used)) { }     // its trigger list has had its turn
                    return used.Value != 0;
                }
                void ClickAll(string when)
                {
                    for (int position = 0; position < 2; position++)
                    {
                        foreach (var sw in lv.Records.Where(r => r.Kind == CellObjects.KindSwitch))
                            if (Click(sw)) clicks++;
                        Look($"switches clicked {position + 1} times{when}");
                    }
                }
                Look("at first");
                ClickAll("");
                for (int k = 0; k < lv.TriggerLists.Length; k++)
                {
                    var walls = lv.TriggerLists[k].Actions.Where(a => a.Operation <= 2 || a.Operation == 4).ToList();
                    if (walls.Count == 0) continue;
                    foreach (var a in walls) objects.Apply(g, a);
                    Look($"after trigger list {k}");
                }
                foreach (var a in lv.TriggerLists.SelectMany(t => t.Actions).Where(a => a.Operation == 0)) objects.Apply(g, a);
                ClickAll(" after all trigger lists");
                p.World.StoryWalls?.Invoke(g);
                Look("changed by the story");
                ClickAll(", changed by the story");
            }
            TestContext.Out.WriteLine($"{p.Key}: {clicks} clicks used");
            Assert.That(clicks, Is.GreaterThan(100));
            Assert.That(missing, Is.Empty);
            Assert.That(all.Where(kv => !shown.Contains(kv.Key) && kv.Value.All(u => u.Contains("its other position"))).Select(kv => $"{kv.Key} {kv.Value.First()}"),
                        Is.Empty, "pictures no switch shows");
        }

        /// <summary>What the game makes of the fixtures and figures of a level has its pictures too: the changes done by the game's code.</summary>
        [Test]
        public void WhatTheStoryTurnsFiguresAndFixturesIntoIsInTheExportOfAll()
        {
            var checkedChanges = new SortedSet<string>();
            void Level(GameProfile p, int n, Action<GameState> change)
            {
                var g = GameWorld.Create(p, Levels(p), name => Bytes(p, name));
                var lv = g.LevelSource(n);
                g.Level = n;
                g.Here = new LevelState(n, lv, g.Numbers.Groups);
                foreach (var s in lv.NpcSpawns) g.Here.Monsters.Add(new PlacedObject { Type = (ushort)s.Type, Row = s.Y << 16, Col = s.X << 16, Walk = new FigureWalkState() });
                foreach (var s in lv.ObjectSpawns) g.Here.Fixtures.Add(new PlacedObject { Type = (ushort)s.Type, Row = s.Y << 16, Col = s.X << 16 });
                var figures = g.Here.Monsters.Select(m => m.Type).ToList();
                var fixtures = g.Here.Fixtures.Select(f => f.Type).ToList();
                change(g);
                for (int i = 0; i < g.Here.Monsters.Count; i++)
                    if (!g.Here.Monsters[i].Absent && (i >= figures.Count || g.Here.Monsters[i].Type != figures[i])) Changed($"Figure {g.Here.Monsters[i].Type} ");
                for (int i = 0; i < g.Here.Fixtures.Count; i++)
                    if (i >= fixtures.Count || g.Here.Fixtures[i].Type != fixtures[i]) Changed($"Object {g.Here.Fixtures[i].Type},");
                void Changed(string what)
                {
                    checkedChanges.Add($"{p.Key} {what}");
                    Assert.That(Named(Of(p).Sprites, n, what), $"{p.Key} level {n}: {what}");
                }
            }
            foreach (var (n, lv) in EveryLevel(Menzoberranzan.Profile, Levels(Menzoberranzan.Profile)))
                if (lv.NpcSpawns.Any(s => s.Type == 0x39 || s.Type == 0x4f))
                    Level(Menzoberranzan.Profile, n, g =>
                    {
                        MenzoConversations.HideFigures(g, 0xffff);
                        MenzoConversations.HideFigures(g, 0x4f);
                    });
            Level(StoneProphet.Profile, ProphetDesert.Level, g =>
            {
                g.SetQuestFlag(0);
                TestWorld.Run(g.Story.SetPresence());
            });
            TestContext.Out.WriteLine(string.Join(", ", checkedChanges));
            Assert.That(checkedChanges, Is.EquivalentTo(new[] { "menzo Figure 29 ", "menzo Figure 33 ", "prophet Object 83," }));
        }

        static bool Named(ArtUses all, int level, string thing) => all.Values.Any(uses => uses.Any(u => u.StartsWith($"L{level}: {thing}")));

        /// <summary>How much it is, as docs/hd-textures.md says ("Exporting the levels"); every palette set of an entry is one of COLORS.</summary>
        [Test]
        public void TheExportOfAllHasTheDocumentedSize()
        {
            foreach (var p in Games)
            {
                var art = Of(p);
                TestContext.Out.WriteLine($"{p.Key}: {art.Levels} levels, {art.Textures.Count} textures, {art.Sprites.Count} sprites");
                Assert.That(art.Textures.Keys.Concat(art.Sprites.Keys).Min(), Is.GreaterThanOrEqualTo(0));
                int sets = ColorsFile.Open(GameData.Require(p.Key, "COLORS")).Count;
                Assert.That(SetsOf(art.Textures).Concat(SetsOf(art.Sprites)).Select(u => u.Set), Is.All.InRange(0, sets - 1), p.Key);
            }
            Assert.That(Games.Select(p => (Of(p).Levels, Of(p).Textures.Count, Of(p).Sprites.Count)),
                        Is.EqualTo(new[] { (32, 574, 3703), (35, 693, 2230), (30, 891, 1720) }));
            // the files in the colours of a further palette set, and how many textures and pictures have one
            Assert.That(Games.SelectMany(p => Art(p).Select(a => a.All.Files(a.All, a.Colours).Where(f => f.Name != $"{f.Entry}").ToList()))
                             .Select(more => (more.Count, more.Select(f => f.Entry).Distinct().Count())),
                        Is.EqualTo(new[] { (0, 0), (0, 0), (1, 1), (297, 113), (0, 0), (40, 24) }), "RES4 and RES3 of each game");
        }

        /// <summary>
        /// The neighbours for tools/hd_upscale.py (Games.HdNeighbours). In Strahd's Possession a face is one picture, so left and
        /// right are those of the cells beside it: taken together, edges that meet are more alike than the same ones put together the
        /// other way round. In the other two the halves of a face stand beside each other as the viewer sees them.
        /// </summary>
        [Test]
        public void TheNeighboursOfAWallMeetAsTheViewerSeesThem()
        {
            SortedDictionary<int, int[]> Neighbours(GameProfile p) => HdNeighbours.Of(p, Levels(p), name => Bytes(p, name), Of(p).Textures);
            var strahd = StrahdsPossession.Profile;
            var res4 = ResFile.Parse(Bytes(strahd, "RES4"), "RES4");
            var palette = ColorsFile.Open(GameData.Require(strahd.Key, "COLORS")).Get(0).Rgb;
            IndexedImage Image(int entry) => strahd.Textures.IsWall(res4.Entries[entry]) ? WallTexture.Decode(res4, res4.Entries[entry], strahd.Textures).Image : null;
            long Seam(IndexedImage left, IndexedImage right)
            {
                long sum = 0;
                for (int row = 0; row < Math.Min(left.Height, right.Height); row++)
                for (int c = 0; c < 3; c++)
                    sum += Math.Abs(palette[left.Pixels[row * left.Width + left.Width - 1] * 3 + c] - palette[right.Pixels[row * right.Width] * 3 + c]);
                return sum;
            }
            var all = Neighbours(strahd);
            long asSeen = 0, turned = 0;
            foreach (var (entry, around) in all)
            {
                IndexedImage own = Image(entry), left = Image(around[0]), right = Image(around[1]);
                if (around[0] == around[1] || own == null || left == null || right == null) continue;
                asSeen += Seam(left, own) + Seam(own, right);
                turned += Seam(right, own) + Seam(own, left);
            }
            TestContext.Out.WriteLine($"edges as seen {asSeen}, turned round {turned}");
            Assert.That(asSeen, Is.LessThan(turned));

            var menzo = Neighbours(Menzoberranzan.Profile);
            Assert.That((menzo[30][1], menzo[31][0], menzo[32][1], menzo[33][0]), Is.EqualTo((31, 30, 33, 32)), "the inn's shelves and fireplace, docs/hd-textures.md");
            Assert.That(menzo[15][2], Is.EqualTo(24), "the upper row above the lower");
            Assert.That((all.Count, menzo.Count, Neighbours(StoneProphet.Profile).Count), Is.EqualTo((413, 489, 754)));
            Assert.That(HdNeighbours.List(new SortedDictionary<int, int[]> { [7] = new[] { 7, 8, -1, 9 } }), Is.EqualTo("# entry left right above below\n7\t7\t8\t-\t9\n"));
        }

        static List<(ArtUses All, ArtColours Colours, ResFile Res)> Art(GameProfile p)
        {
            var colors = ColorsFile.Open(GameData.Require(p.Key, "COLORS"));
            return new[] { "RES4", "RES3" }.Select(name =>
            {
                var res = ResFile.Parse(Bytes(p, name), name);
                bool sprites = name == "RES3";
                return (sprites ? Of(p).Sprites : Of(p).Textures, new ArtColours(res, p.Textures, colors, sprites), res);
            }).ToList();
        }

        /// <summary>
        /// Wherever a level shows a picture, the file drawn there, with every file of the export of all in the HD folder, has
        /// the colours the original has there; the file named after the entry alone those of the first level that uses it;
        /// and what one level's export writes has the name the export of all has for the same picture.
        /// </summary>
        [TestCaseSource(nameof(Games))]
        public void EveryPictureHasAFileInTheColoursOfEachLevel(GameProfile p)
        {
            var colors = ColorsFile.Open(GameData.Require(p.Key, "COLORS"));
            var wrong = new List<string>();
            foreach (var (all, colours, res) in Art(p))
            {
                var files = all.Files(all, colours).ToDictionary(f => f.Name);
                foreach (var (entry, sets) in all.PaletteSets)
                {
                    var seen = sets.Count > 1 ? Seen(entry, sets) : null;       // one set: one file, nothing to compare
                    foreach (int set in sets)
                    {
                        string name = LevelArt.Override(entry, set, files.ContainsKey);
                        if (seen != null && !seen[set].AsSpan().SequenceEqual(seen[files[name].PaletteSet])) wrong.Add($"{entry} in set {set}: {name} has other colours");
                        if (name != $"{entry}" && seen[set].AsSpan().SequenceEqual(seen[sets[0]])) wrong.Add($"{name}: the same colours as {entry}");
                        if (!all.In(entry, set).All(files[name].Uses.Contains)) wrong.Add($"{name}: its uses in set {set} are missing");
                        var one = new ArtUses();
                        one.BeginLevel(set);
                        one.Use(entry, "seen");
                        if (one.Files(all, colours).Single().Name != name) wrong.Add($"{entry} in set {set}: one level's export writes another file than {name}");
                    }
                    var levels = all[entry].Where(u => u.StartsWith("L")).Select(u => int.Parse(u.Substring(1, u.IndexOf(':') - 1))).ToList();
                    if (levels.Count > 0 && !files[$"{entry}"].Uses.Any(u => u.StartsWith($"L{levels.Min()}: "))) wrong.Add($"{entry}: not in the colours of level {levels.Min()}");
                }

                Dictionary<int, byte[]> Seen(int entry, List<int> sets)
                {
                    var e = res.Entries[entry];
                    if (!p.Textures.IsShape(e))
                    {
                        var image = WallTexture.Decode(res, e, p.Textures).Image;
                        return sets.ToDictionary(set => set, set => image.ToRgba(colors.Get(set)));
                    }
                    ResCompression.Decode(res.ReadPayload(e), e.Compression, e.DecodedSize, out byte[] data);
                    var shape = ColumnShape.Decode(data);
                    return sets.ToDictionary(set => set, set => shape.ToRgba(colors.Get(set)));
                }
            }
            Assert.That(wrong, Is.Empty);
        }

        /// <summary>An HD folder may have both files of an entry, either or none.</summary>
        [TestCase("7,7_p12", 12, "7_p12")]
        [TestCase("7,7_p12", 9, "7")]
        [TestCase("7,7_p12", 1, "7")]
        [TestCase("7_p12", 9, null)]
        [TestCase("17,17_p12", 12, null)]
        public void TheFileOfTheShownPaletteSetComesFirst(string folder, int set, string drawn) =>
            Assert.That(LevelArt.Override(7, set, folder.Split(',').Contains), Is.EqualTo(drawn));

        /// <summary>What a level alone doesn't list: figures in every state, doors that change their picture, animated walls, missiles.</summary>
        [Test]
        public void TheExportOfAllHoldsWhatOneLevelLeavesOut()
        {
            foreach (var p in Games)
            {
                var sprites = Of(p).Sprites.Values.SelectMany(u => u).ToList();
                foreach (string part in new[] { "Figure ", "Object ", "Item ", "Missile " })
                    Assert.That(sprites.Any(u => u.Contains(part)), $"{p.Key}: {part}");
                Assert.That(Of(p).Textures.Values.Any(u => u.Any(x => x.Contains("animated wall"))), $"{p.Key}: animated wall");
            }
            Assert.That(Of(Menzoberranzan.Profile).Textures.Values.Any(u => u.Any(x => x.Contains("door leaf opening"))), "M's doors that change their picture");
            Assert.That(Of(StoneProphet.Profile).Sprites.Values.Any(u => u.Any(x => x.Contains("its own movement"))), "P's figures that come out of the ground");
        }
    }
}
