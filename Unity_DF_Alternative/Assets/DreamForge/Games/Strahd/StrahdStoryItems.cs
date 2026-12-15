// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's story items used from the hand (revenloft-re src/game/items/use.c) and the seed puzzle
// (src/game/world/interact.c). Conversations and films stand as placards until they are ported.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdStoryItems
    {
        /// <summary>The rod of rebirth.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_use_rod_of_rebirth")]
        [NotOriginal(NotOriginalKind.Placeholder, "the story items are not ported yet: nothing happens")]
        public static IEnumerable<Request> RodOfRebirth(GameState g) { yield break; }

        /// <summary>The tome of evil.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_use_tome_of_evil")]
        [NotOriginal(NotOriginalKind.Placeholder, "the story items are not ported yet: nothing happens")]
        public static IEnumerable<Request> TomeOfEvil(GameState g) { yield break; }

        /// <summary>One of the three special scrolls (<paramref name="scrollFlag"/>) in hand <paramref name="hand"/> of member <paramref name="member"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_use_special_scroll")]
        [NotOriginal(NotOriginalKind.Placeholder, "the story items are not ported yet: nothing happens")]
        public static IEnumerable<Request> SpecialScroll(GameState g, int scrollFlag, int member, int hand) { yield break; }

        /// <summary>The golden dust in hand <paramref name="hand"/> of member <paramref name="member"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_use_golden_dust")]
        [NotOriginal(NotOriginalKind.Placeholder, "the story items are not ported yet: nothing happens")]
        public static IEnumerable<Request> GoldenDust(GameState g, int member, int hand) { yield break; }

        /// <summary>Digging with the pick.</summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_dig_with_pick")]
        [NotOriginal(NotOriginalKind.Placeholder, "the story items are not ported yet: nothing happens")]
        public static IEnumerable<Request> DigWithPick(GameState g) { yield break; }

        /// <summary>The seed puzzle of level 16.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "story_check_seed_puzzle")]
        [NotOriginal(NotOriginalKind.Placeholder, "the seed puzzle is not ported yet: nothing is checked")]
        public static IEnumerable<Request> CheckSeedPuzzle(GameState g) { yield break; }
    }
}
