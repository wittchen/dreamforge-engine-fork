// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the colours the party sees the level in. The address is the original program's (menzo-code2).
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoSight
    {
        /// <summary>The first set of COLORS for a party that sees in the dark, one per wall set: as the common one, but its darkest colours are deep red, not black.</summary>
        const int DarkSets = 0x1a;
        /// <summary>The items whose carrier needs no eyes for the dark; on the pointer one counts for everybody. Candles are not among them: they only make the view brighter (SkyClock).</summary>
        static readonly int[] SightItems = { 0x0f, 0x0a, 0x11, 0xa5 };
        /// <summary>The status of a member turned into another shape; the mark and the race of the companion, a ranger, who needs none of them.</summary>
        const int StatusOtherShape = 0x20, CompanionRace = 8;
        public const int StatusCompanion = 0x80;
        /// <summary>The one race that does not see in the dark.</summary>
        const int RaceHuman = 0;

        /// <summary>
        /// The set of COLORS the current level is shown in: its wall set's, counted from <see cref="WorldNumbers.WallSetPalette"/>;
        /// while a member carries none of the items and one of the party sees in the dark, its wall set's among those with the deep red.
        /// Asked anew every frame.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000304dc")]
        [OriginalBug("DF-E291", "an empty slot, a dead member and one in another shape counted as one who sees in the dark, by the race left in the record",
                     "only living members count (owner, 22 December 2026), and only in their own shape, as in the question for the items (session, 22 December 2026)", "0x000304dc")]
        [OriginalBug("DF-E295", "the colours were chosen anew only on eleven occasions, so an item put down or taken up changed them late",
                     "they follow what is carried (session, confirmed by the owner, 22 December 2026)", "0x000304dc")]
        public static int Set(GameState g)
        {
            bool lacksItem = false, seesInTheDark = false;
            foreach (var c in g.Party)
            {
                if (c == null || c.Status >= CombatRules.StatusDead || (c.Status & StatusOtherShape) != 0) continue;
                seesInTheDark |= c.Race != RaceHuman;
                lacksItem |= !((c.Status & StatusCompanion) != 0 && c.Race == CompanionRace && c.ClassIds[0] == ItemRules.ClassRanger) && !HasSightItem(g, c);
            }
            return g.Here.Data.Header.WallSet + (lacksItem && seesInTheDark ? DarkSets : g.Numbers.WallSetPalette);
        }

        // Whether the member carries one of the items, also in a container, or the pointer holds one.
        [PortedFrom("menzo-code2", "0x000215c0")]
        static bool HasSightItem(GameState g, Character c)
        {
            foreach (int wanted in SightItems)
            {
                if (g.HeldItem != -1 && Containers.Holds(g, g.HeldItem, wanted)) return true;
                foreach (int item in c.Items) if (item != -1 && Containers.Holds(g, item, wanted)) return true;
            }
            return false;
        }
    }
}
