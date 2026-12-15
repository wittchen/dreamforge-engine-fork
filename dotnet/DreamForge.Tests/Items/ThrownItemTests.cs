// SPDX-License-Identifier: GPL-3.0-only
// Thrown items (revenloft-re src/game/ui/spellpanel.c thrown_item_throw, thrown_item_launch, thrown_item_step and the
// floor loop of world_step) in the open 12 x 12 test level; the expected values are worked out from the original's code.
using System.Linq;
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

        /// <summary>World steps until nothing flies (at most 100).</summary>
        static void Fly(GameState g)
        {
            for (int k = 0; k < 100 && g.Here.FloorItems.Any(i => i.Flying); k++) WorldStep.Step(g);
        }

        /// <summary>Where an item thrown along the facing is after <paramref name="steps"/> steps (row, column).</summary>
        static (int, int) After(GameState g, int steps)
        {
            PartyMotion.StepVector(g, ThrownItems.StepDistance, g.Facing, out int colStep, out int rowStep);
            return (g.PartyY + steps * rowStep, g.PartyX + steps * colStep);
        }

        [Test]
        public void AThrownItemFliesItsRangeAndLands()
        {
            var g = Throwing();
            ThrownItems.Throw(g, Stone, 1, ThrownItems.StraightAhead, -1);
            Fly(g);
            var it = g.Here.FloorItems.Single();
            Assert.That(((it.Row, it.Col), it.Flying, it.Identified), Is.EqualTo((After(g, 5), false, true)));
        }

        /// <summary>The wall in row 5: at 4.75 the item touches it and flies on (its own cell is open); at 5.5 it is in the wall and goes back a step.</summary>
        [Test]
        public void AWallStopsAThrownItemInFrontOfIt()
        {
            var g = Throwing();
            g.Here.Data.SetWordAt(5 * TestWorld.W + 6, 1);
            ThrownItems.Throw(g, Stone, 0, ThrownItems.StraightAhead, -1);
            Fly(g);
            var it = g.Here.FloorItems.Single();
            Assert.That((it.Row, it.Col), Is.EqualTo(After(g, 3)));
        }

        /// <summary>Member 0 throws the returning axe: it flies out (range (5 * 16 + 9) / 18 = 4), turns round, comes back and goes to the empty main hand, still identified.</summary>
        [Test]
        public void AReturningWeaponComesBackToTheThrowersHand()
        {
            var g = Throwing();
            ThrownItems.Throw(g, Axe, 1, ThrownItems.StraightAhead, 0);
            Fly(g);
            Assert.That(g.Here.FloorItems, Is.Empty);
            Assert.That((g.Party[0].Items[PartyInventory.SlotHand0], PartyInventory.SlotIdentified(g, 0, PartyInventory.SlotHand0)), Is.EqualTo((Axe, 1)));
        }

        /// <summary>B1102: the returning axe thrown from the cursor has no thrower; it flies like any item and stays where it lands.</summary>
        [Test]
        public void AReturningWeaponFromTheCursorStaysWhereItLands()
        {
            var g = Throwing();
            ThrownItems.Throw(g, Axe, 0, ThrownItems.StraightAhead, -1);
            Fly(g);
            var it = g.Here.FloorItems.Single();
            Assert.That(((it.Row, it.Col), it.Flying), Is.EqualTo((After(g, 5), false)));
            Assert.That(g.Party.Any(c => c.Items.Contains(Axe)), Is.False);
        }
    }
}
