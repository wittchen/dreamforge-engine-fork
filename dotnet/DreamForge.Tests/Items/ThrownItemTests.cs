// SPDX-License-Identifier: GPL-3.0-only
// Thrown items (revenloft-re src/game/ui/spellpanel.c thrown_item_throw, thrown_item_launch, thrown_item_step and the
// floor loop of world_step) in the open 12 x 12 test level; the expected values are worked out from the original's code.
using System.Linq;
using DreamForge.Core;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;
using static DreamForge.Tests.Items.ItemWorld;

namespace DreamForge.Tests.Items
{
    public class ThrownItemTests
    {
        const int Stone = 0x13, Axe = 0x57;

        /// <summary>The party at (row 2.5, column 6.5) facing towards row + 1; the stone and the axe weigh 20 (range (30 - 20) / 2 = 5 steps without a thrower).</summary>
        static GameState Throwing()
        {
            var g = New(Types(new Def(Stone, 0x10, weight: 20), new Def(Axe, ItemClass.Thrown, weight: 20)));
            g.PartyY = TestWorld.Fx(2, 0x8000);
            g.PartyX = TestWorld.Fx(6, 0x8000);
            g.Facing = 0;
            return g;
        }

        /// <summary>Member 0's hands and pack full: a returning weapon that comes back is dropped at the party.</summary>
        static void FullHandsAndPack(GameState g)
        {
            for (int k = 0; k < PartyInventory.PackSlots; k++) g.Party[0].Items[k] = Stone;
            g.Party[0].Items[PartyInventory.SlotHand0] = g.Party[0].Items[PartyInventory.SlotHand1] = Stone;
        }

        /// <summary>World steps until nothing flies (at most 100).</summary>
        static void Fly(GameState g)
        {
            for (int k = 0; k < 100 && g.Here.FloorItems.Any(i => i.Flying); k++) TestWorld.Run(WorldStep.Step(g));
        }

        /// <summary>Where an item thrown along the facing is after <paramref name="steps"/> steps (row, column).</summary>
        static (int, int) After(GameState g, int steps)
        {
            PartyMotion.StepVector(g, ThrownItems.StepDistance, g.Facing, out int colStep, out int rowStep);
            return (g.PartyY + steps * rowStep, g.PartyX + steps * colStep);
        }

        /// <summary>The wall in row 5: at 4.75 the item touches it and flies on (its own cell is open); at 5.5 it is in the wall and goes back a step.</summary>
        [Test]
        public void AWallStopsAThrownItemInFrontOfIt()
        {
            var g = Throwing();
            g.Here.Data.SetWordAt(5 * TestWorld.W + 6, 1);
            TestWorld.Run(ThrownItems.Throw(g, Stone, 0, g.Numbers.AheadColumn, -1));
            Fly(g);
            var it = g.Here.FloorItems.Single();
            Assert.That((it.Row, it.Col), Is.EqualTo(After(g, 3)));
        }

        /// <summary>Member 0 throws the returning axe: it flies out (range (5 * 16 + 9) / 18 = 4), turns round, comes back and goes to the empty main hand, still identified.</summary>
        [Test]
        public void AReturningWeaponComesBackToTheThrowersHand()
        {
            var g = Throwing();
            TestWorld.Run(ThrownItems.Throw(g, Axe, 1, g.Numbers.AheadColumn, 0));
            Fly(g);
            Assert.That(g.Here.FloorItems, Is.Empty);
            Assert.That((g.Party[0].Items[PartyInventory.SlotHand0], PartyInventory.SlotIdentified(g, 0, PartyInventory.SlotHand0)), Is.EqualTo((Axe, 1)));
        }

        /// <summary>
        /// DF-E7 fixed in the throw: walls in rows 1 and 3 keep the whole flight near the party, so the axe goes out, turns
        /// round (direction 180), comes back and is dropped at member 0, whose hands and pack are full. The dropped record
        /// (fresh, direction 0) stays; the original removed it and left the flown one.
        /// </summary>
        [Test]
        public void AReturningWeaponDroppedAtTheThrowerStaysWhenTheThrowEnds()
        {
            var g = Throwing();
            g.Here.Data.SetWordAt(3 * TestWorld.W + 6, 1);
            g.Here.Data.SetWordAt(1 * TestWorld.W + 6, 1);
            FullHandsAndPack(g);
            TestWorld.Run(ThrownItems.Throw(g, Axe, 1, g.Numbers.AheadColumn, 0));
            var it = g.Here.FloorItems.Single();
            Assert.That((it.Type, it.Direction, it.Flying, it.Identified), Is.EqualTo((Axe, 0, false, true)));
        }

