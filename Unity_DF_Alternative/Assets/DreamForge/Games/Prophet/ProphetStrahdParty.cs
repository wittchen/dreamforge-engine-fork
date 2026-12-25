// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: a party from a save of Strahd's Possession begins a new game. The saves are only read.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetStrahdParty
    {
        /// <summary>A member with one of these status bits stays behind: nobody, dead, possessed, a companion of the story, and one more state.</summary>
        const int StaysBehind = 0xc1c0;
        /// <summary>The palette the four sheets are shown in, and the line under them.</summary>
        const int SheetPalette = 9;
        [NotOriginal(NotOriginalKind.Addition, "the wording is the engine's own")]
        public const string Question = "LEFT BUTTON TAKES THEM ALONG, RIGHT BUTTON GOES BACK";

        /// <summary>What becomes of the things: runs of Strahd's item numbers, this game's number of the first, how many. A thing without a number is gone.</summary>
        [PortedFrom("prophet-code2", "0x0008ee50, 0x0003033c")]
        static readonly (int From, int To, int Count)[] ItemRuns =
        {
            (0x8, 0x77, 1), (0xa, 0x78, 1), (0xc, 0x7b, 1), (0xe, 0x7f, 1), (0x10, 0x81, 1), (0x12, 0x82, 1), (0x14, 0x84, 1), (0x16, 0x86, 1), (0x18, 0x87, 1),
            (0x1a, 0x6b, 1), (0x1b, 0x6f, 3), (0x1e, 0x73, 3), (0x21, 0x13, 18), (0x36, 0x28, 2), (0x39, 0x2b, 2), (0x3c, 0x2e, 13), (0x4b, 0x1f5, 2), (0x4d, 0x1fb, 1),
            (0x4e, 0x1fe, 2), (0x51, 0x42, 1), (0x52, 0x1d0, 1), (0x53, 0x43, 2), (0x56, 0xa4, 1), (0x57, 0xf, 1), (0x58, 0x1d1, 1), (0x59, 0xe, 1), (0x5a, 0xd, 1),
            (0x5b, 0xc, 1), (0x5d, 0x1cd, 1), (0x5f, 0x1d2, 1), (0x65, 0xb, 1), (0x66, 0x1d3, 1), (0x67, 0x10, 1), (0x68, 0x1d4, 2), (0x7e, 0x4f, 9), (0x9e, 0x1d6, 2),
            (0xa4, 0x47, 2), (0xa6, 0x26, 1), (0xa7, 0xdc, 4), (0xab, 0xe2, 2), (0xad, 0xe5, 1), (0xae, 0xe8, 2), (0xb0, 0xed, 2), (0xb2, 0xf3, 1), (0xb3, 0xec, 1),
            (0xb4, 0xf4, 3), (0xb7, 0xf8, 1), (0xb8, 0xfe, 1), (0xb9, 0xf9, 4), (0xbd, 0xff, 1), (0xbe, 0x102, 1), (0xbf, 0x104, 1), (0xc0, 0x106, 2), (0xc2, 0x109, 2),
            (0xc4, 0x10c, 2), (0xc6, 0x110, 3), (0xc9, 0x10f, 1), (0xca, 0x113, 1), (0xcb, 0x116, 1), (0xcc, 0x114, 1), (0xcd, 0x118, 1), (0xce, 0x11a, 3),
            (0xd1, 0x11e, 1), (0xd2, 0x121, 3), (0xd5, 0x120, 1), (0xd6, 0x11f, 1), (0xd7, 0x126, 2), (0xd9, 0x129, 3), (0xdc, 0x12e, 1), (0xdd, 0x12d, 1),
            (0xde, 0x12f, 1), (0xdf, 0x131, 1), (0xe0, 0x134, 1), (0xe1, 0x133, 1), (0xe2, 0x135, 1), (0xe3, 0x139, 2), (0xec, 0x1bb, 1), (0xee, 0x1bc, 1),
            (0xf0, 0x1b1, 2), (0xf2, 0x1cf, 1), (0xf3, 0x1af, 1), (0xf4, 0x190, 4), (0xf8, 0x195, 2), (0xfa, 0x198, 2), (0xfc, 0x19b, 8), (0x104, 0x1b8, 2),
            (0x106, 0x1c0, 1), (0x10a, 0x7a, 1), (0x10b, 0x1c6, 1), (0x11e, 0x13f, 1), (0x124, 0x1ce, 1), (0x125, 0x1c7, 1), (0x12d, 0x136, 1),
            (0x14a, 0x1f7, 4), (0x14e, 0x1fc, 2),
        };

        /// <summary>Places in the mage's and the priest's book, by spell level and Strahd's order of the spells.</summary>
        [PortedFrom("prophet-code2", "0x0008f390, 0x0003038c")]
        static readonly int[][] MagePlaces =
        {
            new[] { 0, 1, 2, 3, 6, 7, 9 }, new[] { 0, 1, 5, 6, 11, 4 }, new[] { 0, 1, 2, 4, 10, 5, 6, 7, 8, 11 }, new[] { 1, 3, 5, 6 }, new[] { 1, 2 }, new[] { 0, 1, 4, 5, 6, 3 },
        };
        [PortedFrom("prophet-code2", "0x0008f4d0, 0x0003038c")]
        static readonly int[][] PriestPlaces =
        {
            new[] { 0, 3, 1, 5, 7, 8, 9 }, new[] { 0, 3, 4, 5, 2, 1 }, new[] { 0, 1, 3, 4, 5 }, new[] { 1, 0, 2, 4 }, new[] { 1, 0, 2, 3 }, new[] { 1, 2 },
        };

        /// <summary>The things with charges that bring theirs along, and where their count stands in this game's charges past Strahd's.</summary>
        const int ChargedFirst = 0x1f5, ChargedLast = 0x1ff, ChargesPast = 0x15;

        /// <summary>This game's number of Strahd's item <paramref name="item"/>; -1: it is gone.</summary>
        public static int ItemOf(int item)
        {
            foreach (var (from, to, count) in ItemRuns)
                if (item >= from && item < from + count) return to + item - from;
            return -1;
        }

        /// <summary>Whether a save holds somebody who can come along.</summary>
        internal static bool AnyoneIn(SaveGame save) => save != null && save.Party.Any(ComesAlong);

        static bool ComesAlong(Character c) => c != null && (c.Status & StaysBehind) == 0;

        /// <summary>
        /// Strahd's member <paramref name="from"/> in this game's record: name, looks, class, levels, scores and hit points as they were, healed of
        /// poison and sickness, the things that this game knows at the places they had, the spells that it knows.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000304d4, 0x0003047c, 0x0003038c")]
        internal static Character Member(Character from)
        {
            const int status = 0x10, items = 0x40;
            var layout = StoneProphet.Profile.Saves;
            var record = new byte[layout.RecordSize];
            Array.Copy(from.Encode(StrahdsPossession.Profile.Saves), record, items);
            record[status] = record[status + 1] = 0;
            var c = Character.Parse(record, 0, layout);
            for (int slot = 0; slot < c.Items.Length; slot++)
            {
                c.Items[slot] = slot < from.Items.Length ? ItemOf(from.Items[slot]) : -1;
                if (c.Items[slot] != -1) c.Identified |= from.Identified & 1 << slot;
            }
            Book(from, from.MageSpells, MagePlaces, c, c.MageSpells);
            Book(from, from.PriestSpells, PriestPlaces, c, c.PriestSpells);
            return c;
        }

        static void Book(Character from, byte[] read, int[][] places, Character to, byte[] written)
        {
            for (int k = 0; k < written.Length; k++) written[k] = 0xff;
            for (int level = 0; level < places.Length; level++)
                for (int spell = 0; spell < places[level].Length; spell++)
                    written[level * to.SpellsPerLevel + places[level][spell]] = read[level * from.SpellsPerLevel + spell];
        }

        /// <summary>
        /// The players' party of <paramref name="save"/>; somebody stands in both middle places when there are two.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000301fc, 0x0003033c")]
        public static Character[] Party(SaveGame save)
        {
            var party = Array.ConvertAll(save.Party, c => ComesAlong(c) ? Member(c) : null);
            foreach (int place in new[] { 1, 2 })
            {
                if (party[place] != null) continue;
                int from = Array.FindIndex(party, c => c != null);
                if (from == 1) from = Array.FindIndex(party, 2, c => c != null);
                if (from < 0) continue;
                party[place] = party[from];
                party[from] = null;
            }
            return party;
        }

        /// <summary>
        /// The party <paramref name="party"/> (four places, null: nobody) begins the game: the state's members are they, with a mage's book, the
        /// spells their level allows, water for two days and what class and people cast without a book, but no starting spells and things.
        /// Of Strahd's <paramref name="charges"/> those of the things they carry come along.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00030130, 0x00031310")]
        [OriginalBug("DF-E467", "how strong the figures are was never reckoned for this party, so they were always the weakest", "by the party's levels, as for every other party when it comes to its first level (Thomas, 23 December 2026)", "0x00043660")]
        public static void Begin(GameState g, IReadOnlyList<Character> party, IReadOnlyList<int> charges)
        {
            for (int k = 0; k < GameState.PartySize; k++)
            {
                if (party[k] == null)
                {
                    g.Party[k].Status = Character.StatusEmpty;
                    continue;
                }
                g.Party[k] = party[k].Copy();
                foreach (int item in g.Party[k].Items)
                {
                    if (item < ChargedFirst || item > ChargedLast) continue;
                    int at = g.ItemTypes[item].Sub, from = at - ChargesPast;
                    if (at >= 0 && at < g.ItemCharges.Length && from >= 0 && charges != null && from < charges.Count) g.ItemCharges[at] = charges[from];
                }
            }
            for (int k = 0; k < GameState.PartySize; k++)
                if (party[k] != null) NewParty.Equip(g, k, ProphetTitle.RulesOf(g, true));
        }

        /// <summary>
        /// Lets the player choose the save the party comes from: the slots of <paramref name="saves"/> in this game's load
        /// screen, then the members' sheets side by side; the left button takes them (<paramref name="chosen"/> is their
        /// save), the right one goes back to the slots and from there to the title.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00030df4, 0x000309f4, 0x000304d4")]
        [NotOriginal(NotOriginalKind.Addition, "the list shows the slots of the rebuilt Strahd's Possession, where the original went through all drives for a file (owner, 22 December 2026)")]
        public static IEnumerable<Request> Choose(GameState g, ISaveStore saves, Out<SaveGame> chosen)
        {
            chosen.Value = null;
            if (g.SaveScreen == null) yield break;
            for (;;)
            {
                TitleScreen.ShowPalette(g, ProphetTitle.Layout.FilmPalette);
                var slot = new Out<int>();
                yield return Request.Call(SaveScreens.Choose(g, g.SaveScreen, saves, slot));
                if (slot.Value < 0) yield break;
                var save = Read(saves, slot.Value + 1);
                if (!AnyoneIn(save))
                {
                    g.Events.Post(GameEventKind.Beep);
                    yield return Request.Frame(1);
                    continue;
                }
                var taken = new Out<bool>();
                yield return Request.Call(Show(g, Party(save), taken));
                if (!taken.Value) continue;
                chosen.Value = save;
                yield break;
            }
        }

        static SaveGame Read(ISaveStore saves, int slot)
        {
            var bytes = saves?.ReadFile(slot, SaveGames.SaveFile);
            if (bytes == null) return null;
            try { return SaveGame.Parse(bytes, StrahdsPossession.Profile.Saves); }
            catch (InvalidDataException) { return null; }
            catch (ArgumentException) { return null; }
        }

        // The sheets of the four places; the state's party is theirs meanwhile.
        [PortedFrom("prophet-code2", "0x000304d4")]
        static IEnumerable<Request> Show(GameState g, Character[] party, Out<bool> taken)
        {
            var kept = (Character[])g.Party.Clone();
            var modes = (int[])g.SheetMode.Clone();
            yield return Request.Call(MenzoStory.FadeOut(g));
            try
            {
                for (int k = 0; k < GameState.PartySize; k++)
                {
                    g.Party[k] = party[k] ?? new Character { Status = Character.StatusEmpty };
                    g.SheetMode[k] = 1;
                }
                g.Screen.Full.Fill(IndexedCanvas.Clear);
                InventoryScreen.DrawSheets(g, g.Phrase(Question));
                g.Screen.Version++;
                TitleScreen.ShowPalette(g, SheetPalette);
                g.PaletteFadesIn++;
                yield return Request.Frame(TitleScreen.FadeTicks);
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                int pressed;
                while ((pressed = Mouse.PollButtons(g)) == 0) yield return Request.Frame(1);
                taken.Value = (pressed & Mouse.ButtonLeft) != 0;
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            }
            finally
            {
                kept.CopyTo(g.Party, 0);
                modes.CopyTo(g.SheetMode, 0);
            }
            yield return Request.Call(MenzoStory.FadeOut(g));
            g.Screen.Full.Fill(IndexedCanvas.Clear);
            g.Screen.Version++;
        }
    }
}
