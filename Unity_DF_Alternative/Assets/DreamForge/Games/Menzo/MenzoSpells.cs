// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the spells' numbers; so far what scribing a scroll in the inventory reads.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoSpells
    {
        /// <summary>The scrolls of each spell level, how many spells of a level an intelligence allows, and the messages.</summary>
        [PortedFrom("menzo-code2", "0x00023b34")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages is the engine's own")]
        [NotOriginal(NotOriginalKind.Placeholder, "the slots, the books' tables and the spells themselves come with the spells")]
        public static SpellTables Tables => new SpellTables
        {
            MageScrollFirst = 0xe1, MageScrollLast = 0x116, NameBase = 0x45, ScribeMessageTicks = 0x36,
            ScrollRanges = new[] { new[] { 0xec, 0xe1 }, new[] { 0xf6, 0xed }, new[] { 0x102, 0xf7 }, new[] { 0x10a, 0x103 }, new[] { 0x10f, 0x10b }, new[] { 0x116, 0x110 } },
            RepeatedScroll = 0xe6,
            MageMaxSpellsByInt = new byte[] { 9, 6, 6, 6, 6, 6, 6, 6, 6, 6, 7, 7, 7, 9, 9, 11, 11, 14, 18, 18, 18 },
            NotUnderstood = "This spell is beyond the reader.", Scribed = " stands in the spell book now.", AlreadyKnown = "The spell book holds this spell already.",
        };

        /// <summary>The people whose members have spells of their own, and whom a disguise makes of the others.</summary>
        internal const int OwnPeople = 8;

        /// <summary>
        /// What class and people let <paramref name="c"/> cast without a book: a paladin 2 spells, a thief 5, a ranger 1; dwarf, gnome and
        /// halfling one, elf and half-elf another, the people of the city 4.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000143e8")]
        internal static void GiveInborn(Character c)
        {
            const int halfElf = 1, halfling = 2, gnome = 3, dwarf = 4, elf = 5;
            bool Has(int cls) => c.ClassIds[0] == cls || c.ClassIds[1] == cls || c.ClassIds[2] == cls;
            if (c.ClassIds[0] == ItemRules.ClassPaladin) CastsUnread(c, 4, 2);
            if (Has(ItemRules.ClassThief)) CastsUnread(c, 6, 5);
            if (Has(ItemRules.ClassRanger)) CastsUnread(c, 9, 1);
            if (c.Race == halfling || c.Race == gnome || c.Race == dwarf) CastsUnread(c, 11, 1);
            if (c.Race == halfElf || c.Race == elf) CastsUnread(c, 12, 1);
            if (c.Race == OwnPeople || (c.Status & MenzoScenes.StatusDisguised) != 0) CastsUnread(c, 13, 4);
        }

        /// <summary>The seventh level of a book holds what is cast without one: <paramref name="count"/> spells from place <paramref name="first"/> on.</summary>
        internal static void CastsUnread(Character c, int first, int count)
        {
            const int level = 6, ready = 0x11, casts = 8;
            int row = level * (c.MageSpells.Length / Character.SpellLevels);
            for (int k = 0; k < count; k++) c.MageSpells[row + first + k] = ready;
            c.Caster |= casts;
        }
    }
}
