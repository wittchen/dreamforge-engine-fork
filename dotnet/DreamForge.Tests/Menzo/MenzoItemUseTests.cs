// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its items used from a hand and from the cursor (MenzoItemUse), what is switched on burning down, and the
// run-time part of a member's record in its saves. The world is the test world, the numbers are the game's.
using System;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoItemUseTests
    {
        const int Hand0 = PartyInventory.SlotHand0, Hand1 = Hand0 + 1, Count = 0x1C0;
        const int Bow = 0x30, Crossbow = 0x19, Sling = 0x31, AimingSling = 0x1a, Bolt = 0x17, Arrow = 0x16, Stone = 0x15, Quiver = 0x5a;
        const int HalfHour = 0x21C;

        // Records for all numbers of the game, those of `defs` with a class and a sub.
        static GameState Party(params (int Item, int Kind, int Sub)[] defs)
        {
            var b = new byte[4 + Count * ItemTypes.RecordSize];
            BitConverter.GetBytes(Count).CopyTo(b, 0);
            foreach (var (item, kind, sub) in defs)
            {
                b[4 + item * ItemTypes.RecordSize + 0x2F] = (byte)kind;
                b[4 + item * ItemTypes.RecordSize + 0x31] = (byte)sub;
            }
            var g = ItemWorld.New(ItemTypes.Parse(b), MenzoItems.Tables, dungeon: true);
            g.Story = new MenzoHooks(g);
            foreach (var c in g.Party) GiveBooks(c);
            return g;
        }

        /// <summary>The game's sizes: timers for its effects and eighteen places in a level of a book, nothing known.</summary>
        internal static void GiveBooks(Character c)
        {
            c.EffectTimer = new int[MenzoSaves.Layout.EffectCount];
            c.SpellsPerLevel = MenzoSaves.Layout.SpellsPerLevel;
            c.MageSpells = Enumerable.Repeat((byte)0xff, Character.SpellLevels * c.SpellsPerLevel).ToArray();
            c.PriestSpells = (byte[])c.MageSpells.Clone();
        }

        static int Use(GameState g, int hand)
        {
            var handled = new Out<int>();
            TestWorld.Run(g.Story.UseItem(0, hand, -1, handled));
            return handled.Value;
        }

        // Half an hour has passed, `times` times.
        static void HalfHours(GameState g, int times)
        {
            for (int k = 0; k < times; k++) TestWorld.Run(g.Story.HalfHourPassed());
        }

        /// <summary>
        /// Every lamp burns four hours and is then used up; a spare one that is off stays, and the next one has its whole time
        /// (DF-E281, DF-E282). Off, it keeps what it has burnt.
        /// </summary>
        [TestCase(0x60, SwitchGroup.Darkness)]
        [TestCase(0x62, SwitchGroup.Protection)]
        [TestCase(0x154, SwitchGroup.Light)]
        public void ALampBurnsFourHoursAndItsSpareStays(int off, SwitchGroup group)
        {
            var g = Party();
            var items = g.Party[0].Items;
            items[Hand0] = items[0] = off;
            Use(g, 0);
            HalfHours(g, 3);
            Use(g, 0);
            Assert.That((items[Hand0], SwitchedItems.GroupOn(g, group)), Is.EqualTo((off, false)), "off again");
            HalfHours(g, 20);
            Use(g, 0);
            HalfHours(g, 4);
            Assert.That(items[Hand0], Is.EqualTo(off + 1), "seven half hours burnt");
            Assert.That(new[] { SwitchGroup.Darkness, SwitchGroup.Protection, SwitchGroup.Light }.Where(x => SwitchedItems.GroupOn(g, x)), Is.EqualTo(new[] { group }));
            HalfHours(g, 1);
            Assert.That((items[Hand0], items[0], SwitchedItems.GroupOn(g, group)), Is.EqualTo((-1, off, false)), "burnt down, the spare one left");
            items[Hand0] = off;
            Use(g, 0);
            HalfHours(g, 7);
            Assert.That(items[Hand0], Is.EqualTo(off + 1), "the next one has its whole time");
            HalfHours(g, 1);
            Assert.That(items[Hand0], Is.EqualTo(-1));
        }

        /// <summary>Of two of a kind that are on one burns down after the other, and the party's light goes with the last (DF-E282).</summary>
        [Test]
        public void TwoThatAreOnBurnDownOneAfterTheOther()
        {
            var g = Party();
            var items = g.Party[0].Items;
            items[Hand0] = items[Hand1] = 0x5e;
            Use(g, 0);
            Use(g, 1);
            HalfHours(g, 8);
            Assert.That((items.Count(i => i == 0x5f), SkyClock.PartyLight(g)), Is.EqualTo((1, 8)));
            HalfHours(g, 8);
            Assert.That((items.Count(i => i == 0x5f), SkyClock.PartyLight(g)), Is.EqualTo((0, 0)));
        }

        /// <summary>The clock's step tells the game of every half hour, so what is on burns while the time runs.</summary>
        [Test]
        public void TheClockBurnsWhatIsOn()
        {
            var g = Party();
            g.Party[0].Items[Hand0] = 0x60;
            Use(g, 0);
            TestWorld.Run(GameClock.AdvanceTime(g));   // sets its marks
            for (int k = 0; k < 8; k++)
            {
                g.Clock.GameClock += HalfHour + 1;
                TestWorld.Run(GameClock.AdvanceTime(g));
            }
            Assert.That(g.Party[0].Items[Hand0], Is.EqualTo(-1));
        }

        /// <summary>The bow leaves the bolts in the quiver, the crossbow takes nothing else.</summary>
        [TestCase(Bow, Arrow, true)]
        [TestCase(Bow, Bolt, false)]
        [TestCase(Crossbow, Bolt, true)]
        [TestCase(Crossbow, Arrow, false)]
        public void ABowShootsItsOwnAmmunition(int bow, int ammunition, bool shoots)
        {
            int type = Array.FindIndex(MenzoItems.Tables.Containers, c => c.Capacity > 0);
            var g = Party((Quiver, ItemClass.Container, type), (Arrow, ItemClass.Arrow, 0), (Bolt, ItemClass.Arrow, 0));
            Array.Fill(g.Containers[type].Slots, -1);
            g.Containers[type].Slots[0] = ammunition;
            g.Party[0].Items[Hand0] = bow;
            g.Party[0].Items[PartyInventory.SlotKey] = Quiver;
            Use(g, 0);
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(shoots ? new[] { ammunition } : new int[0]));
            Assert.That(g.Containers[type].Slots[0], Is.EqualTo(shoots ? -1 : ammunition));
        }

        /// <summary>The plain sling throws the other hand's stone; the one that aims keeps it while only dead figures are in sight.</summary>
        [TestCase(Sling, true, true)]
        [TestCase(AimingSling, true, false)]
        [TestCase(AimingSling, false, true)]
        public void ASlingThrowsTheStoneOfTheOtherHand(int sling, bool dead, bool throws)
        {
            var g = Party((Stone, ItemClass.Bullet, 0));
            foreach (var m in g.Here.Monsters) m.Dead = dead;
            TestWorld.AllInSight(g);
            g.Party[0].Items[Hand1] = sling;
            g.Party[0].Items[Hand0] = Stone;
            Use(g, 1);
            Assert.That((g.Here.FloorItems.Count, g.Party[0].Items[Hand0]), Is.EqualTo(throws ? (1, -1) : (0, Stone)));
        }

        /// <summary>A potion drunk from a hand or from the cursor is used up there, and only that one.</summary>
        [TestCase(0x3b, 0)]
        [TestCase(0x3b, -1)]
        [TestCase(0x3f, 1)]
        [TestCase(0x3f, -1)]
        [TestCase(TimedPotions.Speed, -1)]
        public void DrinkingUsesUpOnePotion(int potion, int hand)
        {
            var g = Party();
            var c = g.Party[0];
            c.HitPoints = 1;
            c.Items[Hand0] = c.Items[Hand1] = c.Items[0] = potion;
            g.SetHeldItem(potion, 1);
            Assert.That(Use(g, hand), Is.EqualTo(1));
            Assert.That((c.Items[Hand0], c.Items[Hand1], g.HeldItem, c.Items[0]),
                        Is.EqualTo((hand == 0 ? -1 : potion, hand == 1 ? -1 : potion, hand == -1 ? -1 : potion, potion)));
        }

        /// <summary>
        /// The potion of flying, an effect of the second word, lasts at least fifty hours and at most eighty and ends for good, also after two
        /// (DF-E280), for a member with no other effect; another member's effect of the first word with the same place in its word stays.
        /// </summary>
        [Test]
        public void FlyingEnds()
        {
            const int SamePlace = MenzoHeight.FlyEffect - Character.FirstWordEffects;
            var g = Party();
            var c = g.Party[0];
            c.Items[Hand0] = c.Items[Hand1] = 0x49;
            var other = g.Party[1];
            other.Effects = 1 << SamePlace;
            other.Effects2 = 1 << SamePlace;
            other.EffectTimer[SamePlace] = int.MaxValue;
            other.EffectTimer[MenzoHeight.FlyEffect] = 1;
            Use(g, 0);
            Use(g, 1);
            g.Clock.GameClock += 5 * CombatRules.TicksPerTenHours - 1;
            MemberEffects.ExpireEffects(g);
            Assert.That(c.HasEffect(MenzoHeight.FlyEffect), Is.True, "flies");
            g.Clock.GameClock += 3 * CombatRules.TicksPerTenHours + 1;
            MemberEffects.ExpireEffects(g);
            Assert.That(c.HasEffect(MenzoHeight.FlyEffect), Is.False, "flies no more");
            Assert.That((other.HasEffect(MenzoHeight.FlyEffect), other.HasEffect(SamePlace)), Is.EqualTo((false, true)), "the other word's effect");
        }

        /// <summary>The scroll whose spell always fails, and the one for a single place, stay in the hand.</summary>
        [TestCase(0x108)]
        [TestCase(0x13e)]
        public void AScrollThatFailsStays(int item)
        {
            var g = Party((item, ItemClass.Scroll, 0));
            g.Party[0].Items[Hand0] = item;
            var charges = (int[])g.ItemCharges.Clone();
            Assert.That(Use(g, 0), Is.EqualTo(1));
            Assert.That(g.Party[0].Items[Hand0], Is.EqualTo(item));
            Assert.That(g.ItemCharges, Is.EqualTo(charges));
        }

        /// <summary>A spell in hand that strikes is spent with the blow; three of them stay.</summary>
        [TestCase(0x7c, false)] [TestCase(0x7e, false)] [TestCase(0x80, true)] [TestCase(0x84, false)] [TestCase(0x86, true)]
        public void AStrikingSpellIsSpent(int item, bool stays)
        {
            var g = Party((item, 0, 0));
            g.Party[0].Items[Hand0] = item;
            Assert.That(Use(g, 0), Is.EqualTo(1));
            Assert.That(g.Party[0].Items[Hand0], Is.EqualTo(stays ? item : -1));
        }

        /// <summary>
        /// The run-time part of the members' records of the save that comes with the game: written back it gives the record
        /// again, at the game's start nothing runs and the slots hold what they can hold, and no field lies over another.
        /// </summary>
        [Test]
        public void TheRunTimePartOfARecordIsReadAndWritten()
        {
            var layout = MenzoSaves.Layout;
            var save = SaveGame.Open(GameData.RequireSave("menzo"), layout);
            foreach (var c in save.Party.Concat(save.BuiltIn).Where(c => !c.IsEmpty))
            {
                Assert.That(c.Encode(layout), Is.EqualTo(c.Record));
                Assert.That(Arrays(c).SelectMany(a => a).Concat(new[] { c.Effects, c.Effects2, c.ItemEffects }), Is.All.Zero, "nothing runs at the start");
                Assert.That(c.Identified >> Character.ItemSlots, Is.Zero, "a bit for each slot");
                Assert.That(c.SlotBonus, Is.All.InRange(-20, 20), "a slot's armour");
            }
            var m = save.Party.First(c => !c.IsEmpty);
            int n = 0x01020304;
            foreach (var a in Arrays(m)) for (int k = 0; k < a.Length; k++) a[k] = n++;
            (m.Effects, m.Effects2, m.ItemEffects, m.StrengthDrainTick, m.TempHitPoints) = (n++, n++, n++, n++, n++);
            (m.AbsorbExtra, m.ArmourAbsorb, m.StrengthBoost, m.DexBoost, m.GiantStrengthSaved, m.StoneskinCount, m.BarkSkin) = (n++, n++, n++, n++, n++, n++, n++);
            var back = Character.Parse(m.Encode(layout), 0, layout);
            Assert.That(Numbers(back), Is.EqualTo(Numbers(m)));
            Assert.That((back.EffectTimer.Length, back.ItemTimer.Length), Is.EqualTo((58, 12)));
            Assert.That((back.Identified, back.SlotBonus, back.Items, back.Name), Is.EqualTo((m.Identified, m.SlotBonus, m.Items, m.Name)));
        }

        static int[][] Arrays(Character c) => new[] { c.HandCooldown, c.EffectTimer, c.HandReady, c.ItemTimer, c.LastDamage, c.ItemStrengthSaved };

        static int[] Numbers(Character c) => Arrays(c).SelectMany(a => a).Concat(new[]
        {
            c.Effects, c.Effects2, c.ItemEffects, c.StrengthDrainTick, c.TempHitPoints, c.AbsorbExtra, c.ArmourAbsorb, c.StrengthBoost, c.DexBoost,
            c.GiantStrengthSaved, c.StoneskinCount, c.BarkSkin,
        }).ToArray();
    }
}
