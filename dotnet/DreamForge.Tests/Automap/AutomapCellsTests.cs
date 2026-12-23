// SPDX-License-Identifier: GPL-3.0-only
// The automap's rules (Simulation/Automap/AutomapCells, revenloft-re src/game/ui/automap.c): the class bytes built from the
// map words, the wall tile by the neighbours, which hostile figures show, the scroll limits after revenloft-re's
// tests/expected/code2/amap4.txt (family scroll), and the level shown from memory.
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Automap
{
    public class AutomapCellsTests
    {
        const int Seen = 0x400, InView = 0x40, Door = 0x80, Mark = 0x800;

        // The test world with the game's automap layout; `setup` makes level 3's map.
        static GameState World(System.Action<Level> setup = null)
        {
            var g = TestWorld.New(setup);
            g.Automap.Layout = StrahdAutomap.Layout;
            g.Automap.IsAlly = StrahdAutomap.IsAlly;
            g.Automap.Level = g.Level;
            return g;
        }

        static byte Class(GameState g, int x, int y) => g.Automap.Cells[g.Automap.Width * y + x];

        [Test]
        public void SeenCellsBecomeFloorWallsOrDoorsAndUnseenWallsOnlyBesideSeenFloor()
        {
            var g = World(lv =>
            {
                for (int y = 0; y < TestWorld.H; y++)
                    for (int x = 0; x < TestWorld.W; x++) TestWorld.SetWord(lv, y, x, 1);           // walls, wall type 1, unseen
                TestWorld.SetWord(lv, 5, 5, Seen);                                                  // a seen open cell
                TestWorld.SetWord(lv, 5, 6, Seen | 1);                                              // a seen wall
                TestWorld.SetWord(lv, 5, 7, Seen | Mark | 1);                                       // a seen marked wall
                TestWorld.SetWord(lv, 6, 6, Seen | Door | 1);                                       // doors: open record, closed record, a switch, none
                TestWorld.SetWord(lv, 7, 6, Seen | Door | 1);
                TestWorld.SetWord(lv, 8, 6, Seen | Door | 1);
                TestWorld.SetWord(lv, 9, 6, Seen | Door | 1);
                TestWorld.SetWord(lv, 2, 2, 0);                                                     // an unseen open cell
                TestWorld.Record(lv, 6, 6, CellObjects.KindDoor, arg6: 0);
                TestWorld.Record(lv, 7, 6, CellObjects.KindDoor, arg6: 8);
                TestWorld.Record(lv, 8, 6, CellObjects.KindSwitch);
            });
            g.PartyX = TestWorld.Fx(0, 0x8000);
            g.PartyY = TestWorld.Fx(0, 0x8000);
            AutomapCells.Build(g, g.Here, true);
            Assert.Multiple(() =>
            {
                Assert.That(Class(g, 5, 5), Is.EqualTo(AutomapCells.FloorOutdoor), "seen open cell under the sky");
                Assert.That(Class(g, 6, 5), Is.EqualTo(AutomapCells.Wall), "seen wall");
                Assert.That(Class(g, 7, 5), Is.EqualTo(AutomapCells.MarkedWall), "seen marked wall");
                Assert.That(Class(g, 6, 6), Is.EqualTo(AutomapCells.Door), "door, record open");
                Assert.That(Class(g, 6, 7), Is.EqualTo(AutomapCells.DoorClosed), "door, record closed (phase 8: 0x8000)");
                Assert.That(Class(g, 6, 8), Is.EqualTo(AutomapCells.DoorClosed), "door with a record that is no door (0x8000)");
                Assert.That(Class(g, 6, 9), Is.EqualTo(AutomapCells.DoorNoRecord), "door without a record");
                Assert.That(Class(g, 4, 4), Is.EqualTo(AutomapCells.Wall), "an unseen wall diagonal to the seen floor");
                Assert.That(Class(g, 5, 6), Is.EqualTo(AutomapCells.Wall), "an unseen wall below the seen floor");
                Assert.That(Class(g, 3, 3), Is.EqualTo(AutomapCells.None), "an unseen wall two cells away");
                Assert.That(Class(g, 2, 2), Is.EqualTo(AutomapCells.None), "an unseen open cell");
                Assert.That(Class(g, 0, 0), Is.EqualTo(AutomapCells.FloorOutdoor), "the party's cell, a wall, on the live level");
            });
        }

        [Test]
        public void AWallOfTheNothingTextureIsFloorAlsoUnseenAndALevelWithoutSkyHasIndoorFloor()
        {
            var g = World(lv =>
            {
                lv.Header.Sky = AutomapCells.NoSky;
                lv.Header.TextureTables = Enumerable.Range(0, 4).Select(_ => new short[64]).ToArray();
                lv.Header.TextureTables[0][2] = LevelTextures.NothingNumber;
                TestWorld.SetWord(lv, 4, 4, 2);                 // unseen wall of wall type 2
                TestWorld.SetWord(lv, 4, 5, Seen | 2);          // seen
                TestWorld.SetWord(lv, 4, 6, Seen);
            });
            AutomapCells.Build(g, g.Here, true);
            Assert.That(new[] { Class(g, 4, 4), Class(g, 5, 4), Class(g, 6, 4) }, Is.All.EqualTo(AutomapCells.FloorIndoor));
        }

        // DF-E101: the original built a level left after the party stood on its arrival cell, so the cell with the arrival's
        // coordinates became floor in the old level's map.
        [Test]
        public void ALevelShownFromMemoryHasNoFloorAtThePartysCoordinates()
        {
            var g = World(lv => { for (int y = 0; y < TestWorld.H; y++) for (int x = 0; x < TestWorld.W; x++) TestWorld.SetWord(lv, y, x, 1); });
            var other = new LevelState(7, TestWorld.NewLevel());
            for (int i = 0; i < other.Data.Cells.Length; i++) other.Data.SetWordAt(i, 1);
            g.Levels[7] = other;
            g.PartyX = TestWorld.Fx(3, 0x8000);
            g.PartyY = TestWorld.Fx(4, 0x8000);
            Assert.That(AutomapCells.Load(g, 7), Is.True, "a visited level loads");
            Assert.That(Class(g, 3, 4), Is.EqualTo(AutomapCells.None), "the other level's cell at the party's coordinates");
            Assert.That(AutomapCells.Load(g, g.Level), Is.True);
            Assert.That(Class(g, 3, 4), Is.EqualTo(AutomapCells.FloorOutdoor), "the live level's party cell");
            Assert.That(AutomapCells.Load(g, 9), Is.False, "a level not visited");
        }

        // A wall-like cell at (5, 5) among neighbours of the given classes (x - 1, y - 1, y + 1, x + 1).
        static int Tile(byte cls, byte west, byte north, byte south, byte east)
        {
            var a = new AutomapState { Layout = StrahdAutomap.Layout, Width = 10, Height = 10 };
            System.Array.Fill(a.Cells, AutomapCells.None);
            int i = 5 * 10 + 5;
            a.Cells[i] = cls;
            a.Cells[i - 1] = west;
            a.Cells[i - 10] = north;
            a.Cells[i + 10] = south;
            a.Cells[i + 1] = east;
            return AutomapCells.PickWallTile(a, i, 5, 5);
        }

        [Test]
        public void TheWallTileFollowsTheNeighbours()
        {
            const byte W = AutomapCells.Wall, F = AutomapCells.FloorIndoor, N = AutomapCells.None;
            Assert.Multiple(() =>
            {
                Assert.That(Tile(W, W, N, N, N), Is.EqualTo(StrahdAutomap.Layout.WallTiles[1]), "plain wall: the game's tile of mask 1");
                Assert.That(Tile(W, W, W, W, W), Is.EqualTo(StrahdAutomap.Layout.WallTiles[15]));
                Assert.That(Tile(AutomapCells.Door, N, W, W, N), Is.EqualTo(0x29), "open door between walls north and south");
                Assert.That(Tile(AutomapCells.Door, W, N, N, W), Is.EqualTo(0x2B), "open door between walls west and east");
                Assert.That(Tile(AutomapCells.Door, W, W, N, N), Is.EqualTo(3), "an open door otherwise: the mask");
                Assert.That(Tile(AutomapCells.DoorClosed, N, W, W, N), Is.EqualTo(0x28));
                Assert.That(Tile(AutomapCells.DoorClosed, W, N, N, W), Is.EqualTo(0x2A));
                Assert.That(Tile(AutomapCells.DoorNoRecord, F, N, N, N), Is.EqualTo(0x21), "door without record, floor west");
                Assert.That(Tile(AutomapCells.DoorNoRecord, N, F, N, N), Is.EqualTo(0x23));
                Assert.That(Tile(AutomapCells.DoorNoRecord, N, N, F, N), Is.EqualTo(0x22));
                Assert.That(Tile(AutomapCells.DoorNoRecord, N, N, N, F), Is.EqualTo(0x20));
                Assert.That(Tile(AutomapCells.DoorNoRecord, F, F, N, N), Is.EqualTo(0x20), "floor west and north: west wins (mask & 9)");
                Assert.That(Tile(AutomapCells.DoorNoRecord, W, N, N, N), Is.EqualTo(1), "no floor: the wall mask");
                Assert.That(Tile(AutomapCells.MarkedWall, W, F, F, W), Is.EqualTo(0x33), "illusion between floors north and south");
                Assert.That(Tile(AutomapCells.MarkedWall, F, W, W, F), Is.EqualTo(0x33), "illusion between floors west and east");
                Assert.That(Tile(AutomapCells.MarkedWall, F, W, N, N), Is.EqualTo(StrahdAutomap.Layout.WallTiles[2]), "illusion otherwise: a wall");
            });
        }

        // A hostile figure of type 1 (TestWorld: hostile) at (x, y); type 0x20 bit of its type's kind flags: undead.
        static GameState WithFigure(int x, int y, bool undead, bool inView)
        {
            var g = World();
            g.Here.Monsters.Clear();
            g.MonsterTypes[1].KindFlags = undead ? MonsterType.Undead : 0;
            g.Here.Monsters.Add(new PlacedObject { Col = TestWorld.Fx(x, 0), Row = TestWorld.Fx(y, 0), Type = 1, Cell = (ushort)(y * TestWorld.W + x) });
            if (inView) TestWorld.SetWord(g.Here.Data, y, x, InView | Seen);
            return g;
        }

        [Test]
        public void AHostileFigureShowsWhenDetectedOrInSightAndNear()
        {
            Assert.Multiple(() =>
            {
                Assert.That(AutomapCells.FindMonster(WithFigure(5, 5, false, true), 5, 5, 0), Is.EqualTo(0), "in sight, 4 cells from the party");
                Assert.That(AutomapCells.FindMonster(WithFigure(5, 5, false, false), 5, 5, 0), Is.EqualTo(-1), "not in sight");
                var near = WithFigure(5, 5, false, true);
                near.PartyY = TestWorld.Fx(5 + 10, 0);
                Assert.That(AutomapCells.FindMonster(near, 5, 5, 0), Is.EqualTo(0), "10 rows away");
                var far = WithFigure(5, 5, false, true);
                far.PartyY = TestWorld.Fx(5 + 11, 0);
                Assert.That(AutomapCells.FindMonster(far, 5, 5, 0), Is.EqualTo(-1), "11 rows away");
                var enemies = WithFigure(5, 5, false, false);
                enemies.DetectEnemies = 1;
                Assert.That(AutomapCells.FindMonster(enemies, 5, 5, 0), Is.EqualTo(0), "Detect Enemies shows it anywhere");
                var undead = WithFigure(5, 5, true, false);
                undead.DetectUndead = 1;
                Assert.That(AutomapCells.FindMonster(undead, 5, 5, 0), Is.EqualTo(0), "Detect Undead shows an undead figure anywhere");
                var absent = WithFigure(5, 5, false, true);
                absent.DetectEnemies = 1;
                absent.Here.Monsters[0].Absent = true;
                Assert.That(AutomapCells.FindMonster(absent, 5, 5, 0), Is.EqualTo(-1), "an absent figure");
            });
        }

        // DF-E100 (the owner's decision, 19.12.2026): the original showed only the undead while Detect Undead ran.
        [Test]
        public void WhileTheUndeadAreDetectedALivingFigureInSightAndNearStillShows()
        {
            var g = WithFigure(5, 5, false, true);
            g.DetectUndead = 1;
            Assert.That(AutomapCells.FindMonster(g, 5, 5, 0), Is.EqualTo(0));
        }

        [Test]
        public void ThePartyIsCentredNotBeyondTheSmallestOrigin()
        {
            var g = World();
            g.PartyX = TestWorld.Fx(30, 0x8000);
            g.PartyY = TestWorld.Fx(2, 0x8000);
            AutomapCells.CentreOnParty(g);
            Assert.That((g.Automap.OriginX, g.Automap.OriginY), Is.EqualTo((6, -22)));
            g.PartyY = TestWorld.Fx(-30, 0);
            AutomapCells.CentreOnParty(g);
            Assert.That(g.Automap.OriginY, Is.EqualTo(AutomapCells.OriginMin));
        }

        // revenloft-re tests/expected/code2/amap4.txt, family scroll: per map size and command the origins (column, row)
        // before and after, read as printed.
        static readonly string[] ScrollTemplate =
        {
            "scroll size=20x15 cmd=00: (-40,100)>(-40,100) (-39,10)>(-39,10) (-4,0)>(-4,0) (-3,-3)>(-3,-3) (0,-4)>(0,-4) (10,-39)>(10,-39) (100,-40)>(100,-40)",
            "scroll size=20x15 cmd=01: (-40,100)>(-40,96) (-39,10)>(-39,6) (-4,0)>(-4,-4) (-3,-3)>(-3,-7) (0,-4)>(0,-8) (10,-39)>(10,-43) (100,-40)>(100,-40)",
            "scroll size=20x15 cmd=02: (-40,100)>(-40,100) (-39,10)>(-39,10) (-4,0)>(-4,0) (-3,-3)>(-3,-3) (0,-4)>(0,-4) (10,-39)>(10,-35) (100,-40)>(100,-36)",
            "scroll size=20x15 cmd=04: (-40,100)>(-40,100) (-39,10)>(-43,10) (-4,0)>(-8,0) (-3,-3)>(-7,-3) (0,-4)>(-4,-4) (10,-39)>(6,-39) (100,-40)>(96,-40)",
            "scroll size=20x15 cmd=08: (-40,100)>(-36,100) (-39,10)>(-35,10) (-4,0)>(-4,0) (-3,-3)>(-3,-3) (0,-4)>(0,-4) (10,-39)>(10,-39) (100,-40)>(100,-40)",
            "scroll size=20x15 cmd=10: (-40,100)>(-40,60) (-39,10)>(-39,-30) (-4,0)>(-4,-40) (-3,-3)>(-3,-40) (0,-4)>(0,-40) (10,-39)>(10,-40) (100,-40)>(100,-40)",
            "scroll size=20x15 cmd=20: (-40,100)>(-40,-32) (-39,10)>(-39,-32) (-4,0)>(-4,-32) (-3,-3)>(-3,-32) (0,-4)>(0,-32) (10,-39)>(10,-32) (100,-40)>(100,-32)",
            "scroll size=20x15 cmd=40: (-40,100)>(-40,100) (-39,10)>(-40,10) (-4,0)>(-40,0) (-3,-3)>(-40,-3) (0,-4)>(-40,-4) (10,-39)>(-30,-39) (100,-40)>(60,-40)",
            "scroll size=20x15 cmd=80: (-40,100)>(-28,100) (-39,10)>(-28,10) (-4,0)>(-28,0) (-3,-3)>(-28,-3) (0,-4)>(-28,-4) (10,-39)>(-28,-39) (100,-40)>(-28,-40)",
            "scroll size=150x120 cmd=00: (-40,100)>(-40,100) (-39,10)>(-39,10) (-4,0)>(-4,0) (-3,-3)>(-3,-3) (0,-4)>(0,-4) (10,-39)>(10,-39) (100,-40)>(100,-40)",
            "scroll size=150x120 cmd=01: (-40,100)>(-40,96) (-39,10)>(-39,6) (-4,0)>(-4,-4) (-3,-3)>(-3,-7) (0,-4)>(0,-8) (10,-39)>(10,-43) (100,-40)>(100,-40)",
            "scroll size=150x120 cmd=02: (-40,100)>(-40,100) (-39,10)>(-39,14) (-4,0)>(-4,4) (-3,-3)>(-3,1) (0,-4)>(0,0) (10,-39)>(10,-35) (100,-40)>(100,-36)",
            "scroll size=150x120 cmd=04: (-40,100)>(-40,100) (-39,10)>(-43,10) (-4,0)>(-8,0) (-3,-3)>(-7,-3) (0,-4)>(-4,-4) (10,-39)>(6,-39) (100,-40)>(96,-40)",
            "scroll size=150x120 cmd=08: (-40,100)>(-36,100) (-39,10)>(-35,10) (-4,0)>(0,0) (-3,-3)>(1,-3) (0,-4)>(4,-4) (10,-39)>(14,-39) (100,-40)>(104,-40)",
            "scroll size=150x120 cmd=10: (-40,100)>(-40,60) (-39,10)>(-39,-30) (-4,0)>(-4,-40) (-3,-3)>(-3,-40) (0,-4)>(0,-40) (10,-39)>(10,-40) (100,-40)>(100,-40)",
            "scroll size=150x120 cmd=20: (-40,100)>(-40,73) (-39,10)>(-39,50) (-4,0)>(-4,40) (-3,-3)>(-3,37) (0,-4)>(0,36) (10,-39)>(10,1) (100,-40)>(100,0)",
            "scroll size=150x120 cmd=40: (-40,100)>(-40,100) (-39,10)>(-40,10) (-4,0)>(-40,0) (-3,-3)>(-40,-3) (0,-4)>(-40,-4) (10,-39)>(-30,-39) (100,-40)>(60,-40)",
            "scroll size=150x120 cmd=80: (-40,100)>(0,100) (-39,10)>(1,10) (-4,0)>(36,0) (-3,-3)>(37,-3) (0,-4)>(40,-4) (10,-39)>(50,-39) (100,-40)>(102,-40)",
        };

        [Test]
        public void TheScrollLimitsAreTheTemplates()
        {
            int cases = 0;
            foreach (var line in ScrollTemplate)
            {
                var head = Regex.Match(line, @"size=(\d+)x(\d+) cmd=([0-9a-f]+):");
                int width = int.Parse(head.Groups[1].Value), height = int.Parse(head.Groups[2].Value);
                int cmd = System.Convert.ToInt32(head.Groups[3].Value, 16);
                foreach (Match m in Regex.Matches(line, @"\((-?\d+),(-?\d+)\)>\((-?\d+),(-?\d+)\)"))
                {
                    var a = new AutomapState { Width = width, Height = height, ScrollCommand = cmd,
                                               OriginX = int.Parse(m.Groups[1].Value), OriginY = int.Parse(m.Groups[2].Value) };
                    AutomapCells.ScrollOrigin(a);
                    Assert.That((a.OriginX, a.OriginY), Is.EqualTo((int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value))), line + " at " + m.Value);
                    cases++;
                }
            }
            Assert.That(cases, Is.EqualTo(18 * 7));
            var two = new AutomapState { Width = 20, Height = 15, ScrollCommand = 3 };
            AutomapCells.ScrollOrigin(two);
            Assert.That((two.OriginX, two.OriginY), Is.EqualTo((0, -4)), "two bits: the lowest wins");
        }

        /// <summary>A page in steps: ten steps of four cells, each held by its own limit, and a held button goes on in single steps.</summary>
        [TestCase(0x10, 0, 0, 0, -40)] [TestCase(0x20, 0, 0, 0, 40)] [TestCase(0x20, 0, 60, 0, 80)] [TestCase(0x80, 50, 0, 86, 0)]
        public void APageInStepsStopsAtTheStepsLimits(int command, int x, int y, int toX, int toY)
        {
            var a = new AutomapState { Layout = new AutomapLayout { PageInSteps = true }, Width = 130, Height = 120, OriginX = x, OriginY = y, ScrollCommand = command };
            AutomapCells.ScrollOrigin(a);
            Assert.That((a.OriginX, a.OriginY, a.ScrollCommand), Is.EqualTo((toX, toY, command >> 4)));
        }

        /// <summary>
        /// DF-E108 kept: a four-cell step down goes on while the origin row is below the height less 43, a step right while
        /// the origin column is below the width less 44, as revenloft-re's automap.c:1139 and 1143 (`<`, built byte for
        /// byte as the original); `amap4`'s scroll family has no origin at these limits.
        /// </summary>
        [Test]
        public void TheStepLimitIsHeightLess43AndWidthLess44()
        {
            (int X, int Y) Step(int cmd, int x, int y)
            {
                var a = new AutomapState { Width = 150, Height = 120, ScrollCommand = cmd, OriginX = x, OriginY = y };
                AutomapCells.ScrollOrigin(a);
                return (a.OriginX, a.OriginY);
            }
            Assert.That(new[] { Step(2, 0, 73), Step(2, 0, 76), Step(2, 0, 77) }, Is.EqualTo(new[] { (0, 77), (0, 80), (0, 77) }), "down: 120 - 43 = 77, a row of 76 still steps, 77 stays");
            Assert.That(new[] { Step(8, 102, 0), Step(8, 105, 0), Step(8, 106, 0) }, Is.EqualTo(new[] { (106, 0), (109, 0), (106, 0) }), "right: 150 - 44 = 106, a column of 105 still steps, 106 stays");
        }
    
        /// <summary>
        /// The cells a save writes (level_save_work): the party's cell is floor on its own level, while the cell of the same
        /// place on another visited level stays what that level's map says (DF-E101); the automap shown is not touched.
        /// </summary>
        [Test]
        public void ASavedLevelsCellsKnowThePartyOnlyOnItsOwnLevel()
        {
            var g = World();
            var other = g.Levels[4] = new LevelState(4, TestWorld.NewLevel());
            TestWorld.SetWord(other.Data, 2, 3, Seen);
            g.Automap.Cells[0] = 0x55;
            int party = TestWorld.W * (g.PartyY >> 16) + (g.PartyX >> 16);

            byte[] here = AutomapCells.ForWork(g, g.Here), there = AutomapCells.ForWork(g, other);
            Assert.That((here.Length, here[party], there[party]), Is.EqualTo((TestWorld.W * TestWorld.H, AutomapCells.FloorOutdoor, AutomapCells.None)), "the party's place");
            Assert.That(there[TestWorld.W * 2 + 3], Is.EqualTo(AutomapCells.FloorOutdoor), "a seen cell of the other level");
            Assert.That(g.Automap.Cells[0], Is.EqualTo(0x55), "the automap shown");
        }
}
}
