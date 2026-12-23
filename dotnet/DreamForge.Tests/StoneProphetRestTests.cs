// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's rest without the game's files: its hours with thirst and what they end, the water of the priests, the
// questions, the dead who recover, where nobody may rest, the paladins' week, and what armour and joining do to the books.
using System;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetRestTests
    {
        const int Full = 50, WaterCell = 2, CureDiseaseCell = 0x6e, HideCell = 0x72, Start = 5 << 16;
        const int Yes = 1, No = 0, ScanEscape = 0x01;

        // Four fighters in the middle of a level without sky and figures, at five in the morning, with water for two days.
        static GameState World()
        {
            var g = TestWorld.New(null, 24, 24);
            var rules = StoneProphet.Profile.World;
            (g.Numbers, g.Combat, g.Items, g.Spells) = (rules.Numbers, rules.Combat, rules.Items, rules.Spells);
            g.Spells.Panel ??= new SpellPanelLayout { UnreadLevel = 6 };
            g.MonsterTypes = Enumerable.Range(0, 0x21).Select(i => new MonsterType { Name = "figure", Radius = 0x5000, Height = 0x80, Frames = 4, Views = 1, Hostile = i > 0 }).ToArray();
            g.Here.Monsters.Clear();
            g.Here.Data.Header.Sky = ViewLayout.NoSky;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i] = Character.Parse(new byte[0x41C], 0, StoneProphet.Profile.Saves);
                (c.Name, c.HitPoints, c.MaxHitPoints, c.Levels[0], c.Water) = ("M" + i, Full, Full, 5, ProphetItems.HoursOfWater);
                c.ClassIds[1] = c.ClassIds[2] = -1;
                Array.Fill(c.Ability, 10);
                Array.Fill(c.BaseAbility, 10);
                Array.Fill(c.Items, -1);
                Array.Fill(c.MageSpells, (byte)0xff);
                Array.Fill(c.PriestSpells, (byte)0xff);
            }
            g.HeldItem = -1;
            g.PartyX = g.PartyY = TestWorld.Fx(10, 0x8000);
            g.PartyHeight = g.Numbers.HeightOnFloor;
            g.Clock.GameClock = 1000;
            g.Clock.TimeOfDay = Start;
            g.Story = new ProphetHooks(g);
            return g;
        }

        static ProphetHooks Hooks(GameState g) => (ProphetHooks)g.Story;

        static Character Cleric(GameState g, int member)
        {
            var c = g.Party[member];
            c.ClassIds[0] = ItemRules.ClassCleric;
            c.Caster = 1;
            return c;
        }

        // Runs the rest, its questions answered in turn (yes when the answers are used up), Escape after so many steps; how many questions came.
        static int RunRest(GameState g, int escapeAfter = int.MaxValue, params int[] answers)
        {
            var runner = new SequenceRunner(Rest.Party(g));
            int steps = 0, asked = 0, guard = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, null))
            {
                Assert.That(++guard, Is.LessThan(20000), "the rest never ends");
                if (!g.Screen.PageOpen)
                {
                    if (r.Kind == RequestKind.WaitInput && r.WaitTicks == g.Spells.RestStepTicks && ++steps >= escapeAfter) g.Input.Key = ScanEscape;
                    continue;
                }
                bool press = r.WaitTicks == 1 && g.Input.Buttons == 0;
                g.Input.Buttons = press ? 1 : 0;
                if (!press) continue;
                g.Input.PointerRow = 0xd0;
                g.Input.PointerCol = asked >= answers.Length || answers[asked] == Yes ? 0xb0 : 0x70;
                asked++;
            }
            return asked;
        }

        /// <summary>A day of rest is a day of thirst and of blindness; the main loop's next frame finds no hour left to count.</summary>
        [Test]
        public void TheHoursOfARestPassOnce()
        {
            var g = World();
            var c = g.Party[0];
            c.HitPoints = Full - 3;
            c.BlindHours = 3;
            c.Status |= 0x10;
            c.Items[0] = ProphetItems.Water;            // else the rest asks
            RunRest(g);
            Assert.That((c.HitPoints, c.Status, c.BlindHours, Hooks(g).Days, Hooks(g).WeekDay), Is.EqualTo((Full, 0, 0, 1, 1)));
            Assert.That(g.Party.Select(p => p.Water), Is.All.EqualTo(ProphetItems.HoursOfWater - 24));
            int hour = g.Clock.TimeOfDay >> 16;
            TestWorld.Run(GameClock.AdvanceTime(g));
            TestWorld.Run(Hooks(g).HourPassed(hour));
            Assert.That(c.Water, Is.EqualTo(ProphetItems.HoursOfWater - 24));
        }

        /// <summary>DF-E665: the second priest's prayer gives water, one cast only, and none while nobody lacks any.</summary>
        [TestCase(0, 2)]
        [TestCase(ProphetItems.HoursOfWater, 3)]
        public void AnyPriestGivesWaterWhereItIsMissing(int water, int left)
        {
            var g = World();
            Cleric(g, 0).PriestSpells[WaterCell] = SpellBooks.Cell(0, 0);
            var second = Cleric(g, 1);
            second.PriestSpells[WaterCell] = SpellBooks.Cell(3, 3);
            g.Party[3].Water = water;
            g.Party[2].HitPoints = 10;
            Assert.That(RunRest(g, 4), Is.Zero, "nobody asks: there is a prayer for water");
            Assert.That((SpellBooks.Left(second.PriestSpells[WaterCell]), g.Party[3].Water), Is.EqualTo((left, ProphetItems.HoursOfWater)));
        }

        /// <summary>No ends the rest: before any time passes where no priest has prayed for water, after the first minute where there is none to drink.</summary>
        [Test]
        public void TheRestAsksAboutTheWater()
        {
            var g = World();
            g.Party[2].HitPoints = 10;
            Assert.That(RunRest(g, 4, No), Is.EqualTo(1));
            int minute = 1000 + ClockState.TicksPerHour;
            Assert.That((g.Clock.GameClock, g.Clock.HourMark), Is.EqualTo((minute, minute)));
            Assert.That(RunRest(g, 4, Yes), Is.EqualTo(1), "only once a rest");

            g = World();
            g.Party[2].HitPoints = 10;
            Cleric(g, 0).PriestSpells[WaterCell] = SpellBooks.Cell(0, 0);
            Assert.That(RunRest(g, 4, No), Is.EqualTo(1));
            Assert.That(g.Clock.GameClock, Is.EqualTo(1000));
        }

        /// <summary>Whoever dies of thirst in a rest leaves what they had to relearn, and the rest ends by itself.</summary>
        [Test]
        public void ADeathOfThirstLeavesTheCounts()
        {
            var g = World();
            var c = g.Party[0];
            c.ClassIds[0] = ItemRules.ClassMage;
            c.Caster = 2;
            c.MageSpells[0] = SpellBooks.Cell(2, 0);
            (c.HitPoints, c.Water, c.Ability[0], c.BaseAbility[0]) = (3, 0, 3, 3);
            RunRest(g);
            Assert.That(c.Status & CombatRules.StatusDead, Is.Not.Zero);
            Assert.That(g.Clock.GameClock, Is.EqualTo(1000 + 60 * ClockState.TicksPerHour), "the step in which the hour was full was the last");
        }

        /// <summary>DF-E669: the dead of the ninth people with the healing effect get up and heal, companion 5 comes back when its time is up; then the rest ends by itself.</summary>
        [Test]
        public void TheDeadWhoRecoverDoSoInARest()
        {
            const int healing = 0x23, with = 5;
            var g = World();
            var c = g.Party[1];
            (c.Race, c.Status, c.HitPoints, c.Effects2) = (ProphetItems.WrappedRace, CombatRules.StatusDead, -5, 1 << healing - Character.FirstWordEffects);
            RunRest(g);
            Assert.That((c.Status, c.HitPoints), Is.EqualTo((0, Full)));

            g = World();
            c = g.Party[1];
            (c.Race, c.Status, c.HitPoints, c.MaxHitPoints) = (ProphetItems.DeadRace, CombatRules.StatusDead, -5, 4);
            g.SetQuestFlag(with);
            Hooks(g).Companion5Due = g.Clock.GameClock + 0xbdd80;
            RunRest(g);
            Assert.That((c.Status, c.HitPoints, Hooks(g).Companion5Due), Is.EqualTo((0, 4, 0)));
        }

        /// <summary>DF-E660 and the other places without rest; a fallen enemy that will rise again counts as one near.</summary>
        [Test]
        public void SomePlacesRefuseTheRest()
        {
            (int Refused, int Event) Asks(Action<GameState> change)
            {
                var g = World();
                change(g);
                var refused = new Out<int>();
                TestWorld.Run(ProphetRest.Refuses(g, refused));
                return (refused.Value, g.PendingStoryEvent);
            }
            Assert.That(Asks(g => { }), Is.EqualTo((0, 0)));
            Assert.That(Asks(g => g.PartyHeight++), Is.EqualTo((1, 0)));
            Assert.That(Asks(g => Hooks(g).OnEdge = true), Is.EqualTo((1, 4)));
            Assert.That(Asks(g => Hooks(g).EndState = ProphetFilmsEnd.State2), Is.EqualTo((1, 0)));

            var fallen = TestWorld.Figure(TestWorld.Fx(11, 0x8000), TestWorld.Fx(10, 0x8000), 6);
            foreach (int rises in new[] { 0, ProphetFigures.RisesBit })
            {
                fallen.Flags = PlacedObject.DeadBit | rises;
                Assert.That(ProphetSpells.Tables.RestFears(World(), fallen), Is.EqualTo(rises != 0));
            }
        }

        /// <summary>The paladin's cures of disease are back every seventh midnight, one more with every five levels, more than are memorised.</summary>
        [Test]
        public void ThePaladinsCuresComeBackByTheWeek()
        {
            var g = World();
            var c = g.Party[0];
            c.ClassIds[0] = ItemRules.ClassPaladin;
            c.Levels[0] = 11;
            for (int day = 1; day <= 7; day++)
            {
                c.MageSpells[CureDiseaseCell] = SpellBooks.Cell(1, 0);
                g.Clock.TimeOfDay = 0;
                TestWorld.Run(Hooks(g).HourPassed(23));
                Assert.That(SpellBooks.Left(c.MageSpells[CureDiseaseCell]), Is.EqualTo(day == 7 ? 3 : 0), "day " + day);
            }
        }

        /// <summary>A ranger hides in light armour or none; a companion joins with no more prayers than its level allows.</summary>
        [Test]
        public void ArmourAndJoiningChangeTheBooks()
        {
            const int light = 1, heavy = 2, companion = 2;
            var g = World();
            var b = new byte[4 + 0x100 * ItemTypes.RecordSize];
            BitConverter.GetBytes(0x100).CopyTo(b, 0);
            g.ItemTypes = ItemTypes.Parse(b);
            g.ItemTypes[light].Weight = 0x32;
            g.ItemTypes[heavy].Weight = 0x33;
            var c = Cleric(g, 0);
            c.ClassIds[1] = ItemRules.ClassRanger;
            (c.Levels[0], c.Levels[1]) = (1, 1);
            for (int i = 0; i < 5; i++) c.PriestSpells[i] = SpellBooks.Cell(1, 1);
            ProphetCompanions.Joined(g, 0, companion);
            Assert.That(c.PriestSpells.Take(5).Sum(x => SpellBooks.Memorised(x)), Is.EqualTo(1));
            Assert.That(c.MageSpells[HideCell], Is.EqualTo(0x11));
            foreach (var (armour, cell) in new[] { (heavy, 0xff), (light, 0x11), (heavy, 0xff), (-1, 0x11) })
            {
                PartyInventory.Put(g, 0, PartyInventory.SlotBody, armour, 0);
                Assert.That(c.MageSpells[HideCell], Is.EqualTo(cell), "armour " + armour);
            }
        }
    }
}
