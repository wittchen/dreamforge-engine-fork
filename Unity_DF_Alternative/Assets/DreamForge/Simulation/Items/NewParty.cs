// SPDX-License-Identifier: GPL-3.0-only
// The start of a new party (revenloft-re src/game/party/newparty.c): after the creation's records are in the party,
// members 0 and 1 are present and 2 and 3 empty, and each present member's run-time values, armour class, THAC0, caster
// bits, spell books and a mage's spell book item are set as a new game starts them.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>What differs from game to game in a new party (<see cref="NewParty.Init(GameState, NewPartyRules)"/>).</summary>
    public sealed class NewPartyRules
    {
        /// <summary>The place of the first of the two members the creation made; the second stands behind it, the other places are empty.</summary>
        public int FirstPlace;
        /// <summary>The starting spells of a mage: per spell level from the first the spell indices, -1 none.</summary>
        public int[][] MageStartSpells = Array.Empty<int[]>();
        /// <summary>The spells a cleric starts with memorised, as <see cref="MageStartSpells"/>; none in Strahd's Possession.</summary>
        public int[][] PriestStartSpells = Array.Empty<int[]>();
        /// <summary>The book cell of a starting spell: 0 known only, 0x11 memorised once with one cast left.</summary>
        public byte StartSpellCell;
        /// <summary>A mage's memorised spells are cut to the slots of its level afterwards (<see cref="SpellBooks.FitMageSlots"/>).</summary>
        public bool FitMageSlots;
        /// <summary>A cleric's memorised prayers are cut to the slots of its level too (<see cref="SpellBooks.FitPriestSlots"/>).</summary>
        public bool FitPriestSlots;
        /// <summary>The mage item takes nobody's thing away: it comes only to a mage without one, and what lies in its place moves.</summary>
        public bool PackKept;
        /// <summary>What a game gives a present member last; null = nothing.</summary>
        public Action<Character> Also;
    }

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
        /// memorised and no cast left (both halves of its cell 0), or with another <paramref name="cell"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/newparty.c", "party_clear_start_spells")]
        public static void ClearStartSpells(GameState g, int member, int[][] startSpells, byte cell = 0) =>
            Put(g.Party[member], g.Party[member].MageSpells, startSpells, cell);

        static void Put(Character c, byte[] book, int[][] startSpells, byte cell)
        {
            for (int level = 0; level < startSpells.Length; level++)
                foreach (int spell in startSpells[level])
                    if (spell != -1) book[level * c.SpellsPerLevel + spell] = cell;
        }

        /// <summary>Strahd's Possession's new party: the members stand first and a mage only knows its starting spells.</summary>
        public static void Init(GameState g, int[][] mageStartSpells) => Init(g, new NewPartyRules { MageStartSpells = mageStartSpells });

        /// <summary>
        /// The party after the creation's records were put in: members 0 and 1 present, 2 and 3 empty; members 0 and 1's
        /// run-time part cleared; every member's spell books emptied (0xff) and its extra hit points, armour pool, hands'
        /// times and identified marks cleared; each present member's base armour class 10 and THAC0 set, the caster bits
        /// from its classes with a paladin's and each cleric class's priest book opened for its level, and a mage given the
        /// game's mage item (<see cref="ItemTables.MageItem"/>) in pack slot 0 and its starting spells
        /// (<see cref="ClearStartSpells"/>). Another game's <paramref name="rules"/> put the two at other places, memorise the
        /// starting spells and give a cleric some too.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/newparty.c", "party_init_new")]
        [PortedFrom("menzo-code2", "0x0002b534, 0x0002b378, 0x0002b2f0, 0x0002b334")]
        [NotOriginal(NotOriginalKind.Addition, "a game without a mage item (ItemTables.MageItem -1) leaves pack slot 0, as the companions' join does")]
        public static void Init(GameState g, NewPartyRules rules)
        {
            int first = rules.FirstPlace;
            for (int member = 0; member < GameState.PartySize; member++)
                g.Party[member].Status = member >= first && member < first + Members ? 0 : Gone;
            for (int member = first; member < first + Members; member++) Companions.ClearRunTime(g.Party[member], g.SaveLayout);
            for (int member = 0; member < GameState.PartySize; member++)
            {
                var m = g.Party[member];
                for (int i = 0; i < m.MageSpells.Length; i++) m.MageSpells[i] = 0xff;
                for (int i = 0; i < m.PriestSpells.Length; i++) m.PriestSpells[i] = 0xff;
                m.TempHitPoints = 0;
                m.ArmourAbsorb = 0;
                Array.Clear(m.HandReady, 0, m.HandReady.Length);
                m.Identified = 0;
                if ((m.Status & Gone) == 0) Equip(g, member, rules);
            }
        }

        /// <summary>
        /// What present member <paramref name="member"/> gets from its classes and levels: the base armour class 10 and THAC0, the caster
        /// bits, the books opened for its level, a mage the game's mage item, and the starting spells and the rest of <paramref name="rules"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/newparty.c", "party_init_new")]
        [PortedFrom("prophet-code2", "0x00031310")]
        public static void Equip(GameState g, int member, NewPartyRules rules)
        {
            var m = g.Party[member];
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
                if (g.Items.MageItem != -1 && rules.PackKept) GiveMageItem(m, g.Items.MageItem);
                else if (g.Items.MageItem != -1) m.Items[0] = g.Items.MageItem;
                m.Caster |= CasterMage;
                ClearStartSpells(g, member, rules.MageStartSpells, rules.StartSpellCell);
                if (rules.FitMageSlots)
                    for (int k = 0; k < Character.Classes; k++)
                        if (m.ClassIds[k] == ClassMage) SpellBooks.FitMageSlots(g, member, m.Levels[k]);
            }
            for (int k = 0; k < Character.Classes; k++)
                if (m.ClassIds[k] == ClassCleric)
                {
                    m.Caster |= CasterPriest;
                    SpellBooks.InitCleric(g, member, m.Levels[k]);
                    Put(m, m.PriestSpells, rules.PriestStartSpells, rules.StartSpellCell);
                    if (rules.FitPriestSlots) SpellBooks.FitPriestSlots(g, member, m.Levels[k]);
                }
            rules.Also?.Invoke(m);
        }

        /// <summary>The mage item comes to the first place of the pack; what lies there goes to a free one, and who carries the item already keeps it where it is.</summary>
        [OriginalBug("DF-E466", "a mage from Strahd's Possession lost what lay in the pack's first place to a spell book, a second one when the own book lay elsewhere", "nothing is lost while the pack has room (Thomas, 23 December 2026)", "0x00031310")]
        static void GiveMageItem(Character m, int item)
        {
            if (Array.IndexOf(m.Items, item) >= 0) return;
            int free = Array.IndexOf(m.Items, -1, 0, Character.BackpackSlots);
            if (m.Items[0] != -1 && free > 0)
            {
                m.Items[free] = m.Items[0];
                m.Identified = m.Identified & ~(1 << free) | (m.Identified & 1) << free;
            }
            m.Items[0] = item;
        }
    }
}
