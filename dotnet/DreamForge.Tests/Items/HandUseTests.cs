// SPDX-License-Identifier: GPL-3.0-only
// The members' hands while playing (revenloft-re src/game/combat/combat.c, src/game/world/interact.c,
// src/game/items/use.c) on items made here; the expected values are worked out from the original's code in each test.
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.Items.ItemWorld;

namespace DreamForge.Tests.Items
{
    public class HandUseTests
    {
        const int LongSword = 0x25, Potion = 0x3F;

        static GameState Party() => New(Types(new Def(LongSword, ItemClass.Edged, weight: 8), new Def(Potion, 0x10)));

        /// <summary>
        /// party_select_next_hand: from member 0's second hand (1) it skips member 1 (status 0x2000) and member 2's first
        /// hand (a potion: no weapon, nothing to throw) and stops at member 2's second, empty hand (5).
        /// </summary>
        [Test]
        public void TheNextHandSkipsMembersWhoCannotActAndHandsWithoutAWeapon()
        {
            var g = Party();
            g.Party[1].Status = HandUse.StatusNoAction;
            g.Party[2].Items[PartyInventory.SlotHand0] = Potion;
            g.ActiveHand = 1;
            HandUse.SelectNextHand(g);
            Assert.That(g.ActiveHand, Is.EqualTo(5));
        }

        /// <summary>When no other hand qualifies the active hand stays.</summary>
        [Test]
        public void TheActiveHandStaysWhenNoOtherQualifies()
        {
            var g = Party();
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m].Status = HandUse.StatusNoAction;
            g.ActiveHand = 6;
            HandUse.SelectNextHand(g);
            Assert.That(g.ActiveHand, Is.EqualTo(6));
        }
    }
}
