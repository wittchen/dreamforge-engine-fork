// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's character creation: what the rules of Simulation/Creation do differently here, and the places and faces of
// its screens. The program is the game's first one (CODE.1); how its screens follow each other is MenzoCreationFlow's.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoCreation
    {
        /// <summary>
        /// The creation's tables. They are those of Strahd's Possession but for the starting equipment and the gnome's second classes.
        /// The program has rows for nine races, yet only the first six can be chosen: the rest are empty.
        /// </summary>
        [PortedFrom("menzo-code1", "0x000128d0, 0x000129b0, 0x00012a04, 0x00012ab8, 0x00012e5c, 0x00011790, 0x00013be0, 0x00031d64")]
        [OriginalBugKept("DF-E85", "as in Strahd's Possession, whose table this is (owner's decision of 19.12.2026): the cleric's row needs 2055 thousand points for level 18, not 2250",
                         "0x000128d0")]
        public static readonly CreationTables Tables = StrahdCreation.Tables.With(new StartEquipment[,]
        {
            {   // fighter
                new StartEquipment(0xaa, 0xc2, 0x1b8, 0x21, 0x2b, 0x1f4, 0x3f, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xab, 0xc6, 0x1b8, -1, 0x27, 0x30, 0x203, 0x3f, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(0xa7, 0xbc, 0x1b6, -1, 0x2b, 0x1fa, 0x3f, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(0xa8, 0xbe, 0x31, 0x1f, 0x1f9, 0x46, 0x24, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(0xab, 0xc4, 0x1b0, 0x22, 0x2a, 0x3e, 0x1f5, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(0xac, 0xc8, 0x1b8, -1, 0x2f, 0x30, 0x202, 0x40, -1, -1, -1, -1, -1, -1), // elf
            },
            {   // paladin
                new StartEquipment(0xab, 0xc6, 0x1ba, 0x22, 0x3c, 0x2b, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            },
            {   // ranger
                new StartEquipment(-1, 0xbe, 0x1b8, 0x20, 0x2b, 0x30, 0x204, 0x3f, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xa7, 0xbc, 0x1bb, 0x1f, 0x30, 0x206, 0x42, -1, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(0xa7, 0xbc, 0x1c4, -1, 0x28, 0x30, 0x205, 0x3f, -1, -1, -1, -1, -1, -1), // elf
            },
            {   // cleric
                new StartEquipment(0xa8, 0xbe, 0x1b2, 0x1f, 0x1ce, 0x12e, 0x121, 0x11d, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xab, 0xc6, 0x1b2, 0x22, 0x46, 0x12e, 0x11e, 0x40, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, 0xbc, 0x1b2, 0x1f, 0x51, 0x31, 0x1fd, 0x12e, 0x11c, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(0xa7, 0xbc, 0x25, 0x20, 0x31, 0x1fb, 0x12e, 0x122, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(0xab, 0xc4, 0x1bc, 0x21, -1, 0x127, 0x12e, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, 0xc8, 0x1b2, 0x21, 0x31, 0x1fc, 0x1ce, 0x12e, 0x11f, -1, -1, -1, -1, -1), // elf
            },
            {   // mage
                new StartEquipment(-1, 0x1d0, 0x1b4, -1, 0x34, 0x2b, 0x2b, 0x3f, 0xeb, 0xfc, -1, -1, -1, -1), // human
                new StartEquipment(-1, 0xb8, 0x1b4, -1, 0x34, 0x51, 0x2b, 0xed, 0xf7, 0x46, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, 0xb8, 0x1b4, -1, 0x34, 0x51, 0x46, 0x2f, 0xfb, 0xf4, -1, -1, -1, -1), // elf
            },
            {   // thief
                new StartEquipment(0xa7, 0x1d2, 0x1b6, -1, 0x32, 0x40, 0x2b, 0x2b, 0x3f, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xa7, 0xbc, 0x1b6, -1, 0x2f, 0x2f, 0x32, 0x3f, 0x46, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(0xa7, 0x1d2, -1, 0x1b6, 0x32, 0x31, 0x1fe, 0x40, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(0xa7, 0xbc, 0x1b6, -1, 0x32, 0x2f, 0xba, 0x3f, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(0xa7, 0x1d2, 0x1b6, -1, 0x32, 0x2b, 0x2b, 0x44, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, 0xbc, 0x27, -1, 0xba, 0x1be, 0x32, 0x30, 0x207, 0x3c, -1, -1, -1, -1), // elf
            },
            {   // fighter / thief
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xa7, 0x1d2, 0x1b8, 0x1f, 0x2f, 0x2f, 0x32, 0x3f, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(0xa7, 0xbc, 0x1b6, 0x1f, 0x2b, 0x32, 0x201, 0x3c, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(0xa7, 0xbc, 0x1b6, 0x1f, 0x32, 0x2b, 0x3c, 0x1f6, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(0xa7, 0xbc, 0x1b0, 0x1f, 0x32, 0x2b, 0x3e, 0x43, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, 0xbc, 0x1b8, -1, 0x30, 0x208, 0x32, 0x51, 0x2e, -1, -1, -1, -1, -1), // elf
            },
            {   // fighter / cleric
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xab, 0xc4, 0x1b2, 0x22, 0x1f8, 0x12e, 0x44, 0x11f, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(0xaa, 0xc2, 0x1b2, 0x21, 0x31, 0x1ff, 0x3f, 0x121, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(0xab, 0xc4, 0x1bc, 0x22, -1, 0x12e, 0x120, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            },
            {   // fighter / mage
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xa7, 0xbc, 0x28, -1, 0x34, 0x1c4, 0xfd, 0xeb, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(0xac, 0xc8, 0x1b8, -1, 0x34, 0x30, 0xea, 0xfe, 0x40, 0x209, -1, -1, -1, -1), // elf
            },
            {   // cleric / thief
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(0xa7, 0x1d2, 0x1b2, -1, 0x31, 0x200, 0x32, 0x1f7, 0x12e, 0x3e, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            },
            {   // ranger / cleric
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xab, 0xc4, 0x1b2, -1, 0x12e, 0x40, 0x1f, 0x127, -1, -1, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            },
            {   // cleric / mage
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(-1, 0xb8, -1, 0x1b4, 0x34, 0x1ce, 0x12e, 0xe7, 0xe1, 0x121, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            },
            {   // mage / thief
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(-1, 0x1d2, 0x1b4, -1, 0x34, 0x32, 0xb4, 0x3f, 0xe2, 0xe8, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, 0x1d2, 0x1b4, -1, 0x34, 0x2b, 0x2b, 0xb4, 0x32, 0xba, 0xed, 0xfa, -1, -1), // elf
            },
            {   // fighter / mage / thief
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xa7, 0x1d2, 0x1b8, -1, 0x34, 0x32, 0x3f, 0xfd, 0xf4, 0x1f, -1, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(0xa7, 0x1d2, 0x1b8, -1, 0x34, 0x32, 0x30, 0x20a, 0xf9, -1, -1, -1, -1, -1), // elf
            },
            {   // fighter / mage / cleric
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // human
                new StartEquipment(0xa7, 0xbc, 0x1ba, -1, 0x34, 0x122, 0x2f, 0x2f, 0x3c, 0xfe, 0x12e, -1, -1, -1), // half-elf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // halfling
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // gnome
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // dwarf
                new StartEquipment(-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1), // elf
            },
        }, SecondClasses());

        /// <summary>The second classes: Strahd's, but a gnome can only be a fighter and a thief.</summary>
        [PortedFrom("menzo-code1", "0x0003128c")]
        static bool[,,] SecondClasses()
        {
            const int gnome = 3;
            var allowed = (bool[,,])StrahdCreation.Tables.RaceClass2Allowed.Clone();
            for (int first = 0; first < 6; first++)
                for (int second = 0; second < 6; second++)
                    allowed[gnome, first, second] = first == CreationRules.ClassFighter && second == CreationRules.ClassThief
                                                 || first == CreationRules.ClassThief && second == CreationRules.ClassFighter;
            return allowed;
        }

        // ==== the screens' places: first row, first column, last row, last column, all inside ====

        /// <summary>A part of the screen that takes a click, its last row and column included.</summary>
        public readonly struct Area
        {
            public readonly int Row, Col, LastRow, LastCol;
            public Area(int row, int col, int lastRow, int lastCol) { Row = row; Col = col; LastRow = lastRow; LastCol = lastCol; }
            public bool Holds(int row, int col) => row >= Row && row <= LastRow && col >= Col && col <= LastCol;
        }

        /// <summary>The first of <paramref name="areas"/> that holds the place; -1 none.</summary>
        [PortedFrom("menzo-code1", "0x000113a0, 0x00011aac, 0x00012408")]
        public static int AreaAt(Area[] areas, int row, int col)
        {
            for (int k = 0; k < areas.Length; k++)
                if (areas[k].Holds(row, col)) return k;
            return -1;
        }

        /// <summary>The races' figures, by race.</summary>
        [PortedFrom("menzo-code1", "0x000310d4")]
        internal static readonly Area[] Races =
        {
            new Area(29, 132, 129, 188), new Area(156, 207, 256, 263), new Area(156, 57, 256, 113),
            new Area(29, 57, 129, 113), new Area(29, 207, 129, 263), new Area(156, 132, 256, 188),
        };

        /// <summary>The classes' figures, by class.</summary>
        [PortedFrom("menzo-code1", "0x00031134")]
        internal static readonly Area[] Classes =
        {
            new Area(94, 194, 195, 256), new Area(226, 88, 327, 150), new Area(226, 172, 327, 233),
            new Area(16, 129, 118, 191), new Area(94, 63, 195, 125), new Area(133, 129, 226, 191),
        };

        /// <summary>The faces' places on a page, by sex.</summary>
        [PortedFrom("menzo-code1", "0x00031834")]
        internal static readonly Area[][] Faces =
        {
            new[]
            {
                new Area(48, 50, 128, 98), new Area(48, 103, 128, 151), new Area(48, 155, 128, 203), new Area(48, 208, 128, 256),
                new Area(136, 50, 216, 98), new Area(136, 103, 216, 151), new Area(136, 155, 216, 203), new Area(136, 208, 216, 256),
                new Area(224, 50, 304, 98), new Area(224, 103, 304, 151), new Area(224, 155, 304, 203), new Area(224, 208, 304, 256),
            },
            new[]
            {
                new Area(48, 76, 128, 124), new Area(48, 128, 128, 176), new Area(48, 182, 128, 230),
                new Area(136, 50, 216, 98), new Area(136, 103, 216, 151), new Area(136, 155, 216, 203), new Area(136, 208, 216, 256),
                new Area(225, 76, 305, 124), new Area(225, 129, 305, 176), new Area(225, 182, 305, 230),
            },
        };

        /// <summary>The portrait at each place, by sex and page.</summary>
        [PortedFrom("menzo-code1", "0x00012468, 0x000125c4, 0x000319cc")]
        internal static readonly int[][][] FaceNumbers =
        {
            new[]
            {
                new[] { 32, 20, 8, 9, 6, 26, 14, 15, 18, 7, 19, 21 },
                new[] { 27, 1, 4, 31, 24, 16, 17, 3, 11, 23, 5, 34 },
                new[] { 22, 2, 25, 13, 29, 0, 33, 12, 35, 10, 28, 30 },
            },
            new[]
            {
                new[] { 22, 0, 19, 2, 23, 3, 9, 4, 25, 6 },
                new[] { 1, 17, 27, 14, 24, 7, 13, 26, 18, 11 },
                new[] { 15, 21, 12, 29, 10, 28, 8, 5, 20, 16 },
            },
        };

        /// <summary>The six abilities' lines on the page of the scores.</summary>
        [PortedFrom("menzo-code1", "0x00031cdc")]
        internal static readonly Area[] Abilities =
        {
            new Area(32, 179, 76, 271), new Area(80, 179, 124, 271), new Area(128, 179, 172, 271),
            new Area(176, 179, 220, 271), new Area(225, 179, 268, 271), new Area(272, 179, 317, 271),
        };

        // ==== rules of its own ====

        /// <summary>How often a click with a Shift key held counts.</summary>
        const int ShiftSteps = 0x96;

        /// <summary>
        /// A click on ability <paramref name="line"/> (0 to 5) or, with <see cref="CreationRules.StatLineHitPoints"/>, on the hit points:
        /// the left button raises by one, the right one lowers; with <paramref name="shift"/> it counts 150 times, which reaches
        /// the limit. A strength of 18 goes on in its percentile for one who has a class that may; lowered, the percentile
        /// goes first, and with its last point the score too. After each step the limits.
        /// </summary>
        [PortedFrom("menzo-code1", "0x000131ec, 0x00013248")]
        public static void AdjustStat(CreationState s, int line, int buttons, bool shift)
        {
            const int percent = CreationRules.AbilityStrengthPercent, rolled = CreationRules.Rolled;
            var m = s.Current;
            bool raise = (buttons & Mouse.ButtonLeft) != 0;
            for (int k = shift ? ShiftSteps : 1; k > 0; k--)
            {
                if (line == CreationRules.StatLineHitPoints) m.MaxHitPoints += raise ? 1 : -1;
                else if (line != CreationRules.AbilityStrength) m.SetAbility(line, rolled, m.Ability(line, rolled) + (raise ? 1 : -1));
                else if (raise)
                {
                    if (m.Ability(line, rolled) != 18) m.SetAbility(line, rolled, m.Ability(line, rolled) + 1);
                    else if (Exceptional(m)) m.SetAbility(percent, rolled, m.Ability(percent, rolled) + 1);
                }
                else
                {
                    if (m.Ability(percent, rolled) != 0) m.SetAbility(percent, rolled, m.Ability(percent, rolled) - 1);
                    if (m.Ability(percent, rolled) == 0) m.SetAbility(line, rolled, m.Ability(line, rolled) - 1);
                }
                CreationRules.ApplyLimits(s);
            }
        }

        // A paladin has no second class, so only the first place is asked for one.
        static bool Exceptional(CreationMember m)
        {
            if (m.Class(0) == CreationRules.ClassPaladin) return true;
            for (int k = 0; k < 3; k++)
                if (m.Class(k) == CreationRules.ClassFighter || m.Class(k) == CreationRules.ClassRanger) return true;
            return false;
        }

        /// <summary>An alignment as the two rings show it: <see cref="Law"/> 0 chaotic, 1 neutral, 2 lawful; <see cref="Good"/> 0 good, 1 neutral.</summary>
        public struct Rings
        {
            public int Law, Good;
            public Rings(int law, int good) { Law = law; Good = good; }

            /// <summary>The alignment's number in the character record.</summary>
            [PortedFrom("menzo-code1", "0x00011da8")]
            public int Alignment => (2 - Law) * 2 + Good;

            /// <summary>The next place of the outer ring (law) or of the inner one.</summary>
            public Rings Turned(bool law) => law ? new Rings((Law + 1) % 3, Good) : new Rings(Law, Good ^ 1);
        }

        /// <summary>The places a click on a ring turns through, the last one allowed; empty when no other place of that ring is.</summary>
        [PortedFrom("menzo-code1", "0x0001203c, 0x000120c0")]
        public static List<Rings> Turns(Rings from, bool law, bool[] allowed)
        {
            var way = new List<Rings>();
            for (var at = from.Turned(law); law ? at.Law != from.Law : at.Good != from.Good; at = at.Turned(law))
            {
                way.Add(at);
                if (allowed[at.Alignment]) return way;
            }
            way.Clear();
            return way;
        }

        /// <summary>The film of a turn that leaves <paramref name="from"/>: of the outer ring or the inner one.</summary>
        [PortedFrom("menzo-code1", "0x00011e74, 0x00031804, 0x0003181c")]
        internal static int TurnFilm(Rings from, bool law) => (law ? OuterTurns : InnerTurns)[from.Law * 2 + from.Good];
        static readonly int[] InnerTurns = { 7, 8, 9, 10, 11, 12 }, OuterTurns = { 14, 17, 15, 18, 13, 16 };
    }
}
