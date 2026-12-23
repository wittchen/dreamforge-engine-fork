// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's view: the pictures by the angle, the light of the sources and of the hour (expected values from the
// original's own code run in an emulator, menzo-code2 0x0004a5d0, 0x0004a2a0, 0x00047ea4, 22.12.2026), and what the rays see.
using System;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoViewTests
    {
        static DrawTables Tables() => MenzoDrawList.Numbers(new DrawTables { Groups = new FixtureGroups(0, 3, 25) });

        /// <summary>Window column, the party's facing and the figure's angle.</summary>
        static readonly (int Column, int Facing, int Angle)[] Seen =
            { (127, 0, 0), (127, 0, 180), (20, 90, 200), (240, 270, 31), (255, 180, 345), (60, 0, 299), (100, 45, 75), (200, 315, 120) };

        // type 0x40 is no enemy, 3 one without all its views, 5 one with them
        [TestCase(0x40, 2, new[] { 0, 0, 0, 1, 0, 0, 1, 0 })]
        [TestCase(0x40, 4, new[] { 0, 0, 2, 1, 0, 2, 3, 0 })]
        [TestCase(3, 4, new[] { 0, 0, 3, 1, 0, 3, 3, 0 })]
        [TestCase(0x40, 6, new[] { 3, 0, 1, 1, 0, 4, 3, 0 })]
        [TestCase(3, 6, new[] { 3, 0, 1, 1, 0, 3, 3, 0 })]
        [TestCase(5, 6, new[] { 3, 0, 1, 1, 0, 4, 3, 0 })]
        [TestCase(3, 8, new[] { 3, 0, 3, 1, 0, 6, 3, 0 })]
        [TestCase(5, 8, new[] { 4, 0, 2, 1, 0, 6, 3, 0 })]
        public void FiguresShowTheViewOfTheirAngle(int type, int views, int[] expected)
        {
            for (int i = 0; i < Seen.Length; i++)
            {
                var figure = new PlacedObject { Type = type, Walk = new FigureWalkState { Angle = Seen[i].Angle } };
                Assert.That(View(SpriteKind.Monster, figure, Seen[i].Column, Seen[i].Facing, views), Is.EqualTo(expected[i]), $"{Seen[i]}");
            }
        }

        // the facings 0, 1, 3 and 6 at window column 150, the party facing 90; the last two types have two layers
        [TestCase(0x60, 2, new[] { 0, 1, 1, 0 })]
        [TestCase(0x60, 3, new[] { 2, 0, 0, 1 })]
        [TestCase(0x60, 6, new[] { 4, 5, 1, 3 })]
        [TestCase(0x60, 8, new[] { 6, 7, 1, 4 })]
        [TestCase(0x60, 16, new[] { 4, 6, 2, 0 })]
        [TestCase(0x5a, 2, new[] { 0, 2, 2, 0 })]
        [TestCase(0x9b, 8, new[] { 2, 2, 2, 2 })]
        public void FixturesShowTheViewOfTheirFacing(int type, int views, int[] expected)
        {
            int[] faces = { 0, 1, 3, 6 };
            for (int i = 0; i < faces.Length; i++)
                Assert.That(View(SpriteKind.Fixture, new PlacedObject { Type = type, Face = faces[i] }, 150, 90, views), Is.EqualTo(expected[i]), $"facing {faces[i]}");
        }

        static int View(SpriteKind kind, PlacedObject o, int column, int facing, int views) =>
            SpriteFrames.PickFrame(new DrawScene { Tables = Tables(), Facing = facing, MiddleColumn = 127 }, new short[25], kind, o.Type, o, column, views);

        /// <summary>
        /// The angle off the view's axis is rounded: at column 10 the sixth of the circle changes between 45 and 46 degrees.
        /// Left of the window (DF-E221) a figure keeps the view of the window's first columns; the original gives 4.
        /// </summary>
        [TestCase(10, 45, 3)]
        [TestCase(10, 46, 2)]
        [TestCase(-1, 0, 3)]
        public void TheAngleOffTheAxisIsRoundedAndSigned(int column, int angle, int expected) =>
            Assert.That(View(SpriteKind.Monster, new PlacedObject { Type = 0x40, Walk = new FigureWalkState { Angle = angle } }, column, 0, 6), Is.EqualTo(expected));

        [Test]
        public void AFiguresStateChoosesItsPicture()
        {
            var t = Tables();
            t.SpriteBase[(int)SpriteKind.Monster] = 1000;
            var type = new MonsterType { ImageBase = 100, Views = 6, Frames = 4 };
            (int, bool) Picture(int state, int frame, int number = 5, bool dead = false) =>
                t.FigurePicture(t, type, new PlacedObject { Type = number, Dead = dead, Walk = new FigureWalkState { State = state, Frame = frame } });
            Assert.That(Picture(0, 3), Is.EqualTo((118, true)), "walking: the first of the frame's six, the view and the kind's first picture come after");
            Assert.That(Picture(1, 2), Is.EqualTo((1126, false)));
            Assert.That(Picture(2, 1), Is.EqualTo((1128, false)));
            Assert.That(Picture(3, 3), Is.EqualTo((1133, false)));
            Assert.That(Picture(0, 1, 0x11), Is.EqualTo((1106, false)), "the type with one view");
            Assert.That(Picture(3, 3, dead: true), Is.EqualTo((3, false)), "dead");
        }

        /// <summary>A light of each strength in cell (5, 5) of a map 20 cells wide, and what eight cells and objects in them get from it.</summary>
        [TestCase(1, new[] { 1, 0, 0, 0, 0, 0, 0, 0 })]
        [TestCase(2, new[] { 2, 1, 0, 0, 0, 0, 0, 0 })]
        [TestCase(3, new[] { 3, 2, 1, 0, 0, 0, 0, 1 })]
        [TestCase(4, new[] { 4, 3, 2, 1, 1, 1, 0, 2 })]
        public void ALightLosesAStepWithEachCell(int strength, int[] expected)
        {
            int[] cells = { 105, 106, 127, 165, 102, 42, 0, 143 };
            var s = new DrawScene
            {
                Tables = Tables(), MapWidth = 20, InView = _ => true,
                MonsterTypes = new[] { new MonsterType { Light = strength }, new MonsterType() },
                Monsters = cells.Select((c, i) => new PlacedObject { Cell = c, Type = Math.Min(i, 1) }).ToArray(),
                Columns = cells.Select(c => new ViewColumn { Cell = c, Height = 100 }).ToArray(),
                Project = (int row, int col, ref int column, out int size) => { column = 127; size = 0x200; },
            };
            var list = new DrawList();
            list.Build(s);
            Assert.That(s.Columns.Select(c => c.Shade), Is.EqualTo(expected), "walls");
            Assert.That(Enumerable.Range(0, list.Count).Select(i => list[i].Light), Is.EqualTo(expected), "objects");
        }

        [Test]
        public void ObjectsStandAtTheirHeight()
        {
            var t = Tables();
            t.FixtureTypes = Enumerable.Range(0, 0x5b).Select(i => new ObjectType { HeightOffset = i == 1 ? 0xBF : 12, ShapeBase = 50, Views = 1 }).ToArray();
            var s = new DrawScene
            {
                Tables = t, InView = _ => true,
                Fixtures = new[] { new PlacedObject { Type = 2, Raise = 30 }, new PlacedObject { Type = 1, Raise = 0xD3 }, new PlacedObject { Type = 0x5a, Raise = 30 } },
                FloorItems = new[] { new PlacedObject { Raise = 5 }, new PlacedObject { Raise = 5, Flying = true } },
                Project = (int row, int col, ref int column, out int size) => { column = 127; size = 0x200; },
            };
            var list = new DrawList();
            list.Build(s);
            Assert.That(Enumerable.Range(0, list.Count).Select(i => list[i].Raise), Is.EqualTo(new[] { 42, 0xD3, 12 - 0x2B, 5 - 64, 5 }),
                        "on another object; hanging; the lower of two layers; an item lying and one in flight");
            Assert.That((list[2].Image, list[2].UpperImage, list[2].UpperLift), Is.EqualTo((51, 50, 0xBF)));
            Assert.That(list.ScaleOf(SpriteKind.FloorItem, 1), Is.EqualTo(0x40), "the clicks find it in the list");
        }

        /// <summary>A living figure has its shadow on the floor, however high it is, and the mark of what holds it at half its height.</summary>
        [TestCase(8, FigureWalk.HeldBit, 201, -50, 1, -10)]
        [TestCase(8, FigureWalk.ImmobileBit, 211, -50, 1, -10)]
        [TestCase(8, FigureWalk.HeldBit | FigureWalk.ImmobileBit, 201, -50, 1, -10)]
        [TestCase(0xB, 0, -1, 0, -1, 0)]
        [TestCase(2, 0, -1, 0, 0, 0)]
        public void FiguresHaveShadowsAndMarks(int type, int flags, int mark, int lift, int shadow, int raise)
        {
            var t = Tables();
            t.MissileTypes = Enumerable.Range(0, 0x15).Select(i => new ObjectType { ShapeBase = i == 0x13 ? 200 : 210, Views = 1 }).ToArray();
            var types = Enumerable.Range(0, 0xC).Select(_ => new MonsterType { Height = 100, Views = 1 }).ToArray();
            var g = new GameState { Here = new LevelState(1, TestWorld.NewLevel()), DrawTables = t, MonsterTypes = types };
            g.Clock.Ticks = 4 * MenzoMainLoop.FrameTicks;
            var figure = new PlacedObject { Type = type, Flags = flags, Raise = 30 };
            g.Here.Monsters.Add(figure);
            var p = SightPictures.Figure(g, null, 0, 0, 0);
            Assert.That((p.HaloImage, p.HaloLift, p.ShadowImage, p.ShadowRaise), Is.EqualTo((mark, lift, shadow, raise)));
            figure.Dead = true;
            p = SightPictures.Figure(g, null, 0, 0, 0);
            Assert.That((p.HaloImage, p.ShadowImage), Is.EqualTo((-1, -1)), "dead");
        }

        /// <summary>Two missile types fill both rows of a high level with two pictures (menzo-code2 0x0004b000); lying low, one of them shows its middle one.</summary>
        [TestCase(0xC, true, 102, 100, 0xC0)]
        [TestCase(0xC, false, 101, -1, 0)]
        [TestCase(1, true, 105, 103, 0xC0)]
        [TestCase(1, false, 100, -1, 0)]
        [TestCase(2, true, 100, -1, 0)]
        public void SomeMissilesFillBothWallRows(int type, bool twoRows, int image, int upper, int lift)
        {
            var t = Tables();
            t.MissileTypes = Enumerable.Range(0, 0xD).Select(_ => new ObjectType { ShapeBase = 100, Views = 1 }).ToArray();
            var missile = new PlacedObject { Type = type, Raise = 20 };
            var list = new DrawList();
            list.Build(new DrawScene
            {
                Tables = t, InView = _ => true, Missiles = new[] { missile }, MissileCount = 1, TwoRows = twoRows,
                Project = (int row, int col, ref int column, out int size) => { column = 127; size = 0x200; },
            });
            Assert.That((list[0].Image, list[0].UpperImage, list[0].Raise, list[0].UpperLift), Is.EqualTo((image, upper, 20, lift)));

            var g = new GameState { Here = new LevelState(1, TestWorld.NewLevel()), DrawTables = t, MissileCount = 1 };
            g.Here.Data.Header.Format = LevelHeaderFormat.WallSetFaces;
            g.Here.Data.Header.TwoRowsFlag = (byte)(twoRows ? 0 : 1);
            g.Missiles.Add(missile);
            var seen = SightPictures.Missile(g, 0, 0, 0);
            Assert.That((seen.FromList, seen.Image, seen.UpperImage, seen.Raise, seen.UpperLift), Is.EqualTo((false, image, upper, 20, lift)), "the same without the list");
        }

        /// <summary>Lights and the way a wall faces take whole steps off its shade, never below 0, and off a sprite's of that size as many.</summary>
        [Test]
        public void LightTakesStepsOffTheShadeOfWallsAndSprites([Values(0, 5, 10)] int darkness)
        {
            var tables = ViewTables.ParseAngles(System.IO.File.ReadAllBytes(GameData.Require("menzo", "SINTAB")));
            var s = RowShade.Build(tables, MenzoView.Layout.LightLevelScale, darkness, 0);
            Assert.That(s.Walls.Max(w => w & 0xFF), Is.InRange(1, 8), "steps to take off, none above the cap that S's pairs have");
            for (int light = 0; light < 16; light++)                              // WallShadeView.Classes
                for (int size = 0; size < s.Walls.Length; size += 4)
                {
                    int step = Math.Max(0, (s.Walls[size] & 0xFF) - light), pair = step << 8 | step;
                    Assert.That(WallShade.Pair(s, size, light, false, false), Is.EqualTo(pair), $"a wall of size {size}, light {light}");
                    Assert.That(SpriteShade.Pair(s, size * 2, 0, light), Is.EqualTo(pair), $"a sprite of size {size * 2}, light {light}");
                }
        }

        // the light of the faces towards x - 1, y + 1, x + 1 and y - 1
        [TestCase(1, 0, 0, 0, 0)]
        [TestCase(2, 4, 8, 4, 1)]
        [TestCase(3, 3, 7, 3, 1)]
        [TestCase(12, 0, 0, 0, 0)]
        [TestCase(14, 8, 8, 8, 8)]
        [TestCase(19, 1, 0, 1, 3)]
        [TestCase(22, 4, 1, 4, 8)]
        public void TheHourLightsTheFaces(int hour, int west, int south, int east, int north)
        {
            var g = new GameState { Here = new LevelState(1, TestWorld.NewLevel()) };
            g.Clock.TimeOfDay = hour << 16;
            MenzoView.LightFaces(g);
            Assert.That(g.FaceLight, Is.EqualTo(new[] { west, south, east, north }));
            g.Here.Data.Header.Sky = ViewLayout.NoSky;
            MenzoView.LightFaces(g);
            Assert.That(g.FaceLight, Is.All.EqualTo(0), "no sky");
        }

        // ---- the walls that change their picture ----

        [TestCase(0, 91, new[] { 92, 93, 90, 91 })]
        [TestCase(0, 118, new[] { 115, 116, 117, 118 })]
        [TestCase(6, 0x33, new[] { 0x32, 0x33, 0x32, 0x33 })]
        [TestCase(6, 0x37, new[] { 0x38, 0x37, 0x38, 0x37 })]
        public void WallsRunThroughTheirPictures(int wallSet, int built, int[] shown)
        {
            var g = new GameState { Here = new LevelState(1, TestWorld.NewLevel()) };
            g.Here.Data.Header.WallSet = (byte)wallSet;
            g.Rays.Level = g.Level;
            foreach (int expected in shown)
            {
                MenzoView.AnimateWalls(g);
                Assert.That(g.WallSwaps[built], Is.EqualTo(expected));
            }
            Assert.That(g.WallSwaps.ContainsKey(94), Is.False, "the fifth of each five stands");
        }

        [Test]
        public void TheGateOpensAndItsCellsAreFree()
        {
            var lv = TestWorld.NewLevel(0x20, 0x30);
            lv.Header.WallSet = 10;
            lv.Header.WallTypes = Enumerable.Range(0, 64).Select(_ => new WallType()).ToArray();
            lv.SetWordAt(4 * 0x20 + 4, 0x418);
            var g = new GameState { Here = new LevelState(1, lv) };
            MenzoView.StartGate(g);
            Assert.That(lv.At(0x18, 0x2C).Word, Is.EqualTo(0x219), "a wall to see through beside the leaves");
            for (int i = 0; i < 7; i++) MenzoView.AnimateWalls(g);
            Assert.That(lv.At(4, 4).WallType, Is.EqualTo(0x18), "seven steps: still a wall");
            MenzoView.AnimateWalls(g);
            Assert.That((lv.At(4, 4).Word, g.TestQuestFlag(63)), Is.EqualTo((0x400, 0)));
            Assert.That(lv.Header.WallTypes[0x19].Faces[2], Is.EqualTo(new WallFace { LowerLeft = 0x28, LowerRight = 0x2D, UpperLeft = 0x28, UpperRight = 0x2D }));
        }

        // ---- the rays ----

        /// <summary>A world of a level with both games' wall tables, the party in the middle of cell (5, 5), with M's real angle tables.</summary>
        static GameState World(Action<Level> setup, int facing = 0)
        {
            var g = TestWorld.New(lv =>
            {
                lv.Header.TextureTables = Enumerable.Range(0, 4).Select(_ => Enumerable.Range(0, 64).Select(t => (short)t).ToArray()).ToArray();
                lv.Header.WallTypes = Enumerable.Range(0, 64).Select(t => new WallType()).ToArray();
                for (int t = 0; t < 64; t++)
                    for (int f = 0; f < 4; f++)
                        lv.Header.WallTypes[t].Faces[f] = new WallFace { LowerLeft = (short)(10 * f + 1), LowerRight = (short)(10 * f + 2), UpperLeft = (short)(10 * f + 3), UpperRight = (short)(10 * f + 4) };
                setup(lv);
            });
            g.View = ViewTables.ParseAngles(System.IO.File.ReadAllBytes(GameData.Require("menzo", "SINTAB")));
            g.ViewLayout = MenzoView.Layout;
            g.LevelLayout = Menzoberranzan.Profile.Levels;
            g.Here.Data.Header.NothingWallType = g.LevelLayout.NothingWallType;
            g.PartyX = g.PartyY = TestWorld.Fx(5, 0x8000);
            g.Facing = facing;
            return g;
        }

        static void Border(Level lv)
        {
            for (int i = 0; i < TestWorld.W; i++)
                foreach (var (r, c) in new[] { (0, i), (TestWorld.H - 1, i), (i, 0), (i, TestWorld.W - 1) }) TestWorld.SetWord(lv, r, c, 1);
        }

        /// <summary>Among solid walls the rays meet the cells and heights Strahd's caster, tested against the original's, meets.</summary>
        [Test]
        public void SolidWallsAreMetAsTheSharedCasterMeetsThem([Values(0, 45, 100, 190, 280, 355)] int facing)
        {
            void Map(Level lv)
            {
                Border(lv);
                foreach (var (r, c) in new[] { (3, 3), (3, 7), (8, 4), (7, 8), (9, 9), (2, 5) }) TestWorld.SetWord(lv, r, c, 2);
            }
            GameState g = World(Map, facing), s = World(Map, facing);
            SightCast.Cast(g);
            RayCast.Cast(s);
            Assert.That(g.Rays.Columns.Select(c => (c.Cell, c.Height)), Is.EqualTo(s.Rays.Columns.Select(c => (c.Cell, c.Height))));
            Assert.That(g.Rays.MaxDepth, Is.EqualTo(s.Rays.Columns.Min(c => c.Height)));
        }

        /// <summary>Facing 0 looks towards y + 1 and meets the faces towards y - 1; x falls from the window's left to its right.</summary>
        [Test]
        public void AFaceShowsItsHalvesFromTheViewersLeft()
        {
            var g = World(Border);
            SightCast.Cast(g);
            var ahead = g.Rays.Columns.Where(c => c.Cell == 11 * TestWorld.W + 5).ToArray();
            Assert.That(ahead.Select(c => (c.Wall, c.Overlay)).Distinct(), Is.EqualTo(new[] { (31, 33), (32, 34) }));
            foreach (var half in ahead.GroupBy(c => c.Wall)) Assert.That(half.Select(c => c.Position), Is.Ordered);
        }

        [Test]
        public void SeeThroughWallsAndTheEmptyTypeAndClosedDoors()
        {
            int Ahead(Action<Level> more, out GameState g)
            {
                g = World(lv => { Border(lv); more(lv); });
                SightCast.Cast(g);
                return g.Rays.Columns[127].Cell / TestWorld.W;
            }
            Assert.That(Ahead(lv => TestWorld.SetWord(lv, 7, 5, 0x202), out var g), Is.EqualTo(11), "the wall behind a see-through one");
            Assert.That((g.Rays.Near[127].Cell / TestWorld.W, SightCast.WallAt(g, 127).Cell / TestWorld.W), Is.EqualTo((7, 7)));

            Assert.That(Ahead(lv => TestWorld.SetWord(lv, 7, 5, 0x3F), out g), Is.EqualTo(7));
            Assert.That((g.Rays.Columns[127].Height, g.Rays.Columns[127].Wall, TestWorld.Word(g, 9, 5) & 0x400), Is.EqualTo((0, SightCast.NoTexture, 0)), "the empty type ends the view without a wall");

            void Door(Level lv, int phase)
            {
                TestWorld.SetWord(lv, 7, 5, 0x1081);
                TestWorld.Record(lv, 7, 5, CellObjects.KindDoor, arg6: (byte)phase);
            }
            Assert.That(Ahead(lv => Door(lv, 8), out g), Is.EqualTo(7), "a closed door");
            Assert.That(g.Rays.Columns[127].Height, Is.LessThan(SolidHeight(7)), "its leaf stands in the middle of the cell");
            Assert.That(Ahead(lv => Door(lv, 3), out g), Is.EqualTo(11), "through the gap of a half open one");
            Assert.That(Ahead(lv => Door(lv, 0), out g), Is.EqualTo(11));
        }

        static int SolidHeight(int row)
        {
            var g = World(lv => { Border(lv); TestWorld.SetWord(lv, row, 5, 1); });
            SightCast.Cast(g);
            return g.Rays.Columns[127].Height;
        }

        /// <summary>DF-E220: on a map without a wall at its edge no ray goes on in the next row.</summary>
        [Test]
        public void TheViewEndsAtTheMapsEdge([Values(90, 270)] int facing)
        {
            var g = World(lv => { }, facing);
            g.PartyX = TestWorld.Fx(facing == 90 ? 0 : TestWorld.W - 1, 0x8000);
            SightCast.Cast(g);
            var seen = Enumerable.Range(0, TestWorld.W * TestWorld.H).Where(i => g.Here.Data.Cells[i].InView).Select(i => i % TestWorld.W).ToArray();
            Assert.That(facing == 90 ? seen.Max() : TestWorld.W - 1 - seen.Min(), Is.LessThanOrEqualTo(2), "only cells by the party's edge");
        }

        /// <summary>The first saved game: from where the party stands the rays mark cells and meet walls.</summary>
        [Test]
        public void TheFirstSaveSeesItsLevel()
        {
            var save = SaveGame.Open(GameData.RequireSave("menzo"), MenzoSaves.Layout);
            var level = LevelsFile.Open(GameData.Require("menzo", "LEVELS.DAT")).ReadLevel(save.Level, Menzoberranzan.Profile.Levels);
            var g = new GameState
            {
                Level = save.Level, PartyX = (int)(save.X * 65536), PartyY = (int)(save.Y * 65536), Facing = save.Angle, ViewLayout = MenzoView.Layout, LevelLayout = Menzoberranzan.Profile.Levels,
                View = ViewTables.ParseAngles(System.IO.File.ReadAllBytes(GameData.Require("menzo", "SINTAB"))), Here = new LevelState(save.Level, level),
            };
            SightCast.Cast(g);
            Assert.That(level.Cells.Count(c => c.InView && c.Seen && c.IsOpen), Is.GreaterThan(3));
            Assert.That(g.Rays.Columns.Count(c => c.Height > 0), Is.GreaterThan(128), "columns with a wall");
            Assert.That(level.At(g.PartyX >> 16, g.PartyY >> 16).InView);
        }
    }
}
