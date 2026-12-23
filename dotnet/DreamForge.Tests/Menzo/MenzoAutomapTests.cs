// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's automap: what it remembers of a level over all games, the areas and their map, and one run through the
// screen's buttons with the game's files.
using System;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoAutomapTests
    {
        const int Seen = 0x400, AreasFlag = 0x40;
        string folder;

        [SetUp]
        public void Folder() => folder = Path.Combine(Path.GetTempPath(), "menzo-automap-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void NoFolder()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        GameState Started()
        {
            var g = MenzoSaveTests.Started();
            g.Automap.FileFolder = folder;
            return g;
        }

        static MenzoMap Map(GameState g) => ((MenzoHooks)g.Story).Map;

        // An open cell not seen, and a wall beside it that no other seen open cell touches.
        static (int Open, int Wall) Unseen(Level d)
        {
            int[] round = { -d.Width - 1, -d.Width, -d.Width + 1, -1, 1, d.Width - 1, d.Width, d.Width + 1 };
            for (int y = 2; y < d.Height - 2; y++)
                for (int x = 2; x < d.Width - 2; x++)
                {
                    int at = y * d.Width + x;
                    if (!d.Cells[at].IsOpen || d.Cells[at].Seen) continue;
                    foreach (int r in round)
                    {
                        var wall = d.Cells[at + r];
                        if (wall.IsOpen || wall.Seen || wall.WallType == 0x3F || round.Any(n => d.Cells[at + r + n].IsOpen && d.Cells[at + r + n].Seen)) continue;
                        return (at, at + r);
                    }
                }
            Assert.Fail("everything is seen");
            return default;
        }

        /// <summary>A cell seen in one game and left behind is shown in another as remembered, with the walls round it, only while the memory is shown; that game adds to the memory and takes nothing from it.</summary>
        [Test]
        public void WhatOneGameSawAnotherRemembers()
        {
            var g = Started();
            int first = g.Level;
            var (open, wall) = Unseen(g.Here.Data);
            g.Here.Data.SetWordAt(open, g.Here.Data.Cells[open].Word | Seen);
            TestWorld.RunClicking(g, LevelEntry.Enter(g, first + 1));

            var h = Started();
            var own = MenzoAutomap.Layout.Own;
            own.Opening(h);
            var plain = own.Cells(h, h.Here);
            h.Automap.ShowMemory = true;
            var shown = own.Cells(h, h.Here);
            Assert.Multiple(() =>
            {
                Assert.That((plain[open], plain[wall]), Is.EqualTo((AutomapCells.None, AutomapCells.None)), "the memory not shown");
                Assert.That(shown[open] & AutomapCells.Remembered, Is.Not.Zero, "remembered, not seen");
                Assert.That(shown[open] & ~AutomapCells.Remembered, Is.EqualTo(AutomapCells.FloorIndoor).Or.EqualTo(AutomapCells.FloorOutdoor));
                Assert.That(shown[wall], Is.EqualTo(AutomapCells.Wall), "the wall beside it");
                Assert.That(MenzoAutomap.ForWork(h, h.Here)[open], Is.EqualTo(MenzoAutomap.None), "a save knows nothing of it");
            });
            int second = Unseen(h.Here.Data).Open;
            if (second == open) second = wall;
            h.Here.Data.SetWordAt(second, h.Here.Data.Cells[second].Word | Seen);
            Assert.That(SaveGames.Save(h, new MemorySaveStore(), 1, "x"), Is.True);
            var kept = MenzoAutomap.Memory(h, h.Here);
            Assert.That((kept[open], kept[second]), Is.EqualTo(((byte)1, (byte)1)), "the first game's cell kept, the second's added by saving");
        }

        /// <summary>A memory that cannot be written keeps what it held.</summary>
        [Test]
        public void AFailedWriteLosesNothingRemembered()
        {
            var g = Started();
            MenzoAutomap.Remember(g, g.Here);
            string file = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Single();
            var was = File.ReadAllBytes(file);
            Directory.CreateDirectory(file + ".part");      // in the way of the new file
            int open = Unseen(g.Here.Data).Open;
            g.Here.Data.SetWordAt(open, g.Here.Data.Cells[open].Word | Seen);
            MenzoAutomap.Remember(g, g.Here);
            Assert.That((was.Contains((byte)1), File.ReadAllBytes(file)), Is.EqualTo((true, was)));
        }

        /// <summary>DF-E482: the area reached over the world map is noted, and a save keeps the areas.</summary>
        [Test]
        public void AnAreaReachedOverTheWorldMapStaysInTheSave()
        {
            const int City = 1 << 14;
            var g = Started();
            Map(g).Areas = 1;
            ((MenzoHooks)g.Story).FromWorldMap = true;
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 45));
            ((MenzoHooks)g.Story).FromWorldMap = false;
            Assert.That(Map(g).Areas, Is.EqualTo(1 | City));
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 1, "areas"), Is.True);
            Assert.That(Map(MenzoSaveTests.Loaded(store, 1)).Areas, Is.EqualTo(1 | City));
        }

        static void Click(GameState g, SequenceRunner runner, int row, int col, int button = Mouse.ButtonLeft)
        {
            runner.Advance(0, new[] { InputEvent.Pointer(button, col, row) });
            runner.Advance(2, null);
            runner.Advance(0, new[] { InputEvent.Pointer(0, col, row) });
            runner.Advance(2, null);
        }

        static void Press(GameState g, SequenceRunner runner, int button)
        {
            var b = MenzoAutomap.Layout.ButtonBoxes[button];
            Click(g, runner, (b.Row0 + b.Row1) / 2, (b.Col0 + b.Col1) / 2);
        }

        static SequenceRunner Open(GameState g)
        {
            var runner = new SequenceRunner(AutomapScreen.Screen(g), g);
            runner.Advance(0, null);
            Assert.That(g.UiScreen, Is.EqualTo(WorldClicks.ScreenAutomap));
            return runner;
        }

        /// <summary>DF-E480: the first area of the table is clicked like the others; the levels' map shows its first level the party has been in.</summary>
        [Test]
        public void TheFirstAreaOfTheTableLeadsToItsLevel()
        {
            const int Row = 217 + 16, Col = 36 + 12, Area = 9, Level = 33;
            var g = Started();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, Level));
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 1));
            Assert.That(Map(g).Areas & 1 << Area, Is.Not.Zero);
            g.SetQuestFlag(AreasFlag);
            var runner = Open(g);
            Press(g, runner, MenzoAutomapScreen.ButtonAreas);
            Assert.That(Map(g).AreaView, Is.True);
            Click(g, runner, Row, Col);
            Assert.That((Map(g).AreaView, g.Automap.Level, g.Automap.Live), Is.EqualTo((false, Level, false)));
        }

        /// <summary>From the play screen's area into the automap, over its buttons and out again by the right button.</summary>
        [Test]
        public void SmokeTheScreenFromThePlayScreenAndBack()
        {
            var g = Started();
            var runner = new SequenceRunner(WorldClicks.Click(g, 337, 120, Mouse.ButtonLeft), g);
            runner.Advance(0, null);
            Assert.That(g.UiScreen, Is.EqualTo(WorldClicks.ScreenAutomap), "opened by its area");
            bool notes = g.Automap.ShowNotes;
            Press(g, runner, MenzoAutomapScreen.ButtonToggleNotes);
            Assert.That(g.Automap.ShowNotes, Is.EqualTo(!notes));
            Press(g, runner, MenzoAutomapScreen.ButtonShowMemory);
            Assert.That(g.Automap.ShowMemory, Is.True);
            Press(g, runner, MenzoAutomapScreen.ButtonAreas);
            Assert.That(Map(g).AreaView, Is.False, "nothing shows the areas yet");
            Press(g, runner, MenzoAutomapScreen.ButtonNextLevel);
            Press(g, runner, MenzoAutomapScreen.ButtonSaveFile);
            Assert.That(File.Exists(AutomapPrint.FilePath(g.Automap, g.Level)), Is.EqualTo(g.Automap.Live), "written on the party's level only");
            Click(g, runner, 100, 100, Mouse.ButtonRight);
            Assert.That(g.UiScreen, Is.Not.EqualTo(WorldClicks.ScreenAutomap));
        }
    }
}
