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
            TitleStage(t);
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

        /// <summary>The spell effect animations (cast_data.c g_spell_fx_anims): HUD picture, row, column from the member's column, frames.</summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast_data.c", "g_spell_fx_anims")]
        static readonly SpellFxAnim[] FxAnims =
        {
            Anim(0x42, 0x138, 4, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 1, 5),
            Anim(0x43, 0x138, 4, 0, 1, 2, 3, 2, 4, 2, 3, 2, 4, 2, 3, 2, 4, 2, 1, 0),
            Anim(0x44, 0x138, 4, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0),
            Anim(0x45, 0x138, 4, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0),
            Anim(0x46, 0x138, 4, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0),
            Anim(0x47, 0x114, 4, 0, 1, 2, 3, 4, 5, 6, 7),
        };

        static SpellFxAnim Anim(int image, int row, int col, params byte[] frames) => new SpellFxAnim(image, row, col, frames.Length, frames);

        /// <summary>Turn Undead's table by 12 - hit dice + level (cast_data.c g_turn_undead_table).</summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast_data.c", "g_turn_undead_table")]
        static readonly sbyte[] TurnUndeadTable =
        {
            0x15, 0x15, 0x15, 0x15, 0x15, 0x15, 0x15, 0x15, 0x14, 0x13, 0x10, 0xd, 10, 7, 4, 0,
            0, -1, -1, -2, -2, -2, -2, -2,
        };

        const int Mage = ItemRules.ClassMage, Cleric = ItemRules.ClassCleric;
        const int Hour = ClockState.TicksPerHour, TenHours = CombatRules.TicksPerTenHours;

        static SpellCastForm OnMember(int mask, int effect, int anim, SpellAmount duration, int sound, int unit, int firstSound = -1) =>
            new SpellCastForm { Form = SpellForm.OnMember, EffectMask = mask, EffectIndex = effect, Anim = anim, Duration = duration, Sound = sound, TickUnit = unit, FirstSound = firstSound };

        static SpellCastForm Cure(int spell, int anim, int sound) =>
            new SpellCastForm { Form = SpellForm.OnMember, EffectMask = -1, EffectIndex = spell, Anim = anim, Duration = SpellAmount.Fixed(-1), Sound = sound, Cure = true };

        static SpellCastForm Conjure(int item, int sound, int bit = -1, int slot = -1, SpellAmount? duration = null, int unit = -1) =>
            new SpellCastForm { Form = SpellForm.Conjure, Item = item, Sound = sound, ItemEffectBit = bit, ItemTimerSlot = slot, Duration = duration ?? SpellAmount.Fixed(-1), TickUnit = unit };

        static SpellCastForm Hold(int sound, int immunity, SpellAmount duration) =>
            new SpellCastForm { Form = SpellForm.Hold, Sound = sound, MonsterImmunity = immunity, MonsterFlag = PlacedObject.GlowBit, Duration = duration, TickUnit = Hour };

        static SpellCastForm Self(int mask, int effect, SpellAmount duration, int unit, int sound, SpellCounter counter = SpellCounter.None, bool light = false) =>
            new SpellCastForm { Form = SpellForm.SelfEffect, EffectMask = mask, EffectIndex = effect, Duration = duration, TickUnit = unit, Sound = sound, Counter = counter,
                                CountOnce = counter != SpellCounter.None, Light = light };

        static SpellCastForm Of(SpellForm form, int sound = -1, int anim = -1) => new SpellCastForm { Form = form, Sound = sound, Anim = anim };

        static SpellCastForm Missile(int type) => new SpellCastForm { Form = SpellForm.Missile, MissileType = type };

        /// <summary>
        /// spell_cast's branches (cast.c:966-1269) by spell number: the form and what the branch passes. The counters of
        /// Detect Undead, See Illusions and Detect Magic rise once per effect (the first by DF-E55).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_cast")]
        static System.Collections.Generic.Dictionary<int, SpellCastForm> Branches() => new System.Collections.Generic.Dictionary<int, SpellCastForm>
        {
            [1] = new SpellCastForm { Form = SpellForm.RayFan, AngleFirst = -0x3c, AngleLast = 0x3c, RayRange = 7, Damage = SpellAmount.Level(Mage, mul: 2).PlusDice(1, 3),
                                      ImmunityMask = 0x2100, MarkCells = 1, RayKind = 8, Sound = 7 },
            [10] = new SpellCastForm { Form = SpellForm.RayAhead, RayRange = 0x14, Damage = SpellAmount.Dice(3, 6), ImmunityMask = 0x2100, MarkCells = 0, RayKind = 8, Sound = 0 },
            [0x7a] = new SpellCastForm { Form = SpellForm.FlameStrike, Sound = 0x20, Sound2 = 0x21 },
            [0x35] = new SpellCastForm { Form = SpellForm.RayAhead, RayRange = 0x14, Damage = SpellAmount.Dice(3, 6), ImmunityMask = 0x900, MarkCells = 0, RayKind = 9, Sound = 0x3d },
            [0x1f] = new SpellCastForm { Form = SpellForm.RaysAroundMonster, AngleFirst = -0xb4, AngleLast = 0xb4, RayRange = 7, Damage = SpellAmount.Dice(3, 0xa),
                                         ImmunityMask = 0x900, MarkCells = 1, RayKind = 9, Sound = 0x2c },
            [0] = OnMember(0x1, 0, 0, SpellAmount.Fixed(0), 3, Hour),
            [4] = Self(0x2, 1, SpellAmount.Level(Mage), TenHours, 0x34, light: true),
            [0x55] = Self(0x400, 10, SpellAmount.Level(Cleric, add: 10), TenHours, 0x35, light: true),
            [3] = Self(0x40000, 18, SpellAmount.Fixed(1), Hour, 0x14, SpellCounter.DetectUndead),
            [0x70] = Self(0x8000, 0, SpellAmount.Fixed(0), 0, 0x22),
            [6] = OnMember(0x4, 2, 0, SpellAmount.Level(Mage, mul: 5), 0x42, Hour),
            [0xb] = OnMember(0x8, 3, 1, SpellAmount.Level(Mage, add: 3), 6, Hour),
            [0x17] = OnMember(0x10, 4, 1, SpellAmount.Level(Mage, add: 3), 0x25, Hour),
            [0x37] = OnMember(0x80, 7, 0, SpellAmount.Level(Mage, mul: 10), 0x18, TenHours),
            [0x20] = OnMember(0x40, 6, 0, SpellAmount.Fixed(0), 0x45, Hour),
            [0x50] = OnMember(0x100, 8, 2, SpellAmount.Fixed(6), 5, Hour),
            [0x54] = OnMember(0x200, 9, 1, SpellAmount.Fixed(6), 0x30, Hour),
            [0x1b] = Of(SpellForm.Invisibility, 0x30, 2),
            [0x5d] = OnMember(0x10000, 0x10, 4, SpellAmount.Level(Cleric), 0x44, Hour),
            [0x5a] = OnMember(0x800, 0xb, 3, SpellAmount.Level(Cleric, add: 1), 2, Hour),
            [0xc] = Of(SpellForm.Identify, 0x2d, 5),
            [0x51] = Cure(0x51, 3, 0x10),
            [0x6e] = Cure(0x6e, 3, 0x11),
            [0x78] = Cure(0x78, 3, 0xe),
            [0x64] = Cure(0x64, 4, 0xf),
            [0x71] = Cure(0x71, 4, 0x3c),
            [0x68] = Cure(0x68, 4, 0x41),
            [0x82] = Cure(0x82, 3, 0x26),
            [2] = Conjure(0x7e, 0xa, 1, 0, SpellAmount.Level(Mage, add: 3), Hour),
            [0x1d] = Conjure(0x7f, 0x47, 2, 1, SpellAmount.Fixed(1), TenHours),
            [0x32] = Conjure(0x80, 0xb, 4, 2, SpellAmount.Level(Mage), Hour),
            [0x52] = Conjure(0x81, -1),
            [0x6f] = Conjure(0x82, 8),
            [0x79] = Conjure(0x83, 8),
            [0x83] = Conjure(0x84, 0x23),
            [0x5b] = Conjure(0x85, 0x1f, 0x80, 7, SpellAmount.Level(Cleric, add: 4, div: 2), Hour),
            [0x34] = Conjure(0x86, 0x33, 0x100, 8, SpellAmount.Level(Mage), Hour),
            [0x18] = new SpellCastForm { Form = SpellForm.Slow, Sound = 0x43, MonsterImmunity = 0x100, MonsterFlag = PlacedObject.SlowBit },   // the type's immunity & 1
            [0x1a] = Hold(0x2a, 0x102, SpellAmount.Level(Mage).PlusDice(1, 4)),
            [0x19] = Hold(0x27, 0x108, SpellAmount.Level(Mage, mul: 2)),
            [0x5c] = Hold(0x28, 0x108, SpellAmount.Level(Cleric, mul: 2)),
            [0x29] = Hold(0x29, 0x110, SpellAmount.Level(Mage)),
            [0x67] = Of(SpellForm.PartyBuff, 0x3e, 2),
            [0x1c] = Missile(1),
            [0x15] = Missile(0),
            [0xf] = Missile(2),
            [0x28] = Missile(3),
            [0x16] = Missile(4),
            [0x56] = Conjure(0xa5, 0x38),
            [5] = Missile(6),
            [0x66] = OnMember(0x4000, 0xe, 2, SpellAmount.Fixed(0), 0x42, 0, firstSound: 0x3b),
            [0x7b] = new SpellCastForm { Form = SpellForm.OnMember, FirstSound = 0x3f, EffectMask = 0x7b, EffectIndex = 0x7b, Anim = 1, Duration = SpellAmount.Fixed(0), Sound = 0x42, Cure = true },
            [0xe] = Of(SpellForm.WizardLock, 0x49),
            [0xd] = Of(SpellForm.Knock, 0x32),
            [0x14] = Of(SpellForm.DispelMagic, 0x16),
            [0x65] = Of(SpellForm.DispelMagic, 0x17),
            [0x57] = Cure(0x57, 3, 0x10),
            [0x36] = Self(0x20000, 17, SpellAmount.Level(Cleric), Hour, 0x46, SpellCounter.SeeIllusions),
            [0x21] = Of(SpellForm.WizardEye, 0x48),
            [0x33] = new SpellCastForm { Form = SpellForm.DeathSpell, Damage = SpellAmount.Dice(4, 20), Sound = 0x12 },
            [0x1e] = new SpellCastForm { Form = SpellForm.Remark, Sound = 0x15, Line = 0x31d },
            [0x53] = Self(0x100000, 20, SpellAmount.Fixed(1), TenHours, 0x13, SpellCounter.DetectMagic),
            [0x58] = Of(SpellForm.TurnUndead),
            [0x5e] = new SpellCastForm { Form = SpellForm.Strength, EffectMask = 0x1000, Sound = 0x1a, Anim = 2 },
            [0x5f] = new SpellCastForm { Form = SpellForm.Dexterity, EffectMask = 0x2000, Sound = 0x19, Anim = 2 },
        };

        static void Area2(SpellTables t)
        {
            t.Branches = Branches();
            t.SlowPoison = 0x5d;                                            // SPELL_SLOW_POISON
            t.SlowPoisonEffect = 0x10;                                      // the effect number its cast passes (cast.c:1043, B045)
            t.ExplosionMissile = 10;                                        // strike.c: Flame Strike's record
            t.SingleTargetRay = 0xb;                                        // strike.c: the ray kind of one figure type ...
            t.SingleTargetType = 8;                                         // ... that type, spared by Death Spell too
            t.SingleTargetMaxHp = 10;
            t.SingleTargetLoss = 2;
            t.CastWhere = "where do you wish to cast the spell?";          // cast_data.c
            t.NoCreatures = "no visible creatures upon which to cast this spell.";
            t.PickCreature = "upon which creature is the spell to be cast? (esc aborts)";
            t.PickMember = "cast spell on which character?";
            t.FxAnims = FxAnims;
            t.FxDrawnTwice = 5;                                             // spell_play_fx: anim_index == 5
            t.FxSecondColumn = 0x21;
            t.TurnUndeadTable = TurnUndeadTable;
            t.RayWorldSoundKinds = new[] { 8, 0 };                          // spell_ray_fan: kind == 8 || kind == 0
            t.RayWorldSound = 0x19;
            t.KnockRemark = 0x320;
            t.RemarkingMember = StrahdParty.RandomAbleMember;
            t.DetectLabelPicture = 0x48;                                    // sprites.c: res_base_hud + 0x48
            t.DetectLabelTypesBelow = 0x22;                                 // MON_TYPE_HOSTILE_BELOW
            t.SpellItemFirst = 0x7e;                                        // ITEM_SPELL_FIRST, _LAST (spells.h)
            t.SpellItemLast = 0x86;
            t.BothHandsSpellItem = 0x80;
            t.AmmunitionSpellItem = 0xa5;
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

        /// <summary>
        /// The spell book screens and the game menu: their pictures past the HUD base and palettes (book.c
        /// spellbook_screen_priest, _mage, spellbook_draw_list; menu.c game_menu, MENU_ROW_HEIGHT), the lists' places and
        /// the words (menu_data.c).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu_data.c", "g_spellbook_list_pos, g_done, g_spell_level_fmt, g_spell_max_fmt, g_menu_entries")]
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_screen_priest, spellbook_screen_mage, spellbook_draw_list (the pictures and palettes)")]
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "game_menu (the strip's picture and places)")]
        static void Area4(SpellTables t)
        {
            t.Book = new SpellBookLayout
            {
                PriestPicture = 0x30, MagePicture = 0x32, Buttons = 0x4a, PriestPalette = 0xa, MagePalette = 0xb,
                ListRows = new[] { 0xf, 0xf, 0xf, 0xe1, 0xe1, 0xe1 },
                ListCols = new[] { 8, 0x6e, 0xd4, 8, 0x6e, 0xd4 },
                Done = "done", LevelFormat = "LEVEL {0}", MaxFormat = "({0} MAX)", Font = 1,
            };
            t.Menu = new GameMenuLayout
            {
                Picture = 0x49, EntryCols = 0x28, StripRows = 0x40, TextRow = 0x1b, Font = 1,
                Entries = new[] { "rest", "pray", "memorize", "automap", "load", "save", "quit", "options" },
            };
        }

        // ==== Stage "spells and rest", area 4: spell book screens, menu, presentation (end) ====

        // ==== Stage "title, menus and character creation", areas 1 and 2: the game menu's quit and options (begin) ====

        /// <summary>
        /// The game menu's quit question (menu_data.c g_quit_prompt) and the options screen's layout (menu.c options_draw,
        /// options_draw_background, options_drag_*, options_screen; menu_data.c g_option_labels, g_min, g_max,
        /// g_options_save_failed, g_game_opt_name): ten lines 30 rows apart from row 15, labels at column 15, controls from column 0x78,
        /// sliders over 0x90 + 10 per value (distancing 1), framed in colour 0x3d.
        /// </summary>
        static void TitleStage(SpellTables t)
        {
            t.Menu.QuitPrompt = "do you wish to quit?";
            t.Menu.Options = new OptionsLayout
            {
                Tiles = 0x35, Controls = 0x40,
                FirstRow = 0xf, RowStep = 0x1e, ClickRows = 0x19, LabelRow = 0x17, LabelCol = 0xf,
                ControlCol = 0x78, CheckBoxCols = 0xa8, SliderZeroCol = 0x90, SliderStep = 10,
                ClickSpeedMax = 9, DistancingMax = 0x80, PaletteMax = 14,
                StripRows = 0x19, StripCols = 0xc8,
                FrameRows = 0x18, FrameColour = 0x3d, FrameCols = new[] { 0x89, 0xaf, 0xbb },
                MinCol = 0x7c, MaxRightCols = new[] { 0xfc, 0x122, 0x12d },
                Min = "MIN", Max = "MAX", SaveFailed = "cannot save game options", FileName = "GAME.OPT", Font = 1,
                Labels = new[] { "Double Click Speed", "Floors", "Ceiling", "Sky", "Sprite Dithering", "Distancing", "Sound", "Music", "Palette Intensity", "Step Movement" },
            };
        }

        // ==== Stage "title, menus and character creation", areas 1 and 2: the game menu's quit and options (end) ====
    }
}
