// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's item rules with the game's files: water and thirst, who wields what, rings, containers, the returning
// weapon and what sees the invisible. The numbers were taken from the original program run in an emulator.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetItemTests
    {
        static readonly GameProfile Prophet = StoneProphet.Profile;
        static readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
        const int Fighter = 0, Cleric = 3, Thief = 5;

        static byte[] Read(string name) => Files.TryGetValue(name, out var b) ? b : Files[name] = File.ReadAllBytes(GameData.Require(Prophet.Key, name));

        /// <summary>Four members of one class with nothing on them, in the first level.</summary>
        internal static GameState Party(int cls = Fighter)
        {
            var g = StoneProphetFilmTests.Short(GameWorld.Create(Prophet, LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT")), Read));
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i] = new Character { Name = "M" + i, HitPoints = 40, MaxHitPoints = 40, Water = ProphetItems.HoursOfWater };
                for (int s = 0; s < c.Items.Length; s++) c.Items[s] = -1;
                for (int k = 0; k < Character.Classes; k++) c.ClassIds[k] = k == 0 ? cls : -1;
                c.Levels[0] = 5;
                for (int a = 0; a < Character.Abilities; a++) c.Ability[a] = c.BaseAbility[a] = 12;
            }
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 1));
            return g;
        }

        static void Hour(GameState g, int hour)
        {
            g.Clock.TimeOfDay = (hour + 1) % 24 << 16;
            TestWorld.RunClicking(g, ((ProphetHooks)g.Story).HourPassed(hour));
        }

        /// <summary>The last skin is drunk without a word; after that strength goes twice a day, and below 4 the thirst hurts every hour.</summary>
        [Test]
        public void ThirstTakesStrengthThenHitPoints()
        {
            var g = Party();
            for (int i = 1; i < 4; i++) g.Party[i].Status = ItemRules.StatusGone;
            var c = g.Party[0];
            c.Water = 1;
            c.Items[0] = ProphetItems.Water;
            Hour(g, 5);
            Assert.That((c.Water, c.Items[0]), Is.EqualTo((0, ProphetItems.Water)));
            Hour(g, 6);
            Assert.That((c.Water, c.Items[0]), Is.EqualTo((ProphetItems.HoursOfWater, -1)), "the skin is drunk");

            c.Water = 0;
            for (int h = 0; h < 24; h++) Hour(g, h);
            Assert.That((c.Ability[0], c.HitPoints), Is.EqualTo((10, 40)), "a point at midnight and at noon");
            g.Clock.GameClock += 1000;
            MemberEffects.ExpireEffects(g);
            Assert.That(c.Ability[0], Is.EqualTo(10), "nothing comes back without water");
            c.Ability[0] = 3;
            Hour(g, 12);
            Assert.That((c.Ability[0], c.HitPoints), Is.EqualTo((3, 37)));
            c.Water = 5;
            MemberEffects.ExpireEffects(g);
            Assert.That(c.Ability[0], Is.EqualTo(4), "with water it returns");
        }

        /// <summary>Those that never drink don't thirst.</summary>
        [Test]
        public void TheDeadNeedNoWater([Values(9, 10)] int race)
        {
            var g = Party();
            g.Party[0].Race = race;
            g.Party[0].Water = 0;
            g.Party[0].Ability[0] = 3;
            Hour(g, 12);
            Assert.That((g.Party[0].HitPoints, g.Party[0].Ability[0]), Is.EqualTo((40, 3)));
        }

        /// <summary>DF-E358: the strength a potion adds is not taken for the member's own.</summary>
        [Test]
        public void DrainedStrengthReturnsUpToTheOwnOne()
        {
            var g = Party();
            var c = g.Party[0];
            c.Ability[0] = 11;
            TimedPotions.Drink(g, 0, 0x30);
            int added = c.GiantStrengthSaved;
            Assert.That(c.Ability[0], Is.EqualTo(11 + added));
            for (int i = 0; i < 5; i++)
            {
                c.StrengthDrainTick = g.Clock.GameClock;
                if (c.StrengthDrainTick == 0) c.StrengthDrainTick = 1;
                g.Clock.GameClock++;
                MemberEffects.ExpireEffects(g);
            }
            MemberEffects.EffectExpire(g, 0, MemberEffects.EffectGiantStrength);
            Assert.That(c.Ability[0], Is.EqualTo(12));
            (c.Ability[0], c.StrengthDrainTick) = (14, 1);
            MemberEffects.ExpireEffects(g);
            Assert.That((c.Ability[0], c.StrengthDrainTick), Is.EqualTo((14, 0)), "above the own one nothing grows");
        }

        /// <summary>DF-E355: a short sword beside another one-handed weapon leaves both hands free, but does not free a paralysed member.</summary>
        [Test]
        public void AShortSwordFreesTheOtherHandOnly()
        {
            var g = Party();
            var c = g.Party[1];
            int other = Enumerable.Range(0, g.ItemTypes.Count).First(i => g.ItemTypes[i]?.Kind == ItemClass.Edged && g.ItemTypes[i].Grip == g.ItemTypes[0x19].Grip
                                                                           && !g.Items.ShortBlades.Contains(i) && !g.Items.Daggers.Contains(i));
            (c.Items[PartyInventory.SlotHand0], c.Items[PartyInventory.SlotHand1]) = (other, 0x19);
            Assert.That((HandRules.Usable(g, 1, 0), HandRules.Usable(g, 1, 1)), Is.EqualTo((true, true)));
            c.Status |= CombatRules.StatusParalysed;
            Assert.That((HandRules.Usable(g, 1, 0), HandRules.Usable(g, 1, 1)), Is.EqualTo((false, false)));
        }

        [TestCase(Cleric, 0x19, false)]
        [TestCase(Cleric, 0x23, true)]
        [TestCase(Fighter, 0x19, true)]
        [TestCase(Fighter, 0xc0, false)]
        [TestCase(Fighter, 0x4d, false)]
        [TestCase(Thief, 0x22, true)]
        [TestCase(Thief, 0x0f, false)]
        [TestCase(Thief, 0xc0, false)]
        public void EachClassHasItsWeapons(int cls, int item, bool may) => Assert.That(ItemRules.CanUseItem(Party(cls), 1, item, out _), Is.EqualTo(may));

        /// <summary>Only the best ring of protection counts, and none beside enchanted armour.</summary>
        [Test]
        public void TheBestRingOfProtectionCounts()
        {
            var g = Party();
            var c = g.Party[0];
            int bare = PartyInventory.ArmourClass(g, 0);
            c.Items[PartyInventory.SlotRing0] = 0x38;
            c.Items[PartyInventory.SlotRing1] = 0xc9;
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(bare - 3));
            c.Items[PartyInventory.SlotBody] = Enumerable.Range(0, g.ItemTypes.Count).First(i => g.ItemTypes[i] != null && g.ItemTypes[i].Kind != ItemClass.Cloak
                                                                                              && g.ItemTypes[i].Enchantment > 0 && g.ItemTypes[i].ArmourClass != 0);
            int armoured = PartyInventory.ArmourClass(g, 0);
            c.Items[PartyInventory.SlotRing1] = -1;
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(armoured));
        }

        /// <summary>DF-E353: the animal companion's quiver has a list of its own; every container a save can hold keeps one.</summary>
        [Test]
        public void TheAnimalsQuiverIsNotTheBagOfHolding()
        {
            var g = Party();
            Assert.That(g.ItemTypes[0xd1].Sub, Is.Not.EqualTo(g.ItemTypes[8].Sub));
            Assert.That(g.Items.Containers[g.ItemTypes[0xd1].Sub].Kind, Is.EqualTo(g.Items.KindArrows));
            Assert.That(g.Items.Containers.Select(t => t.Capacity), Has.All.InRange(4, 8));
        }

        /// <summary>The returning weapon goes no farther than 14 cells, whatever the thrower's strength, and comes back into the hand.</summary>
        [Test]
        public void TheThrownHammerComesBack()
        {
            var g = Party();
            Assert.That((ThrownItems.Range(g, 0x0e, 0), ThrownItems.Range(g, 0x0f, 3)), Is.EqualTo((15, 15)));
            TestWorld.RunClicking(g, ThrownItems.Launch(g, 0x0e, 1, 0, 0, g.PartyY, g.PartyX));
            var done = new Out<bool>();
            var item = g.Here.FloorItems.FirstOrDefault(i => i.Type == 0x0e);
            for (int step = 0; step < 60 && item != null && !done.Value; step++) TestWorld.RunClicking(g, ThrownItems.Step(g, item, true, done));
            Assert.That(g.Party[0].Items.Contains(0x0e) || g.HeldItem == 0x0e, Is.True);
        }

        /// <summary>An item in a bag is enough to see the invisible, a helm only on a head that can act.</summary>
        [Test]
        public void WhatShowsTheInvisible()
        {
            var g = Party();
            Assert.That(PartyInventory.SeesHidden(g), Is.False);
            g.Containers[g.ItemTypes[8].Sub].Slots[0] = 0xb3;
            g.Party[2].Items[3] = 8;
            Assert.That(PartyInventory.SeesHidden(g), Is.True);
            g.Party[2].Items[3] = -1;
            g.Party[1].Items[PartyInventory.SlotHead] = 0x90;
            Assert.That(PartyInventory.SeesHidden(g), Is.True);
            g.Party[1].Status = CombatRules.StatusDead;
            Assert.That(PartyInventory.SeesHidden(g), Is.False);
        }

        /// <summary>A double click on a hand of the strip: the wrapped companion's takes nothing, and the item whose effect lasts while it is held brings the effect and takes it along.</summary>
        [Test]
        public void AHandOfTheStripTakesAnItem()
        {
            var g = Party();
            void DoubleClick() => TestWorld.RunClicking(g, HandUse.ClickHand(g, 0, 1, HandUse.DoubleClick));
            int item = g.Items.HandEffectItem;
            g.SetHeldItem(item, 0);
            g.Party[0].Race = ProphetItems.WrappedRace;
            DoubleClick();
            Assert.That((g.HeldItem, g.Party[0].Items[PartyInventory.SlotHand1]), Is.EqualTo((item, -1)));
            g.Party[0].Race = 0;
            DoubleClick();
            Assert.That((g.HeldItem, g.Party[0].Effects & g.Items.HandItemEffect), Is.EqualTo((-1, g.Items.HandItemEffect)));
            DoubleClick();
            Assert.That((g.HeldItem, g.Party[0].Effects & g.Items.HandItemEffect), Is.EqualTo((item, 0)));
        }

        /// <summary>The glowing things light in a hand only.</summary>
        [Test]
        public void ThePelletLightsInTheHand()
        {
            var g = Party();
            g.Party[0].Items[2] = ProphetItems.Pellet;
            Assert.That(SkyClock.PartyLight(g), Is.Zero);
            g.Party[0].Items[PartyInventory.SlotHand1] = ProphetItems.Pellet;
            Assert.That(SkyClock.PartyLight(g), Is.GreaterThan(0));
        }
    }
}
