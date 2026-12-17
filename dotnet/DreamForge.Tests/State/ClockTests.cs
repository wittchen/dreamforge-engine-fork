// SPDX-License-Identifier: GPL-3.0-only
// The game clock's hours and the sky through them (revenloft-re src/game/clock/clock.c clock_advance_time, src/engine/
// view/sky.c sky_hourly_update, src/game/level/load.c level_enter). The clock cases and their results are those of
// revenloft-re's story1 driver (tests/game/ui/t_story1.c, tests/expected/code2/story1.txt): the game clock 0x10000 +
// gap, both marks 0x10000 (3 before the first step), the time of day 23:00 or 0xFFFF:00. The driver stubs
// sky_hourly_update, which keeps the hour to 0..23; here it runs, so the driver's 24:00 and 25:00 are 0:00 and 1:00.
using System;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class ClockTests
    {
        static readonly ViewLayout View = StrahdsPossession.Profile.View;

        [TestCase(0x0, -1, 0x00170000, 0, 0x10000, 0x10000, 0x00170000)]
        [TestCase(0x0, 0, 0x00170000, 0, 0x10000, 0x10000, 0x00170000)]
        [TestCase(0x0, 1, 0x00170000, 1, 0x10000, 0x10000, 0x00170000)]
        [TestCase(0x0, 2, 0x00170000, 2, 0x10000, 0x10000, 0x00170000)]
        [TestCase(0x437, -1, unchecked((int)0xFFFF0000), 0, 0x10437, 0x10437, unchecked((int)0xFFFF0000))]
        [TestCase(0x437, 0, unchecked((int)0xFFFF0000), 1, 0x10000, 0x10437, unchecked((int)0xFFFF0000))]
        [TestCase(0x437, 1, unchecked((int)0xFFFF0000), 2, 0x10000, 0x10437, unchecked((int)0xFFFF0000))]
        [TestCase(0x437, 2, unchecked((int)0xFFFF0000), 3, 0x10000, 0x10437, unchecked((int)0xFFFF0000))]
        [TestCase(0x438, -1, 0x00170000, 0, 0x10438, 0x10438, 0x00170000)]
        [TestCase(0x438, 0, 0x00170000, 1, 0x10438, 0x10438, 0x00000000)]
        [TestCase(0x438, 1, 0x00170000, 2, 0x10438, 0x10438, 0x00000000)]
        [TestCase(0x438, 2, 0x00170000, 3, 0x10438, 0x10438, 0x00000000)]
        [TestCase(0x439, -1, unchecked((int)0xFFFF0000), 0, 0x10439, 0x10439, unchecked((int)0xFFFF0000))]
        [TestCase(0x439, 0, unchecked((int)0xFFFF0000), 1, 0x10439, 0x10439, 0x00000000)]
        [TestCase(0x439, 1, unchecked((int)0xFFFF0000), 2, 0x10439, 0x10439, 0x00000000)]
        [TestCase(0x439, 2, unchecked((int)0xFFFF0000), 3, 0x10439, 0x10439, 0x00000000)]
        [TestCase(0x870, -1, 0x00170000, 0, 0x10870, 0x10870, 0x00170000)]
        [TestCase(0x870, 0, 0x00170000, 1, 0x10870, 0x10870, 0x00010000)]
        [TestCase(0x870, 1, 0x00170000, 2, 0x10870, 0x10870, 0x00010000)]
        [TestCase(0x870, 2, 0x00170000, 3, 0x10870, 0x10870, 0x00010000)]
        [TestCase(0x21C, -1, unchecked((int)0xFFFF0000), 0, 0x1021C, 0x1021C, unchecked((int)0xFFFF0000))]
        [TestCase(0x21C, 0, unchecked((int)0xFFFF0000), 0, 0x10000, 0x10000, unchecked((int)0xFFFF0000))]
        [TestCase(0x21C, 1, unchecked((int)0xFFFF0000), 1, 0x10000, 0x10000, unchecked((int)0xFFFF0000))]
        [TestCase(0x21C, 2, unchecked((int)0xFFFF0000), 2, 0x10000, 0x10000, unchecked((int)0xFFFF0000))]
        [TestCase(0x21D, -1, 0x00170000, 0, 0x1021D, 0x1021D, 0x00170000)]
        [TestCase(0x21D, 0, 0x00170000, 1, 0x10000, 0x1021D, 0x00170000)]
        [TestCase(0x21D, 1, 0x00170000, 2, 0x10000, 0x1021D, 0x00170000)]
        [TestCase(0x21D, 2, 0x00170000, 3, 0x10000, 0x1021D, 0x00170000)]
        [TestCase(0x1500, -1, unchecked((int)0xFFFF0000), 0, 0x11500, 0x11500, unchecked((int)0xFFFF0000))]
        [TestCase(0x1500, 0, unchecked((int)0xFFFF0000), 1, 0x11500, 0x11500, 0x00030000)]
        [TestCase(0x1500, 1, unchecked((int)0xFFFF0000), 2, 0x11500, 0x11500, 0x00030000)]
        [TestCase(0x1500, 2, unchecked((int)0xFFFF0000), 3, 0x11500, 0x11500, 0x00030000)]
        public void TheClockStepsAsTheOriginal(int gap, int phase0, int timeOfDay, int phase, int hourMark, int effectMark, int timeAfter)
        {
            var g = new GameState();
            var c = g.Clock;
            c.EffectPhase = phase0;
            c.GameClock = 0x10000 + gap;
            c.HourMark = c.EffectMark = phase0 == -1 ? 3 : 0x10000;
            c.TimeOfDay = timeOfDay;
            TestWorld.Run(GameClock.AdvanceTime(g));
            Assert.That((c.EffectPhase, c.HourMark, c.EffectMark, c.TimeOfDay), Is.EqualTo((phase, hourMark, effectMark, timeAfter)));
        }

        static Character Member(int status, int race, int hp, int max, bool ring)
        {
            var m = new Character { Status = status, Race = race, HitPoints = hp, MaxHitPoints = max };
            Array.Fill(m.Items, -1);
            if (ring) m.Items[GameClock.SlotRing1] = GameClock.RegenerationRing;
            return m;
        }

        /// <summary>
        /// The hour to midnight: the living heal one point, and one more with the ring of regeneration; a member at full
        /// health stays. B077 fixed: a dead member wearing the ring does not heal, an elf or not (the original healed the
        /// dead non-elf).
        /// </summary>
        [Test]
        public void MidnightAndTheRingHealOnlyTheLiving()
        {
            var g = new GameState();
            g.Party[0] = Member(0, 1, 5, 10, ring: false);
            g.Party[1] = Member(0, 1, 5, 10, ring: true);
            g.Party[2] = Member(GameClock.StatusDead, 1, 5, 10, ring: true);
            g.Party[3] = Member(0, 5, 10, 10, ring: true);
            g.Clock.EffectPhase = 0;
            g.Clock.TimeOfDay = 23 << 16;
            g.Clock.GameClock = ClockState.TicksPerHour;
            TestWorld.Run(GameClock.AdvanceTime(g));
            Assert.That(g.Party.Select(p => p.HitPoints), Is.EqualTo(new[] { 6, 7, 5, 10 }), "midnight");
            g.Clock.GameClock += ClockState.TicksPerHour;
            TestWorld.Run(GameClock.AdvanceTime(g));
            Assert.That(g.Party.Select(p => p.HitPoints), Is.EqualTo(new[] { 6, 8, 5, 10 }), "1:00, only the ring");
        }

        /// <summary>
        /// More than half an hour since the effect mark runs the poison and disease step (clock.c: party_poison_disease_tick
        /// before the phase goes on): the poisoned member takes 1 point, the diseased one 3 (party.c), the others nothing.
        /// </summary>
        [Test]
        public void HalfAnHourRunsThePoisonAndDiseaseStep()
        {
            var g = new GameState();
            for (int k = 0; k < GameState.PartySize; k++) g.Party[k] = Member(0, 1, 10, 10, ring: false);
            g.Party[1].Status = CombatRules.StatusPoisoned;
            g.Party[2].Status = CombatRules.StatusDiseased;
            g.Clock.EffectPhase = 0;
            g.Clock.GameClock = GameClock.TicksPerHalfHour + 1;
            TestWorld.Run(GameClock.AdvanceTime(g));
            Assert.That(g.Party.Select(p => (int)p.HitPoints), Is.EqualTo(new[] { 10, 9, 7, 10 }));
            Assert.That(g.Clock.EffectPhase, Is.EqualTo(1));
        }

        /// <summary>A state on a level with sky set 0, whose object 0 is the sun at angle 0 and object 1 a mountain.</summary>
        static GameState WithSky()
        {
            var g = TestWorld.New();
            g.ViewLayout = View;
            g.SkyObjects = new[] { new[] { new SkyObject(0x18, 0, 32, 4), new SkyObject(29, 320, 128, 77) } };
            g.Here.Data.Header.Sky = 0;
            g.Clock.EffectPhase = 0;
            return g;
        }

        static void NextHour(GameState g)
        {
            g.Clock.GameClock += ClockState.TicksPerHour;
            TestWorld.Run(GameClock.AdvanceTime(g));
        }

        /// <summary>
        /// At 0:00 the first night picture (0) takes object 0's place at the hour's angle and row, and the random numbers
        /// are seeded from the raw ticks; at 1:00 it stays (no new seed); by day the sun comes back and the ambient light is
        /// the hour's darkness; the next night has picture 1.
        /// </summary>
        [Test]
        public void TheSkyFollowsTheHour()
        {
            var g = WithSky();
            g.Clock.Ticks = 1234;
            g.Clock.TimeOfDay = 23 << 16;
            g.SkyLastHour = 23;
            NextHour(g);
            var o = g.SkyObjects[0];
            Assert.That((o[0].Picture, o[0].Angle, o[0].Width, o[0].Row), Is.EqualTo(((short)0, (short)View.HourSunAngle[0], (short)32, (short)View.HourSunRow[0])));
            Assert.That((g.Ambient, g.SkyNightPicture, g.SkyNextNightPicture), Is.EqualTo((View.HourDarkness[0], 0, 1)));
            var seeded = new OriginalRandom();
            seeded.Seed(1234);
            Assert.That(g.Random.Next(), Is.EqualTo(seeded.Next()), "seeded from the ticks");
            Assert.That(o[1].Picture, Is.EqualTo((short)29), "the other objects stay");

            g.Clock.Ticks = 99;
            NextHour(g);
            Assert.That((o[0].Picture, o[0].Angle, o[0].Row), Is.EqualTo(((short)0, (short)View.HourSunAngle[1], (short)View.HourSunRow[1])), "1:00: the same moon");
            seeded.Seed(99);
            Assert.That(g.Random.Next(), Is.Not.EqualTo(seeded.Next()), "no new seed");

            g.Clock.GameClock += 13 * ClockState.TicksPerHour;
            TestWorld.Run(GameClock.AdvanceTime(g));
            Assert.That((o[0].Picture, o[0].Angle, o[0].Row), Is.EqualTo(((short)0x18, (short)View.HourSunAngle[14], (short)View.HourSunRow[14])), "14:00: the sun");
            Assert.That((g.Ambient, g.SkyNightPicture), Is.EqualTo((View.HourDarkness[14], -1)));

            g.Clock.GameClock += 10 * ClockState.TicksPerHour;
            TestWorld.Run(GameClock.AdvanceTime(g));
            Assert.That((g.Clock.TimeOfDay >> 16, o[0].Picture, g.SkyNextNightPicture), Is.EqualTo((0, (short)1, 2)), "the next night's picture");
        }

        /// <summary>
        /// Entering a level without a sky takes its ambient light and boost from the level table; its hours do not change
        /// them. A level with a sky takes the hour's darkness and keeps the boost.
        /// </summary>
        [Test]
        public void ALevelWithoutSkyKeepsItsOwnLight()
        {
            var g = WithSky();
            g.LevelSource = n =>
            {
                var lv = TestWorld.NewLevel();
                lv.Header.Sky = n == 5 ? (byte)0 : (byte)ViewLayout.NoSky;
                return lv;
            };
            g.Clock.TimeOfDay = 14 << 16;
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.EnterLevel(1));
            Assert.That((g.Ambient, g.LightBoost), Is.EqualTo((View.AmbientByLevel[1], View.BoostByLevel[1])), "level 1");
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.EnterLevel(8));
            Assert.That((g.Ambient, g.LightBoost), Is.EqualTo((View.AmbientByLevel[8], View.BoostByLevel[8])), "level 8");
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.EnterLevel(0));
            NextHour(g);
            Assert.That((g.Ambient, g.LightBoost), Is.EqualTo((View.AmbientByLevel[0], View.BoostByLevel[0])), "an hour on level 0");
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.EnterLevel(5));
            Assert.That((g.Ambient, g.LightBoost), Is.EqualTo((View.HourDarkness[15], View.BoostByLevel[0])), "level 5 has a sky");
        }
    }
}
