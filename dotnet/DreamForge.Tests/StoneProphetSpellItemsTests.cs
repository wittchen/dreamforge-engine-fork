// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: what its spells have in items, in a hand, in the blow, in the thieves' skills and in the shape of the
// eighth people. Made-up figures in a made-up level.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetSpellItemsTests
    {
        const int Hand0 = PartyInventory.SlotHand0, Backstab = 0x34, Body = PartyInventory.SlotBody;

        static int At(int cell) => TestWorld.Fx(cell, 0x8000);

        // The party in the middle of cell (20, 20) of a level without sky, four fighters who never miss but on a rolled 1.
        static GameState World()
        {
            var g = TestWorld.New(null, 40, 40);
            var rules = StoneProphet.Profile.World;
            (g.Numbers, g.Combat, g.Items) = (rules.Numbers, rules.Combat, rules.Items);
            var types = new byte[4 + 0x200 * ItemTypes.RecordSize];
            BitConverter.GetBytes(0x200).CopyTo(types, 0);
            g.ItemTypes = ItemTypes.Parse(types);
            g.MonsterTypes = Enumerable.Range(0, 0x21).Select(_ => new MonsterType
            {
                Name = "figure", Radius = 0x5000, Height = 0x80, Frames = 4, Views = 1, Wait = 1, Steps = new[] { 0x1000, 0x1000, 0x1000, 0x1000 }, Hostile = true, Xp = 1, HitDice = 1,
            }).ToArray();
            g.MissileTypes = Enumerable.Range(0, 0x1b).Select(_ => new ObjectType { Frames = 4 }).ToArray();
            g.Here.Monsters.Clear();
            g.Here.Data.Header.Sky = ViewLayout.NoSky;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i] = Character.Parse(new byte[0x41C], 0, StoneProphet.Profile.Saves);
                (c.Name, c.HitPoints, c.MaxHitPoints, c.Levels[0], c.BaseArmourClass, c.Thac0) = ("M" + i, 50, 50, 1, 10, -40);
                c.ClassIds[1] = c.ClassIds[2] = -1;
                Array.Fill(c.Ability, 12);
                Array.Fill(c.BaseAbility, 12);
                Array.Fill(c.Items, -1);
            }
            g.HeldItem = -1;
            g.PartyX = g.PartyY = At(20);
            g.PartyHeight = g.Numbers.HeightOnFloor;
            g.Clock.Ticks = 1000;
            g.Clock.GameClock = 1000;
            g.Story = new ProphetHooks(g);
            return g;
        }

        static PlacedObject Add(GameState g, int row, int col, int type = 6, int flags = 0)
        {
            var m = TestWorld.Figure(row, col, type);
            (m.Hp, m.Flags, m.Walk) = (1000, FigureWalk.AwakeBit | flags, new FigureWalkState { Attack = 1 });
            g.Here.Monsters.Add(m);
            return m;
        }

        static void Use(GameState g, int item, int target = -1)
        {
            g.Party[0].Items[Hand0] = item;
            TestWorld.Run(g.Story.UseItem(0, 0, target, new Out<int>()));
        }

        // ---- the thieves' skills ----

        /// <summary>Each skill has its own base, its own gifts of people and dexterity and its own hindrance by the armour; no other armour leaves any chance.</summary>
        [TestCase(1, 0, 12, -1, new[] { 33, 33, 28, 23 })]
        [TestCase(5, 4, 19, 0x81, new[] { 90, 65, 80, 50 })]
        [TestCase(3, 2, 9, 0x7c, new[] { 34, 29, 29, 34 })]
        [TestCase(0, 0, 12, 0x7b, new[] { 25, 20, 20, 15 })]
        [TestCase(9, 4, 19, 0x7d, new[] { 0, 0, 0, 0 })]
        public void EachSkillHasItsOwnChance(int level, int race, int dexterity, int armour, int[] chances)
        {
            var g = World();
            var c = g.Party[0];
            c.Race = race;
            c.Ability[PartyInventory.Dexterity] = dexterity;
            c.Items[Body] = armour;
            Assert.That(Enumerable.Range(0, 4).Select(k => ProphetClicks.SkillChance(c, level, k)), Is.EqualTo(chances));
        }

        // ---- the spell that is thrown ----

        /// <summary>The thrown weapon turns at what it meets, or fifteen cells away; it strikes once, and the hand has it a while after it is back.</summary>
        [TestCase(true, 0)]
        [TestCase(false, 45)]
        public void TheThrownWeaponComesBack(bool meets, int facing)
        {
            var g = World();
            g.Facing = facing;
            PartyMotion.StepVector(g, 0x10000, facing, out int dCol, out int dRow);
            var figure = Add(g, g.PartyY + 5 * dRow, g.PartyX + 5 * dCol);
            figure.Absent = !meets;
            Use(g, ProphetCombat.ReturningSpell);
            var c = g.Party[0];
            var m = g.Missiles.Single();
            Assert.That((c.HandCooldown[0], m.Top, figure.Hp), Is.EqualTo((int.MaxValue, 1, 1000)), "on its way");
            int furthest = 0, hp = 1000, blows = 0;
            for (int step = 0; g.Missiles.Count > 0; step++)
            {
                Assert.That(step, Is.LessThan(100), "it never comes back");
                TestWorld.Run(Missiles.WorldStep(g));
                furthest = Math.Max(furthest, Math.Max(Math.Abs((m.Row >> 16) - 20), Math.Abs((m.Col >> 16) - 20)));
                if (figure.Hp != hp) blows++;
                hp = figure.Hp;
            }
            Assert.That((furthest >= 15, blows, c.HandCooldown[0], c.Items[Hand0]), Is.EqualTo((!meets, meets ? 1 : 0, g.Clock.GameClock + 0x5a, ProphetCombat.ReturningSpell)));
        }

        /// <summary>The end of the spell takes the weapon out of the air, and the hand is free; it waited for good otherwise.</summary>
        [Test]
        public void TheEndOfTheThrownSpellFreesTheHand()
        {
            var g = World();
            Use(g, ProphetCombat.ReturningSpell);
            Assert.That(g.Missiles, Has.Count.EqualTo(1));
            MemberEffects.SpellItemExpire(g, 0, Array.IndexOf(g.Combat.SpellItems, ProphetCombat.ReturningSpell));
            Assert.That((g.Missiles.Count, g.Party[0].Items[Hand0], g.Party[0].HandCooldown[0]), Is.EqualTo((0, -1, 0)));
        }

        // ---- the blow ----

        /// <summary>A blow that misses costs the skill of the thief's blow, and the spells that are good for one blow; the others stay in the hand.</summary>
        [TestCase(0x4d)]
        [TestCase(0x51)]
        [TestCase(0x56)]
        public void AMissCostsWhatIsGoodForOneBlow(int spell)
        {
            var g = World();
            Add(g, At(19), At(20));
            var c = g.Party[0];
            c.Thac0 = 100;
            MemberEffects.Set(c, Backstab);
            Use(g, spell, 0);
            Assert.That((c.HasEffect(Backstab), c.Items[Hand0]), Is.EqualTo((false, spell == 0x51 || spell >= 0x56 ? spell : -1)));
        }

        /// <summary>What the spells do beside their harm: two keep a figure from rising again, and that before the harm (DF-E672), one holds whom nothing guards.</summary>
        [TestCase(0x4d, 5, false)]
        [TestCase(0x50, 0, false)]
        [TestCase(0x56, 0, false)]
        [TestCase(0x57, 5, false)]
        [TestCase(0x57, 0, false)]
        [TestCase(0x57, 5, true)]
        public void ASpellInHandDoesMoreThanHarm(int spell, int damage, bool guarded)
        {
            var g = World();
            var figure = Add(g, At(19), At(20), 5, ProphetFigures.RisesBit);
            g.MonsterTypes[5].Immunity = guarded ? 0x20 : 0;
            ProphetCombat.SpellItemDamage(g, 0, spell, figure, out _);
            uint longest = 0;
            for (int i = 0; i < 40; i++)
            {
                ProphetCombat.SpellStruck(g, 0, spell, figure, damage);
                longest = Math.Max(longest, figure.Walk.HeldUntil);
            }
            bool holds = spell == 0x57 && damage > 0 && !guarded;
            Assert.Multiple(() =>
            {
                Assert.That((figure.Flags & ProphetFigures.RisesBit) == 0, Is.EqualTo(spell == 0x50 || spell == 0x56));
                Assert.That(((figure.Flags & FigureWalk.HeldBit) != 0, longest), Is.EqualTo((holds, holds ? g.Clock.Ticks + 4 * 0xb4 : 0)));
            });
        }

        // ---- the eighth people ----

        /// <summary>DF-E668: death ends the other shape and leaves the own one alone; other peoples have but one.</summary>
        [TestCase(ProphetCombat.ShifterRace, 0x43, 0x3a, 0)]
        [TestCase(ProphetCombat.ShifterRace, 0x3a, 0x3a, 1)]
        [TestCase(2, 0x43, 0x43, 1)]
        public void DeathEndsTheOtherShapeOnly(int race, int before, int after, int flag)
        {
            var g = World();
            (g.Party[1].Race, g.Party[1].Portrait) = (race, before);
            g.SetQuestFlag(ProphetChange.OtherShape);
            TestWorld.RunClicking(g, ProphetChange.Dies(g, 1));
            Assert.That((g.Party[1].Portrait, g.TestQuestFlag(ProphetChange.OtherShape) != 0 ? 1 : 0), Is.EqualTo((after, flag)));
        }

        // ---- scrolls ----

        /// <summary>Every scroll casts its own spell, also the two whose spells have the numbers of other items (DF-E667); given up it is back in the hand.</summary>
        [TestCase(0xdc, 0)]
        [TestCase(0xe8, 18)]
        [TestCase(0x112, 5 * 18 + 6)]
        [TestCase(0x113, 0x90)]
        [TestCase(0x117, 0x94)]
        [TestCase(0x11f, 0xa3)]
        [TestCase(0x13a, 0x90 + 5 * 18 + 2)]
        public void AScrollCastsItsSpell(int scroll, int spell)
        {
            var g = World();
            int cast = -1, ends = SpellCast.Aborted;
            IEnumerable<Request> Casts(GameState _, int number, int member, Out<int> result)
            {
                (cast, result.Value) = (number, ends);
                yield break;
            }
            g.CastSpell = Casts;
            Use(g, scroll);
            Assert.That((cast, g.Party[0].Items[Hand0]), Is.EqualTo((spell, scroll)), "given up");
            ends = SpellCast.Cast;
            Use(g, scroll);
            Assert.That(g.Party[0].Items[Hand0], Is.EqualTo(-1), "read");
        }

        // ---- talks ----

        /// <summary>DF-E666: the party understands foreign tongues while anyone is under the spell or uses the skill; the end of one leaves the other.</summary>
        [Test]
        public void EitherOfTwoEffectsUnderstands()
        {
            var g = World();
            bool Understands() => ProphetConversations.ScriptFlag(g, 0x80, out bool set) && set;
            var heard = new List<bool> { Understands() };
            MemberEffects.Set(g.Party[1], 0x20);
            MemberEffects.Set(g.Party[3], 0x32);
            heard.Add(Understands());
            MemberEffects.Clear(g.Party[1], 0x20);
            heard.Add(Understands());
            MemberEffects.Clear(g.Party[3], 0x32);
            heard.Add(Understands());
            Assert.That(heard, Is.EqualTo(new[] { false, true, true, false }));
        }
    }
}
