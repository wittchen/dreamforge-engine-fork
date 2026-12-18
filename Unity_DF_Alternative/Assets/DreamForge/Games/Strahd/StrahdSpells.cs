// SPDX-License-Identifier: GPL-3.0-only
// The game's spells: the tables, numbers and texts of its program the shared spell code reads through WorldRules.Spells
// (Simulation/Spells). From revenloft-re src/game/ui/menu_data.c, spellpanel_data.c, inventory_data.c,
// src/game/spells/cast_data.c and include/spells.h. One section per area of the stage "spells and rest"; each area
// writes into its own section only.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdSpells
    {
        /// <summary>The game's spell tables (<see cref="WorldRules.Spells"/>), built on first use (after every table below).</summary>
        public static SpellTables Tables => tables ??= Build();
        static SpellTables tables;

        static SpellTables Build()
        {
            var t = new SpellTables();
            Area1(t);
            Area2(t);
            Area3(t);
            Area4(t);
            return t;
        }

        // ==== Stage "spells and rest", area 1: state, books, spell panels (begin) ====

        /// <summary>Slots per spell level for class levels 1 to 20, eight per level (menu_data.c g_mage_slots, g_cleric_slots, g_paladin_slots).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu_data.c", "g_mage_slots")]
        static readonly byte[] MageSlots =
        {
            1, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0,
            2, 1, 0, 0, 0, 0, 0, 0, 3, 2, 0, 0, 0, 0, 0, 0,
            4, 2, 1, 0, 0, 0, 0, 0, 4, 2, 2, 0, 0, 0, 0, 0,
            4, 3, 2, 1, 0, 0, 0, 0, 4, 3, 3, 2, 0, 0, 0, 0,
            4, 3, 3, 2, 1, 0, 0, 0, 4, 4, 3, 2, 2, 0, 0, 0,
            4, 4, 4, 3, 3, 0, 0, 0, 4, 4, 4, 4, 4, 1, 0, 0,
            5, 5, 5, 4, 4, 2, 0, 0, 5, 5, 5, 4, 4, 2, 1, 0,
            5, 5, 5, 5, 5, 2, 1, 0, 5, 5, 5, 5, 5, 3, 2, 1,
            5, 5, 5, 5, 5, 3, 3, 2, 5, 5, 5, 5, 5, 3, 3, 2,
            5, 5, 5, 5, 5, 3, 3, 3, 5, 5, 5, 5, 5, 4, 3, 3,
        };

        [PortedFrom("revenloft-re", "src/game/ui/menu_data.c", "g_cleric_slots")]
        static readonly byte[] ClericSlots =
        {
            1, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0,
            2, 1, 0, 0, 0, 0, 0, 0, 3, 2, 0, 0, 0, 0, 0, 0,
            3, 3, 1, 0, 0, 0, 0, 0, 3, 3, 2, 0, 0, 0, 0, 0,
            3, 3, 2, 1, 0, 0, 0, 0, 3, 3, 3, 2, 0, 0, 0, 0,
            4, 4, 3, 2, 1, 0, 0, 0, 4, 4, 3, 3, 2, 0, 0, 0,
            5, 4, 4, 3, 2, 1, 0, 0, 6, 5, 5, 3, 2, 2, 0, 0,
            6, 6, 6, 4, 2, 2, 0, 0, 6, 6, 6, 5, 3, 2, 1, 0,
            6, 6, 6, 6, 4, 2, 1, 0, 7, 7, 7, 6, 4, 3, 1, 0,
            7, 7, 7, 7, 5, 3, 2, 0, 8, 8, 8, 8, 6, 4, 2, 0,
            9, 9, 8, 8, 6, 4, 2, 0, 9, 9, 9, 8, 7, 5, 2, 0,
        };

        [PortedFrom("revenloft-re", "src/game/ui/menu_data.c", "g_paladin_slots")]
        static readonly byte[] PaladinSlots =
        {
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            1, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0,
            2, 1, 0, 0, 0, 0, 0, 0, 2, 2, 0, 0, 0, 0, 0, 0,
            2, 2, 1, 0, 0, 0, 0, 0, 3, 2, 1, 0, 0, 0, 0, 0,
            3, 2, 1, 1, 0, 0, 0, 0, 3, 3, 2, 1, 0, 0, 0, 0,
            3, 3, 3, 1, 0, 0, 0, 0, 3, 3, 3, 2, 0, 0, 0, 0,
            3, 3, 3, 3, 0, 0, 0, 0, 3, 3, 3, 3, 0, 0, 0, 0,
        };

        /// <summary>The first spell level an intelligence of 0 to 19 no longer reaches, 0 for none (g_mage_max_level_by_int).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu_data.c", "g_mage_max_level_by_int")]
        static readonly byte[] MageMaxLevelByInt = { 0, 4, 4, 4, 4, 4, 4, 4, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9 };

        /// <summary>
        /// The spells of one level a book may hold for an intelligence of 0 to 19 (g_mage_max_spells_by_int). revenloft-re
        /// declares 13 entries, but member_scribe_check reads it with any member's intelligence: the original's bytes behind the cut, which revenloft-re gives as the start of
        /// g_priest_bonus_by_wis, are the rest of this table, written out here to intelligence 19 (the stage's decision).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu_data.c", "g_mage_max_spells_by_int, g_priest_bonus_by_wis (its first seven bytes)")]
        static readonly byte[] MageMaxSpellsByInt = { 9, 6, 6, 6, 6, 6, 6, 6, 6, 6, 7, 7, 7, 9, 9, 11, 11, 14, 18, 18 };

        /// <summary>
        /// A priest's bonus slots per spell level by wisdom 0 to 20, eight per wisdom (g_priest_bonus_by_wis). The row of
        /// wisdom 0 is never read; it holds the original's bytes there, the end of the intelligence table above.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu_data.c", "g_priest_bonus_by_wis")]
        static readonly byte[] PriestBonusByWis =
        {
            9, 9, 0xb, 0xb, 0xe, 0x12, 0x12, 0x12, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0,
            2, 0, 0, 0, 0, 0, 0, 0, 2, 1, 0, 0, 0, 0, 0, 0,
            2, 2, 0, 0, 0, 0, 0, 0, 2, 2, 1, 0, 0, 0, 0, 0,
            2, 2, 1, 1, 0, 0, 0, 0, 3, 2, 1, 2, 0, 0, 0, 0,
            3, 3, 1, 3, 0, 0, 0, 0,
        };

        static void Area1(SpellTables t)
        {
            t.MageSlots = MageSlots;
            t.ClericSlots = ClericSlots;
            t.PaladinSlots = PaladinSlots;
            t.MageMaxLevelByInt = MageMaxLevelByInt;
            t.MageMaxSpellsByInt = MageMaxSpellsByInt;
            t.PriestBonusByWis = PriestBonusByWis;
            t.PriestSpellsPerLevel = new[] { 7, 6, 5, 4, 4, 2, 0, 0 };      // g_priest_spells_per_level
            t.MageSpellsPerLevel = new[] { 7, 6, 10, 4, 2, 6, 0, 0 };       // g_mage_spells_per_level
            t.NameBase = 0x42;                                              // STR_SPELL_NAMES_MAGE
            t.PriestBase = 0x50;                                            // PRIEST_SPELL_BASE

            // Scribing (inventory.c member_scribe_scroll, scribe.c member_scribe_check, inventory_data.c).
            t.MageScrollFirst = 0xa7;
            t.MageScrollLast = 0xc9;
            t.ScrollRanges = new[] { new[] { 173, 167 }, new[] { 179, 174 }, new[] { 189, 180 }, new[] { 193, 190 }, new[] { 195, 194 }, new[] { 201, 196 } };
            t.ScribeQuestFlag = 0xba;
            t.ScribeMessageTicks = 0x36;
            t.NotUnderstood = "you do not understand this spell to scribe it.";
            t.Scribed = " SPELL SCRIBED.";
            t.AlreadyKnown = "that spell is already in your spell book.";

            // The spell panel's messages (spellpanel_data.c) and the cures' (cast_data.c, spells.h).
            t.Casts = "{0} CASTS ";
            t.Fails = "THE INCANTATION FAILS";
            t.Aborted = "THE SPELL IS ABORTED";
            t.Resurrected = "{0} is resurrected.";
            t.NotResurrectable = "{0} cannot be resurrected.";
            t.NoResurrectElf = "you cannot resurrect an elf.";
            t.StillAlive = "{0} is still alive.";
            t.CureLight = 0x51;
            t.LayOnHands = 0x57;
            t.CureDisease = 0x64;
            t.RemoveParalysis = 0x68;
            t.CureSerious = 0x6e;
            t.NeutralizePoison = 0x71;
            t.CureCritical = 0x78;
            t.RaiseDead = 0x7b;
            t.Heal = 0x82;

            // The spell panels (spellpanel.c, hud.c): the HUD base + 0x15 and + 0x1a, each plus the palette set;
            // SPELLPANEL_ROW, _COL_LEFT, _COL_RIGHT, _VISIBLE, _BUSY_TICKS and the click zones of spellpanel_click.
            t.Panel = new SpellPanelLayout
            {
                PanelEntry = 15 + 0x15, TabEntry = 15 + 0x1a, Columns = new[] { 2, 0xd5 }, Row = 0x136,
                TabRow = 3, TabCol = 8, TabStep = 16, LinesRow = 0x11, NameCol = 10, LineStep = 11, Visible = 6, Font = 1,
                MageTint = 3, BusyTint = 0, OwnerTint = 4,
                ScrollCols = 6, ScrollUpLast = 0x15f, TabsLast = 0x146, FirstLine = 0x147, TabsCol = 10,
                EmptyRowsShown = 0x136 - 0x113, BusyTicks = 0x40,
            };
        }

        // ==== Stage "spells and rest", area 1: state, books, spell panels (end) ====

        // ==== Stage "spells and rest", area 2: casting (begin) ====

        static void Area2(SpellTables t)
        {
        }

        // ==== Stage "spells and rest", area 2: casting (end) ====

        // ==== Stage "spells and rest", area 3: rest (begin) ====

        /// <summary>
        /// The rest's places, messages and pace: never on level 0x1d east of column 0x41 (of the level's figures only Strahd stands there);
        /// always in the room at columns 4 to 7, rows 7 to 0xb of level 0xb (rest.c rest_blocked); the messages of
        /// menu_data.c.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/rest.c", "rest_blocked (the fixed places)")]
        [PortedFrom("revenloft-re", "src/game/ui/menu_data.c", "g_rest_too_many_monsters, g_rest_heal_prompt, g_rest_poisoned_prompt, g_rest_diseased_prompt, g_rest_learned_fmt, g_rest_hours_fmt, g_rest_minutes_fmt")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 18.12.2026: a frame per rest step and a short stand for each spell relearned; the ticks are the main loop's frame (StrahdMainLoop.FrameTicks, about 5 seconds for 8 hours) and one second, to be set at the acceptance")]
        static void Area3(SpellTables t)
        {
            t.RestPlaces = new[]
            {
                new RestPlace { Level = 0x1d, ColFrom = 0x42, Allowed = false },
                new RestPlace { Level = 0xb, ColFrom = 4, ColTo = 7, RowFrom = 7, RowTo = 0xb, Allowed = true },
            };
            t.RestRefused = "You cannot rest here...too many monsters about";
            t.RestHealPrompt = "Do you want spell casters to heal the party?";
            t.RestPoisoned = "party members are poisoned...continue resting?";
            t.RestDiseased = "party members are diseased...continue resting?";
            t.RestLearned = "{0} LEARNED ";
            t.RestHours = "RESTED {0} HOURS {1} MINUTES";
            t.RestMinutes = "RESTED {0} MINUTES";
            t.RestStepTicks = StrahdMainLoop.FrameTicks;
            t.RestLearnedTicks = 0x12;
        }

        // ==== Stage "spells and rest", area 3: rest (end) ====

        // ==== Stage "spells and rest", area 4: spell book screens, menu, presentation (begin) ====

        static void Area4(SpellTables t)
        {
        }

        // ==== Stage "spells and rest", area 4: spell book screens, menu, presentation (end) ====
    }
}
