// SPDX-License-Identifier: GPL-3.0-only
// The automap screen's drawing (Simulation/Automap/AutomapScreen, revenloft-re src/game/ui/automap.c): the facing line
// after tests/expected/code2/amap2.txt (family marker, with the template's step vector), the line stepper, the random
// draws of the frame and of the page (DF-E104), the places of cells, symbols and notes, the legend's tree (DF-E102),
// the symbols of a level shown from memory (B031, DF-E103) and a smoke test on the quick start.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Automap
{
    public class AutomapScreenTests
    {
        const int Seen = 0x400;

        // The test world with the game's automap layout and, with `art`, the game's pictures and strings.
        static GameState World(bool art, System.Action<Level> setup = null)
        {
            var g = TestWorld.New(setup);
            g.Automap.Layout = StrahdAutomap.Layout;
            g.Automap.IsAlly = StrahdAutomap.IsAlly;
            g.Automap.Level = g.Level;
            if (art)
            {
                System.Func<string, byte[]> read = name => System.IO.File.ReadAllBytes(GameData.Require(StrahdsPossession.Profile.Key, name));
                g.Art = new ScreenArt(read);
                g.Art.ReadBases(read("INIT"), 0, 2, 14);
            }
            return g;
        }

        static int Hud(GameState g, int picture) => g.Art.HudBase + picture;

        static List<IndexedCanvas.Op> Drawn(GameState g, int picture, int sprite = -2) =>
            g.Screen.Pages.Draw.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES0" && o.Picture.Entry == Hud(g, picture)
                                               && (sprite == -2 || o.Picture.Frame == sprite)).ToList();

        // amap2 family marker: position (row, column), facing, and the line's end or none; the template's step vector is
        // ((90 - facing) * 0x300, (facing - 180) * 0x400) for the row and the column.
        static readonly (int row, int col, int facing, int endRow, int endCol)[] Markers =
        {
            (100, 100, 0, 108, 77), (3, 3, 90, -1, -1), (0x18F, 50, 180, 390, 50), (0x190, 70, 270, 383, 81), (0, 0, 45, -1, -1),
            (200, 0, 359, 174, 22), (50, 1, 100, -1, -1), (300, 99, 200, 289, 101), (120, 200, 10, 127, 178), (60, 140, 300, 40, 155),
            (2, 100, 180, -1, -1), (395, 100, 0, -1, -1),
        };

        [Test]
        public void TheFacingLineEndsAsTheTemplatesAndOnlyOnTheScreen()
        {
            foreach (var m in Markers)
            {
                bool drawn = AutomapScreen.FacingLineEnd(m.row, m.col, (90 - m.facing) * 0x300, (m.facing - 180) * 0x400, out int endRow, out int endCol);
                Assert.That(drawn, Is.EqualTo(m.endRow >= 0), $"marker at ({m.row}, {m.col}) facing {m.facing}: drawn");
                if (drawn) Assert.That((endRow, endCol), Is.EqualTo((m.endRow, m.endCol)), $"marker at ({m.row}, {m.col}) facing {m.facing}: end");
            }
        }

        [Test]
        public void TheLineStepsAsTheOriginalsStepper()
        {
            static List<(int, int)> Pixels(int c0, int r0, int c1, int r1)
            {
                var c = new IndexedCanvas(20, 20);
                c.Line(c0, r0, c1, r1, 7);
                Assert.That(c.Ops.Skip(1).All(o => o.What == IndexedCanvas.Op.Kind.Rect && o.W == 1 && o.H == 1 && o.Colour == 7), "one pixel per call");
                return c.Ops.Skip(1).Select(o => (o.X, o.Y)).ToList();
            }
            Assert.That(Pixels(0, 0, 5, 2), Is.EqualTo(new[] { (0, 0), (1, 0), (2, 1), (3, 1), (4, 2), (5, 2) }), "flat: along the columns");
            Assert.That(Pixels(0, 0, 4, 2), Is.EqualTo(new[] { (0, 0), (1, 1), (2, 1), (3, 2), (4, 2) }), "flat: an error of 0 steps the row");
            Assert.That(Pixels(5, 2, 0, 0), Is.EqualTo(new[] { (0, 0), (1, 0), (2, 1), (3, 1), (4, 2), (5, 2) }), "from the left end");
            Assert.That(Pixels(0, 0, 2, 5), Is.EqualTo(new[] { (0, 0), (0, 1), (1, 2), (1, 3), (2, 4), (2, 5) }), "steep: along the rows");
            Assert.That(Pixels(1, 5, 3, 1), Is.EqualTo(new[] { (1, 5), (2, 4), (2, 3), (3, 2), (3, 1) }), "rising: an error of 0 steps the column");
            Assert.That(Pixels(4, 3, 4, 0).Count, Is.EqualTo(4), "a column");
            Assert.That(Pixels(18, 3, 22, 3).Count, Is.EqualTo(2), "pixels off the canvas are left out");
        }

        static OriginalRandom After(int seed, int draws)
        {
            var r = new OriginalRandom((ushort)seed);
            for (int i = 0; i < draws; i++) r.Next();
            return r;
        }

        // The frame draws 76 + 69 border pieces from the second seed; the page after a note mode 44 + 46 from the same seed (DF-E104).
        [Test]
        public void TheFrameAndThePageDrawTheOriginalsCountOfRandomNumbers()
        {
            var g = World(false);
            g.Clock.Ticks = 0x12345;
            AutomapScreen.DrawScreenFrame(g);
            Assert.That((g.Automap.FloorSeed, g.Automap.BorderSeed), Is.EqualTo((0x12345, 0x12345)));
            Assert.That(g.Random.Next(), Is.EqualTo(After(0x2345, 76 + 69).Next()), "the frame's border");
            AutomapScreen.RedrawPage(g, false);
            Assert.That(g.Random.Next(), Is.EqualTo(After(0x2345, 44 + 46).Next()), "the page's border");
            Assert.That(g.Screen.Pages.DrawPage, Is.EqualTo(1), "the page is shown and the draw page flipped");
        }

        [Test]
        public void CellsSymbolsAndTheFacingLineStandAtTheirPlaces()
        {
            var g = World(true, lv => TestWorld.SetWord(lv, 3, 2, Seen));         // map cell (2, 3) seen
            g.Here.Monsters.Clear();
            g.Here.Fixtures.Add(new PlacedObject { Col = TestWorld.Fx(2, 0x4000), Row = TestWorld.Fx(3, 0x6666), Type = 0x99 });
            g.PartyX = TestWorld.Fx(2, 0x2000);
            g.PartyY = TestWorld.Fx(3, 0x3333);
            g.Facing = 0;
            AutomapCells.Build(g, g.Here, true);
            AutomapScreen.RedrawWindow(g, 0, 0, AutomapCells.WindowCols, AutomapCells.WindowRows, false);
            int row = 2 * AutomapScreen.CellRows + 6, col = 3 * AutomapScreen.CellCols + 4;
            Assert.Multiple(() =>
            {
                Assert.That(Drawn(g, 0x34, AutomapCells.FloorOutdoor).Select(o => (o.X, o.Y)), Is.EqualTo(new[] { (col, row) }), "the cell's tile");
                Assert.That(Drawn(g, 0x34, AutomapScreen.FixtureIcon).Select(o => (o.X, o.Y)), Is.EqualTo(new[] { (col + 2, row - 1 + 2) }), "the fixture by its fractions");
                Assert.That(Drawn(g, 0x34, AutomapScreen.PartyIcon).Select(o => (o.X, o.Y)), Is.EqualTo(new[] { (col + 1, row + 1 - 2) }), "the party's marker, two rows up");
                var line = g.Screen.Pages.Draw.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Rect && o.Colour == AutomapScreen.LineColour).ToList();
                Assert.That(line.First().X, Is.EqualTo(col + 1), "the line starts at the marker's place");
                Assert.That(line.Max(o => o.X), Is.EqualTo(col + 1 + 7), "facing 0 is along the map's rows: across; the test's sine steps 0xFFFF, so 8 steps reach 7 columns");
                Assert.That(line.All(o => o.Y == row + 1), "a straight line");
                Assert.That(Drawn(g, 0x3E).All(o => o.Clip.Equals(AutomapScreen.Window)), "the backdrop is kept to the window");
            });
        }

        [Test]
        public void TheLegendShowsTheTreeOnALevelWithASky()
        {
            int Legend(byte sky)
            {
                var g = World(true, lv => lv.Header.Sky = sky);
                AutomapScreen.DrawScreenFrame(g);
                return Drawn(g, 0x34).Count(o => o.X == 0xF6 && o.Picture.Frame == AutomapScreen.TreeIcon);
            }
            Assert.That(Legend(1), Is.EqualTo(1), "with a sky");
            Assert.That(Legend(AutomapCells.NoSky), Is.Zero, "without");
        }

        // B031 (a): the exit's symbol read the live table at the shown fixture's index; DF-E103: the live level's allies showed over another level.
        [Test]
        public void ALevelShownFromMemoryShowsItsOwnFixturesAndNoAlliesOfTheLiveLevel()
        {
            var g = World(true);
            g.Here.Monsters.Clear();
            g.Here.Fixtures.Add(new PlacedObject { Col = TestWorld.Fx(2, 0), Row = TestWorld.Fx(2, 0), Type = 0x3E });
            g.Here.Monsters.Add(new PlacedObject { Col = TestWorld.Fx(2, 0), Row = TestWorld.Fx(2, 0), Type = 0x48 });     // a bystander
            var other = new LevelState(5, TestWorld.NewLevel());
            for (int i = 0; i < other.Data.Cells.Length; i++) other.Data.SetWordAt(i, Seen);
            other.Fixtures.Add(new PlacedObject { Col = TestWorld.Fx(2, 0), Row = TestWorld.Fx(2, 0), Type = StrahdAutomap.Layout.Teleporter });
            g.Levels[5] = other;
            g.Automap.Live = false;
            g.Automap.Level = 5;
            Assert.That(AutomapCells.Load(g, 5), Is.True);
            AutomapScreen.RedrawWindow(g, 0, 0, AutomapCells.WindowCols, AutomapCells.WindowRows, false);
            Assert.That(Drawn(g, 0x34, AutomapScreen.TeleporterIcon).Count, Is.EqualTo(1), "the shown level's exit");
            Assert.That(Drawn(g, 0x34, AutomapScreen.AllyIcon), Is.Empty, "no ally of the live level");
            g.Automap.Live = true;
            g.Automap.Level = g.Level;
            AutomapCells.Load(g, g.Level);
            TestWorld.SetWord(g.Here.Data, 2, 2, Seen);
            AutomapCells.Build(g, g.Here, true);
            AutomapScreen.RedrawWindow(g, 0, 0, AutomapCells.WindowCols, AutomapCells.WindowRows, false);
            Assert.That(Drawn(g, 0x34, AutomapScreen.AllyIcon).Count, Is.EqualTo(1), "the ally on the live level");
        }

        // B031 (b): a floor item's symbol took its place in the cell from the figure table at the item's index.
        [Test]
        public void AFloorItemsSymbolStandsAtTheItemsOwnPlace()
        {
            var g = World(true, lv => TestWorld.SetWord(lv, 2, 2, Seen));
            g.Here.Monsters[0].Col = TestWorld.Fx(30, 0xE000);
            g.Here.Monsters[0].Row = TestWorld.Fx(30, 0xCCCC);
            g.Here.FloorItems.Add(new PlacedObject { Col = TestWorld.Fx(2, 0x4000), Row = TestWorld.Fx(2, 0x6666), Type = 1 });
            AutomapCells.Build(g, g.Here, true);
            AutomapScreen.RedrawWindow(g, 0, 0, AutomapCells.WindowCols, AutomapCells.WindowRows, false);
            int row = 2 * AutomapScreen.CellRows + 6, col = 2 * AutomapScreen.CellCols + 4;
            Assert.That(Drawn(g, 0x34, AutomapScreen.FloorItemIcon).Select(o => (o.X, o.Y)), Is.EqualTo(new[] { (col + 2, row - 1 + 2) }));
        }

        [Test]
        public void ANoteRunsToTheRightAndEachNextLineStands12RowsLowerKeptToTheWindow()
        {
            var g = World(true);
            var notes = g.Here.Notes;
            int note = AutomapNotes.Start(notes, 8 * 3 + 6, 5 * 4 + 4);       // the window's place of map cell (3, 4) with the origin at 0
            foreach (char c in "AB\rC\rD") AutomapNotes.Add(notes, note, (byte)c);
            AutomapScreen.DrawNotes(g, 0, 0);
            var font = g.Art.Font(StrahdAutomap.Layout.Font);
            var glyphs = g.Screen.Pages.Draw.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == StrahdAutomap.Layout.Font).ToList();
            Assert.That(glyphs.Select(o => (o.Picture.Frame, o.X, o.Y)), Is.EqualTo(new[]
                { ('A', 24, 30), ('B', 24 + font.Advance('A'), 30), ('C', 24, 42), ('D', 24, 54) }.Select(t => ((int)t.Item1, t.Item2, t.Item3))));
            Assert.That(glyphs.All(o => o.Clip.Equals(AutomapScreen.Window)), "kept to the window");
            g.Screen.Pages.Draw.Fill(IndexedCanvas.Clear);
            AutomapScreen.DrawNotes(g, 0, 60);
            Assert.That(g.Screen.Pages.Draw.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Draw), Is.Zero, "a note left of the window");
        }

        [Test]
        public void SmokeTheQuickStartsMapIsDrawnWithItsSeenCellsAndTheParty()
        {
            var g = TestWorld.QuickStart();
            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            for (int frame = 0; frame < 6; frame++) runner.Advance(2, null);
            var a = g.Automap;
            a.Level = g.Level;
            a.Live = true;
            a.Title = "";
            AutomapCells.CentreOnParty(g);
            Assert.That(AutomapCells.Load(g, g.Level), Is.True);
            g.Screen.Pages.Open();
            AutomapScreen.DrawScreenFrame(g);
            AutomapScreen.RedrawWindow(g, a.OriginX, a.OriginY, AutomapCells.WindowCols, AutomapCells.WindowRows, true);
            g.Screen.Pages.ShowWithItem(g.Screen.Pages.DrawPage);
            int party = a.Width * (g.PartyY >> 16) + (g.PartyX >> 16);
            Assert.That(a.Cells[party], Is.EqualTo(AutomapCells.FloorIndoor).Or.EqualTo(AutomapCells.FloorOutdoor), "the party's cell is floor");
            Assert.That(a.Cells.Take(a.Width * a.Height).Count(c => c != AutomapCells.None), Is.GreaterThan(1), "seen cells are shown");
            Assert.That(a.Title, Is.Not.Empty, "the level's title");
            Assert.That(g.Screen.Full.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Draw), Is.GreaterThan(100), "the page is shown");
        }
    }
}
