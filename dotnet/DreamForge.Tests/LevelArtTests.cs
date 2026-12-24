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
                foreach (var kv in one.PaletteSets) Check(kv.Key, kv.Value, $"level {n}", lv);
                regions = Math.Max(regions, one.PaletteSets.Where(kv => SetsWith(kv.Key).Any()).Select(kv => kv.Value).Distinct().Count());
            }
            foreach (var kv in Of(p).Textures.PaletteSets) Check(kv.Key, kv.Value, "every level", null);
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

        /// <summary>How much it is, as docs/hd-textures.md says ("Exporting the levels"); every entry has the palette set it is written in.</summary>
        [Test]
        public void TheExportOfAllHasTheDocumentedSize()
        {
            foreach (var p in Games)
            {
                var art = Of(p);
                TestContext.Out.WriteLine($"{p.Key}: {art.Levels} levels, {art.Textures.Count} textures, {art.Sprites.Count} sprites");
                Assert.That(art.Textures.Keys.Concat(art.Sprites.Keys).Min(), Is.GreaterThanOrEqualTo(0));
                int sets = ColorsFile.Open(GameData.Require(p.Key, "COLORS")).Count;
                Assert.That(art.Textures.PaletteSets.Values.Concat(art.Sprites.PaletteSets.Values), Is.All.InRange(0, sets - 1), p.Key);
            }
            Assert.That(Games.Select(p => (Of(p).Levels, Of(p).Textures.Count, Of(p).Sprites.Count)),
                        Is.EqualTo(new[] { (32, 574, 3703), (35, 693, 2230), (30, 891, 1720) }));
        }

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
