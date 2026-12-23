// SPDX-License-Identifier: GPL-3.0-only
// The automap screen's drawing (Simulation/Automap/AutomapScreen, revenloft-re src/game/ui/automap.c): the places of cells,
// symbols and the facing line, the symbols of a level shown from memory (B031, DF-E103) and a smoke test on the quick start.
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
