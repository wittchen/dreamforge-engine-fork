// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's item tables, the program's data (revenloft-re src/game/ui/inventory_data.c,
// src/game/combat/cmbtable.c), and the item numbers its rules name (include/codes.h ITEM_*, the item_is_* tests of
// src/game/items/use.c and src/game/ui/inventory.c, src/game/items/invrules.c).
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdItems
    {
        static ItemTables Build()
        {
            var t = new ItemTables
            {
                DexAdjust = DexAdjust, EncumbranceLimits = EncumbranceLimits, XpTable = XpTable,
                DollMedium = DollMedium, DollSmall = DollSmall,
                HandSpellFirst = 0x7E, HandSpellLast = 0x86,
                MageScrollFirst = 0xA7, MageScrollLast = 0xC9, PriestScrollFirst = 0xCA, PriestScrollLast = 0xE4, PriestScrollExtra = 0x12D,
                Bow = 0x30, Sling = 0x31, Bracers = 0x51, DexterityGloves = 0x53, StrengthGloves = 0x54,
                ProtectionRing = 0x46, SpellSlotRing = 0x48,
                HandEffectItem = 0x67, HandItemEffect = 0x400000,
                AnyContainerItem = 0x50, AnyContainerType = 0x14,
                QuestBook = 0x35, QuestPieceFirst = 0x61, QuestPieceLast = 0x64,
                MageItem = StrahdParty.KeptOnDrop,
                Daggers = new[] { 0x2B, 0x59, 0x68, 0x9F, 0x102, 0x103 },
                ThrowableItems = new[] { 0x2E, 0x2F, 0x41, 0x57, 0x59, 0x5A },
                ThiefWeapons = new[] { 0x30, 0x29, 0xFE, 0xFF, 0x28, 0xFC, 0xFD, 0x27, 0xFA, 0xFB, 0x26, 0xF8, 0xF9 },
                MageWeapons = new[] { 0x31, 0x5B, 0x26, 0xF8, 0xF9 },
                // item_is_key: in S's item data these thirteen are quivers, which go into the key slot.
                KeySlotItems = new[] { 6, 0x109, 0x10E, 0x120, 0x127, 0x131, 0x134, 0x135, 0x13B, 0x13D, 0x141, 0x146, 0x147 },
                ElvenChain = new[] { 0x10, 0x5F },
                ThiefArmour = new[] { 0x10, 0x5F, 0xC, 0xEC, 0xEE },
                ScrollCaseRefuses = new[] { 0x114, 0x115, 0x128 },
                ReturningWeapons = new[] { 0x57, 0x59 },
                FieryOil = 0x41,
                HitEndsFlight = new[] { 0x58, 0x5A },
                ReversedInFlight = new[] { 0x24, 0x25, 0xF4, 0xF5, 0xF6, 0xF7, 0x2A, 0x100, 0x101, 0x65, 0x69 },
                Texts = new ItemTexts
                {
                    InventoryFull = "NOT ENOUGH SPACE IN INVENTORY.",
                    NoQuiver = "YOU DO NOT HAVE A QUIVER EQUIPPED",
                    NoArrows = "YOU DO NOT HAVE ANY ARROWS IN YOUR QUIVER",
                    NoStones = "YOU HAVE NO STONES IN YOUR POUCH",
                    NeedSlingStone = "YOU MUST HOLD A SLING STONE OR SLING POUCH IN THE OTHER HAND.",
                    NoHealingNeeded = "{0} does not need healing.",
                    FeelsBetter = "{0} feels better.",
                    NoOintmentNeeded = "{0} does not need keoghtom's ointment",
                },
            };
            for (int i = 0; i < t.StartCharges.Length; i++) t.StartCharges[i] = 12;
            int n = ContainerRows.GetLength(0);
            t.Containers = new ContainerType[n];
            for (int k = 0; k < n; k++)
            {
                var c = new ContainerType
                {
                    Capacity = ContainerRows[k, 0], SlotsPerColumn = ContainerRows[k, 1], MaxWeight = ContainerRows[k, 2],
                    SlotY0 = ContainerRows[k, 3], Kind = ContainerRows[k, 4], StartMask = ContainerRows[k, 6],
                };
                c.StartSlots = new int[c.Capacity];
                System.Array.Copy(SlotStore, ContainerRows[k, 5], c.StartSlots, 0, c.Capacity);
                t.Containers[k] = c;
            }
            return t;
        }

        // g_container_types: capacity, slots per column, weight limit, row of the first slot, kind, the slot list's start in the store, mask.
        static readonly int[,] ContainerRows =
        {
            { 4, 2, 0x8, 14, 0, 0, 0 },
            { 8, 4, 0x1E, 5, 1, 36, 0 },
            { 8, 4, 0x64, 5, 2, 84, 0 },
            { 8, 4, 0x7F, 5, 3, 188, 0 },
            { 6, 3, 0x7F, 14, 4, 252, 0 },
            { 6, 3, 0x7F, 14, 5, 300, 0 },
            { 8, 4, 0x7F, 5, 6, 318, 0 },
            { 6, 3, 0x7F, 14, 4, 258, 0 },
            { 8, 4, 0x7F, 5, 6, 326, 0 },
            { 8, 4, 0x64, 5, 2, 92, 0 },
            { 4, 2, 0x8, 14, 0, 4, 0 },
            { 8, 4, 0x7F, 5, 6, 334, 0 },
            { 8, 4, 0x64, 5, 2, 100, 0 },
            { 6, 3, 0x7F, 14, 5, 306, 0 },
            { 8, 4, 0x64, 5, 2, 108, 0 },
            { 4, 2, 0x8, 14, 0, 8, 0 },
            { 8, 4, 0x64, 5, 2, 116, 0 },
            { 4, 2, 0x8, 14, 0, 12, 0 },
            { 8, 4, 0x64, 5, 2, 124, 0 },
            { 8, 4, 0x7F, 5, 3, 196, 0 },
            { 8, 4, 0xFF, 5, 1, 430, 0 },
            { 8, 4, 0x64, 5, 2, 132, 0 },
            { 8, 4, 0x64, 5, 2, 140, 0 },
            { 8, 4, 0x64, 5, 2, 148, 0 },
            { 6, 3, 0x7F, 14, 5, 312, 0 },
            { 8, 4, 0x7F, 5, 6, 342, 0 },
            { 8, 4, 0x64, 5, 2, 156, 0 },
            { 4, 2, 0x8, 14, 0, 16, 0 },
            { 6, 3, 0x7F, 14, 4, 264, 0 },
            { 8, 4, 0x7F, 5, 6, 350, 0 },
            { 8, 4, 0x64, 5, 2, 164, 0 },
            { 8, 4, 0x64, 5, 2, 172, 0 },
            { 8, 4, 0x1E, 5, 1, 44, 0 },
            { 8, 4, 0x64, 5, 2, 180, 0 },
            { 8, 4, 0x1E, 5, 1, 52, 0 },
            { 8, 4, 0x7F, 5, 3, 204, 0 },
            { 8, 4, 0x1E, 5, 1, 60, 0 },
            { 8, 4, 0x7F, 5, 6, 358, 0 },
            { 4, 2, 0x8, 14, 0, 20, 0 },
            { 8, 4, 0x1E, 5, 1, 68, 0 },
            { 8, 4, 0x7F, 5, 6, 366, 0 },
            { 8, 4, 0x7F, 5, 6, 374, 0 },
            { 4, 2, 0x8, 14, 0, 24, 0 },
            { 8, 4, 0x7F, 5, 3, 212, 0 },
            { 8, 4, 0x7F, 5, 3, 220, 0 },
            { 6, 3, 0x7F, 14, 4, 270, 0 },
            { 6, 3, 0x7F, 14, 4, 276, 0 },
            { 8, 4, 0x7F, 5, 6, 382, 0 },
            { 8, 4, 0x7F, 5, 3, 228, 0 },
            { 8, 4, 0x7F, 5, 6, 390, 0 },
            { 4, 2, 0x8, 14, 0, 28, 0 },
            { 8, 4, 0x7F, 5, 3, 236, 0 },
            { 8, 4, 0x1E, 5, 1, 76, 0 },
            { 8, 4, 0x7F, 5, 6, 398, 0 },
            { 6, 3, 0x7F, 14, 4, 282, 0 },
            { 8, 4, 0x7F, 5, 3, 244, 0 },
            { 4, 2, 0x8, 14, 0, 32, 0 },
            { 6, 3, 0x7F, 14, 4, 288, 0 },
            { 8, 4, 0x7F, 5, 6, 406, 0 },
            { 8, 4, 0x7F, 5, 6, 414, 0 },
            { 6, 3, 0x7F, 14, 4, 294, 0 },
            { 8, 4, 0x7F, 5, 6, 422, 0 },
        };

        // The slot store behind g_dex_adj: the start contents of every container type's slot list (-1 empty).
        static readonly int[] SlotStore =
        {
            0x47, -1, -1, -1, -1, -1, -1, -1, 0x46, -1, -1, -1, 0x45, -1, -1, -1,
            0x46, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, 0x5D, -1, 0xB5, 0xB6, 0xCA, 0xDF, -1, -1, 0x3C, 0x3F, 0x41, 0x41,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, 0x2F, 0x2F, 0x2F, 0x2F, 0x3, 0x3F, 0x3C, 0x41, 0x3F, 0x3F, 0x3F, 0x41,
            -1, -1, -1, -1, 0xE, 0x28, -1, -1, -1, -1, -1, -1, 0x5D, 0xA, 0x112, -1,
            -1, -1, -1, -1, 0x42, 0x3D, -1, -1, -1, -1, -1, -1, 0xD5, 0xD6, 0xD7, 0x5D,
            -1, -1, -1, -1, 0x3C, 0x3C, 0x1B, -1, -1, -1, -1, -1, 0x7C, 0x44, 0x3E, -1,
            -1, -1, -1, -1, 0x5D, 0x2B, 0xDC, 0xC4, 0x11D, -1, -1, -1, 0x1B, 0x3F, 0x3F, 0xDC,
            0x3C, 0x1A, 0x2F, 0x2F, 0x42, 0xD9, 0xE0, 0xDB, -1, -1, -1, -1, 0xC5, 0x3F, 0x3C, -1,
            -1, -1, -1, -1, 0x44, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, 0x3A, 0x3A, 0x3A, 0x56, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A,
            0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A,
            0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A,
            0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, 0x3A, -1, -1, -1, -1,
            -1, -1, 0xC9, -1, -1, -1, -1, -1, 0xD2, 0xCB, 0xCD, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, 0x39, 0x39,
            0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x58, 0x58, 0x58, 0x58, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39,
            0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39,
            0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39,
            0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39,
            0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39,
            0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0x39, 0xA4, 0xA4,
            0xA4, 0xA4, 0xA4, 0xA4, 0xA4, 0xA4,
        };

        // g_dex_adj: entry n - 1 for a dexterity of n.
        static readonly int[] DexAdjust = { 5, 5, 4, 3, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, -1, -2, -3, -4, -4, 0 };

        // g_xp_table[6][20]: thousands of experience points per level.
        static readonly int[,] XpTable =
        {
            { 0, 2, 4, 8, 16, 32, 64, 125, 250, 500, 750, 1000, 1250, 1500, 1750, 2000, 2250, 2500, 2750, 3000 },
            { 0, 2, 4, 9, 18, 36, 75, 150, 300, 600, 900, 1200, 1500, 1800, 2100, 2400, 2700, 3000, 3300, 3600 },
            { 0, 2, 4, 9, 18, 36, 75, 150, 300, 600, 900, 1200, 1500, 1800, 2100, 2400, 2700, 3000, 3300, 3600 },
            { 0, 1, 3, 6, 13, 27, 55, 110, 225, 450, 675, 900, 1125, 1350, 1575, 1800, 2025, 2055, 2475, 2700 },
            { 0, 2, 5, 10, 20, 40, 60, 90, 135, 250, 375, 750, 1125, 1500, 1875, 2250, 2625, 3000, 3375, 3750 },
            { 0, 1, 2, 5, 10, 20, 40, 70, 110, 160, 220, 440, 660, 880, 1100, 1320, 1540, 1760, 1980, 2200 },
        };

        // g_encumbrance_limits[22][5]: pounds, row = strength - 2.
        static readonly int[,] EncumbranceLimits =
        {
            { 1, 2, 3, 4, 6 },
            { 5, 6, 7, 9, 10 },
            { 10, 13, 16, 19, 25 },
            { 10, 13, 16, 19, 25 },
            { 20, 29, 38, 46, 55 },
            { 20, 29, 38, 46, 55 },
            { 35, 50, 65, 80, 90 },
            { 35, 50, 65, 80, 90 },
            { 40, 58, 76, 96, 110 },
            { 40, 58, 76, 96, 110 },
            { 45, 69, 93, 117, 140 },
            { 45, 69, 93, 117, 140 },
            { 55, 85, 115, 145, 170 },
            { 55, 85, 115, 145, 170 },
            { 70, 100, 130, 160, 195 },
            { 85, 121, 157, 193, 220 },
            { 110, 149, 188, 227, 255 },
            { 135, 174, 213, 252, 280 },
            { 160, 199, 238, 277, 305 },
            { 185, 224, 263, 302, 330 },
            { 235, 274, 313, 352, 380 },
            { 335, 374, 413, 452, 480 },
        };

        // g_doll_hotspots_medium: slot, buttons, x0, y0, x1, y1 (the bytes as ints; the last int is cut to three bytes in the original's array).
        static readonly DollHotspot[] DollMedium =
        {
            new DollHotspot(17, 1, 128, 30, 153, 49),
            new DollHotspot(18, 1, 154, 34, 170, 44),
            new DollHotspot(16, 1, 154, 27, 291, 52),
            new DollHotspot(19, 1, 130, 17, 163, 31),
            new DollHotspot(20, 1, 178, 16, 195, 27),
            new DollHotspot(20, 1, 178, 52, 195, 63),
            new DollHotspot(12, 1, 248, 3, 279, 18),
            new DollHotspot(13, 1, 248, 61, 279, 76),
            new DollHotspot(14, 1, 110, 3, 291, 26),
            new DollHotspot(15, 1, 110, 53, 291, 76),
        };

        // g_doll_hotspots_small: slot, buttons, x0, y0, x1, y1 (the bytes as ints; the last int is cut to three bytes in the original's array).
        static readonly DollHotspot[] DollSmall =
        {
            new DollHotspot(17, 1, 146, 30, 171, 49),
            new DollHotspot(18, 1, 172, 34, 188, 44),
            new DollHotspot(16, 1, 172, 27, 291, 52),
            new DollHotspot(19, 1, 148, 17, 181, 31),
            new DollHotspot(20, 1, 196, 16, 213, 27),
            new DollHotspot(20, 1, 196, 52, 213, 63),
            new DollHotspot(12, 1, 248, 3, 279, 18),
            new DollHotspot(13, 1, 248, 61, 279, 76),
            new DollHotspot(14, 1, 128, 3, 291, 26),
            new DollHotspot(15, 1, 128, 53, 291, 76),
        };


        // ---- The rules of the item uses with the game's own numbers (src/game/items/itemrule.c) ----

        /// <summary>The missile a charged wand fires: 6 for 0x4E, 3 for 0x4D, 0x14E and 0x14F, else 0.</summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "item_wand_missile")]
        public static int WandMissile(int item) => item == 0x4E ? 6 : item == 0x4D || item == 0x14E || item == 0x14F ? 3 : 0;

        /// <summary>The monster type the holding staff does not hold.</summary>
        public const int StaffImmune = 8;
        /// <summary>The monster flag of a held monster.</summary>
        public const int MonsterHeld = 8;

        /// <summary>The staff holds monster <paramref name="monster"/>: unless it is of type 8 it gets flag 8 and a timer of 0 .. 4 times 180 ticks.</summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "item_staff_hold")]
        public static void StaffHold(GameState g, int monster)
        {
            var m = g.Here.Monsters[monster];
            if (m.Type == StaffImmune) return;
            m.Flags |= MonsterHeld;
            m.Timer = (int)((uint)(g.Random.Next() * 5) >> 15) * 180;
        }

        /// <summary>Potions with an effect over time: fire resistance, giant strength, speed.</summary>
        public const int PotionFireResistance = 0x3D, PotionGiantStrength = 0x3E, PotionSpeed = 0x40;
        const int FireResistEffect = 0x80000, SpeedEffect = 0x1000000, TicksPerTenHours = 0x2A30;

        /// <summary>
        /// Member <paramref name="member"/> drinks <paramref name="item"/>: fire resistance, giant strength (strength up by
        /// at most 20 points, the change saved to be taken back; a second potion adds to it) or speed, each for 1d4+4 times ten hours. The dice are
        /// rolled before the clock is read, as in the original.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "item_potion_drink")]
        [OriginalBug("DF-E52", "the fork's find (review N8): a second potion of giant strength while the first works saves the strength it adds, 0 at the top, " +
                               "in place of the first's boost, so the strength gained stays for good when the effect ends",
                     "the second potion keeps the first's boost and adds what it adds; the effect ends with the strength from before (Thomas, 18.12.2026: fix)",
                     "src/game/items/itemrule.c:71")]
        public static void PotionDrink(GameState g, int member, int item)
        {
            var c = g.Party[member];
            switch (item)
            {
                case PotionFireResistance:
                    c.Effects |= FireResistEffect;
                    c.EffectTimer[19] = Dice.Roll(g.Random, 1, 4, 0, 4) * TicksPerTenHours + g.Clock.GameClock;
                    break;
                case PotionGiantStrength:
                {
                    int added = PartyInventory.AddStrength(g, member, 0x14);
                    // DF-E52: a second potion while the first works keeps the first's boost and adds what it adds (0 at the top)
                    c.GiantStrengthSaved = (c.Effects & PartyInventory.EffectGiantStrength) != 0 ? c.GiantStrengthSaved + added : added;
                    c.Effects |= PartyInventory.EffectGiantStrength;
                    c.EffectTimer[23] = Dice.Roll(g.Random, 1, 4, 0, 4) * TicksPerTenHours + g.Clock.GameClock;
                    break;
                }
                case PotionSpeed:
                    c.Effects |= SpeedEffect;
                    c.EffectTimer[24] = Dice.Roll(g.Random, 1, 4, 0, 4) * TicksPerTenHours + g.Clock.GameClock;
                    break;
            }
        }

        /// <summary>The five relics of the ending, asked in this order.</summary>
        public static readonly int[] EndingRelics = { 0x74, 0x5C, 0x76, 0x8B, 0x77 };

        /// <summary>The ending item (0x79): true when the party holds all five relics; otherwise story event 0x35 is queued.</summary>
        [PortedFrom("revenloft-re", "src/game/items/itemrule.c", "item_relics_complete")]
        public static bool RelicsComplete(GameState g)
        {
            foreach (int r in EndingRelics) if (!PartyInventory.HasItem(g, r)) { g.PendingStoryEvent = 0x35; return false; }
            return true;
        }

        // Last: the tables above are initialised in the order they stand.
        /// <summary>The game's item tables.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory_data.c", "g_container_types, g_dex_adj_and_slot_store, g_xp_table, g_encumbrance_limits, g_doll_hotspots_medium, g_doll_hotspots_small")]
        [PortedFrom("revenloft-re", "src/game/combat/cmbtable.c", "item_charges")]
        [PortedFrom("revenloft-re", "src/game/items/use_data.c", "g_msg_no_quiver, g_msg_no_arrows, g_msg_no_stones, g_msg_need_sling_stone, g_fmt_no_healing_needed, g_fmt_feels_better, g_fmt_no_ointment_needed")]
        [PortedFrom("revenloft-re", "src/game/world/interact_data.c", "g_msg_inventory_full")]
        public static readonly ItemTables Tables = Build();
    }
}
