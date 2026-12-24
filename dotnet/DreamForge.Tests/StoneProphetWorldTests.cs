// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's world on the simulation with the game's files: the save read into the state, and every level entered and
// walked in with the game's own main loop.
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
    public class StoneProphetWorldTests
    {
        static readonly GameProfile Prophet = StoneProphet.Profile;
        static readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();

        static byte[] Read(string name) => Files.TryGetValue(name, out var b) ? b : Files[name] = File.ReadAllBytes(GameData.Require(Prophet.Key, name));

        /// <summary>The game's own first save; it may lie beside the program instead of beside INIT.</summary>
        static string StartSave()
        {
            var saves = DataPaths.SaveFiles(GameData.Require(Prophet.Key, "INIT"), DataPaths.Folders(Prophet.Key, null));
            if (saves.Count == 0) Assert.Ignore("SAVE01/SAVE.DAT not found");
            return saves[0];
        }

        static GameState Start()
        {
            var g = StoneProphetFilmTests.Short(GameWorld.Create(Prophet, LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT")), Read));
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(StartSave(), Prophet.Saves)));
            return g;
        }

        static readonly (int X, int Y)[] Ahead = { (0, 1), (-1, 0), (0, -1), (1, 0) };     // the facings 0, 90, 180, 270

        /// <summary>The pictures on floors and ceilings are textures of RES4, in the middle of their cell and as dark as the floor beside them (0x5a6bc, 0x5a37c), and an open pit shows one.</summary>
        [Test]
        public void FloorPicturesAreTextures()
        {
            var levels = LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT"));
            var res = ResFile.Open(GameData.Require(Prophet.Key, "RES4"));
            var rule = Prophet.Levels.Decals;
            int first = Decals.TextureBase(Read("INIT"), rule.TextureBaseInitEntry);
            var all = Enumerable.Range(0, Prophet.LevelCount).SelectMany(n => Decals.Find(new CellObjects(levels.ReadLevel(n, Prophet.Levels)), rule, first).Select(d => (Level: n, Decal: d))).ToList();
            Assert.That(all.Where(d => !Prophet.Textures.IsTile(res.Entries[d.Decal.Entry])), Is.Empty);
            Assert.That((rule.Margin * 0x10000, (1 - rule.Margin) * 0x10000, rule.ShadedAsFloor), Is.EqualTo((0x5000, 0xb000, true)));
            Assert.That((all.Count, all.Count(d => d.Decal.Ceiling), string.Join(" ", all.GroupBy(d => d.Level).OrderByDescending(l => l.Count()).Take(4).Select(l => $"{l.Key}:{l.Count()}"))), Is.EqualTo((126, 0, "30:31 20:15 2:14 0:10")));
        }

        /// <summary>
        /// The desert's sixteen obelisks stand on the sand from every side (DF-E735): the widest row of the picture, the foot of
        /// the face seen straight on or the two side corners behind the near one, lies on the floor.
        /// </summary>
        [Test]
        public void TheObelisksStandOnTheSand()
        {
            const int storey = 192;     // rows of the canvas
            var g = Start();
            var res = ResFile.Open(GameData.Require(Prophet.Key, "RES3"));
            var over = new List<int>();
            for (int i = 0; i < g.Here.Fixtures.Count; i++)
            {
                var o = g.Here.Fixtures[i];
                if (o.Type < 0xcb || o.Type > 0xd1 && o.Type != 0xd4) continue;
                foreach (var (x, y) in Ahead.Concat(new[] { (1, 1), (-1, 1), (-1, -1), (1, -1) }))
                {
                    var p = SightPictures.Placed(g, SpriteKind.Fixture, i, o.Col + x * 0x20000, o.Row + y * 0x20000);
                    var e = res.Entries[p.Image];
                    Assert.That(ResCompression.Decode(res.ReadPayload(e), e.Compression, e.DecodedSize, out var data).Ok, Is.True);
                    var shape = ColumnShape.Decode(data, storey);
                    int Wide(int row) => Enumerable.Range(0, shape.Width).Count(column => shape.Opaque[row * shape.Width + column]);
                    over.Add(p.Raise + storey - 1 - Enumerable.Range(0, shape.Height).OrderBy(Wide).ThenBy(row => row).Last());
                }
            }
            Assert.That(over.Count, Is.EqualTo(16 * 8));
            Assert.That(over, Is.All.InRange(0, 1));
        }

        [Test]
        public void TheGameBeginsInTheDesert()
        {
            var g = Start();
            Assert.That((g.Level, g.PartyX / 65536.0, g.PartyY / 65536.0, g.Facing), Is.EqualTo((ProphetDesert.Level, 232.5, 27.5, 45)));
            Assert.That(g.Clock.TimeOfDay >> 16, Is.EqualTo(7));
            Assert.That(g.Here.Data.HeaderAt(232, 27).WallSet, Is.EqualTo(9), "region 12");
            Assert.That(ProphetDesert.OneRow(g), Is.True);
        }

        /// <summary>At the desert's outer edge the party dies at once; its line stands until a click, then the game starts anew. A companion alone doesn't save it.</summary>
        [Test]
        public void TheEdgeOfTheDesertEndsTheGame([Values] bool companion)
        {
            var g = Start();
            if (companion) { g.Party[3] = g.Party[1].Copy(); g.Party[3].Race = 9; g.Party[3].HitPoints = 30000; g.Party[3].Status = 0; }
            foreach (int said in new[] { 0x99, 0x9a }) g.SetQuestFlag(said);        // what is said of the desert on the way, which waits for a click
            g.PartyY = (7 << 16) + 0x8000;
            g.SetFacing(180);
            PartyMotion.ForgetCell(g);
            var runner = new SequenceRunner(Prophet.World.Loop(g), g);
            var seen = new List<GameEventKind>();
            void Take() { while (g.Events.TryTake(out var e)) seen.Add(e.Kind); }
            for (int frame = 0; frame < 200; frame++) { runner.Advance(4, frame == 0 ? new[] { InputEvent.KeyDown(0x148) } : null); Take(); }
            Assert.That((g.Party[1].HitPoints, g.Party[2].HitPoints), Is.EqualTo((0, 0)));
            Assert.That(seen, Does.Not.Contain(GameEventKind.Defeat), "it waits for a click");
            for (int frame = 0; frame < 5; frame++) runner.Advance(1, new[] { InputEvent.Pointer(1, 160, 100) });
            Take();
            Assert.That(seen, Does.Contain(GameEventKind.Defeat));
        }

        /// <summary>An item thrown any way and taken up harms nobody: the bit that traps an item is not one of its picture's direction.</summary>
        [Test]
        public void AThrownItemIsNoTrap([Values(0, 90)] int angle)
        {
            var g = Start();
            int[] before = g.Party.Select(c => c.HitPoints).ToArray();
            TestWorld.RunClicking(g, ThrownItems.Launch(g, 0xcd, 0, angle, -1, g.PartyY, g.PartyX));
            var item = g.Here.FloorItems.Last();
            Assert.That(item.Type, Is.EqualTo(0xcd));
            TestWorld.RunClicking(g, ProphetClicks.Trap(g, item));
            Assert.That(g.Party.Select(c => c.HitPoints), Is.EqualTo(before));
        }

        /// <summary>The party arrives on a figure of a type that rises again: it is dead and stays so.</summary>
        [Test]
        public void AFigureArrivedUponStaysDead()
        {
            var g = Start();
            var m = new PlacedObject { Type = 5, Row = (30 << 16) + 0x8000, Col = (232 << 16) + 0x8000, Cell = 30 * g.Here.Data.Width + 232, Hp = 40, Flags = 0x2000, Walk = new FigureWalkState() };
            g.Here.Monsters.Add(m);
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, 232, 27, 232, 30, 0, g.Level));
            Assert.That((m.Dead, m.Hp), Is.EqualTo((true, 0)));
            var runner = new SequenceRunner(Prophet.World.Loop(g), g);
            for (int frame = 0; frame < 120; frame++) runner.Advance(ProphetMainLoop.FrameTicks, null);
            Assert.That(m.Dead, Is.True);
        }

        /// <summary>A right click opens a chest: what it held lies on the floor, once, and it is no longer in the way.</summary>
        [Test]
        public void AChestOpensOnce()
        {
            var g = Start();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0x16));
            int index = g.Here.Fixtures.FindIndex(f => f.Type == 0x55 && f.Holds.Any(i => i != -1));
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            var chest = g.Here.Fixtures[index];
            var held = chest.Holds.Where(i => i != -1).ToArray();
            int before = g.Here.FloorItems.Count;
            for (int click = 0; click < 2; click++)
            {
                TestWorld.RunClicking(g, g.Story.SpriteClicked(WorldClicks.SightFixture, index, Mouse.ButtonRight, new Out<int>()));
                Assert.That(chest.Frame, Is.EqualTo(5));
                Assert.That(g.Here.FloorItems.Skip(before).Select(i => i.Type), Is.EqualTo(held));
            }
        }

        /// <summary>Every level: the party stands on an open cell, then walks, turns and clicks its way for some seconds; nothing breaks, and what is seen has pictures.</summary>
        [Test]
        public void EveryLevelRuns()
        {
            var res = ResFile.Open(GameData.Require(Prophet.Key, "RES3"));
            var problems = new List<string>();
            var notes = new List<string>();
            for (int level = 0; level < Prophet.LevelCount; level++)
            {
                int frames = 0;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    var g = Start();
                    TestWorld.RunClicking(g, LevelEntry.Enter(g, level));
                    double entered = watch.Elapsed.TotalMilliseconds;
                    var lv = g.Here.Data;
                    int cell = Enumerable.Range(0, lv.Cells.Length).Where(c => lv.Cells[c].IsOpen && c % lv.Width > 20 && c % lv.Width < lv.Width - 20)
                                         .DefaultIfEmpty(Enumerable.Range(0, lv.Cells.Length).First(c => lv.Cells[c].IsOpen))
                                         .OrderByDescending(c => Ahead.Count(a => Open(lv, c % lv.Width + a.X, c / lv.Width + a.Y))).First();
                    g.PartyX = (cell % lv.Width << 16) + 0x8000;
                    g.PartyY = (cell / lv.Width << 16) + 0x8000;
                    PartyMotion.ForgetCell(g);
                    var runner = new SequenceRunner(Prophet.World.Loop(g), g);
                    runner.Advance(0, null);
                    int seen = 0;
                    for (; frames < 120; frames++)
                    {
                        var events = new List<InputEvent>();
                        if (g.Screen.PageOpen) events.Add(InputEvent.Pointer(g.Input.Buttons == 0 ? Mouse.ButtonLeft : 0, 160, 132));
                        else if (frames % 40 == 0) events.Add(InputEvent.KeyDown(0x148));
                        else if (frames % 40 == 25) events.Add(InputEvent.KeyUp(0x148));
                        else if (frames % 40 == 26) events.Add(InputEvent.KeyDown(0x149));
                        else if (frames % 40 == 32) events.Add(InputEvent.KeyUp(0x149));
                        runner.Advance(ProphetMainLoop.FrameTicks, events);
                        seen = Math.Max(seen, g.DrawList.Count);
                        for (int i = 0; i < g.DrawList.Count; i++)
                            if (g.DrawList[i].Image >= res.Entries.Count || !Prophet.Textures.IsShape(res.Entries[g.DrawList[i].Image]))
                                problems.Add($"level {level}: {g.DrawList[i].Kind} {g.DrawList[i].Index} shows {g.DrawList[i].Image}");
                    }
                    notes.Add($"{level}: {lv.Width}x{lv.Height}, {g.Here.Monsters.Count} figures, seen {seen}, now level {g.Level} at {g.PartyX / 65536.0:0.0} {g.PartyY / 65536.0:0.0}, entered in {entered:0} ms, a frame {(watch.Elapsed.TotalMilliseconds - entered) / frames:0.00} ms, light {g.Ambient}, zone {g.ShadeZone}");
                }
                catch (Exception ex) { problems.Add($"level {level}, frame {frames}: {ex.GetType().Name}: {ex.Message} {ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("DreamForge"))}"); }
            }
            TestContext.WriteLine(string.Join("\n", notes));
            Assert.That(problems.Distinct(), Is.Empty);

            static bool Open(Level lv, int x, int y) => x >= 0 && y >= 0 && x < lv.Width && y < lv.Height && lv.At(x, y).IsOpen;
        }
    }
}
