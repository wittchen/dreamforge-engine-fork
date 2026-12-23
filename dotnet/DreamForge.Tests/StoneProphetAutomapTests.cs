// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's automap: its largest level with the memory, which figures the map shows, and one run through the screen's
// buttons with the game's files.
using System;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetAutomapTests
    {
        const int Seen = 0x400, InView = 0x40, Desert = 0x29;
        string folder;

        [SetUp]
        public void Folder() => folder = Path.Combine(Path.GetTempPath(), "prophet-automap-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void NoFolder()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        GameState Started()
        {
            var g = StoneProphetSaveTests.Started();
            g.Automap.FileFolder = folder;
            return g;
        }

        static void See(GameState g, int at, int bit = Seen) => g.Here.Data.SetWordAt(at, g.Here.Data.Cells[at].Word | bit);

        static void Click(SequenceRunner runner, int row, int col, int button = Mouse.ButtonLeft)
        {
            runner.Advance(0, new[] { InputEvent.Pointer(button, col, row) });
            runner.Advance(2, null);
            runner.Advance(0, new[] { InputEvent.Pointer(0, col, row) });
            runner.Advance(2, null);
        }

        static void Press(SequenceRunner runner, int button)
        {
            var b = ProphetAutomap.Layout.ButtonBoxes[button];
            Click(runner, (b.Row0 + b.Row1) / 2, (b.Col0 + b.Col1) / 2);
        }

        /// <summary>The largest level has more cells than a map of the other games: its last cells show, those of the edge with a floor of their own, and another game remembers them.</summary>
        [Test]
        public void TheLargestLevelShowsAndIsRemembered()
        {
            var g = Started();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, Desert));
            var d = g.Here.Data;
            int edge = Enumerable.Range(0, d.Cells.Length).Last(at => d.Cells[at].WallType == 0 && !d.Cells[at].Seen);
            int inner = Enumerable.Range(0, d.Cells.Length).Last(at => d.Cells[at].WallType == 0 && !d.Cells[at].Seen && at / d.Width < 0xe0 && at % d.Width < 0xe0);
            Assert.That(edge, Is.GreaterThan(0x4000));
            See(g, edge);
            See(g, inner);
            var runner = new SequenceRunner(AutomapScreen.Screen(g), g);
            runner.Advance(0, null);
            Assert.That((g.Automap.Cells[edge], g.Automap.Cells[inner]), Is.EqualTo((ProphetAutomap.EdgeFloor, ProphetAutomap.Floor)));

            var h = Started();
            TestWorld.RunClicking(h, LevelEntry.Enter(h, Desert));
            runner = new SequenceRunner(AutomapScreen.Screen(h), h);
            runner.Advance(0, null);
            Assert.That(h.Automap.Cells[edge], Is.EqualTo(AutomapCells.None), "the memory not shown");
            Press(runner, MemoryAutomapScreen.ButtonShowMemory);
            Assert.That((h.Automap.Cells[edge], h.Automap.Cells[inner]),
                Is.EqualTo(((byte)(ProphetAutomap.EdgeFloor | AutomapCells.Remembered), (byte)(ProphetAutomap.Floor | AutomapCells.Remembered))));
            Assert.That(ProphetAutomap.ForWork(h, h.Here)[edge], Is.EqualTo(MenzoAutomap.None), "a save knows nothing of it");
        }

        /// <summary>What was seen of a level is remembered by leaving it and by saving, without the map ever opened.</summary>
        [Test]
        public void LeavingAndSavingRemember()
        {
            var g = Started();
            var left = g.Here;
            int Unseen() => Enumerable.Range(0, g.Here.Data.Cells.Length).First(at => g.Here.Data.Cells[at].WallType == 0 && !g.Here.Data.Cells[at].Seen);
            int first = Unseen();
            See(g, first);
            Assert.That(MenzoAutomap.Memory(g, left)?[first] ?? 0, Is.Zero, "not yet");
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, g.PartyX >> 16, g.PartyY >> 16, 0x17, 0x18, 0, 0x1e));
            Assert.That(g.Here, Is.Not.SameAs(left));
            Assert.That(MenzoAutomap.Memory(g, left)[first], Is.EqualTo(1), "by leaving");
            int second = Unseen();
            See(g, second);
            Assert.That(MenzoAutomap.Memory(g, g.Here)?[second] ?? 0, Is.Zero, "not yet");
            Assert.That(SaveGames.Save(g, new MemorySaveStore(), 1, "x"), Is.True);
            Assert.That(MenzoAutomap.Memory(g, g.Here)[second], Is.EqualTo(1), "by saving");
        }

        /// <summary>A hostile figure beside the party and in its view shows, unless it hides in the ground or nobody sees it; what detects enemies shows each, what detects the undead those too (DF-E100).</summary>
        [Test]
        public void WhichHostileFiguresTheMapShows()
        {
            var g = Started();
            g.DetectEnemies = g.DetectUndead = 0;
            int undead = Enumerable.Range(1, 0x20).First(t => (g.TypeNumbered(t).Abilities & 0x200) != 0 && (g.TypeNumbered(t).Resistance & 1) == 0);
            int living = Enumerable.Range(1, 0x20).First(t => (g.TypeNumbered(t).Abilities & 0x200) == 0);
            PlacedObject Figure(int type, int flags, int colsAway)
            {
                int col = (g.PartyX >> 16) + colsAway, row = g.PartyY >> 16;
                return new PlacedObject { Type = type, Flags = flags, Col = col << 16 | 0x8000, Row = row << 16 | 0x8000, Cell = row * g.Here.Data.Width + col };
            }
            var near = Figure(living, 0, 1);
            Assert.That(ProphetConversations.UnderstandsAnimals(g), Is.False);
            g.Here.Data.SetWordAt(near.Cell, g.Here.Data.Cells[near.Cell].Word & ~InView);
            Assert.That(ProphetAutomapScreen.Shows(g, near), Is.False, "out of view");
            See(g, near.Cell, InView);
            var hidden = Figure(living, ProphetFigures.HiddenBit, 1);
            var unseen = Figure(living, ProphetFigures.InvisibleBit, 1);
            var farUndead = Figure(undead, 0, 11);
            Assert.Multiple(() =>
            {
                Assert.That(ProphetAutomapScreen.Shows(g, near), Is.True, "near and in view");
                Assert.That(ProphetAutomapScreen.Shows(g, hidden), Is.False, "in the ground");
                Assert.That(ProphetAutomapScreen.Shows(g, unseen), Is.False, "seen by nobody");
                Assert.That(ProphetAutomapScreen.Shows(g, farUndead), Is.False, "far");
                Assert.That(ProphetAutomapScreen.Shows(g, Figure(living, PlacedObject.DeadBit, 1)), Is.False, "dead");
                g.DetectUndead = 1;
                Assert.That(ProphetAutomapScreen.Shows(g, farUndead), Is.True, "undead, detected");
                Assert.That(ProphetAutomapScreen.Shows(g, near), Is.True, "the near one still");
                Assert.That(ProphetAutomapScreen.Shows(g, unseen), Is.False, "seen by nobody, no undead");
                g.TypeNumbered(undead).Resistance |= 1;
                Assert.That(ProphetAutomapScreen.Shows(g, farUndead), Is.False, "an undead that escapes the detection");
                g.DetectEnemies = 1;
                Assert.That(ProphetAutomapScreen.Shows(g, unseen) && ProphetAutomapScreen.Shows(g, hidden), Is.True, "every enemy, detected");
            });
        }

        /// <summary>From the play screen's area into the automap, over its buttons to another level and back, and out again by the right button.</summary>
        [Test]
        public void SmokeTheScreenFromThePlayScreenAndBack()
        {
            var g = Started();
            int first = g.Level, second = first == 0 ? 1 : 0;
            TestWorld.RunClicking(g, LevelEntry.Enter(g, second));
            TestWorld.RunClicking(g, LevelEntry.Enter(g, first));
            var runner = new SequenceRunner(WorldClicks.Click(g, 337, 120, Mouse.ButtonLeft), g);
            runner.Advance(0, null);
            Assert.That(g.UiScreen, Is.EqualTo(WorldClicks.ScreenAutomap), "opened by its area");
            bool notes = g.Automap.ShowNotes;
            Press(runner, MemoryAutomapScreen.ButtonToggleNotes);
            Assert.That(g.Automap.ShowNotes, Is.EqualTo(!notes));
            Press(runner, MemoryAutomapScreen.ButtonSaveFile);
            Assert.That(File.Exists(AutomapPrint.FilePath(g.Automap, g.Level)), Is.True);
            Press(runner, MemoryAutomapScreen.ButtonNextLevel);
            Assert.That((g.Automap.Level, g.Automap.Live), Is.EqualTo((second, false)));
            Press(runner, MemoryAutomapScreen.ButtonPreviousLevel);
            Assert.That((g.Automap.Level, g.Automap.Live), Is.EqualTo((first, true)));
            Click(runner, 100, 100, Mouse.ButtonRight);
            Assert.That(g.UiScreen, Is.Not.EqualTo(WorldClicks.ScreenAutomap));
        }
    }
}
