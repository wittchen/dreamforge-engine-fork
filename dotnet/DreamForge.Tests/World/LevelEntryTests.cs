// SPDX-License-Identifier: GPL-3.0-only
// Entering a level against revenloft-re tests/game/level/t_lev1.c (tests/expected/code2/lev1.txt): the entry flags,
// the fog limit, the placing of figures, fixtures and floor items, the palette set, the clock and the world switch.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class LevelEntryTests
    {
        [TestCase(5, 0, 0)]
        [TestCase(0x1A, 1, 0)]
        [TestCase(0xB, 0, 1)]
        public void TheSameLevelAgainSetsOnlyItsEntryFlags(int level, int flag1d, int flag1e)
        {
            var g = New();
            g.Level = level;
            var here = g.Here;
            DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, level));
            Assert.That((g.TestQuestFlag(0x1D), g.TestQuestFlag(0x1E), g.Here, g.Clock.Depth), Is.EqualTo((flag1d, flag1e, here, 0)));
        }

        [TestCase(1, 0, 128)]        // lev1: level 0, Distancing 0
        [TestCase(41, 5, 125)]       // level 1
        [TestCase(42, 10, 121)]      // level 2
        [TestCase(48, 40, 103)]      // level 8
        [TestCase(0, 0x80, 1)]       // a fog range of 0 counts as 1
        public void TheFogLimitComesFromTheFogRangeAndDistancing(int fog, int distancing, int limit)
        {
            var g = New();
            g.Distancing = distancing;
            g.LevelSource = n => { var lv = NewLevel(); lv.Header.FogRange = (short)fog; return lv; };
            DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, 7));
            Assert.That((g.FogLimit, (int)g.Here.Data.Header.FogRange), Is.EqualTo((limit, fog == 0 ? 1 : fog)));
        }

        [Test]
        public void ANewLevelPlacesItsFiguresFixturesAndFloorItems()
        {
            var g = New();
            g.MonsterTypes[1].Flags = 0x10000040;
            g.MonsterTypes[1].HitDice = 3;
            g.MonsterTypes[2].Flags = 0x40;
            g.LevelSource = n =>
            {
                var lv = NewLevel();
                lv.NpcSpawns = new[]
                {
                    new Spawn { Type = 1, X = 2, Y = 3, XFraction = 0x4000, YFraction = 0x8000, Facing = 5 },
                    new Spawn { Type = 2, X = 4, Y = 1 },
                    new Spawn { Type = 8, X = 0, Y = 0 },
                };
                lv.ObjectSpawns = new[] { new Spawn { Type = 1 }, new Spawn { Type = 5, X = 1 }, new Spawn { Type = 32 }, new Spawn { Type = 7, X = 6, Y = 2, Facing = 3 } };
                lv.ItemSpawns = new[] { new Spawn { Type = 0x54, X = 3, Y = 4, Facing = 6 }, new Spawn { Type = 0x12 } };
                return lv;
            };
            const int hp = 10;   // 3d8 from the generator's start state 1, worked out by hand after rng.c and dice.c
            DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, 7));
            var m = g.Here.Monsters;
            Assert.That((m[0].Row, m[0].Col, m[0].Flags, m[0].StateBits, m[0].Cell, (int)m[0].Hp), Is.EqualTo((Fx(3, 0x8000), Fx(2, 0x4000), 0x10000040, 5 << 3, 3 * W + 2, hp)), "hit dice rolled");
            Assert.That(((int)m[1].Hp, m[1].Cell), Is.EqualTo((0, W + 4)), "no roll without flag bits 28-29");
            Assert.That((int)m[2].Hp, Is.EqualTo(0x37), "type 8");
            Assert.That(g.Here.GroupFixture, Is.EqualTo(new[] { 0, 3, -1, -1, -1, -1, -1, -1, -1, -1 }), "type 1 counts to group 0 as in C, type 32 to none");
            Assert.That((g.Here.Fixtures[3].StateBits, g.Here.Fixtures[3].Cell), Is.EqualTo((3 << 3, 2 * W + 6)));
            var item = g.Here.FloorItems[0];
            Assert.That((item.Type, item.StateBits, item.Cell, g.Here.FloorItems[1].Type), Is.EqualTo((0x58, 0, 4 * W + 3, 0x12)));
        }

        [Test]
        public void TheOldLevelIsKeptAndTakenBackAsItWasLeft()
        {
            var g = New();
            var three = g.Here;
            SetWord(three.Data, 2, 2, 0x15);
            DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, 5));
            Assert.That(g.Here, Is.Not.SameAs(three));
            DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, 3));
            Assert.That((g.Here, Word(g, 2, 2), g.Level), Is.EqualTo((three, 0x15, 3)));
        }

        [TestCase(5, 0, 5)]
        [TestCase(0, 5, 0)]
        [TestCase(0, 0, 0)]
        public void TheLevelSetsItsPaletteSet(int ofLevel, int before, int after)
        {
            var g = New();
            g.PaletteSetByLevel = new int[8];
            g.PaletteSetByLevel[7] = ofLevel;
            g.PaletteSet = before;
            DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, 7));
            Assert.That(g.PaletteSet, Is.EqualTo(after));
        }

        [Test]
        public void TheClockAndTheWorldSwitchComeBackAndTheTimedScriptsStartOver()
        {
            var g = New();
            g.WorldActive = 1;
            g.MissileCount = 3;
            g.TimedScriptPhase = 2;
            g.TimedScriptMark = 9;
            g.Clock.Running = 1;
            DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, 7));
            Assert.That((g.WorldActive, g.MissileCount, g.TimedScriptPhase, g.TimedScriptMark, g.Clock.Running, g.Clock.Depth, g.Level),
                        Is.EqualTo((1, 0, 0, 0, 1, 0, 7)));
        }
    }
}
