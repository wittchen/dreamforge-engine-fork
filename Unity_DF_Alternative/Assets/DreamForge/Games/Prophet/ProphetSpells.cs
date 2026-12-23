// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: what a member casts without a book. The spells themselves come with their stage.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetSpells
    {
        /// <summary>The peoples with a spell of their own, beside the elves.</summary>
        const int HalfElf = 1, Elf = 5, Seventh = 7, Eighth = 8;
        /// <summary>The place of the armour, and the weight from which on a ranger does without one of the spells.</summary>
        const int Body = 16, HeavyArmour = 0x33;

        /// <summary>
        /// What class and people let <paramref name="c"/> cast without a book: the seventh level of the mage book holds it,
        /// once each; a paladin's first once more with every five levels.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00014b50, 0x00027e78")]
        public static void GiveInborn(GameState g, Character c)
        {
            const byte once = 0x11;
            const int unread = 8;
            int row = 6 * c.SpellsPerLevel;
            void Give(params int[] places)
            {
                foreach (int place in places) c.MageSpells[row + place] = once;
                c.Caster |= unread;
            }
            bool Has(int cls) => c.ClassIds[0] == cls || c.ClassIds[1] == cls || c.ClassIds[2] == cls;
            if (c.ClassIds[0] == ItemRules.ClassPaladin)
            {
                Give(3, 8, 12);
                c.MageSpells[row + 2] = SpellBooks.Cell(1, (c.Levels[0] - 1) / 5 + 1);
            }
            if (Has(ItemRules.ClassCleric)) c.MageSpells[row + 12] = once;
            if (Has(ItemRules.ClassRanger))
            {
                Give(11);
                c.MageSpells[row + 6] = (g.ItemTypes?[c.Items[Body]]?.Weight ?? 0) < HeavyArmour ? once : SpellBooks.Cell(0xf, 0xf);
            }
            if (Has(ItemRules.ClassThief)) Give(5, 0, 6);
            if (c.Race == Elf || c.Race == HalfElf) Give(4);
            if (c.Race == Seventh) Give(7);
            if (c.Race == Eighth) Give(1);
        }
    }
}
