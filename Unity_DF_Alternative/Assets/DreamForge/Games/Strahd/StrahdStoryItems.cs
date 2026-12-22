// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's story items used from the hand (revenloft-re src/game/items/use.c) and the seed puzzle
// (src/game/world/interact.c). Films play through StrahdStory.PlayScene; conversations run (StrahdStory.Conversation).
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdStoryItems
    {
        /// <summary>
        /// The rod of rebirth: the first fixture of type 0x9b on a cell in sight leaves the level's fixtures; quest flag
        /// 0x30; the figures of type 0x2c and 0x2a come into the level, those of type 0x29 leave it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_use_rod_of_rebirth")]
        public static IEnumerable<Request> RodOfRebirth(GameState g)
        {
            var fixtures = g.Here.Fixtures;
            for (int i = 0; i < fixtures.Count; i++)
            {
                if (fixtures[i].Type != 0x9b || !InSight(g, fixtures[i].Cell)) continue;
                fixtures.RemoveAt(i);
                g.SetQuestFlag(0x30);
                foreach (var m in g.Here.Monsters)
                {
                    if (m.Type == 0x2c) m.Absent = false;
                    if (m.Type == 0x29) m.Absent = true;
                    if (m.Type == 0x2a) m.Absent = false;
                }
                g.FiguresChanged++;
                yield break;
            }
        }

        /// <summary>
        /// The tome of evil: before quest flag 0x2c, with all four pieces' quest flags 0 to 3 set and a figure of type 0x39
        /// on a cell in sight, quest flag 0x2c, conversation 0x17, the figures of type 0x29 and 0x39 leave the level and
        /// those of type 0x2a and 0x3a come in. Otherwise the tome is read as a document (picture 5, the map, caption 4);
        /// with the four flags but no such figure story event 0x19 too.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_use_tome_of_evil")]
        [OriginalBug("B086", "quest flag 2 was tested twice and flag 3 never, so three of the four pieces were enough",
                     "flags 0 to 3 are all needed (Thomas: all four pieces)", "src/game/items/use.c:599")]
        public static IEnumerable<Request> TomeOfEvil(GameState g)
        {
            bool done = false;
            if (g.TestQuestFlag(0x2c) == 0 && g.TestQuestFlag(0) == 1 && g.TestQuestFlag(1) == 1 && g.TestQuestFlag(2) == 1 && g.TestQuestFlag(3) == 1)
            {
                var monsters = g.Here.Monsters;
                for (int k = 0; k < monsters.Count; k++)
                {
                    if (monsters[k].Type != 0x39 || !InSight(g, monsters[k].Cell)) continue;
                    g.SetQuestFlag(0x2c);
                    yield return Request.Call(StrahdStory.Conversation(g, 0x17));
                    foreach (var n in g.Here.Monsters)
                    {
                        if (n.Type == 0x29) n.Absent = true;
                        if (n.Type == 0x2a) n.Absent = false;
                        if (n.Type == 0x39) n.Absent = true;
                        if (n.Type == 0x3a) n.Absent = false;
                    }
                    g.FiguresChanged++;
                    done = true;
                    break;
                }
                if (!done) g.PendingStoryEvent = 0x19;
            }
            if (!done) yield return Request.Call(DocumentPage.Show(g, 5, 4, 0x40, 0x37, 0xf));
        }

        /// <summary>
        /// One of the three special scrolls (its quest flag <paramref name="scrollFlag"/>, 0x32 to 0x34) in hand
        /// <paramref name="hand"/> of member <paramref name="member"/>: until quest flag 0x27, for each figure of type 0x37
        /// on a cell in sight while quest flag 0x43 is set, the scroll's flag and the hand emptied; with all three flags
        /// quest flag 0x27, conversation 0x15 and the figures of type 0x37 leave the level. No such figure: story event 0x15.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_use_special_scroll")]
        public static IEnumerable<Request> SpecialScroll(GameState g, int scrollFlag, int member, int hand)
        {
            if (g.TestQuestFlag(0x27) == 1) yield break;
            bool found = false, all = false;
            foreach (var m in g.Here.Monsters)
            {
                if (m.Type != 0x37 || !InSight(g, m.Cell) || g.TestQuestFlag(0x43) != 1) continue;
                g.SetQuestFlag(scrollFlag);
                HandUse.ClearHand(g, member, hand);
                found = true;
                if (g.TestQuestFlag(0x32) == 1 && g.TestQuestFlag(0x33) == 1 && g.TestQuestFlag(0x34) == 1)
                {
                    all = true;
                    break;
                }
            }
            if (all)
            {
                g.SetQuestFlag(0x27);
                yield return Request.Call(StrahdStory.Conversation(g, 0x15));
                foreach (var m in g.Here.Monsters)
                    if (m.Type == 0x37) m.Absent = true;
                g.FiguresChanged++;
            }
            else if (!found) g.PendingStoryEvent = 0x15;
        }

        /// <summary>
        /// The golden dust in hand <paramref name="hand"/> of member <paramref name="member"/>: a figure of type 0x3b on a
        /// cell in sight before quest flag 0x35 gets conversation 0x19 and the flag, one of type 0x3c before 0x36
        /// conversation 0x1a and that flag; each empties the hand.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_use_golden_dust")]
        public static IEnumerable<Request> GoldenDust(GameState g, int member, int hand)
        {
            var monsters = g.Here.Monsters;
            for (int k = 0; k < monsters.Count; k++)
            {
                var m = monsters[k];
                if (m.Type == 0x3b && g.TestQuestFlag(0x35) == 0)
                {
                    if (!InSight(g, m.Cell)) continue;
                    yield return Request.Call(StrahdStory.Conversation(g, 0x19));
                    g.SetQuestFlag(0x35);
                    HandUse.ClearHand(g, member, hand);
                }
                else if (m.Type == 0x3c && g.TestQuestFlag(0x36) == 0)
                {
                    if (!InSight(g, m.Cell)) continue;
                    yield return Request.Call(StrahdStory.Conversation(g, 0x1a));
                    g.SetQuestFlag(0x36);
                    HandUse.ClearHand(g, member, hand);
                }
            }
        }

        /// <summary>
        /// Digging with the pick: on level 0xb at cell column 2 to 4, row 0x77 to 0x79, before quest flag 0x40, item 0x71
        /// comes out of the ground at the party's place; quest flag 0x40, and 0xbb: the remark on that ground (59) counts as said.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "story_dig_with_pick")]
        [OriginalBug("DF-E157", "digging marked remark 29 as said (quest flag 0x9d) instead of 59, the one on the ground dug up (PUBLISHABLE_FINDINGS.md F-51): the party could still remark on the " +
                                "ground afterwards, and remark 29 of the same level was lost when the digging came first",
                     "remark 59's flag (0xbb) is set (Thomas, 21.12.2026: \"Beheben\")", "src/game/items/use.c:714")]
        public static IEnumerable<Request> DigWithPick(GameState g)
        {
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (g.TestQuestFlag(0x40) != 0 || g.Level != 0xb || col < 2 || col > 4 || row < 0x77 || row > 0x79) yield break;
            yield return Request.Call(FloorItems.DropChecked(g, 0x80, 0x71, 0, g.PartyX, g.PartyY, true, false));
            g.SetQuestFlag(0x40);
            g.SetQuestFlag(0x80 + 59);      // DF-E157
        }

        /// <summary>The level of the seed puzzle; the quest flag it sets when solved; the cells (column, row) its four markers must lie on.</summary>
        public const int SeedPuzzleLevel = 16, SeedPuzzleSolved = 0x44;
        static readonly int[] SeedGoals = { 13, 19, 11, 21, 13, 23, 15, 21 };

        /// <summary>
        /// The seed puzzle of level 16, until it is solved: when a marker (item <see cref="StrahdHooks.PuzzleMarker"/>) lies
        /// on each of the four goal cells, quest flag 0x44, film 8 and item 0x73 for the party.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "story_check_seed_puzzle")]
        public static IEnumerable<Request> CheckSeedPuzzle(GameState g)
        {
            if (g.Level != SeedPuzzleLevel || g.TestQuestFlag(SeedPuzzleSolved) != 0) yield break;
            var covered = new bool[4];
            foreach (var item in g.Here.FloorItems)
            {
                if (item.Type != StrahdHooks.PuzzleMarker) continue;
                for (int k = 0; k < 4; k++)
                    if (item.Col >> 16 == SeedGoals[k * 2] && item.Row >> 16 == SeedGoals[k * 2 + 1])
                    {
                        covered[k] = true;
                        break;
                    }
            }
            if (!(covered[0] && covered[1] && covered[2] && covered[3])) yield break;
            g.SetQuestFlag(SeedPuzzleSolved);
            yield return Request.Call(StrahdStory.PlayScene(g, 8));
            StrahdParty.GiveItem(g, 0x73);
        }

        // Whether map cell number cell (row times the map's width plus column) is in sight (CELL_IN_VIEW).
        static bool InSight(GameState g, int cell)
        {
            int width = g.Here.Data.Width;
            return width > 0 && g.Here.InSight(cell % width, cell / width);
        }
    }
}
