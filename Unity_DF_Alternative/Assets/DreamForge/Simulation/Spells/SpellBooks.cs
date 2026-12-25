// SPDX-License-Identifier: GPL-3.0-only
// The members' spell books (revenloft-re src/game/spells/book.c, scribe.c): which class slot casts, the slots per spell
// level, fitting the books to a new class level, opening a cleric's or paladin's book, and scribing a mage scroll. A
// book is a member's MageSpells or PriestSpells: per cell the memorised count in the low four bits (0xf: not known) and
// the casts left in the high four bits. The tables are the game's (GameState.Spells).
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class SpellBooks
    {
        /// <summary>The memorised count that marks a spell not in the book (SPELL_NOT_KNOWN).</summary>
        public const int NotKnown = 0xf;
        /// <summary>The book kinds: priest (0) and mage (1), as the original's mode or kind argument.</summary>
        public const int Priest = 0, Mage = 1;
        /// <summary>member_scribe_check's answers (SCRIBE_*).</summary>
        public const int ScribeNotUnderstood = 0, ScribeNew = 1, ScribeKnown = 2;
        /// <summary>The cell of a paladin's Lay on Hands and of the turning of the undead in the priest book's first level.</summary>
        public const int LayOnHandsCell = 7, TurnUndeadCell = 8;
        // The cells of a spell level that scribing counts (DF-E265).
        const int CountedCells = 10;
        // The abilities' indices (revenloft-re include/codes.h ABIL_INT, ABIL_WIS).
        const int AbilityInt = 3, AbilityWis = 4;

        // ---- the cells

        /// <summary>The times the spell of <paramref name="cell"/> is memorised (0xf: not known).</summary>
        public static int Memorised(byte cell) => cell & 0xf;
        /// <summary>The casts of <paramref name="cell"/> left until the next rest.</summary>
        public static int Left(byte cell) => cell >> 4;
        /// <summary>A cell with <paramref name="memorised"/> and <paramref name="left"/> (each kept to four bits, as the original's bit fields).</summary>
        public static byte Cell(int memorised, int left) => (byte)((memorised & 0xf) | (left & 0xf) << 4);

        /// <summary>The cell index of spell <paramref name="index"/> of spell level <paramref name="level"/> (0-based) in <paramref name="c"/>'s books.</summary>
        public static int At(Character c, int level, int index) => level * c.SpellsPerLevel + index;

        /// <summary>Member <paramref name="c"/>'s book of <paramref name="kind"/> (<see cref="Priest"/> or <see cref="Mage"/>).</summary>
        public static byte[] Book(Character c, int kind) => kind == Mage ? c.MageSpells : c.PriestSpells;

        /// <summary>Sets the memorised count of a cell, its casts left kept.</summary>
        public static void SetMemorised(byte[] book, int i, int memorised) => book[i] = Cell(memorised, Left(book[i]));
        /// <summary>Sets the casts left of a cell, its memorised count kept.</summary>
        public static void SetLeft(byte[] book, int i, int left) => book[i] = Cell(Memorised(book[i]), left);

        /// <summary>The cell of spell <paramref name="spell"/> in <paramref name="c"/>'s books: a mage's number, or a priest's from <see cref="SpellTables.PriestBase"/>; false: the books have none.</summary>
        public static bool CellOf(GameState g, Character c, int spell, out byte[] book, out int i)
        {
            bool priest = spell >= g.Spells.PriestBase;
            book = priest ? c.PriestSpells : c.MageSpells;
            i = priest ? spell - g.Spells.PriestBase : spell;
            return i >= 0 && i < SpellTables.Levels * c.SpellsPerLevel;
        }

        /// <summary>The paladin's Lay on Hands is there again: at its number's cell (<see cref="SpellTables.LayOnHands"/>), without one at the priest book's eighth.</summary>
        public static void LayOnHandsAgain(GameState g, Character c)
        {
            if (g.Spells.LayOnHands == SpellTables.NoSpell) c.PriestSpells[At(c, 0, LayOnHandsCell)] = Cell(1, 1);
            else if (CellOf(g, c, g.Spells.LayOnHands, out var book, out int i)) book[i] = Cell(1, 1);
        }

        /// <summary>Whether the game brought spell tables; without them (a bare state, a game whose spells are not connected) the books stay as they are.</summary>
        public static bool HasTables(GameState g) => g.Spells.MageSlots.Length > 0;

        // ---- who casts

        /// <summary>
        /// Which class slot (0 to 2) of member <paramref name="member"/> casts spells of <paramref name="kind"/>, or -1 when
        /// none: a member who cannot act casts nothing; a cleric for priest spells (a paladin from level 9, first class slot
        /// only), a mage for mage spells.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spell_caster_slot")]
        public static int CasterSlot(GameState g, int kind, int member)
        {
            var m = g.Party[member];
            if ((m.Status & PartyMotion.CannotAct) == 0)
            {
                if (kind == Priest)
                {
                    if (m.ClassIds[0] == ItemRules.ClassCleric) return 0;
                    if (m.ClassIds[1] == ItemRules.ClassCleric) return 1;
                    if (m.ClassIds[2] == ItemRules.ClassCleric) return 2;
                    if (m.ClassIds[0] == ItemRules.ClassPaladin && m.Levels[0] >= 9) return 0;
                }
                else
                {
                    if (m.ClassIds[0] == ItemRules.ClassMage) return 0;
                    if (m.ClassIds[1] == ItemRules.ClassMage) return 1;
                    if (m.ClassIds[2] == ItemRules.ClassMage) return 2;
                }
            }
            return -1;
        }

        // ---- slots

        /// <summary>
        /// The slots per spell level (eight, into <see cref="GameState.SpellSlots"/>) member <paramref name="member"/> may
        /// memorise: row <paramref name="row"/> of <paramref name="table"/> (the row of the class level, from 0); for priests
        /// (<paramref name="mode"/> 0, not a paladin) the wisdom's bonus at the levels where the cleric table has slots in that
        /// row; for mages (mode 1) the levels from the first one the intelligence no longer reaches cleared. No slots below the
        /// first class level (a member who died of a level drain).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_slots_for_level")]
        [PortedFrom("prophet-code2", "0x00016bb8")]
        [OriginalBug("B1082", "the eight slot counts are one array in the original, three objects in revenloft-re's sources, and a host build cleared only two of them",
                     "one array of eight", "src/game/spells/book.c:416-430")]
        [NotOriginal(NotOriginalKind.Inferred, "abilities inside the game's tables assumed (the game's data and the original's tests have 0 to 19); one past them throws where the original read on into the next table")]
        public static void SlotsForLevel(GameState g, int mode, int member, int row, byte[] table)
        {
            var t = g.Spells;
            var slots = g.SpellSlots;
            Array.Clear(slots, 0, SpellTables.Levels);
            if (row < 0) return;
            Array.Copy(table, row * SpellTables.Levels, slots, 0, SpellTables.Levels);
            var m = g.Party[member];
            if (mode == Priest)
            {
                if (m.ClassIds[0] != ItemRules.ClassPaladin)
                {
                    int wis = m.Ability[AbilityWis];
                    for (int k = 0; k < SpellTables.Levels; k++)
                        if (t.ClericSlots[row * SpellTables.Levels + k] != 0) slots[k] = (byte)(slots[k] + t.PriestBonusByWis[wis * SpellTables.Levels + k]);
                }
            }
            else
            {
                int first = t.MageMaxLevelByInt[m.Ability[AbilityInt]];
                if (first != 0)
                    for (int k = first; k < SpellTables.Levels; k++) slots[k] = 0;
            }
        }

        /// <summary>
        /// After a change of member <paramref name="member"/>'s mage level to <paramref name="classLevel"/> (from 1): the
        /// mage slot row of that level (<see cref="SlotsForLevel"/>), then per spell level the known spells' memorised counts
        /// cut so their sum stays within the slots, and each spell's casts left cut to its memorised count and their sum to
        /// the slots.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_fit_mage_slots")]
        [PortedFrom("prophet-code2", "0x00014704")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's spell tables nothing is fitted (HasTables)")]
        public static void FitMageSlots(GameState g, int member, int classLevel)
        {
            if (!HasTables(g)) return;
            classLevel--;
            SlotsForLevel(g, Mage, member, classLevel, g.Spells.MageSlots);
            Clamp(g, g.Party[member], g.Party[member].MageSpells, g.Spells.MageSpellsPerLevel);
        }

        /// <summary>
        /// The priest twin of <see cref="FitMageSlots"/>: the paladin's or the cleric's slot row by the first class; a
        /// paladin's Lay on Hands cell 1 / 1 and, from level 4 on, the turning cell 1 / 1 (before: not known); anyone else's
        /// turning cell 1 / 1; then the priest book's counts cut to the slots with the priest spells per level.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_fit_priest_slots")]
        [PortedFrom("prophet-code2", "0x00014868")]
        [OriginalBug("B042", "the cut ran over the mage spells per level, so after a lost level a prayer level with more prayers than mage spells kept more memorised than slots",
                     "Thomas, 18.12.2026: fixed - the cut runs over the priest spells per level", "src/game/spells/book.c:124")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's spell tables nothing is fitted (HasTables)")]
        public static void FitPriestSlots(GameState g, int member, int classLevel)
        {
            if (!HasTables(g)) return;
            var m = g.Party[member];
            var t = g.Spells;
            classLevel--;
            bool paladin = m.ClassIds[0] == ItemRules.ClassPaladin;
            SlotsForLevel(g, Priest, member, classLevel, paladin ? t.PaladinSlots : t.ClericSlots);
            var book = m.PriestSpells;
            if (paladin)
            {
                LayOnHandsAgain(g, m);
                if (t.TurnsUndead) book[At(m, 0, TurnUndeadCell)] = classLevel < 3 ? Cell(NotKnown, NotKnown) : Cell(1, 1);
            }
            else if (t.TurnsUndead) book[At(m, 0, TurnUndeadCell)] = Cell(1, 1);
            Clamp(g, m, book, t.PriestSpellsPerLevel);
        }

        // The shared cut of both fits: per spell level the memorised counts' sum and the casts left kept within the slots.
        static void Clamp(GameState g, Character m, byte[] book, int[] spellsPerLevel)
        {
            var slots = g.SpellSlots;
            for (int level = 0; level < SpellTables.Levels; level++)
            {
                int memorisedSum = 0, leftSum = 0;
                for (int spell = 0; spell < spellsPerLevel[level]; spell++)
                {
                    int i = At(m, level, spell);
                    if (Memorised(book[i]) == NotKnown) continue;
                    if (memorisedSum + Memorised(book[i]) > slots[level]) SetMemorised(book, i, slots[level] - memorisedSum);
                    memorisedSum += Memorised(book[i]);
                    if (Left(book[i]) > Memorised(book[i])) SetLeft(book, i, Memorised(book[i]));
                    if (leftSum + Left(book[i]) > slots[level]) SetLeft(book, i, slots[level] - leftSum);
                    leftSum += Left(book[i]);
                }
            }
        }

        // ---- opening the books

        /// <summary>
        /// The priest book of member <paramref name="member"/> for cleric level <paramref name="classLevel"/> (from 1): the
        /// turning cell 1 / 1; at each spell level where the cleric table has slots the unknown spells become known (0 / 0),
        /// at the others every spell becomes unknown.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_init_cleric")]
        [PortedFrom("prophet-code2", "0x000149cc")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's spell tables the book stays as it is (HasTables)")]
        public static void InitCleric(GameState g, int member, int classLevel)
        {
            if (!HasTables(g)) return;
            var m = g.Party[member];
            classLevel--;
            if (g.Spells.TurnsUndead) m.PriestSpells[At(m, 0, TurnUndeadCell)] = Cell(1, 1);
            Open(g, m, g.Spells.ClericSlots, classLevel);
        }

        /// <summary>
        /// The priest book of paladin <paramref name="member"/> for paladin level <paramref name="paladinLevel"/> (from 1):
        /// Lay on Hands 1 / 1, from level 4 on the turning cell 1 / 1 too; then as <see cref="InitCleric"/> with the paladin table.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_init_paladin")]
        [PortedFrom("prophet-code2", "0x00014acc")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's spell tables the book stays as it is (HasTables)")]
        public static void InitPaladin(GameState g, int member, int paladinLevel)
        {
            if (!HasTables(g)) return;
            var m = g.Party[member];
            paladinLevel--;
            LayOnHandsAgain(g, m);
            if (paladinLevel >= 3 && g.Spells.TurnsUndead) m.PriestSpells[At(m, 0, TurnUndeadCell)] = Cell(1, 1);
            Open(g, m, g.Spells.PaladinSlots, paladinLevel);
        }

        // Both inits' loop: per spell level with slots in the row unknown cells become 0 / 0, without slots known cells unknown.
        static void Open(GameState g, Character m, byte[] table, int row)
        {
            var book = m.PriestSpells;
            var perLevel = g.Spells.PriestSpellsPerLevel;
            for (int level = 0; level < SpellTables.Levels; level++)
            {
                bool slots = table[row * SpellTables.Levels + level] != 0;
                for (int spell = 0; spell < perLevel[level]; spell++)
                {
                    int i = At(m, level, spell);
                    if (slots && Memorised(book[i]) == NotKnown) book[i] = Cell(0, 0);
                    else if (!slots && Memorised(book[i]) != NotKnown) book[i] = Cell(NotKnown, NotKnown);
                }
            }
        }

        // ---- scribing

        /// <summary>
        /// Can member <paramref name="member"/> scribe mage scroll <paramref name="scroll"/>? <paramref name="level"/> and
        /// <paramref name="index"/> get the spell's level (0 to 5) and its index in the level; the answer is
        /// <see cref="ScribeNotUnderstood"/> when the book holds exactly as many spells of that level as the intelligence
        /// allows, <see cref="ScribeNew"/> when the spell is not in the book, else <see cref="ScribeKnown"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/scribe.c", "member_scribe_check")]
        [PortedFrom("menzo-code2", "0x00023b34")]
        [OriginalBugKept("DF-E265", "session, confirmed by the owner, 22 December 2026: kept, it favours the player - only the first ten of M's eighteen cells of a level count, " +
                                    "so from an intelligence of 15 on the book never refuses a spell", "0x00023b34")]
        [OriginalBugKept("B063", "as the original: a scroll above the last range matches no level and gives level 6; its index, unset in the original, is 0 here; the callers pass mage scrolls only, so it is never reached", "src/game/spells/scribe.c:23-29")]
        [NotOriginal(NotOriginalKind.Inferred, "the intelligence table is read beyond the entries revenloft-re declares: the original's bytes behind its cut are the rest of the table " +
                                               "(the game's table holds them); an intelligence past the table throws where the original read on into the next one")]
        public static int ScribeCheck(GameState g, int member, int scroll, out int level, out int index)
        {
            var m = g.Party[member];
            var ranges = g.Spells.ScrollRanges;
            index = 0;
            for (level = 0; level < ranges.Length; level++)
            {
                if (scroll <= ranges[level][0])
                {
                    index = scroll - ranges[level][1];
                    if (g.Spells.RepeatedScroll != -1 && scroll >= g.Spells.RepeatedScroll && ranges[level][1] <= g.Spells.RepeatedScroll) index--;
                    break;
                }
            }
            int known = 0;
            for (int k = 0; k < CountedCells; k++)
                if (Memorised(m.MageSpells[At(m, level, k)]) != NotKnown) known++;
            if (known == g.Spells.MageMaxSpellsByInt[m.Ability[AbilityInt]]) return ScribeNotUnderstood;
            if (Memorised(m.MageSpells[At(m, level, index)]) == NotKnown) return ScribeNew;
            return ScribeKnown;
        }

        /// <summary>Member <paramref name="member"/> learns mage spell <paramref name="index"/> of level <paramref name="level"/>: its cell becomes 0 memorised, 0 casts.</summary>
        [PortedFrom("revenloft-re", "src/game/spells/scribe.c", "member_learn_spell")]
        public static void LearnSpell(GameState g, int member, int level, int index)
        {
            var m = g.Party[member];
            m.MageSpells[At(m, level, index)] = Cell(0, 0);
        }

        /// <summary>Whether member <paramref name="member"/> has a mage class in one of its class slots (the fork's test for scribing, DF-E26).</summary>
        public static bool IsMage(GameState g, int member) => Array.IndexOf(g.Party[member].ClassIds, ItemRules.ClassMage) >= 0;

        /// <summary>The name of spell <paramref name="spell"/> (a mage's number, or a priest's from <see cref="SpellTables.PriestBase"/>) from the game's strings.</summary>
        public static string Name(GameState g, int spell) => g.Art?.Text(g.Spells.NameBase + spell) ?? "";

        /// <summary>The name as the spell panel shows it: the short form where the panel cuts names off (<see cref="SpellPanelLayout.NameWidth"/>) and the translation has one.</summary>
        [NotOriginal(NotOriginalKind.Addition, "short forms of the German spell names; the original cuts a long name off")]
        public static string PanelName(GameState g, int spell) =>
            g.Spells.Panel is var l && l?.NameWidth > 0 ? g.Art?.Text(g.Spells.NameBase + spell, g.Art.Font(l.Font), l.NameWidth) ?? "" : Name(g, spell);
    }
}
