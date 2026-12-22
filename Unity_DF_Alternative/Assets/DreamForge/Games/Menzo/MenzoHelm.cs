// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the helm that is put together from parts (ItemTables.Helms, ItemTables.Joins) and what it gives while it is
// on a head. Only the head slot counts; MenzoHooks.SlotChanged calls On and Off whenever that slot changes.
using System;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoHelm
    {
        /// <summary>The level from which the helm gives strength, and the one from which it gives dexterity too; how much of each.</summary>
        const int StrengthLevel = 2, DexterityLevel = 3, StrengthGiven = 1, DexterityGiven = 2;
        /// <summary>Where the strength really given is kept: the second of the two strengths in the member's record, which this game does not use otherwise. The original's saves have 0 there and one point given, so none given is kept as -1.</summary>
        const int Given = 1, NoneGiven = -1;

        /// <summary>The level of helm <paramref name="item"/>, 1 to 3; 0 for any other item.</summary>
        [PortedFrom("menzo-code2", "0x00038d8c")]
        public static int Level(GameState g, int item) => Array.IndexOf(g.Items.Helms, item) + 1;

        /// <summary>Helm <paramref name="item"/> is on the head of member <paramref name="member"/> now: strength from level 2 on, up to the highest there is, dexterity at level 3.</summary>
        [PortedFrom("menzo-code2", "0x00024870")]
        [OriginalBug("DF-E274", "Menzoberranzan took a point of strength away with the helm even when a strength of 20 had let it give none, so each putting on and taking off cost a point for good",
                     "owner, 22 December 2026: fixed - what was really given is kept in the member's record, and exactly that goes with the helm", "0x00024870, 0x000247b8")]
        [NotOriginal(NotOriginalKind.Placeholder, "the helm's four spells and the two effects put away with it come with the spells")]
        public static void On(GameState g, int member, int item)
        {
            var c = g.Party[member];
            int level = Level(g, item);
            if (level >= StrengthLevel)
            {
                int given = PartyInventory.AddStrength(g, member, StrengthGiven);
                c.ItemStrengthSaved[Given] = given == 0 ? NoneGiven : given;
            }
            if (level >= DexterityLevel) c.Ability[PartyInventory.Dexterity] = (c.Ability[PartyInventory.Dexterity] + DexterityGiven) & 0xFF;
        }

        /// <summary>Helm <paramref name="item"/> has left the head of member <paramref name="member"/>: exactly what it gave goes.</summary>
        [PortedFrom("menzo-code2", "0x000247b8")]
        [NotOriginal(NotOriginalKind.Placeholder, "putting its spells and the two effects away comes with the spells")]
        public static void Off(GameState g, int member, int item)
        {
            var c = g.Party[member];
            int level = Level(g, item);
            if (level >= StrengthLevel)
            {
                int given = c.ItemStrengthSaved[Given];
                PartyInventory.AddStrength(g, member, given == 0 ? -StrengthGiven : given == NoneGiven ? 0 : -given);
            }
            c.ItemStrengthSaved[Given] = 0;
            if (level >= DexterityLevel) c.Ability[PartyInventory.Dexterity] = (c.Ability[PartyInventory.Dexterity] - DexterityGiven) & 0xFF;
        }
    }
}
