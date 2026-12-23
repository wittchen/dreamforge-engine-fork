// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's nine companions: how they join, what they say, how they leave. They are known by their templates'
// numbers. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetCompanions
    {
        /// <summary>The quest flags of companion n: n while it is with the party, these plus n once it left dead or was sent away.</summary>
        const int DiedFlags = 0xa, LeftFlags = 0x14;

        /// <summary>The companions with rules of their own, by their templates' numbers.</summary>
        internal const int Companion0 = 0, Companion7 = 7, Companion8 = 8;

        /// <summary>What each says as it is sent away, line and voice, and the figure type it is in the world.</summary>
        [PortedFrom("prophet-code2", "0x00085bb4, 0x00085bfc")]
        static readonly (int Line, int Voice, int Figure)[] Table =
        {
            (0x1a6, 0x57, 0x32), (0x1c5, 0x65, 0x33), (0x20e, 0x8f, 0x37), (0x2b5, 0xd2, 0x3c), (0x2cd, 0xe0, 0x3d), (0x2eb, 0xef, 0x3e), (0x362, 0x124, 0x46), (0x375, 0x12d, 0x47), (-1, 0, 0x50),
        };

        /// <summary>The slot of companion <paramref name="template"/> while it is in the party and not dead, else -1.</summary>
        [PortedFrom("prophet-code2", "0x0002c7a8")]
        public static int Find(GameState g, int template) => Array.FindIndex(g.Party, c => Is(g, c, template) && (c.Status & Companions.Dead) == 0);

        static bool Is(GameState g, Character c, int template) =>
            c != null && (c.Status & Companions.Guest) != 0 && template >= 0 && template < g.NpcTemplates.Length && g.NpcTemplates[template] != null && c.Name == g.NpcTemplates[template].Name;

        /// <summary>
        /// Companion <paramref name="n"/> says string <paramref name="line"/> with voice <paramref name="voice"/>, when it is
        /// there and has not said it yet (<paramref name="once"/>: the number of its flag, -1: it may come again); only what was said counts as said.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00038e98")]
        public static IEnumerable<Request> Says(GameState g, int n, int line, int voice, int once)
        {
            int slot = Find(g, n);
            if (slot < 0 || once != ProphetEvents.Again && g.TestQuestFlag(ProphetEvents.SaidFlags + once) != 0) yield break;
            yield return Request.Call(PartySay.Say(g, slot, line, voice));
            if (once != ProphetEvents.Again) g.SetQuestFlag(ProphetEvents.SaidFlags + once);
        }

        // ------------------------------------------------------------------ joining

        const int WaterAtFirst = 0x18, Status10 = 0x10, PlainArmour = 0x8b, JoinedFlag = 0x24;

        /// <summary>
        /// Companion <paramref name="n"/> has joined in slot <paramref name="slot"/>: water for a day, for those who drink, something to wear,
        /// no more memorised than its levels allow, and what its class and people cast without a book.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0002c6a4, 0x00031310")]
        public static void Joined(GameState g, int slot, int n)
        {
            var c = g.Party[slot];
            c.Water = n == 5 || n == 6 ? 0 : WaterAtFirst;
            if (n == Companion0) c.Status |= Status10;
            if (c.Items[PartyInventory.SlotBody] == -1 && n != 4 && n != 6) c.Items[PartyInventory.SlotBody] = PlainArmour;
            if (n == 1) g.SetQuestFlag(JoinedFlag);
            for (int k = 0; k < Character.Classes; k++)
            {
                if (c.ClassIds[k] == ItemRules.ClassMage) SpellBooks.FitMageSlots(g, slot, c.Levels[k]);
                if (c.ClassIds[k] == ItemRules.ClassCleric) SpellBooks.FitPriestSlots(g, slot, c.Levels[k]);
            }
            ProphetSpells.GiveInborn(g, c);
            g.OpenContainers[slot] = OpenContainer.Closed;
        }

        // ------------------------------------------------------------------ leaving

        /// <summary>Whether the companion in slot <paramref name="slot"/> does not go when the player sends it away.</summary>
        [PortedFrom("prophet-code2", "0x0002ca70")]
        public static bool Refuses(GameState g, int slot) => slot >= 0 && slot == Find(g, Companion7);

        /// <summary>The player sends the one in slot <paramref name="slot"/> away: companion 7 has a line of its own, and the choice goes on.</summary>
        [PortedFrom("prophet-code2", "0x0002ca70")]
        public static IEnumerable<Request> Asked(GameState g, int slot, Out<int> stays)
        {
            if (!Refuses(g, slot)) yield break;
            stays.Value = 1;
            yield return Request.Call(Says(g, Companion7, Table[Companion7].Line, Table[Companion7].Voice, 0x2d));
        }

        /// <summary>The companion in slot <paramref name="slot"/> is sent away: a living one says farewell, and the story hears of it.</summary>
        [PortedFrom("prophet-code2", "0x0002c804, 0x0002ca70")]
        [OriginalBug("DF-E520", "after a farewell outside one region companion 8's own flag stayed on, so it could not be met again",
                     "the flag goes and its state goes back to its template, as with the others (owner, 22 December 2026)", "0x0002ca70, 0x0002c914")]
        public static IEnumerable<Request> Farewell(GameState g, ProphetHooks hooks, int slot)
        {
            const int otherLineFlag = 0x38, noLineFlag = 0x2b;
            int n = 0;
            for (; n < Table.Length && !Is(g, g.Party[slot], n); n++) { }
            if (n == Table.Length) yield break;
            bool dead = (g.Party[slot].Status & Companions.Dead) != 0;
            if (n == Companion8 && !dead)
            {
                yield return Request.Call(Companion8Leaves(g, hooks));
                yield break;
            }
            if (!dead && !(n == 5 && g.TestQuestFlag(noLineFlag) != 0))
            {
                int other = n == 2 && g.TestQuestFlag(otherLineFlag) != 0 ? 1 : 0;
                yield return Request.Call(PartySay.Say(g, slot, Table[n].Line + other, Table[n].Voice + other));
            }
            g.ClearQuestFlag(n);
            g.SetQuestFlag(LeftFlags + n);
            if (dead) g.SetQuestFlag(DiedFlags + n);
        }

        // Companion 8's rule: one line and flags on level 0x28 and in one part of the desert, others elsewhere.
        [PortedFrom("prophet-code2", "0x0002ca70, 0x0002ca20")]
        static IEnumerable<Request> Companion8Leaves(GameState g, ProphetHooks hooks)
        {
            const int flag3F = 0x3f, flag3E = 0x3e, flag30 = 0x30, flag2F = 0x2f;
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (g.Level == 0x28 || g.Level == ProphetDesert.Level && col >= 0x8c && col <= 0xb6 && row >= 0x3d && row <= 0x84)
            {
                foreach (int flag in new[] { flag3F, flag3E, flag30 }) g.ClearQuestFlag(flag);
                g.SetQuestFlag(flag2F);
                yield return Request.Call(Says(g, Companion8, 0x42d, 0x17b, 0x2e));
                g.SetQuestFlag(LeftFlags + Companion8);
                ProphetStory.Deed(g, hooks, 0);
            }
            else
            {
                g.SetQuestFlag(flag3E);
                g.SetQuestFlag(flag3F);
                yield return Request.Call(Says(g, Companion8, 0x42c, 0x17a, 0x2f));
            }
            g.ClearQuestFlag(Companion8);
        }

        /// <summary>
        /// Companion <paramref name="n"/>, if it lives, leaves by itself, without a word: its magic ends, all it carries falls
        /// at the party, and its figures in this level are there again at once.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0002d4c4, 0x0002c9a8")]
        public static IEnumerable<Request> Leaves(GameState g, int n)
        {
            int slot = Find(g, n);
            if (slot < 0) yield break;
            MemberEffects.DispelMagic(g, slot);
            PartyInventory.DropPack(g, slot, ProphetItems.SpellBook);
            g.ClearQuestFlag(n);
            SpellPanels.CloseFor(g, slot);
            HandUse.SelectNextHand(g);
            g.Party[slot].Status = ItemRules.StatusGone;
            foreach (var m in g.Here?.Monsters ?? new List<PlacedObject>()) if (m.Type == Table[n].Figure) m.Absent = false;
            g.FiguresChanged++;
            yield return Request.Call(CombatFlow.CheckAllDown(g));
        }
    }
}
