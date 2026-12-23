// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's character creation: the tables of the creation program CODE.1 (revenloft-re
// src/app/code1/main_data.c, src/game/chargen/cgrules.c, equipment_data.c) for the rules of Simulation/Creation.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdCreation
    {
        /// <summary>The creation program's tables: experience, race and class rules, ability limits, age, hit points, armour class, starting equipment and the cards' places.</summary>
        [PortedFrom("revenloft-re", "src/app/code1/main_data.c", "g_class_xp_table, g_race_ability_adjust, g_race_class_allowed, g_race_class2_allowed, g_class_ability_min, g_class_hit_die, g_card_pos")]
        [PortedFrom("revenloft-re", "src/game/chargen/cgrules.c", "g_chargen_rules")]
        [PortedFrom("revenloft-re", "src/game/chargen/equipment_data.c", "g_start_equipment")]
        [OriginalBugKept("DF-E85", "owner's decision of 19.12.2026 (found in the fork's reading of revenloft-re, the misprint of docs/PUBLISHABLE_FINDINGS.md F-15): the cleric's row needs 2055 thousand points for level 18, not 2250; no effect on the starting levels (35 thousand points at most)",
                         "src/app/code1/main_data.c:87-88")]
        public static readonly CreationTables Tables = new CreationTables
        {
            StartingXp = 35004,
            XpUnit = 1000,
            // fighter, paladin, ranger, cleric, mage, thief; levels 1 to 20
            ClassXp = new int[,]
            {
                { 0, 2, 4, 8, 16, 32, 64, 125, 250, 500, 750, 1000, 1250, 1500, 1750, 2000, 2250, 2500, 2750, 3000 },
                { 0, 2, 4, 9, 18, 36, 75, 150, 300, 600, 900, 1200, 1500, 1800, 2100, 2400, 2700, 3000, 3300, 3600 },
                { 0, 2, 4, 9, 18, 36, 75, 150, 300, 600, 900, 1200, 1500, 1800, 2100, 2400, 2700, 3000, 3300, 3600 },
                { 0, 1, 3, 6, 13, 27, 55, 110, 225, 450, 675, 900, 1125, 1350, 1575, 1800, 2025, 2055, 2475, 2700 },
                { 0, 2, 5, 10, 20, 40, 60, 90, 135, 250, 375, 750, 1125, 1500, 1875, 2250, 2625, 3000, 3375, 3750 },
                { 0, 1, 2, 5, 10, 20, 40, 70, 110, 160, 220, 440, 660, 880, 1100, 1320, 1540, 1760, 1980, 2200 },
            },
            // human, half-elf, halfling, gnome, dwarf, elf; strength, dexterity, constitution, intelligence, wisdom, charisma
            RaceAbilityAdjust = new int[,]
            {
                { 0, 0, 0, 0, 0, 0 },
                { 0, 0, 0, 0, 0, 0 },
                { -1, 1, 0, 0, 0, 0 },
                { 0, 0, 0, 1, -1, 0 },
                { 0, 0, 1, 0, 0, -1 },
                { 0, 1, -1, 0, 0, 0 },
            },
            RaceClassAllowed = Flags(new int[,]
            {
                { 1, 1, 1, 1, 1, 1 },
                { 1, 0, 1, 1, 1, 1 },
                { 1, 0, 0, 1, 0, 1 },
                { 1, 0, 0, 1, 0, 1 },
                { 1, 0, 0, 1, 0, 1 },
                { 1, 0, 1, 1, 1, 1 },
            }),
            // [race, first class, second class]
            RaceClass2Allowed = Flags(new int[,,]
            {
                {
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                },
                {
                    { 0, 0, 0, 1, 1, 1 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 1, 0, 0 },
                    { 1, 0, 1, 0, 1, 0 },
                    { 1, 0, 0, 1, 0, 1 },
                    { 1, 0, 0, 0, 1, 0 },
                },
                {
                    { 0, 0, 0, 0, 0, 1 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 1, 0, 0, 0, 0, 0 },
                },
                {
                    { 0, 0, 0, 1, 0, 1 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 1, 0, 0, 0, 0, 1 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 1, 0, 0, 1, 0, 0 },
                },
                {
                    { 0, 0, 0, 1, 0, 1 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 1, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 1, 0, 0, 0, 0, 0 },
                },
                {
                    { 0, 0, 0, 0, 1, 1 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 0, 0, 0, 0, 0, 0 },
                    { 1, 0, 0, 0, 0, 1 },
                    { 1, 0, 0, 0, 1, 0 },
                },
            }),
            // [ability, column]: the class code is the column; columns 6 to 14 are never read (B003)
            ClassAbilityMin = new int[,]
            {
                { 9, 12, 13, 0, 0, 0, 9, 9, 9, 0, 13, 0, 0, 9, 9 },
                { 0, 0, 13, 0, 0, 9, 9, 0, 0, 9, 13, 0, 9, 9, 0 },
                { 0, 9, 14, 0, 0, 0, 0, 0, 0, 0, 14, 0, 0, 0, 0 },
                { 0, 0, 0, 0, 9, 0, 0, 0, 9, 0, 0, 9, 9, 9, 9 },
                { 0, 13, 14, 9, 0, 0, 0, 9, 0, 9, 14, 9, 0, 0, 9 },
                { 0, 17, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
            },
            ClassHitDie = new[] { 10, 10, 10, 8, 4, 6 },
            ConHpAdjust = new int[,]
            {
                { -3, -2, -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5 },
                { -3, -2, -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 2, 2, 2 },
            },
            RaceAbilityMin = new int[,]
            {
                { 3, 3, 3, 3, 3, 3 },
                { 3, 6, 6, 4, 3, 3 },
                { 7, 7, 10, 6, 3, 3 },
                { 6, 3, 8, 6, 3, 3 },
                { 8, 3, 11, 3, 3, 3 },
                { 3, 6, 7, 8, 3, 8 },
            },
            RaceAbilityMax = new int[,]
            {
                { 18, 18, 18, 18, 18, 18 },
                { 18, 18, 18, 18, 18, 18 },
                { 18, 18, 18, 18, 17, 18 },
                { 18, 18, 18, 18, 18, 18 },
                { 18, 17, 18, 18, 18, 17 },
                { 18, 18, 18, 18, 18, 18 },
            },
            AgeBase = new[] { 15, 15, 20, 60, 40, 100 },
            AgeDice = new[] { 1, 1, 3, 3, 5, 5 },
            AgeSides = new[] { 4, 6, 4, 12, 6, 6 },
            DexAcAdjust = new[] { 5, 5, 4, 3, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, -1, -2, -3, -4, -4 },
            // the class combination (CreationRules.ClassCombo) by race; head, body, main hand, off hand, then the pack
            StartEquipment = Rows(
            // fighter
            new StartEquipment(0x1b, 0xe, 0xfc, -1, 0x2b, 0x12e, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(0x1e, 0xe, 0xfc, -1, 0x2f, 0x3c, -1, -1, -1, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(0xf0, 0xc, 0xfb, -1, 0x3c, 0x132, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(0x1a, 0xee, 0x27, 0x21, 0x31, 0x12f, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(0x1e, 0xe, 0xf4, -1, 0x3c, 0x130, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(0x1c, 0xe, 0xfc, -1, 0x2b, 0x30, 0x131, -1, -1, -1, -1, -1, -1, -1), // elf
            // paladin
            new StartEquipment(0x1e, 0xe, 0xfe, 0x22, 0x133, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            // ranger
            new StartEquipment(0x1a, 0xec, 0xfc, 0x21, 0x27, 0x30, 0x134, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(0x1a, 0xec, 0xfc, 0x21, 0x27, 0x2f, 0x2f, 0x2f, 0x136, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(0x1a, 0xc, 0xfc, 0x22, 0x102, 0x30, 0x135, -1, -1, -1, -1, -1, -1, -1), // elf
            // cleric
            new StartEquipment(0x1b, 0x5d, 0x22, 0x25, 0xdc, 0xdf, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(0x1b, 0x5d, 0xf6, -1, 0xcb, 0xcb, -1, -1, -1, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, 0x8, 0x25, -1, 0x31, 0xdc, 0xdc, 0x138, 0x139, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, 0x8, 0x25, 0x22, 0x31, 0xce, 0xdc, 0xdd, 0x137, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(0x1b, 0xc, 0x100, 0x21, 0xd9, 0x3c, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(0x1c, 0x5d, 0xf8, 0x22, 0xd9, 0xdc, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            // mage
            new StartEquipment(-1, 0xa, -1, -1, 0xa6, 0x46, 0x51, 0x102, 0xa7, 0xae, 0x3c, -1, -1, -1), // human
            new StartEquipment(-1, 0xa, 0x26, -1, 0xa6, 0x51, 0x46, 0x2b, 0xb5, 0x3c, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, 0xa, 0xf8, -1, 0xa6, 0x51, 0x2b, 0xbb, 0x3c, 0x13a, -1, -1, -1, -1), // elf
            // thief
            new StartEquipment(0xf0, 0xec, 0x27, -1, 0xf8, 0x32, 0x40, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(0x1a, 0xc, 0x2f, 0x21, 0xfa, 0x32, 0x3c, -1, -1, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(0x1a, 0xc, 0xfa, -1, 0x32, 0x3c, 0x3e, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(0x1a, 0xc, 0xf9, -1, 0x56, 0x32, 0x3c, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(0xf0, 0xc, 0x102, -1, 0x46, 0x2a, 0x32, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, 0xc, 0x30, -1, 0x51, 0x46, 0xfa, 0x2b, 0x32, 0x13b, -1, -1, -1, -1), // elf
            // fighter / thief
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(0x1a, 0xec, 0x21, 0xfd, 0x2f, 0x3f, 0x1e, 0x32, -1, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(0xf0, 0xc, 0xfa, -1, 0x32, 0x3c, 0x40, 0x13e, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(0x1a, 0xec, 0xfa, -1, 0x31, 0x32, 0x3c, 0x3c, 0x13c, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(0xf0, 0xc, 0xf4, 0xf2, 0x2b, 0x32, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, 0xec, 0xfc, -1, 0x2b, 0x30, 0x46, 0x32, 0x13d, -1, -1, -1, -1, -1), // elf
            // fighter / cleric
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(0x1b, 0xe, 0xf6, -1, 0x3c, 0xdc, 0x140, -1, -1, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(0x1a, 0xee, 0x22, 0xf6, 0x31, 0xce, 0xdc, 0x13f, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(0x1e, 0xe, 0x100, -1, 0x3c, 0x3c, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            // fighter / mage
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(-1, 0xa, -1, -1, 0xa6, 0x2f, 0x46, 0x3c, 0x51, 0x46, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, 0xa, 0xfc, -1, 0xa6, 0x30, 0xbb, 0x3f, 0x141, 0x142, 0x51, 0x46, -1, -1), // elf
            // cleric / thief
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(0x1a, 0xc, 0x30, -1, 0xf8, 0x149, 0x32, 0xdc, 0xdc, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(0x1e, 0xec, 0x26, -1, 0x31, 0xce, 0xdc, 0xd3, 0x56, 0x32, 0x143, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            // ranger / cleric
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(-1, 0xec, 0x21, 0xf6, 0xdc, 0xdc, 0x144, 0x145, -1, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            // cleric / mage
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(-1, 0x5d, 0x25, -1, 0xa6, 0xdc, 0xf8, 0xac, -1, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            // mage / thief
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(0x1a, 0xc, 0xfa, -1, 0xa6, 0x2f, 0x32, 0x3c, 0x26, -1, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, 0xec, 0x2b, -1, 0xa6, 0xbb, 0x3c, 0xfa, 0x30, 0x32, 0x148, 0x146, -1, -1), // elf
            // fighter / mage / thief
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(-1, 0x5d, -1, 0xfa, 0xa6, 0x2f, 0x3c, 0x26, 0x32, 0x51, -1, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, 0x5d, -1, 0xfc, 0xa6, 0x2b, 0x30, 0xbb, 0x3c, 0x32, 0x147, 0x51, -1, -1), // elf
            // fighter / mage / cleric
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
            new StartEquipment(-1, 0x5d, -1, 0x100, 0xa6, 0x3c, 0x46, 0x26, 0xb5, 0xcb, 0x51, -1, -1, -1), // half-elf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
            new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1) // elf
            ),
            // the nine cards of a screen, then the six panels of the sheet column (screen rows, columns)
            CardRow = new[] { 13, 67, 91, 91, 67, 13, 91, 91, 91, 276, 276, 276, 276, 276, 276 },
            CardColumn = new[] { 3, 56, 109, 162, 215, 268, 83, 136, 189, 3, 56, 109, 162, 215, 268 },
            CardRows = 0x7A,
            CardColumns = 0x30,
            BackRow = 0x114, BackRowEnd = 0x18E, BackColumn = 0x10C, BackColumnEnd = 0x13C,
            AcceptRowCard = 13, AcceptColumnCard = 4,
        };

        // ==== Stage "title, menus and character creation", area 4: the creation's screens (begin) ====

        /// <summary>
        /// The creation program's screens: its pictures in RES7, its strings in T, the sheet's and the panels' places, the
        /// portraits, the colour tables' ranges, the title animation, palette 8 and the title's music and sounds.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_deal_cards, chargen_flip_cards, chargen_draw_sheet_panel, chargen_step_portrait, chargen_step_review, chargen_edit_name, chargen_title_animation")]
        [PortedFrom("revenloft-re", "src/game/chargen/state.c", "g_chargen")]
        [PortedFrom("revenloft-re", "src/app/code1/main_data.c", "g_msg_click_accept")]
        [NotOriginal(NotOriginalKind.Addition, "the owner's decision, 20.12.2026 (after -card-pace 1 in the player build): each picture of the cards' animations stands 1 tick, half a frame of the main loop; the original showed them as fast as it drew them")]
        public static readonly CreationLayout Layout = new CreationLayout
        {
            Group = 7, FaceGroup = 1, Palette = 8, CardFont = 0, MessageFont = 1,
            FrameTicks = 1,
            BackgroundUpper = 0x18, BackgroundLower = 0x19, BackgroundLowerRow = 0xc8,
            MessageBar = 0x2a, MessageRow = 5, MessageCol = 0, MessageSpan = 0x140, MessageRows = 0x14,
            CardBlank = 0x15, CardBack = 0x1e, LabelCard = 0x1a, NarrowCard = 0x17,
            ClassIcon = 6, SexIcon = 0xc, AlignIcon = 0xe, Frame = 0x14, FaceRow = 0x15, FaceCopyRows = 0x50,
            Reroll = 0x16, Edit = 0x2e, Plus = 0x2c, Minus = 0x2d, Keep = 0x2f, Delete = 0x30,
            FlyerFrames = new[] { 0x15, 0x27, 0x28, 0x29, 0x28, 0x27, 0x15, 0x27, 0x28, 0x29, 0x28, 0x27 },
            FlyerFlip = new[] { false, false, false, false, true, true, false, false, false, false, true, true },
            FlyerStartRow = -0x38, FlyerStartCol = 0xa0, FlyerSteps = 12,                       // chargen_deal_cards: fly_x, fly_y, j < 12
            SheetRow = 0x114, SheetSexCol = 3, SheetRaceCol = 0x38, SheetClassCol = 0x6d, SheetAlignmentCol = 0xa2, SheetPortraitCol = 0xd7, SheetStatsCol = 0x10c,
            SheetClassRowStep = 0x14, SheetClassColStep = 1, SheetCopyRow = 0xec, SheetCopyRows = 0xa4,   // chargen_draw_sheet_panel (SHEET_X - k * 0x14, SHEET_ROW_CLASS - k), chargen_flip_cards
            PanelRow = 0x5b, PanelCol = 0x88, EditCardCol = 0xbd,
            NameRow = 0x93, NameMax = 15, NameWidth = 0x30, NameBlinkTicks = 9, NameCursorOn = 0, NameCursorOff = 0x5f,
            Highlight = 0x5a, HighlightFrom = 8,
            FacesPerSex = 0x17, FaceCount = 0x2e, FacesPerPage = 6, FacesOffered = 0x12, FaceBlocked = 0x11,
            GreyRamp = 0x1c, MatchRange = 0xf,
            TextMemberEmpty = 0, TextBothMade = 1, TextLeave = 2,
            TextBackSex = 8, TextBackRace = 9, TextBackClass = 0xa, TextBackClassAgain = 0xb, TextBackAlignment = 0xc, TextBackPortrait = 0xd, TextBackReview = 0xe,
            TextAccept = 3, TextMore = 4, TextEditBack = 3,
            MessageSex = 0x26, MessageRace = 0x27, MessageClass = 0x28, MessageAlignment = 0x29, MessagePortrait = 0x2a,
            MessageEdit = 0x2c, MessageKeep = 0x2d, MessageName = 0x2e,
            MessageClickAccept = 0x2b, ClickAccept = "\"CLICK ON ATTRIBUTE CARD TO ACCEPT\"",
            TextStatLabel = 0x2f,
            TitleUpper = 0x1b, TitleLower = 0x1c, SignFixed = 0x3b, SignSwing = 0x3c, SignTurn = 0x3d, SignRow = 0xe5,
            Piece = 0x31, PieceRow = 0x15f, PieceCol = 0x74,
            LogoFrames = new[] { 0x36, 0x37, 0x38, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3a }, LogoRow = 0x96, LogoCol = 0x8c,
            BandFirst = 0x32, BandSecond = 0x33, BandFirstCol = 0x95, BandSecondCol = 0xb2,
            TitleGrab = (0xe5, 0, 0xaa, 0x50), BackdropFirst = (0x96, 0x8c, 0xe2, 0x68), BackdropSecond = (0x96, 0x8c, 0xd8, 0x68),
            TitleTicks = 2, TitleBandFrames = 0x19, TitleBandSoundAt = 0xf, TitleLogoSoundAt = 1,   // chargen_title_animation
            TitleMusic = 0x18, TitleSoundLogo = 0xd, TitleSoundBand = 0xc,
        };

        // ==== Stage "title, menus and character creation", area 4: the creation's screens (end) ====

        // A table of 0 and 1 as the rules read it.
        static bool[,] Flags(int[,] v)
        {
            var b = new bool[v.GetLength(0), v.GetLength(1)];
            for (int i = 0; i < v.GetLength(0); i++) for (int j = 0; j < v.GetLength(1); j++) b[i, j] = v[i, j] != 0;
            return b;
        }

        static bool[,,] Flags(int[,,] v)
        {
            var b = new bool[v.GetLength(0), v.GetLength(1), v.GetLength(2)];
            for (int i = 0; i < v.GetLength(0); i++) for (int j = 0; j < v.GetLength(1); j++) for (int k = 0; k < v.GetLength(2); k++) b[i, j, k] = v[i, j, k] != 0;
            return b;
        }

        // The 90 rows of the equipment table, six races per class combination.
        internal static StartEquipment[,] Rows(params StartEquipment[] rows)
        {
            var t = new StartEquipment[15, 6];
            for (int i = 0; i < rows.Length; i++) t[i / 6, i % 6] = rows[i] ?? new StartEquipment(-1, -1, -1, -1);
            return t;
        }
    }
}
