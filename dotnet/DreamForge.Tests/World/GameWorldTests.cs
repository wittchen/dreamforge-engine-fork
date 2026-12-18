// SPDX-License-Identifier: GPL-3.0-only
// Smoke test of Strahd's world on the simulation with the game's files: the state made from them (Games/GameWorld.cs),
// the quick-start save read into it, and the main loop pumped for a few frames, as SimulationHost does; and the
// assassin's pieces picked up by clicks through the runner after the remark his death brings.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class GameWorldTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        [Test]
        public void TheQuickStartRunsOnTheSimulation()
        {
            var levels = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(Strahd, levels, name => File.ReadAllBytes(GameData.Require(Strahd.Key, name)));
            var save = SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);
            DreamForge.Tests.World.TestWorld.RunClicking(g, GameWorld.Start(g, save));

            Assert.That(g.Level, Is.EqualTo(save.Level));
            Assert.That(g.Here, Is.Not.Null.And.Property("Number").EqualTo(save.Level));
            Assert.That(g.MonsterTypes.Length, Is.EqualTo(NpcTypes.Parse(File.ReadAllBytes(GameData.Require(Strahd.Key, "NPCS.DAT")), Strahd.NpcTypes).Count));
            Assert.That(g.FixtureRadius, Is.Not.Empty);
            Assert.That(g.WorldSoundBase, Is.Positive);
            Assert.That(g.PaletteSetByLevel.Length, Is.EqualTo(levels.Count));
            Assert.That(g.Story, Is.Not.Null);
            Assert.That(g.DrawTables?.TwoLayerFigure, Is.EqualTo(StrahdDrawList.SetNumbers(new DrawTables()).TwoLayerFigure), "the draw list's tables with the game's numbers");
            Assert.That(g.FrameTicks, Is.EqualTo(StrahdMainLoop.FrameTicks), "the frames between the loop's frames wait as long as one of its frames");

            var runner = new SequenceRunner(Strahd.World.Loop(g), g);
            uint ticks = g.Clock.Ticks;
            for (int frame = 0; frame < 10; frame++)
                Assert.That(runner.Advance(3, Array.Empty<InputEvent>()).Kind, Is.Not.EqualTo(RequestKind.Done));
            Assert.That(g.Clock.Ticks, Is.GreaterThan(ticks), "the clock runs");
            Assert.That(g.Scene.Version, Is.Positive, "frames drawn");
            Assert.That(g.Scene.Level, Is.EqualTo(save.Level));
        }

        /// <summary>
        /// The quick start as SimulationHost runs it: the assassin killed by clicks on him, his death's remark closed by a
        /// quick click (pressed and let go between two ticks), then a click on one of his pieces puts it on the cursor.
        /// </summary>
        [Test]
        public void AfterTheAssassinsRemarkAClickPicksUpHisPiece()
        {
            var levels = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(Strahd, levels, name => File.ReadAllBytes(GameData.Require(Strahd.Key, name)));
            var save = SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);
            IEnumerable<Request> StartThenLoop()
            {
                yield return Request.Call(GameWorld.Start(g, save));
                yield return Request.Call(Strahd.World.Loop(g));
            }
            var runner = new SequenceRunner(StartThenLoop(), g);
            runner.Advance(0, Array.Empty<InputEvent>());
            const int ViewCol = 160, ViewRow = 132;     // the 3D view's middle
            void Click(int col, int row, int kind, int index, int held)
            {
                var press = new List<InputEvent>();
                if (kind != 0) press.Add(InputEvent.SightHit(kind, index));
                press.Add(InputEvent.Pointer(1, col, row));
                runner.Advance(0, press);
                runner.Advance(held, null);
                runner.Advance(0, new[] { InputEvent.Pointer(0, col, row) });
            }
            void Frames(int n) { for (int i = 0; i < n; i++) runner.Advance(StrahdMainLoop.FrameTicks, null); }

            Frames(7);      // the screen redrawn on entering the start level (view_set_palette_set: the set was none) shows one frame before the remark
            Assert.That(g.Screen.PageOpen, Is.True, "the quick start's remark");
            Click(ViewCol, ViewRow, 0, -1, 3);
            Frames(1);
            Assert.That(g.Screen.PageOpen, Is.False);

            g.PartyX = 25 << 16 | 0x8000;
            g.PartyY = 7 << 16 | 0x8000;
            g.Facing = 90;
            int a = g.Here.Monsters.FindIndex(m => m.Type == 9);
            var assassin = g.Here.Monsters[a];
            for (int i = 0; i < 100 && assassin.Col >> 16 != 24; i++) Frames(1);
            Assert.That(assassin.Col >> 16, Is.EqualTo(24), "he comes to the end of his way, next to the party");
            for (int i = 0; i < 20 && !assassin.Absent; i++)
            {
                Click(ViewCol, ViewRow, WorldClicks.SightFigure, a, 3);
                Frames(6);
            }
            Assert.That(assassin.Absent, Is.True, "killed by clicks");
            for (int i = 0; i < 20 && !g.Screen.PageOpen; i++) Frames(1);
            Assert.That(g.Screen.PageOpen, Is.True, "his death's remark");
            runner.Advance(10, null);

            runner.Advance(0, new[] { InputEvent.Pointer(1, ViewCol, ViewRow), InputEvent.Pointer(0, ViewCol, ViewRow) });
            runner.Advance(2, null);
            Assert.That((g.Screen.PageOpen, g.Input.ClickTail), Is.EqualTo((false, g.Input.ClickHead)), "a quick click closes the remark and goes with it");

            g.PartyX = 24 << 16 | 0x8000;
            g.Motion.LastCol = 24;
            g.Motion.LastRow = 7;
            Frames(2);
            int piece = g.Here.FloorItems.FindIndex(f => f.Type == 0xe9);
            Assert.That(g.DrawList.ScaleOf(SpriteKind.FloorItem, piece), Is.GreaterThanOrEqualTo(DrawList.ClickMinScale), "near enough to click");
            Click(140, 208, WorldClicks.SightFloorItem, piece, 3);
            Frames(1);
            Assert.That((g.HeldItem, g.Here.FloorItems.Exists(f => f.Type == 0xe9), g.Input.ClickTail), Is.EqualTo((0xe9, false, g.Input.ClickHead)),
                        "the parchment is on the cursor");
        }
    }
}
