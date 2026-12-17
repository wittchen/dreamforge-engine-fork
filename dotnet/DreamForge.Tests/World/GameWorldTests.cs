// SPDX-License-Identifier: GPL-3.0-only
// Smoke test of Strahd's world on the simulation with the game's files: the state made from them (Games/GameWorld.cs),
// the quick-start save read into it, and the main loop pumped for a few frames, as SimulationHost does.
using System;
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
    }
}
