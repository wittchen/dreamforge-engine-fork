// SPDX-License-Identifier: GPL-3.0-only
// The spells' tables and texts a game brings (revenloft-re src/game/ui/menu_data.c, spellpanel_data.c, inventory_data.c,
// src/game/spells/cast_data.c): the slots per class level, the ability tables, the spells per level, the names' base in T,
// the scribing items and the spell panel's layout. The game fills them (WorldRules.Spells); the bare state has empty ones.
using System;

namespace DreamForge.Simulation
{
    public sealed class SpellTables
    {
        /// <summary>Spell levels of a slot row (the original's one array of eight counts, B1082).</summary>
        public const int Levels = 8;

        /// <summary>Slots per spell level for each class level, a row of <see cref="Levels"/> per level from 1 (g_mage_slots, g_cleric_slots, g_paladin_slots).</summary>
        public byte[] MageSlots = Array.Empty<byte>(), ClericSlots = Array.Empty<byte>(), PaladinSlots = Array.Empty<byte>();
        /// <summary>The first spell level a mage's intelligence no longer reaches, 0 for none (g_mage_max_level_by_int), by intelligence.</summary>
        public byte[] MageMaxLevelByInt = Array.Empty<byte>();
        /// <summary>How many spells of one level a mage's intelligence lets the book hold (g_mage_max_spells_by_int), by intelligence.</summary>
        public byte[] MageMaxSpellsByInt = Array.Empty<byte>();
        /// <summary>A priest's bonus slots per spell level by wisdom, a row of <see cref="Levels"/> per wisdom (g_priest_bonus_by_wis).</summary>
        public byte[] PriestBonusByWis = Array.Empty<byte>();
        /// <summary>The spells of each spell level in the priest and in the mage book (g_priest_spells_per_level, g_mage_spells_per_level).</summary>
        public int[] PriestSpellsPerLevel = new int[Levels], MageSpellsPerLevel = new int[Levels];

        /// <summary>The string (T) of mage spell 0; spell n's name is this + n, a priest's (from <see cref="PriestBase"/>) too (STR_SPELL_NAMES_MAGE).</summary>
        public int NameBase = -1;
        /// <summary>The first priest spell's number (PRIEST_SPELL_BASE); a cell's spell is level * spells per level + index, plus this for a priest.</summary>
        public int PriestBase;

        /// <summary>The mage scrolls, one per mage spell of the levels the scroll ranges cover (ITEM_SCROLL_MAGE_FIRST, _LAST); the book they go into is the inventory layout's (InventoryLayout.SpellBookItem).</summary>
        public int MageScrollFirst = -1, MageScrollLast = -1;
        /// <summary>Per spell level the last and the first mage scroll item (member_scribe_check's scroll_range).</summary>
        public int[][] ScrollRanges = Array.Empty<int[]>();
        /// <summary>The quest flag every reading of a scroll on the book sets; the ticks the scribe message stays in the description bar.</summary>
        public int ScribeQuestFlag = -1, ScribeMessageTicks;
        /// <summary>The scribe messages: not understood, the suffix after the spell's name, already known.</summary>
        public string NotUnderstood = "", Scribed = "", AlreadyKnown = "";

        /// <summary>The spell panel's messages: "%s CASTS " (the member's name, then the spell's), the failed and the aborted cast.</summary>
        public string Casts = "{0}", Fails = "", Aborted = "";
        /// <summary>The cures' messages about raising the dead (a {0} is the member's name).</summary>
        public string Resurrected = "{0}", NotResurrectable = "{0}", NoResurrectElf = "", StillAlive = "{0}";

        /// <summary>
        /// The spell numbers the cures know (spell_apply_cure's cases; -1 is the healing potion's and the ointment's cure, so
        /// none of these may be -1): raise dead, the three cures of wounds, heal, neutralize poison, cure disease, remove
        /// paralysis, lay on hands. <see cref="NoSpell"/>: the game has no such spell.
        /// </summary>
        public int RaiseDead = NoSpell, CureLight = NoSpell, CureSerious = NoSpell, CureCritical = NoSpell, Heal = NoSpell,
                   NeutralizePoison = NoSpell, CureDisease = NoSpell, RemoveParalysis = NoSpell, LayOnHands = NoSpell;
        /// <summary>A spell number no spell has.</summary>
        public const int NoSpell = int.MinValue;

        /// <summary>The spell panels' layout; null: the game has none (no panel opens).</summary>
        public SpellPanelLayout Panel;

        // ==== Stage "spells and rest", area 2: casting (fields begin) ====
        // ==== Stage "spells and rest", area 2: casting (fields end) ====

        // ==== Stage "spells and rest", area 3: rest (fields begin) ====

        /// <summary>The places with a fixed rest rule, tested in order before anything else (rest_blocked's level tests); none by default.</summary>
        public RestPlace[] RestPlaces = Array.Empty<RestPlace>();
        /// <summary>
        /// The rest's messages: refused, the healing prompt, the poison and the disease prompt, a spell relearned ({0} the
        /// member's name; the spell's name follows), the time rested in hours ({0}) and minutes ({1}), in minutes only ({0}).
        /// </summary>
        public string RestRefused = "", RestHealPrompt = "", RestPoisoned = "", RestDiseased = "", RestLearned = "{0}",
                      RestHours = "{0} {1}", RestMinutes = "{0}";
        /// <summary>The ticks each 10-minute step of a rest stands (one frame), and each spell relearned (Thomas, 18.12.2026: not in the original; to be set at the acceptance).</summary>
        public int RestStepTicks, RestLearnedTicks;

        // ==== Stage "spells and rest", area 3: rest (fields end) ====

        // ==== Stage "spells and rest", area 4: spell book screens, menu, presentation (fields begin) ====
        // ==== Stage "spells and rest", area 4: spell book screens, menu, presentation (fields end) ====
    }

    /// <summary>The two spell panels over the party strip, in the original's pixels (revenloft-re src/game/ui/spellpanel.c).</summary>
    public sealed class SpellPanelLayout
    {
        /// <summary>RES0 entries, each plus the palette set: the panel's picture and the level tabs' marker (one picture per level).</summary>
        public int PanelEntry, TabEntry;
        /// <summary>The left column of each panel (members 0 and 1, members 2 and 3) and the row of the panel's top.</summary>
        public int[] Columns = { 0, 0 };
        public int Row;
        /// <summary>The tab marker: row under the top, column from the panel's, the columns per level.</summary>
        public int TabRow, TabCol, TabStep = 1;
        /// <summary>The spell names: first row under the top, column from the panel's, rows per line (at least 1), lines shown (also the scroll step), font.</summary>
        public int LinesRow, NameCol, LineStep = 1, Visible, Font;
        /// <summary>The tints of the names (rows of the status tints): a mage spell, every name while the panel is busy, the panel member's caster icon.</summary>
        public int MageTint, BusyTint, OwnerTint;
        /// <summary>The click zones: the scroll strip's last column from the panel's, the last row that scrolls up, the tabs' last row, the first spell line's row, the tabs' first column from the panel's.</summary>
        public int ScrollCols, ScrollUpLast, TabsLast, FirstLine, TabsCol;
        /// <summary>The rows of an empty party slot's picture still drawn above an open panel (hud_draw_party_panels: gfx_draw_picture_part).</summary>
        public int EmptyRowsShown;
        /// <summary>The ticks of the game clock a panel stays greyed after a cast (SPELLPANEL_BUSY_TICKS).</summary>
        public int BusyTicks;
    }
}
