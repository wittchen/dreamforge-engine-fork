// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's figures on a made-up level. The angles and places of a step are the original routine's (0x2fb00),
// computed with these inputs in Ghidra's emulator, with the test's sine as the sine table.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoFigureTests
    {
        const int Size = 64, Awake = 0x10000000, Asleep = 0x20000000, Wandering = 0x40000000;

        static int At(int cell, int fraction = 0x8000) => TestWorld.Fx(cell, fraction);

        // The party in the middle of cell (10, 10), figure types of four walking pictures with their step lengths.
        static GameState World(Action<Level> setup = null)
        {
            var g = TestWorld.New(setup, Size, Size);
            g.Numbers = new WorldNumbers { FiguresWalkFreely = true, FiguresFight = false, WakeDistance = 0xA0000, SleepDistance = 0xD0000, Records = new MenzoRecords() };
            g.MonsterTypes = new[] { new MonsterType { Radius = 0x2000, Frames = 4, Wait = 4, Steps = new[] { 0x1800, 0x2000, 0x1000, 0x2800 }, Hostile = true } };
            g.Here.Monsters.Clear();
            for (int i = 0; i < GameState.PartySize; i++) g.Party[i] = new Character();
            g.PartyX = At(10);
            g.PartyY = At(10);
            g.Clock.Ticks = 1000;
            return g;
        }

        static PlacedObject Add(GameState g, int row, int col, int flags)
        {
            var m = TestWorld.Figure(row, col, 0);
            m.Flags = flags;
            m.Walk = new FigureWalkState();
            g.Here.Monsters.Add(m);
            return m;
        }

        // figure row, col, picture before; then the angle, row and col after one world step
        [TestCase(10, 0x8000, 13, 0x8000, 0, 90, 688128, 878593)]
        [TestCase(10, 0x8000, 7, 0x8000, 1, 270, 688128, 499711)]
        [TestCase(7, 0x8000, 10, 0x8000, 2, 0, 495615, 688128)]
        [TestCase(13, 0x8000, 10, 0x8000, 3, 180, 874497, 688128)]
        [TestCase(11, 0xB333, 13, 0x4CCD, 0, 113, 764366, 865979)]
        [TestCase(4, 0xE666, 9, 0x3333, 1, 347, 329105, 604787)]
        [TestCase(10, 0x999A, 14, 0x8000, 2, 91, 694610, 946177)]
        public void AnAwakeFigureTurnsToThePartyAndSteps(int cellRow, int rowFraction, int cellCol, int colFraction, int frame,
                                                         int angle, int row, int col)
        {
            var g = World();
            var m = Add(g, At(cellRow, rowFraction), At(cellCol, colFraction), Awake);
            m.Walk.Frame = frame;
            TestWorld.Run(WorldStep.Step(g));
            Assert.That((m.Walk.Angle, m.Row, m.Col, m.Walk.Frame), Is.EqualTo((angle, row, col, (frame + 1) % 4)));
        }

        [Test]
        public void ABlockedFigureStaysAndKeepsItsStepsAndDirection()
        {
            var g = World(lv => lv.SetWordAt(10 * Size + 12, 1));       // a wall face beside it
            var m = Add(g, At(10), At(13, 0x5000), Wandering);
            m.Walk.Angle = 90;
            m.Walk.StepsLeft = 5;
            FigureWalk.Step(g, 0, out _);
            Assert.That((m.Row, m.Col, m.Walk.Angle, m.Walk.StepsLeft, m.Walk.Frame), Is.EqualTo((At(10), At(13, 0x5000), 90, 4, 0)));
        }

        // The waiting time: the type's ticks, three times when slow, divided by the game's pace; it acts after them.
        [TestCase(0, 0, 4)]
        [TestCase(75, 0, 5)]
        [TestCase(75, PlacedObject.SlowBit, 16)]
        public void AFigureWaitsItsTypesTicksAtTheGamesPace(int pace, int flags, int ticks)
        {
            var g = World();
            g.FigurePace = pace;
            var m = Add(g, At(10), At(13), Awake | flags);
            m.Walk.SlowUntil = 5000;
            FigureWalk.Step(g, 0, out _);
            int col = m.Col;
            g.Clock.Ticks += (uint)ticks;
            FigureWalk.Step(g, 0, out _);
            Assert.That(m.Col, Is.EqualTo(col), "still waiting");
            g.Clock.Ticks++;
            FigureWalk.Step(g, 0, out _);
            Assert.That(m.Col, Is.LessThan(col));
        }

        // Cells and 16.16 rest of the figure's distance to the party on both axes, or one of them one unit off.
        [TestCase(Awake, 0xD0000, 0xD0000, Asleep)]
        [TestCase(Awake, 0xD0000, 0xCFFFF, Awake)]
        [TestCase(Asleep, 0xA0000, 0xA0000, Awake)]
        [TestCase(Asleep, 0xA0000, 0xA0001, Asleep)]
        public void AFigureFallsAsleepFarAwayAndWakesNear(int before, int dx, int dy, int after)
        {
            var g = World();
            var m = Add(g, g.PartyY + dy, g.PartyX + dx, before);
            FigureWalk.Step(g, 0, out _);
            Assert.That(m.Flags, Is.EqualTo(after));
            Assert.That(m.Col != g.PartyX + dx, Is.EqualTo(after == Awake), "only an awake figure walks");
        }

        static Spawn Thing(short type, short x, short y) => new Spawn { Type = type, X = x, Y = y, XFraction = 0x4000, YFraction = 0x4000 };

        [Test]
        public void AnItemOnAFiguresPlaceIsCarriedAndFallsWhenItDies()
        {
            var g = World();
            g.FixtureHeight = new[] { 0, 30 };
            var lv = TestWorld.NewLevel(Size, Size);
            lv.NpcSpawns = new[] { Thing(0, 20, 12) };
            lv.ObjectSpawns = new[] { Thing(1, 5, 5) };
            lv.ItemSpawns = new[] { Thing(7, 20, 12), Thing(8, 5, 5), Thing(9, 20, 12) };
            g.LevelSource = _ => lv;
            g.PartyX = At(20);
            g.PartyY = At(12);
            TestWorld.Run(LevelEntry.Enter(g, 5));
            var m = g.Here.Monsters.Single();
            Assert.That(m.Walk.Carried, Is.EqualTo(new[] { 7, 9, -1 }));
            Assert.That(g.Here.FloorItems.Select(i => (i.Type, i.Raise)), Is.EqualTo(new[] { (8, 30) }), "the other one lies on the fixture");

            FigureWalk.Die(g, 0);
            Assert.That(m.Dead, Is.True);
            Assert.That(m.Walk.Carried, Is.EqualTo(new[] { -1, -1, -1 }));
            // Its own place is taken while it drops them: they fall where the party stands.
            Assert.That(g.Here.FloorItems.Skip(1).Select(i => (i.Type, i.Row, i.Col)), Is.EqualTo(new[] { (7, At(12), At(20)), (9, At(12), At(20)) }));
        }

        /// <summary>DF-E262: the original kills it.</summary>
        [Test]
        public void StepModeLeavesAFigureWithNowhereToStandInItsCell()
        {
            var g = World();
            for (int k = 0; k < g.Here.Data.Cells.Length; k++) g.Here.Data.SetWordAt(k, 1);
            var m = Add(g, At(30, 0x2000), At(30, 0x2000), 0);
            m.Hp = 5;
            m.Walk.Carried[0] = 7;
            g.StepMovement = true;
            Monsters.SnapToGrid(g);
            Assert.That((m.Dead, m.Absent, m.Hp, m.Walk.Carried[0]), Is.EqualTo((false, false, 5, 7)));
            Assert.That((m.Row, m.Col), Is.EqualTo((At(30), At(30))), "in the middle of its cell");
            Assert.That(g.Here.FloorItems, Is.Empty);
        }

        sealed class PresenceOnly : PlainStoryHooks
        {
            readonly GameState g;
            public PresenceOnly(GameState state) => g = state;
            public override IEnumerable<Request> SetPresence()
            {
                MenzoPresence.Set(g);
                yield break;
            }
        }

        /// <summary>Back in its level a dead figure lies there as a body, as in the original (0x2c424 counts no dead figure as an enemy); an enemy without hit points stays away.</summary>
        [Test]
        public void ADeadFigureLiesThereOnTheWayBack()
        {
            var g = World();
            g.MonsterTypes[0].Flags = Awake;
            g.MonsterTypes[0].HitDice = 2;
            var full = TestWorld.NewLevel(Size, Size);
            full.NpcSpawns = new[] { Thing(0, 30, 30), Thing(0, 40, 40) };
            var empty = TestWorld.NewLevel(Size, Size);
            g.LevelSource = n => n == 5 ? full : empty;
            g.Story = new PresenceOnly(g);
            TestWorld.Run(LevelEntry.Enter(g, 5));
            var m = g.Here.Monsters[0];
            m.Hp = 0;
            m.Dead = m.Absent = true;
            g.Here.Monsters[1].Dead = false;
            g.Here.Monsters[1].Hp = 0;
            TestWorld.Run(LevelEntry.Enter(g, 6));
            TestWorld.Run(LevelEntry.Enter(g, 5));
            Assert.That((g.Here.Monsters[0], m.Dead, m.Absent), Is.EqualTo((m, true, false)), "a body in sight");
            Assert.That(g.Here.Monsters[1].Absent, Is.True, "without hit points");
        }

        /// <summary>A level from its work file has this game's groups, and its figures walk.</summary>
        [Test]
        public void ALevelFromItsWorkFileWalks()
        {
            var g = World();
            g.Numbers.Groups = new FixtureGroups(0, 3, 25);
            var m = Add(g, At(10), At(13), Awake);
            m.Walk.Angle = 225;
            g.Here.Fixtures.Add(new PlacedObject { Type = 61, Row = At(5), Col = At(5) });
            g.Here = LevelState.FromWork(g.Here.Number, g.Here.ToWork(null, g.Numbers.Records), g.Numbers);
            Assert.That(g.Here.GroupFixture[20], Is.EqualTo(0));
            m = g.Here.Monsters.Single();
            Assert.That(m.Walk.Angle, Is.EqualTo(225));
            TestWorld.Run(WorldStep.Step(g));
            Assert.That(m.Col, Is.LessThan(At(13)));
        }
    }
}
