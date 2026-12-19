// SPDX-License-Identifier: GPL-3.0-only
// The start of a new party (revenloft-re src/game/party/newparty.c): after the creation's records are in the party,
// members 0 and 1 are present and 2 and 3 empty, and each present member's run-time values, armour class, THAC0, caster
// bits, spell books and a mage's spell book item are set as a new game starts them.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class NewParty
    {
        // Status bits, class and caster codes (revenloft-re include/codes.h MEMBER_*, CLASS_*, CASTER_*).
        const int Gone = 0x8000;
        const int ClassPaladin = 1, ClassCleric = 3, ClassMage = 4;
        const int CasterPriest = 1, CasterMage = 2, CasterPaladin = 4;
        /// <summary>The members a new party has (the creation makes two); the others are empty.</summary>
        public const int Members = 2;
        /// <summary>The base armour class of a new member.</summary>
        public const int BaseArmourClass = 10;

        /// <summary>
        /// Member <paramref name="member"/>'s mage book gets its starting spells: each spell index of
        /// <paramref name="startSpells"/> (one row per spell level from the first; -1 none) is put in the book with nothing
        /// memorised and no cast left (both halves of its cell 0).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/newparty.c", "party_clear_start_spells")]
        public static void ClearStartSpells(GameState g, int member, int[][] startSpells)
        {
            var c = g.Party[member];
            for (int level = 0; level < startSpells.Length; level++)
                foreach (int spell in startSpells[level])
                    if (spell != -1) c.MageSpells[level * c.SpellsPerLevel + spell] = 0;
        }

        /// <summary>
        /// The party after the creation's records were put in: members 0 and 1 present, 2 and 3 empty; members 0 and 1's
        /// run-time part cleared; every member's spell books emptied (0xff) and its extra hit points, armour pool, hands'
        /// times and identified marks cleared; each present member's base armour class 10 and THAC0 set, the caster bits
        /// from its classes with a paladin's and each cleric class's priest book opened for its level, and a mage given the
        /// game's mage item (<see cref="ItemTables.MageItem"/>) in pack slot 0 and its starting spells
        /// (<paramref name="mageStartSpells"/>, <see cref="ClearStartSpells"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/newparty.c", "party_init_new")]
        [NotOriginal(NotOriginalKind.Placeholder, "the records' raw bytes keep their run-time part (unk_11b, unk_1f6), which nothing reads and the creation clears (CODE.1)")]
        [NotOriginal(NotOriginalKind.Addition, "a game without a mage item (ItemTables.MageItem -1) leaves pack slot 0, as the companions' join does")]
        public static void Init(GameState g, int[][] mageStartSpells)
        {
            for (int member = 0; member < GameState.PartySize; member++)
                g.Party[member].Status = member < Members ? 0 : Gone;
            for (int member = 0; member < Members; member++) Companions.ClearRunTime(g.Party[member]);
            for (int member = 0; member < GameState.PartySize; member++)
            {
                var m = g.Party[member];
                for (int i = 0; i < m.MageSpells.Length; i++) m.MageSpells[i] = 0xff;
                for (int i = 0; i < m.PriestSpells.Length; i++) m.PriestSpells[i] = 0xff;
                m.TempHitPoints = 0;
                m.ArmourAbsorb = 0;
                Array.Clear(m.HandReady, 0, m.HandReady.Length);
                m.Identified = 0;
                if ((m.Status & Gone) != 0) continue;
                m.BaseArmourClass = BaseArmourClass;
                m.Thac0 = Advancement.Thac0(g, member);
                m.Caster = 0;
                if (m.ClassIds[0] == ClassPaladin)
                {
                    m.Caster |= CasterPaladin;
                    SpellBooks.InitPaladin(g, member, m.Levels[0]);
                }
                if (m.ClassIds[0] == ClassMage || m.ClassIds[1] == ClassMage || m.ClassIds[2] == ClassMage)
                {
                    if (g.Items.MageItem != -1) m.Items[0] = g.Items.MageItem;
                    m.Caster |= CasterMage;
                    ClearStartSpells(g, member, mageStartSpells);
                }
                for (int k = 0; k < Character.Classes; k++)
                    if (m.ClassIds[k] == ClassCleric)
                    {
                        m.Caster |= CasterPriest;
                        SpellBooks.InitCleric(g, member, m.Levels[k]);
                    }
            }
        }
    }
}
