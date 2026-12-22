// SPDX-License-Identifier: GPL-3.0-only
// The items that are switched on and off by hand and burn down while they are on (ItemTables.Switched). What they do for
// the party is asked of what it carries, not counted: only the time burnt is kept (GameState.SwitchedBurn).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class SwitchedItems
    {
        /// <summary>
        /// The item in hand <paramref name="hand"/> of member <paramref name="member"/> (-1: the one on the cursor) is switched
        /// on or off: it changes its number. False when it is no switched item.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0003b5f8, 0x00030f3c")]
        public static bool Switch(GameState g, int member, int hand)
        {
            int item = HandUse.ItemIn(g, member, hand);
            foreach (var s in g.Items.Switched)
                if (item == s.Off || item == s.On)
                {
                    HandUse.BecomesItem(g, member, hand, item == s.Off ? s.On : s.Off);
                    return true;
                }
            return false;
        }

        /// <summary>
        /// Half an hour has passed (<see cref="IStoryHooks.HalfHourPassed"/>): every kind the party carries switched on has
        /// burnt half an hour more; after <see cref="ItemTables.SwitchedLasts"/> the burning one is used up and the time starts anew.
        /// Switched off, an item keeps the time it has burnt.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00030fc4, 0x000364c0")]
        [OriginalBug("DF-E281", "switching on one of the lights set a bit past the byte that says what burns, so that light never burnt down",
                     "it lasts as long as the others (owner, 22 December 2026)", "0x0003b5f8")]
        [OriginalBug("DF-E282", "the time burnt was not set back when an item was used up, and a spare one that was off went with it; a second one switched on burnt for good",
                     "only the burning one is used up, and the next has its whole time (owner, 22 December 2026)", "0x00030fc4")]
        public static void HalfHour(GameState g)
        {
            var switched = g.Items.Switched;
            for (int n = 0; n < switched.Length; n++)
            {
                if (!PartyInventory.HasItem(g, switched[n].On) || ++g.SwitchedBurn[n] < g.Items.SwitchedLasts) continue;
                PartyInventory.RemoveItem(g, switched[n].On);
                g.SwitchedBurn[n] = 0;
            }
        }

        /// <summary>Whether a member not gone, or the cursor, carries an item of <paramref name="group"/> that is on, also in a container.</summary>
        [OriginalBug("DF-E284", "what is on was counted as it was switched, dropped and used up, and some ways were missed, so an effect stayed or went for good",
                     "asked of what the party carries, as the lights (DF-E202; session, 22 December 2026)", "0x0003b5f8, 0x00030f3c, 0x000364c0")]
        public static bool GroupOn(GameState g, SwitchGroup group)
        {
            foreach (var s in g.Items.Switched)
                if (s.Group == group && PartyInventory.HasItem(g, s.On)) return true;
            return false;
        }
    }
}
