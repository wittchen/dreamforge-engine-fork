// SPDX-License-Identifier: GPL-3.0-only
// The members' hands while playing (revenloft-re src/game/combat/combat.c, src/game/world/interact.c,
// src/game/items/use.c): which hand is active, the hand buttons' clicks and what using the item in a hand does.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class HandUse
    {
        /// <summary>A member at or above this status cannot use a hand (MEMBER_STATE_2000).</summary>
        public const int StatusNoAction = 0x2000;

        /// <summary>
        /// The active hand (0 to 7, member * 2 + hand) steps on, wrapping, to the next hand of a member below
        /// <see cref="StatusNoAction"/> whose hand is usable and empty or holds a weapon or a throwable item; it stays
        /// when no other hand qualifies.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "party_select_next_hand")]
        [NotOriginal(NotOriginalKind.Placeholder, "the two portraits marked for redrawing (portrait_dirty) are the presentation's: it draws the party strip every frame")]
        public static void SelectNextHand(GameState g)
        {
            int start = g.ActiveHand;
            do
            {
                g.ActiveHand = (g.ActiveHand + 1) & 7;
                int member = g.ActiveHand / 2, side = g.ActiveHand % 2;
                var c = g.Party[member];
                if (c == null || c.Status >= StatusNoAction || !HandRules.Usable(g, member, side)) continue;
                int item = c.Items[PartyInventory.SlotHand0 + side];
                if (item == -1 || ItemRules.IsWeapon(g, item) || ItemRules.IsThrowable(g, item)) break;
            } while (g.ActiveHand != start);
        }
    }
}