        /// <summary>
        /// DF-E7 fixed in the world step: with the floor list full, the axe dropped at member 0 pushes the oldest record
        /// out, which moves the flown axe one place down. The flown axe leaves the list and the dropped one (direction 0)
        /// stays; the original removed the record at the flown axe's old place, the dropped one.
        /// </summary>
        [Test]
        public void AReturningWeaponDroppedIntoAFullListStays()
        {
            var g = Throwing();
            FullHandsAndPack(g);
            for (int k = 0; k < FloorItems.Max - 1; k++) g.Here.FloorItems.Add(new PlacedObject { Type = Stone });
            TestWorld.Run(ThrownItems.Throw(g, Axe, 1, g.Numbers.AheadColumn, 0));
            Fly(g);
            var axes = g.Here.FloorItems.Where(i => i.Type == Axe).ToList();
            Assert.That((g.Here.FloorItems.Count, axes.Count, axes[0].Direction), Is.EqualTo((FloorItems.Max - 1, 1, 0)));
        }

        /// <summary>B1102: the returning axe thrown from the cursor has no thrower; it flies like any item and stays where it lands.</summary>
        [Test]
        public void AReturningWeaponFromTheCursorStaysWhereItLands()
        {
            var g = Throwing();
            TestWorld.Run(ThrownItems.Throw(g, Axe, 0, g.Numbers.AheadColumn, -1));
            Fly(g);
            var it = g.Here.FloorItems.Single();
            Assert.That(((it.Row, it.Col), it.Flying), Is.EqualTo((After(g, 5), false)));
            Assert.That(g.Party.Any(c => c.Items.Contains(Axe)), Is.False);
        }

        const int Knife = 0x2E;

        /// <summary>
        /// A knife (1d1 + 3, weight 20) for the party at (row 2.5, column 6.5) facing towards row + 1, the game's combat
        /// tables, and a hostile figure with 50 hit points in row <paramref name="row"/>.5 of column 6; member 2 is invisible.
        /// </summary>
        static GameState KnifeAndFigure(int row, out PlacedObject figure)
        {
            var g = New(Types(new Def(Knife, ItemClass.Thrown, weight: 20)));
            g.PartyY = TestWorld.Fx(2, 0x8000);
            g.PartyX = TestWorld.Fx(6, 0x8000);
            g.Facing = 0;
            var knife = g.ItemTypes[Knife];
            knife.DamageDice = 1;
            knife.DamageSides = 1;
            knife.DamageAdd = 3;
            g.Combat = DreamForge.Games.StrahdCombat.Tables;
            g.MonsterTypes = Enumerable.Range(0, 0x60).Select(k => new MonsterType { Radius = 0x8000, HitDice = 3, Hostile = DreamForge.Games.StrahdHooks.IsHostileType(k) }).ToArray();
            figure = TestWorld.Figure(TestWorld.Fx(row, 0x8000), TestWorld.Fx(6, 0x8000), Combat.CombatFlowTests.Blows);
            figure.Hp = 50;
            g.Here.Monsters.Add(figure);
            g.Party[2].Effects = CombatRules.EffectInvisible;
            return g;
        }

        /// <summary>
        /// A thrown knife meets a hostile figure in its way during the world step (spellpanel.c:303-308, missile_hit_monsters):
        /// the figure takes the knife's 1d1 + 3, the knife stops there. Thrown from the cursor (no thrower) the hit breaks
        /// only the party's Invisibility (DF-E14).
        /// </summary>
        [Test]
        public void AThrownItemHitsAFigureInItsWay()
        {
            var g = KnifeAndFigure(5, out var figure);
            TestWorld.Run(ThrownItems.Throw(g, Knife, 1, g.Numbers.AheadColumn, -1));
            Fly(g);
            var it = g.Here.FloorItems.Single();
            Assert.That((figure.Hp, it.Flying, g.Party[2].Effects), Is.EqualTo((46, false, 0)));
            Assert.That(it.Row, Is.LessThan(TestWorld.Fx(6, 0)), "it stopped at the figure, short of its range");
        }

