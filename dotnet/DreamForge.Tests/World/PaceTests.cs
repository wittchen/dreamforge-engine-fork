// SPDX-License-Identifier: GPL-3.0-only
// The game's pace of 17.12.2026 (not in the original): the figures' turns in the world step at the figure pace
// (WorldStep.FiguresTakeTurn), the hands' busy time at the hand pace (HandRules.Paced), and the assassin, the walker,
// on its row with a plain figure's steps at the real quick start (needs the game's files).
using System.Linq;
using DreamForge.Core;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class PaceTests
    {
        // A standing figure with a long timer and a fixture with 7 frames, 100 world steps: the figure counts its timer
        // only in its turns, the fixture steps every time; 0 and over 100 are the original's pace.
        [TestCase(50, 50)]
        [TestCase(0, 100)]
        [TestCase(150, 100)]
        public void TheFiguresTakeTheirTurnInTheirShareOfTheWorldSteps(int pace, int turns)
        {
            var g = MonsterTests.World(16, 16);
            g.FigurePace = pace;
            var m = TestWorld.Figure(TestWorld.Fx(5, 0x8000), TestWorld.Fx(5, 0x8000), 1);
            m.Timer = 1000;
            g.Here.Monsters.Add(m);
            g.FixtureFrames = new int[3];
            g.FixtureFrames[2] = 7;
            var f = TestWorld.Fixture(TestWorld.Fx(2, 0x8000), TestWorld.Fx(2, 0x8000), 2, 0);
            g.Here.Fixtures.Add(f);
            var counted = new int[100];
            for (int step = 0; step < 100; step++)
            {
                TestWorld.Run(WorldStep.Step(g));
                counted[step] = 1000 - m.Timer;
            }
            Assert.That((counted[99], f.Frame, g.FigurePaceRest), Is.EqualTo((turns, 100 % 7, 0)));
            if (pace == 50) Assert.That(counted.Take(6), Is.EqualTo(new[] { 0, 1, 1, 2, 2, 3 }), "a turn in every second world step");
            if (pace == 100) Assert.That(counted.Take(3), Is.EqualTo(new[] { 1, 2, 3 }), "the original's: a turn in every world step");
        }

        // PlayStyle.Original: the original's pace whatever the game's is, and the game's own again afterwards.
        [Test]
        public void TheOriginalsStyleHasTheOriginalsPace()
        {
            var g = MonsterTests.World(16, 16);
            g.FigurePace = g.HandPace = 50;
            var m = TestWorld.Figure(TestWorld.Fx(5, 0x8000), TestWorld.Fx(5, 0x8000), 1);
            m.Timer = 1000;
            g.Here.Monsters.Add(m);
            g.Clock.GameClock = 1000;
            (int, int) TenSteps()
            {
                int before = m.Timer;
                for (int i = 0; i < 10; i++) TestWorld.Run(WorldStep.Step(g));
                HandRules.Cooldown(g, 1, 0, 0x12);
                return (before - m.Timer, (int)(g.Party[1].HandCooldown[0] - g.Clock.GameClock));
            }
            g.UseStyle(PlayStyle.Original);
            Assert.That(TenSteps(), Is.EqualTo((10, 18)));
            g.UseStyle(PlayStyle.Modern);
            Assert.That(TenSteps(), Is.EqualTo((5, 36)));
        }

        // The player's slower enemies: fewer turns, the party's hands as fast as before; the original's style knows none of it.
        [TestCase(EnemyPace.Normal, 75)]
        [TestCase(EnemyPace.Slow, 50)]
        [TestCase(EnemyPace.VerySlow, 35)]
        public void SlowerEnemiesTakeFewerTurnsThePartyKeepsItsPace(EnemyPace enemies, int turns)
        {
            var g = MonsterTests.World(16, 16);
            g.FigurePace = g.HandPace = 75;
            g.UseRules(100, enemies, false, false);
            var m = TestWorld.Figure(TestWorld.Fx(5, 0x8000), TestWorld.Fx(5, 0x8000), 1);
            m.Timer = 1000;
            g.Here.Monsters.Add(m);
            for (int step = 0; step < 100; step++) TestWorld.Run(WorldStep.Step(g));
            Assert.That((1000 - m.Timer, g.HandPaceNow), Is.EqualTo((turns, 75)));
            g.UseStyle(PlayStyle.Original);
            Assert.That(g.FigurePaceNow, Is.EqualTo(100));
        }

        // A bare-handed blow's 18 ticks (0x12) at the hand pace: times 100 / pace, rounded up; 0 and 100 the original's.
        [TestCase(0, 18)]
        [TestCase(70, 26)]
        public void TheHandPaceStretchesAHandsBusyTime(int pace, int ticks)
        {
            var g = MonsterTests.World(16, 16);
            g.HandPace = pace;
            g.Clock.GameClock = 1000;
            HandRules.Cooldown(g, 1, 0, 0x12);
            Assert.That(g.Party[1].HandCooldown[0], Is.EqualTo(1000 + ticks));
        }

        // The quick start's assassin (the walker) towards the party east of its end cell (25, 7), at the game's pace: it
        // steps less than a cell at a time, never past its end cell, stops in the middle of cell (24, 7) and attacks from there.
        [Test]
        public void TheAssassinWalksToItsEndCellInPlainStepsAndAttacksThere()
        {
            var g = TestWorld.QuickStart();
            g.Clock.BootTicksAtZero = 0;
            int index = g.Here.Monsters.FindIndex(o => !o.Absent && Monsters.Role(g, o.Type) == FigureRole.Walker);
            Assert.That(index, Is.Not.Negative, "the quick start's level has the walker");
            var m = g.Here.Monsters[index];
            int endCol = g.Combat.WalkerEndCol, endRow = g.Combat.WalkerEndRow;
            Assert.That(m.Row >> 16, Is.EqualTo(endRow), "it starts on its end cell's row");
            g.PartyX = TestWorld.Fx(endCol + 1, 0x8000);
            g.PartyY = TestWorld.Fx(endRow, 0x8000);
            int end = endCol << 16 | 0x8000, steps = 0, firstAttackCol = -1, arrivedAt = -1;
            for (int step = 0; step < 400 && (arrivedAt < 0 || firstAttackCol < 0); step++)
            {
                int col = m.Col;
                TestWorld.RunClicking(g, WorldStep.Step(g));
                if (m.Col != col)
                {
                    steps++;
                    Assert.That(m.Col - col, Is.InRange(1, 0xFFFF), $"world step {step}: less than a cell");
                    Assert.That(m.Col, Is.LessThanOrEqualTo(end), $"world step {step}: not past the end cell's middle");
                }
                if (arrivedAt < 0 && m.Col == end) arrivedAt = step;
                if (firstAttackCol < 0 && m.State == 2) firstAttackCol = m.Col;
            }
            TestContext.Out.WriteLine($"steps {steps}, arrived at world step {arrivedAt}, first attack at col {firstAttackCol >> 16}.{firstAttackCol & 0xFFFF:x4}");
            Assert.That((m.Col, m.Row >> 16, m.Cell), Is.EqualTo((end, endRow, endRow * g.Here.Data.Width + endCol)), "it ends in its end cell's middle");
            Assert.That(steps, Is.GreaterThan(endCol - 14), "more steps than cells");
            Assert.That(firstAttackCol >> 16, Is.EqualTo(endCol), "it attacks in its end cell");
        }
    }
}
