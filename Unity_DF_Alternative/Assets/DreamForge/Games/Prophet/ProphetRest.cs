// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its rest, the spell book screens and what the hours of a rest bring.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetRest
    {
        /// <summary>The rest's part of the tables.</summary>
        [PortedFrom("prophet-code2", "0x000154dc, 0x00014cf0, 0x00014dac, 0x00016360, 0x00082eac")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages is the engine's own")]
        [NotOriginal(NotOriginalKind.Addition, "a frame per rest step and a short stand for each spell relearned, as Thomas chose for Strahd's Possession on 18.12.2026")]
        internal static void Fill(SpellTables t)
        {
            var menzo = MenzoSpells.Tables;
            t.RestRefused = menzo.RestRefused;
            t.RestHealPrompt = menzo.RestHealPrompt;
            t.RestPoisoned = menzo.RestPoisoned;
            t.RestDiseased = menzo.RestDiseased;
            t.RestLearned = menzo.RestLearned;
            t.RestHours = menzo.RestHours;
            t.RestMinutes = menzo.RestMinutes;
            t.RestStepTicks = ProphetMainLoop.FrameTicks;
            t.RestLearnedTicks = 0x12;
            t.RestNearCells = 2;
            t.RestRaySteps = 0x80;
            t.RestFears = (g, m) => (m.Flags & ProphetFigures.RisesBit) != 0 || !m.Absent && ProphetFigures.Hostile(g, m);
            t.RestHour = (g, before) => ((ProphetHooks)g.Story).RestHour(before);
            t.RestCountsDead = (g, member) => ((ProphetHooks)g.Story).Recovers(member);
            t.RestHealingItem = ProphetHooks.HealingItem;

            t.WaterSpell = 0x92;
            t.WaterItem = ProphetItems.Water;
            t.RestWater = g =>
            {
                if (!Array.Exists(g.Party, c => Thirsts(c) && c.Water == 0)) return false;
                CreateWater(g);
                return true;
            };
            t.RestNoWaterPrayed = "No priest has prayed for water. Rest all the same?";
            t.RestWaterGone = "There is nothing left to drink. Rest on?";

            t.Book = new SpellBookLayout
            {
                PriestPicture = 0x30, MagePicture = 0x32, Buttons = 0x4a, MageButtons = 0x4a, PriestPalette = 0, MagePalette = 1,
                ListRows = menzo.Book.ListRows, ListCols = menzo.Book.ListCols, ClickEnd = 0x2d + 13 * 0xc,
                TabRow = 2, TabNameFrom = 0, Dimmed = false,
                Done = menzo.Book.Done, LevelFormat = menzo.Book.LevelFormat, MaxFormat = menzo.Book.MaxFormat,
                TextColours = new[] { (0x0f, 0xec) }, PointerColours = new[] { (0x0f, 0xec) },
            };
        }

        internal static bool Thirsts(Character c) => c != null && c.Status < CombatRules.StatusDead && ProphetItems.Drinks(c);

        /// <summary>Water for two days for every living member who drinks: the priests' spell as a rest casts it.</summary>
        [PortedFrom("prophet-code2", "0x0001d48c")]
        internal static void CreateWater(GameState g)
        {
            foreach (var c in g.Party) if (Thirsts(c)) c.Water = ProphetItems.HoursOfWater;
        }

        /// <summary>
        /// Where the game itself forbids to rest (<paramref name="refused"/> gets 1): in the air, in foul air, in the desert's edge and
        /// while the hours of the end are counted. An enemy near comes before all that and is left to <see cref="Rest.Party"/>.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000154dc")]
        [OriginalBug("DF-E660", "each minute of a rest moves the clock on an hour, so resting while the hours of the end were counted went past the one at which they end, and no end ever came",
                     "Thomas, 23.12.2026: no rest then, only a line", "0x0003c668")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the two lines is the engine's own")]
        public static IEnumerable<Request> Refuses(GameState g, Out<int> refused)
        {
            const int foulAir = 0x63, edge = 4;
            var hooks = (ProphetHooks)g.Story;
            if (Rest.Blocked(g)) yield break;
            refused.Value = 1;
            if (g.PartyHeight != MenzoHeight.Floor) Say(g, g.Phrase("Nobody can rest in the air."));
            else if (ProphetCells.IsHazard(g, g.PartyX >> 16, g.PartyY >> 16)) g.PendingStoryEvent = foulAir;
            else if (hooks.OnEdge) g.PendingStoryEvent = edge;
            else if (hooks.EndHasBegun) Say(g, g.Phrase("There is no time to rest now."));
            else refused.Value = 0;
        }

        static void Say(GameState g, string line)
        {
            g.PostMessage(line);
            MessageLine.Draw(g);
        }
    }
}