        /// <summary>
        /// A figure right in front of the party is hit by the throw itself: thrown_item_launch steps the knife while it is
        /// near the party with thrown_item_step(entry, 0) (spellpanel.c:383-389), whose first step to row 3.25 meets the
        /// figure (spellpanel.c:303-308): it takes 1d1 + 3, the party's Invisibility breaks and the knife stops there,
        /// before any world step.
        /// </summary>
        [Test]
        public void TheThrowHitsAFigureRightInFrontOfTheParty()
        {
            var g = KnifeAndFigure(3, out var figure);
            TestWorld.Run(ThrownItems.Throw(g, Knife, 1, g.Numbers.AheadColumn, -1));
            var it = g.Here.FloorItems.Single();
            Assert.That((figure.Hp, it.Flying, g.Party[2].Effects, (it.Row, it.Col)), Is.EqualTo((46, false, 0, After(g, 1))));
        }

        const int Arrow = 57, SlayUndead = 88;

        /// <summary>
        /// DF-E739: Strahd's arrows have no dice of their own. An arrow does 1d6 and its enchantment, the arrow of slay undead
        /// slays an undead figure and hurts any other; in the original's style both do nothing.
        /// </summary>
        [TestCase(Arrow, 0, false, PlayStyle.Modern, 44, 49)]
        [TestCase(SlayUndead, 3, false, PlayStyle.Modern, 41, 46)]
        [TestCase(SlayUndead, 3, true, PlayStyle.Modern, 0, 0)]
        [TestCase(Arrow, 0, false, PlayStyle.Original, 50, 50)]
        [TestCase(SlayUndead, 3, true, PlayStyle.Original, 50, 50)]
        public void AnArrowWithoutDiceHurtsButInTheOriginalsStyle(int arrow, int plus, bool undead, PlayStyle style, int least, int most)
        {
            var g = KnifeAndFigure(5, out var figure);
            g.UseStyle(style);
            g.ItemTypes = Types(new Def(arrow, ItemClass.Arrow, ench: plus));
            if (undead) g.MonsterTypes[figure.Type].KindFlags |= MonsterType.Undead;
            TestWorld.Run(ThrownItems.Throw(g, arrow, 1, g.Numbers.AheadColumn, 0));
            Fly(g);
            Assert.That(figure.Hp, Is.InRange(least, most));
        }

        const string Menzo = "menzo", Prophet = "prophet";

        /// <summary>
        /// DF-E745: Menzoberranzan's bolt, stone and magical stone and Stone Prophet's bolt have no dice of their own either. Each
        /// does its game's, and its enchantment once; in the original's style they do nothing, nor does another thing without dice anywhere.
        /// </summary>
        [TestCase(Menzo, 0x17, 0, PlayStyle.Modern, 1, 6)]
        [TestCase(Menzo, 0x5c, 0, PlayStyle.Modern, 1, 4)]
        [TestCase(Menzo, 0x5d, 0, PlayStyle.Modern, 2, 5)]
        [TestCase(Menzo, 0x5d, 2, PlayStyle.Modern, 4, 7)]
        [TestCase(Menzo, 0x5e, 0, PlayStyle.Modern, 0, 0)]
        [TestCase(Menzo, 0x17, 0, PlayStyle.Original, 0, 0)]
        [TestCase(Menzo, 0x5c, 0, PlayStyle.Original, 0, 0)]
        [TestCase(Menzo, 0x5d, 0, PlayStyle.Original, 0, 0)]
        [TestCase(Prophet, 0xa, 0, PlayStyle.Modern, 1, 6)]
        [TestCase(Prophet, 0xa, 0, PlayStyle.Original, 0, 0)]
        public void MissilesWithoutDiceHurtButInTheOriginalsStyle(string game, int item, int plus, PlayStyle style, int least, int most)
        {
            var harm = new System.Collections.Generic.HashSet<int>();
            var g = KnifeAndFigure(5, out var figure);
            g.UseStyle(style);
            g.Combat = GameProfile.ForKey(game).World.Combat;
            g.ItemTypes = Types(new Def(item, item == 0x17 || item == 0xa ? ItemClass.Arrow : ItemClass.Bullet, ench: plus));
            for (int k = 0; k < 100; k++)
            {
                figure.Hp = 50;
                g.Clock.BootTicksAtZero = (uint)k * 7919;     // the random source is seeded from it at every step
                TestWorld.Run(ThrownItems.Throw(g, item, 1, g.Numbers.AheadColumn, 0));
                Fly(g);
                harm.Add(50 - figure.Hp);
            }
            Assert.That(harm, Is.EquivalentTo(Enumerable.Range(least, most - least + 1)));
        }
    }
}
