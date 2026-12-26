// SPDX-License-Identifier: GPL-3.0-only
// The figures' thinking and walking (Simulation/World/Monsters.cs) against revenloft-re tests/game/monster/t_mon1.c and its
// expected output tests/expected/code2/mon1.txt (the heading ranks, the wanderer's new spot, the stalker's 24 printed
// calls, the walker's four), plus what the template fakes away: the reseeding from the BIOS counter, a turn, a blocked
// step that thinks again, the snap to the grid and a figure that hunts the party down. No game data.
using System;
using System.Globalization;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class MonsterTests
    {
        // mon1.txt: the `pick` lines (px, py, the rank bytes, the headings for choice 0 to 5) and the `stalker` lines i < 24
        // (column and row cells from the party, state word before and after, row and column after).
        static readonly string[] Picks =
        {
            "00000000 00000000 0000000000000000 77 77 77 77 5 77",
            "00000000 00008000 0000000000000000 77 77 77 77 3 77",
            "00000000 ffff8000 0000010003000200 77 4 6 2 2 77",
            "00000000 00010000 0300010000000200 77 0 6 2 1 77",
            "00000000 ffff0000 0000010003000200 77 4 6 2 2 77",
            "00000000 00020000 0300010000000200 77 0 6 2 5 77",
            "00000000 fffd0000 0000010003000200 77 4 6 2 6 77",
            "00000000 7fff0000 0300010000000200 77 0 6 2 3 77",
            "00008000 00000000 0000000000000000 77 77 77 77 5 77",
            "00008000 00008000 0000000000000000 77 77 77 77 6 77",
            "00008000 ffff8000 0000010003000200 77 4 6 2 1 77",
            "00008000 00010000 0300010000000200 77 0 6 2 0 77",
            "00008000 ffff0000 0000010003000200 77 4 6 2 2 77",
            "00008000 00020000 0300010000000200 77 0 6 2 0 77",
            "00008000 fffd0000 0000010003000200 77 4 6 2 3 77",
            "00008000 7fff0000 0300010000000200 77 0 6 2 7 77",
            "ffff8000 00000000 0100000002000300 77 6 4 0 4 77",
            "ffff8000 00008000 0100000002000300 77 6 4 0 0 77",
            "ffff8000 ffff8000 0200010003000400 6 4 0 2 6 77",
            "ffff8000 00010000 0300010002000400 6 0 4 2 1 77",
            "ffff8000 ffff0000 0200010003000400 6 4 0 2 6 77",
            "ffff8000 00020000 0400020001000300 0 6 2 4 1 77",
            "ffff8000 fffd0000 0100020004000300 4 6 2 0 6 77",
            "ffff8000 7fff0000 0400020001000300 0 6 2 4 2 77",
            "00010000 00000000 0100030002000000 77 2 4 0 0 77",
            "00010000 00008000 0100030002000000 77 2 4 0 6 77",
            "00010000 ffff8000 0200040003000100 2 4 0 6 2 77",
            "00010000 00010000 0300040002000100 2 0 4 6 2 77",
            "00010000 ffff0000 0200040003000100 2 4 0 6 2 77",
            "00010000 00020000 0400030001000200 0 2 6 4 7 77",
            "00010000 fffd0000 0100030004000200 4 2 6 0 0 77",
            "00010000 7fff0000 0400030001000200 0 2 6 4 5 77",
            "ffff0000 00000000 0100000002000300 77 6 4 0 0 77",
            "ffff0000 00008000 0100000002000300 77 6 4 0 3 77",
            "ffff0000 ffff8000 0200010003000400 6 4 0 2 7 77",
            "ffff0000 00010000 0300010002000400 6 0 4 2 6 77",
            "ffff0000 ffff0000 0200010003000400 6 4 0 2 1 77",
            "ffff0000 00020000 0400020001000300 0 6 2 4 7 77",
            "ffff0000 fffd0000 0100020004000300 4 6 2 0 3 77",
            "ffff0000 7fff0000 0400020001000300 0 6 2 4 5 77",
            "00020000 00000000 0100030002000000 77 2 4 0 3 77",
            "00020000 00008000 0100030002000000 77 2 4 0 0 77",
            "00020000 ffff8000 0200040003000100 2 4 0 6 0 77",
            "00020000 00010000 0300040002000100 2 0 4 6 0 77",
            "00020000 ffff0000 0200040003000100 2 4 0 6 3 77",
            "00020000 00020000 0300040002000100 2 0 4 6 3 77",
            "00020000 fffd0000 0100030004000200 4 2 6 0 6 77",
            "00020000 7fff0000 0400030001000200 0 2 6 4 3 77",
            "fffd0000 00000000 0100000002000300 77 6 4 0 0 77",
            "fffd0000 00008000 0100000002000300 77 6 4 0 2 77",
            "fffd0000 ffff8000 0200010003000400 6 4 0 2 3 77",
            "fffd0000 00010000 0300010002000400 6 0 4 2 2 77",
            "fffd0000 ffff0000 0200010003000400 6 4 0 2 1 77",
            "fffd0000 00020000 0300010002000400 6 0 4 2 1 77",
            "fffd0000 fffd0000 0200010003000400 6 4 0 2 4 77",
            "fffd0000 7fff0000 0400020001000300 0 6 2 4 5 77",
            "7fff0000 00000000 0100030002000000 77 2 4 0 3 77",
            "7fff0000 00008000 0100030002000000 77 2 4 0 7 77",
            "7fff0000 ffff8000 0200040003000100 2 4 0 6 6 77",
            "7fff0000 00010000 0300040002000100 2 0 4 6 1 77",
            "7fff0000 ffff0000 0200040003000100 2 4 0 6 6 77",
            "7fff0000 00020000 0300040002000100 2 0 4 6 2 77",
            "7fff0000 fffd0000 0200040003000100 2 4 0 6 3 77",
            "7fff0000 7fff0000 0300040002000100 2 0 4 6 2 77",
        };
        static readonly string[] Stalker =
        {
            "1 2 c198 c070 00200101 00297777",
            "2 -2 8078 8071 001c0101 002a7777",
            "3 2 c1a0 c070 00200101 002b7777",
            "3 -3 c188 c070 001b0101 002b7777",
            "-3 2 8188 8191 00200101 00257777",
            "3 -3 c068 c0b0 001b0101 002b7777",
            "-2 3 8090 80a1 00210101 00267777",
            "1 -3 0170 0141 001b0101 00297777",
            "-1 0 c148 0008 00397809 00449159",
            "-3 -2 00b0 8092 001c0101 00257777",
            "0 0 00b8 00ba 001e0101 00287777",
            "3 -1 0008 0031 001d0101 002b7777",
            "2 2 00e8 00f1 00200101 002a7777",
            "0 0 c028 c068 001e0101 00287777",
            "1 3 00d0 00e1 00210101 00297777",
            "-1 1 0198 019a 001f0101 00277777",
            "0 3 80c8 80e1 00210101 00287777",
            "0 0 c1e0 c0a0 001e0101 00287777",
            "-2 0 0178 c038 001e0101 00267777",
            "-1 3 4098 809a 00210101 00277777",
            "0 2 40e8 40e1 00200101 00287777",
            "1 -3 c0a0 c0c0 001b0101 00297777",
            "3 3 0158 0171 00210101 002b7777",
            "-2 1 4188 4191 001f0101 00267777",
        };

        /// <summary>
        /// A free map of <paramref name="width"/> x <paramref name="height"/> without figures, four members, Strahd's rules
        /// and tables, 0x60 hostile-by-the-game figure types of radius 0x2000 with four frames of half a cell.
        /// </summary>
        internal static GameState World(int width = 0x50, int height = 0x40)
        {
            var g = TestWorld.New(null, width, height);
            g.Here.Monsters.Clear();
            for (int i = 0; i < GameState.PartySize; i++) g.Party[i] = new Character { Name = "M" + i };
            g.Combat = StrahdCombat.Tables;
            g.MonsterTypes = Enumerable.Range(0, 0x60).Select(k => new MonsterType
            {
                Radius = 0x2000, Hostile = StrahdHooks.IsHostileType(k), Frames = 4, Steps = new[] { 0x8000, 0x8000, 0x8000, 0x8000 },
            }).ToArray();
            g.MonsterSoundBase = 1000;
            g.CombatSoundBase = 2000;
            return g;
        }

        static int Hex(string s) => unchecked((int)uint.Parse(s, NumberStyles.HexNumber));

        static void Wall(GameState g, int row, int col) => g.Here.Data.SetWordAt(row * g.Here.Data.Width + col, 1);

        static int[] Sounds(GameState g)
        {
            var list = new System.Collections.Generic.List<int>();
            SoundQueue.Flush(g);     // as the main loop's frame does
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample) list.Add(e.Sound.Sample);
            return list.ToArray();
        }

        // ------------------------------------------------------------------ mon1.txt

        [Test]
        public void TheHeadingRanksAndChoicesAreTheTemplatesForEveryDelta()
        {
            int[] sv = { 0, 0x8000, -0x8000, 0x10000, -0x10000, 0x20000, -0x30000, 0x7FFF0000 };
            var g = World();
            g.Random.Seed(11);
            var rank = new byte[8];
            int line = 0;
            for (int i = 0; i < 8; i++)
                for (int j = 0; j < 8; j++)
                {
                    var got = Enumerable.Range(0, 6).Select(n => Monsters.PickHeading(g, sv[i], sv[j], 77, n, rank).ToString()).ToArray();
                    string ranks = string.Concat(rank.Select(b => b.ToString("x2")));
                    Assert.That($"{sv[i]:x8} {sv[j]:x8} {ranks} {string.Join(" ", got)}", Is.EqualTo(Picks[line++]), $"pick line {line}");
                }
        }

        [Test]
        public void TheWandererStandsOnARandomFreeSpotOfTheAreaAfterTheCycleAndTriesAgainWhereItCannot()
        {
            var g = World();
            g.Here.Monsters.AddRange(Enumerable.Range(0, 6).Select(_ => TestWorld.Figure(0, 0, 8, absent: true)));
            var m = new PlacedObject { Row = 0x11111111, Col = 0x22222222, Type = 8, StateBits = 5 << 6 | 0xC000 | 1 };
            g.Random.Seed(120);
            Monsters.WanderNextTarget(g, m, 5);
            Assert.That((m.Row, m.Col, m.StateBits), Is.EqualTo((0x0037D2DF, 0x00492027, 0x0001)), "wander step=5 script=0");

            // script=1: the first two spots refused (walls there), the third taken.
            Wall(g, 0x37, 0x44);
            Wall(g, 0x2F, 0x4C);
            m = new PlacedObject { Row = 0x11111111, Col = 0x22222222, Type = 8, StateBits = 5 << 6 | 0xC000 | 1 };
            g.Random.Seed(121);
            Monsters.WanderNextTarget(g, m, 6);
            Assert.That((m.Row, m.Col, m.StateBits), Is.EqualTo((0x003013BB, 0x00474A85, 0x0001)), "wander step=5 script=1");

            m.Frame = 2;
            Monsters.WanderNextTarget(g, m, 6);
            Assert.That((m.Row, m.Col, m.Frame), Is.EqualTo((0x003013BB, 0x00474A85, 3)), "inside the cycle it only counts the frame");
        }

        /// <summary>DF-E53: the wanderer's jump and a figure's step aside when it snaps to the grid carry its cell along.</summary>
        [Test]
        public void AJumpAndAStepAsideAtTheSnapCarryTheFiguresCell()
        {
            var g = World();
            g.Here.Monsters.AddRange(Enumerable.Range(0, 6).Select(_ => TestWorld.Figure(0, 0, 8, absent: true)));
            var m = new PlacedObject { Row = 0x11111111, Col = 0x22222222, Cell = 7, Type = 8, StateBits = 5 << 6 | 0xC000 | 1 };
            g.Random.Seed(120);
            Monsters.WanderNextTarget(g, m, 5);
            Assert.That(m.Cell, Is.EqualTo(0x37 * g.Here.Data.Width + 0x49), "the jump's cell (row 0x37, column 0x49)");

            g = World(16, 16);
            g.StepMovement = true;
            g.PartyY = TestWorld.Fx(14, 0x8000);
            g.PartyX = TestWorld.Fx(14, 0x8000);
            var walled = new PlacedObject { Row = TestWorld.Fx(8, 0x4000), Col = TestWorld.Fx(8, 0x4000), Cell = 8 * 16 + 8, Type = 1, Face = 1 };
            g.Here.Monsters.Add(walled);
            Wall(g, 8, 8);
            g.Random.Seed(3);
            Monsters.SnapToGrid(g);
            int row = walled.Row >> 16, col = walled.Col >> 16;
            Assert.That(Math.Abs(row - 8) <= 1 && Math.Abs(col - 8) <= 1 && (row, col) != (8, 8), Is.True, "it stepped aside, not anew in a random cell");
            Assert.That(walled.Cell, Is.EqualTo(row * 16 + col), "the cell it stepped to");
        }

        [Test]
        public void TheStalkerThinksAsTheTemplatesTwentyFourCalls()
        {
            var g = World();
            g.PartyX = TestWorld.Fx(40, 0x1000);
            g.PartyY = TestWorld.Fx(30, 0x2000);
            for (int k = 0; k < 4; k++) g.Here.Monsters.Add(TestWorld.Figure(0, 0, 8, absent: true));
            g.Random.Seed(8);
            for (int i = 0; i < Stalker.Length; i++)
            {
                var f = Stalker[i].Split(' ');
                int dc = int.Parse(f[0]), dr = int.Parse(f[1]);
                var m = new PlacedObject { Col = (40 + dc) << 16 | 0x7777, Row = (30 + dr) << 16 | 0x0101, Type = 8, StateBits = Hex(f[2]) };
                g.Here.Monsters[3] = m;
                Monsters.ThinkStalker(g, m, 3);
                Assert.That((m.StateBits, m.Row, m.Col), Is.EqualTo((Hex(f[3]), Hex(f[4]), Hex(f[5]))), $"stalker i={i}");
                g.Random.Next();        // the template's CRC takes one number after each call
            }
        }

        // mon1.txt's walker lines (starting at fraction 0x1234), with the walker's step of 17.12.2026 (Monsters.Move): its
        // type's step of frame 1 (0x5000 here) and frame 2, where the original stepped a whole cell (columns 0x19, 0x18,
        // 0x19, 0x18 after, cells 409, 0, 537, 472) and kept frame 1; on the end cell's row it goes no further than that
        // cell's middle and stays there. Off its row it walks on as in the original.
        [TestCase(0x18, 7, 0x1234, 0x18 << 16 | 0x6234, 472, 2)]
        [TestCase(0x18, 7, 0x7000, 0x18 << 16 | 0x8000, 472, 2)]
        [TestCase(0x18, 7, 0x8000, 0x18 << 16 | 0x8000, 0, 1)]
        public void TheWalkerStepsAlongItsRowUntilTheEndCellWithoutTheMap(int col, int row, int fraction, int colAfter, int cellAfter, int frameAfter)
        {
            var g = World(64, 48);
            g.MonsterTypes[9].Steps = new[] { 0x1000, 0x5000, 0x9000, 0xD000 };
            var m = new PlacedObject { Col = col << 16 | fraction, Row = row << 16 | 0x4321, Type = 9, Flags = PlacedObject.ErraticBit, Hp = 2, StateBits = 1 << 6 };
            g.Here.Monsters.Add(m);
            Monsters.Move(g, m, g.TypeNumbered(9), 0);
            Assert.That((m.Row, m.Col, m.Cell, m.Hp, m.Frame), Is.EqualTo((row << 16 | 0x4321, colAfter, cellAfter, 1, frameAfter)));
        }

        // ------------------------------------------------------------------ what the template fakes away

        // A plain hostile figure at (row 5.5, col 3.5) facing east, the party at (5.5, 9.5) unless placed otherwise.
        static (GameState g, PlacedObject m) Hunter(int face = 2, int partyRow = 5, int partyCol = 9)
        {
            var g = World(16, 16);
            g.PartyY = TestWorld.Fx(partyRow, 0x8000);
            g.PartyX = TestWorld.Fx(partyCol, 0x8000);
            var m = new PlacedObject { Row = TestWorld.Fx(5, 0x8000), Col = TestWorld.Fx(3, 0x8000), Type = 1, Face = face };
            m.Cell = 5 * 16 + 3;
            g.Here.Monsters.Add(m);
            return (g, m);
        }

        [Test]
        public void ThinkingSeedsTheGeneratorFromTheBiosCounterAndAgainAtTheEnd()
        {
            var (g, m) = Hunter();
            uint growls = Enumerable.Range(1, 5000).Select(s => (uint)s).First(s => (int)(unchecked((uint)(new OriginalRandom((ushort)s).Next() * 1000)) >> 15) > 0x3DE);
            g.Clock.BootTicksAtZero = growls;
            g.Random.Seed(99);
            Monsters.Think(g, m, 0, 0);
            Assert.That(Sounds(g), Is.EqualTo(new[] { 1000 + g.TypeNumbered(1).Growl }), "the first number after the seed decides the growl");
            Assert.That(g.Random.Next(), Is.EqualTo(new OriginalRandom((ushort)growls).Next()), "the generator is seeded again at the end");
        }

        [Test]
        public void AFigureTurnsOneStepAFrameTowardsTheHeadingWantedAndStands()
        {
            var (g, m) = Hunter(face: 6, partyRow: 6, partyCol: 7);
            Monsters.Move(g, m, g.TypeNumbered(1), 0);
            Assert.That((m.Face, m.MovePending, m.Row, m.Col), Is.EqualTo((7, false, TestWorld.Fx(5, 0x8000), TestWorld.Fx(3, 0x8000))));
            Monsters.Move(g, m, g.TypeNumbered(1), 0);
            Assert.That(m.Face, Is.EqualTo(0), "the turn table keeps turning it the same way");
        }

        [Test]
        public void ABlockedFigureThinksAgainAndTakesTheNextBestHeading()
        {
            var (g, m) = Hunter(face: 2, partyRow: 6, partyCol: 7);
            Wall(g, 5, 4);
            Monsters.Move(g, m, g.TypeNumbered(1), 0);
            Assert.That((m.Face, m.Col, m.Frame), Is.EqualTo((0, TestWorld.Fx(3, 0x8000), 1)), "south instead of east");
            Assert.That(m.Row, Is.GreaterThan(TestWorld.Fx(5, 0x8000)), "it stepped south");
        }

        [Test]
        public void SteppingModeCentresTheHostileFiguresAndMovesThoseThatCannotStand()
        {
            var g = World(16, 16);
            g.StepMovement = true;
            g.PartyY = TestWorld.Fx(14, 0x8000);
            g.PartyX = TestWorld.Fx(14, 0x8000);
            var free = new PlacedObject { Row = TestWorld.Fx(3, 0x1234), Col = TestWorld.Fx(4, 0xF000), Type = 1, Face = 3 };
            var walled = new PlacedObject { Row = TestWorld.Fx(8, 0x4000), Col = TestWorld.Fx(8, 0x4000), Type = 1, Face = 1 };
            var friendly = new PlacedObject { Row = TestWorld.Fx(10, 0x1234), Col = TestWorld.Fx(10, 0x1234), Type = 0x22, Face = 3 };
            g.Here.Monsters.AddRange(new[] { free, walled, friendly });
            Wall(g, 8, 8);
            g.Random.Seed(3);
            Monsters.SnapToGrid(g);
            Assert.That((free.Row, free.Col, free.Face), Is.EqualTo((TestWorld.Fx(3, 0x8000), TestWorld.Fx(4, 0x8000), 2)));
            Assert.That((friendly.Row, friendly.Col, friendly.Face), Is.EqualTo((TestWorld.Fx(10, 0x1234), TestWorld.Fx(10, 0x1234), 3)), "not a hostile type");
            Assert.That((walled.Row >> 16, walled.Col >> 16), Is.Not.EqualTo((8, 8)), "it left the wall's cell");
            Assert.That((walled.Row & 0xFFFF, walled.Col & 0xFFFF, walled.Face), Is.EqualTo((0x8000, 0x8000, 0)));
            Assert.That(Monsters.FigureFits(g, walled.Row, walled.Col, 1), Is.True);
        }

        /// <summary>
        /// The world step walks a hunting figure (monster.c:428-433: ai or erratic, mon_move): the hunter east of the party's
        /// row steps towards it, then waits the type's wait.
        /// </summary>
        [Test]
        public void TheWorldStepWalksAHuntingFigure()
        {
            var (g, m) = Hunter();
            m.Ai = 1;
            g.MonsterTypes[1].Wait = 4;
            TestWorld.Run(WorldStep.Step(g));
            Assert.That((m.Row >> 16, m.Col > TestWorld.Fx(3, 0x8000), m.Frame, (int)m.Timer), Is.EqualTo((5, true, 1, 4)));
        }

        /// <summary>
        /// DF-E741: the Living Wall, whose steps are 0 long, never leaves its cell in step movement, neither as it moves nor
        /// as it snaps to the grid with the party too near for it to fit; in the original's style it walks cells and steps aside.
        /// </summary>
        [TestCase(PlayStyle.Modern)]
        [TestCase(PlayStyle.Original)]
        public void TheLivingWallStaysInStepMovement(PlayStyle style)
        {
            var (g, m) = Hunter(partyRow: 6, partyCol: 4);
            g.UseStyle(style);
            g.StepMovement = true;
            m.Type = StrahdCombat.LivingWall;
            g.MonsterTypes[m.Type].Steps = new int[4];
            for (int k = 0; k < 8; k++)
            {
                m.State = 0;
                Monsters.Move(g, m, g.TypeNumbered(m.Type), 0);
            }
            Assert.That((m.Col >> 16 == 3, m.Cell == 5 * 16 + 3), style == PlayStyle.Modern ? Is.EqualTo((true, true)) : Is.EqualTo((false, false)), "as it moves");

            (g, m) = Hunter(partyCol: 3);
            g.UseStyle(style);
            g.StepMovement = true;
            m.Type = StrahdCombat.LivingWall;
            Monsters.SnapToGrid(g);
            Assert.That((m.Row >> 16, m.Col >> 16), style == PlayStyle.Modern ? Is.EqualTo((5, 3)) : Is.Not.EqualTo((5, 3)), "as it snaps");
        }

        /// <summary>DF-E741: a Living Wall that an older save has moved opens the wall behind its place in the game's level, in the original's style the one behind where it stands.</summary>
        [TestCase(PlayStyle.Modern, 5, 2)]
        [TestCase(PlayStyle.Original, 5, 5)]
        public void AMovedLivingWallOpensTheWallBehindItsPlace(PlayStyle style, int row, int col)
        {
            var (g, m) = Hunter();
            g.UseStyle(style);
            m.Type = StrahdCombat.LivingWall;
            m.Col = TestWorld.Fx(6, 0x8000);
            g.LevelSource = _ => new Level { NpcSpawns = new[] { new Spawn { Type = StrahdCombat.LivingWall, X = 3, Y = 5, Facing = 2 } } };
            for (int k = 1; k < 8; k++) Wall(g, 5, k);
            StrahdCombat.OpenWallBehind(g, m);
            Assert.That(Enumerable.Range(0, 16 * 16).Where(c => g.Here.Data.WordAt(c) == 0 && c / 16 == 5 && c % 16 >= 1 && c % 16 < 8), Is.EqualTo(new[] { row * 16 + col }));
        }

        [Test]
        public void SmokeAFigureHuntsThePartyDownAndAttacks()
        {
            var (g, m) = Hunter();
            int moves = 0;
            while (m.State == 0 && ++moves < 20) Monsters.Move(g, m, g.TypeNumbered(1), 0);
            Assert.That((m.State, m.Ai, m.Col >> 16, m.Row >> 16), Is.EqualTo((1, 1, 8, 5)), $"after {moves} moves");
        }
    }
}
