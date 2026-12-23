// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the item numbers and tables the item rules read. The addresses are the original program's (menzo-code2).
using System.Linq;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoItems
    {
        /// <summary>The race that carries its pack beside itself, and the smallest race: both dress by rules of their own (RaceRules).</summary>
        const int PackRace = 6, SmallRace = 7;
        /// <summary>The race and first class of the companion who fights with two blades.</summary>
        const int BladesRace = 8, Ranger = 2;

        /// <summary>The item numbers and tables of the item rules. The tables both games share are Strahd's Possession's.</summary>
        [PortedFrom("menzo-code2", "0x00033d98, 0x000340f8, 0x00039d80, 0x00035e50, 0x00038fa4, 0x00039140, 0x00039160, 0x000390b4, 0x0003987c, " +
                                   "0x00039930, 0x00039988, 0x00038e04, 0x00038e44, 0x00038eb0, 0x00024a3c, 0x0003a720, 0x0003a81c, 0x0003a910, 0x0003b5f8, " +
                                   "0x00067930, 0x000671d4, 0x00068644, 0x00068734, 0x000753e0")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages is the engine's own")]
        public static readonly ItemTables Tables = new ItemTables
        {
            // Who uses what.
            StatusUsesNothing = MenzoCombat.StatusPetrified,
            Bows = new[] { 0x30, 0x19 }, Slings = new[] { 0x31, 0x1a }, AimingSlings = new[] { 0x1a }, AttackItems = new[] { 0x31, 0x1a },
            Ammunition = new[] { new BowAmmunition { Bow = 0x30, Never = new[] { 0x17 } }, new BowAmmunition { Bow = 0x19, Only = new[] { 0x17 } } },
            Daggers = new[] { 0x2b, 0x1c, 0x2f, 0x14, 0x1be, 0x1bf },
            ThrowableItems = new[] { 0x1b, 0x1c, 0x1d, 0x2e, 0x2f, 0x41 },
            ThiefWeapons = new[] { 0x30, 0x19, 0x26, 0x27, 0x28, 0x29, 0x1b4, 0x1b5, 0x1b6, 0x1b7, 0x1b8, 0x1b9, 0x1ba, 0x1bb },
            MageWeapons = new[] { 0x31, 0x1a, 0x26, 0x1b4, 0x1b5, 0x25, 0x1b2, 0x1b3 },
            ClericForbids = new[] { 0x19, 0x30, 0x1c, 0x1d }, PureClericOnly = true,
            RearRankItems = new[] { 0x19, 0x7d },
            HandSpellFirst = 0x7b, HandSpellLast = 0x86, WeaponSpellFirst = 0x7e, WeaponSpellLast = 0x86, HandLocked = new[] { 0x79 },
            MageScrollFirst = 0xe1, MageScrollLast = 0x116, PriestScrollFirst = 0x117, PriestScrollLast = 0x13d,
            FreeScrolls = new[] { 0x108 }, UnscribableScrolls = new[] { 0x13e, 0x13f, 0x108 },
            PairedBlades = new PairedBlades { BladeA = 0x15, BladeB = 0x16, Race = BladesRace, FirstClass = Ranger, StatusBit = 0x80 },

            // Slots, armour and weight.
            KeySlotItems = Range(0x19b, 0x1a3).Concat(Range(0x202, 0x20a)).Prepend(6).ToArray(),
            DrunkAtHead = new[] { 0x3b, 0x3c, 0x3d, 0x3e, 0x3f, 0x40, 0x49, 0x147 },
            ElvenChain = new[] { 0xc8, 0x1de }, ThiefArmour = new[] { 0xbc, 0xbe, 0xc8, 0x1d2, 0x1d4, 0x1de, 0xe0 },
            RaceRules = new[]
            {
                new RaceWear { Race = PackRace, OnlyArmour = new[] { 0xde }, NoCloak = true },
                new RaceWear
                {
                    Race = SmallRace, OnlyArmour = new[] { 0xe0 }, OwnArmour = new[] { 0xe0 }, NoCloak = true,
                    BarredSlots = new[] { PartyInventory.SlotHead, PartyInventory.SlotKey },
                },
            },
            HalfWeightRace = PackRace, ShortPackRace = PackRace,
            Bracers = 0x51, DexterityGloves = 0x53, StrengthGloves = 0x54, ProtectionRing = 0x46, SpellSlotRing = 0x48,
            HandEffectItem = 0x1e, HandItemEffect = 0x400000, MageItem = 0x34,
            Helms = new[] { 0xa3, 0xa4, 0xa5 }, Joins = new[] { new ItemJoin(0xa3, 0x7a, 0xa4), new ItemJoin(0xa4, 0x11, 0xa5) },
            DexAdjust = new[] { 5, 5, 4, 3, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, -1, -2, -3, -4, -4, -4, -5, -5, -5, -6, -6 },
            EncumbranceLimits = StrahdItems.Tables.EncumbranceLimits, XpTable = StrahdItems.Tables.XpTable,
            DollMedium = StrahdItems.Tables.DollMedium, DollSmall = StrahdItems.Tables.DollSmall,

            // Containers, charges, taking away.
            KindArrows = Quiver, KindStones = Stones, KindScrolls = Scrolls, KindKeys = Keys,
            KindHolds = new[] { new[] { Stones, Scrolls }, new[] { Pouch, Stones, Scrolls, Keys }, new[] { Pouch, Sack, Quiver, Stones, Scrolls, Keys } },
            Containers = BuildContainers(), AnyContainerType = 0, AnyContainerItem = 8, AnyContainerTakesAny = true,
            StartCharges = Enumerable.Repeat(12, 20).ToArray(),
            RemovesFirstOnly = true,

            // Throwing.
            ReturningWeapons = new[] { 0x1c, 0x1d }, ReturnBeforeLeaving = true, ReturnEndsAtOnce = true, GoneOnHit = new[] { 0x1b }, FieryOil = 0x41,

            // Light and items switched by hand.
            LightItems = new[] { 0x33, 0x5f, 0x153, 0x155 },
            Switched = new[]
            {
                new SwitchedItem(0x60, 0x61, SwitchGroup.Darkness), new SwitchedItem(0x14a, 0x14b, SwitchGroup.Darkness), new SwitchedItem(0x14c, 0x14d, SwitchGroup.Darkness),
                new SwitchedItem(0x62, 0x63, SwitchGroup.Protection), new SwitchedItem(0x14e, 0x14f, SwitchGroup.Protection), new SwitchedItem(0x150, 0x151, SwitchGroup.Protection),
                new SwitchedItem(0x5e, 0x5f, SwitchGroup.Light), new SwitchedItem(0x152, 0x153, SwitchGroup.Light), new SwitchedItem(0x154, 0x155, SwitchGroup.Light),
            },
            SwitchedLasts = 8,
            SpeedInOwnByte = true,

            Texts = new ItemTexts
            {
                InventoryFull = "No room in the pack",
                NoQuiver = "There is no quiver to draw from",
                NoArrows = "Nothing in the quiver fits",
                NoStones = "The pouch holds no stones",
                NeedSlingStone = "The other hand must hold a stone or a pouch of stones",
                NoHealingNeeded = "{0} is not hurt",
                FeelsBetter = "{0} is better now",
                NoOintmentNeeded = "{0} has no use for the ointment",
                NotScribable = "This scroll cannot be copied",
            },
        };

        static int[] Range(int first, int last) => Enumerable.Range(first, last - first + 1).ToArray();

        // The kinds of container, as the program numbers them.
        const int Pouch = 0, Sack = 1, Chest = 2, Quiver = 3, Stones = 4, Scrolls = 5, Keys = 6;

        /// <summary>
        /// The 94 container types: each number has its kind, the kind the size; only type 0 differs, whose weight limit is
        /// never reached. The quivers and the pouches of stones start full, a few others with single items.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00068120")]
        static ContainerType[] BuildContainers()
        {
            var types = new ContainerType[94];
            void Fill(int first, int last, int kind, int capacity, int perColumn, int maxWeight, int slotY0)
            {
                for (int t = first; t <= last; t++)
                    types[t] = new ContainerType
                    {
                        Kind = kind, Capacity = capacity, SlotsPerColumn = perColumn, MaxWeight = maxWeight, SlotY0 = slotY0,
                        StartSlots = Enumerable.Repeat(-1, capacity).ToArray(),
                    };
            }
            void Start(int type, int first, int count, int item)
            {
                for (int i = first; i < first + count; i++) types[type].StartSlots[i] = item;
            }

            Fill(0, 0, Sack, 8, 4, 0xff, 5);
            Fill(1, 10, Pouch, 4, 2, 8, 14); Fill(84, 84, Pouch, 4, 2, 8, 14);
            Fill(11, 20, Sack, 8, 4, 30, 5); Fill(71, 75, Sack, 8, 4, 30, 5);
            Fill(21, 30, Chest, 8, 4, 100, 5);
            Fill(31, 40, Stones, 8, 4, 0x7f, 5); Fill(76, 83, Stones, 8, 4, 0x7f, 5);
            Fill(41, 50, Scrolls, 6, 3, 0x7f, 14);
            Fill(51, 60, Keys, 6, 3, 0x7f, 14);
            Fill(61, 70, Quiver, 8, 4, 0x7f, 5); Fill(85, 93, Quiver, 8, 4, 0x7f, 5);

            Start(4, 0, 4, 0x33); Start(6, 0, 4, 0x33);
            Start(14, 0, 5, 0x59); Start(14, 5, 1, 0x3f); Start(14, 6, 1, 0x3d);
            Start(15, 0, 6, 0x17); Start(15, 6, 1, 0x42);
            Start(16, 0, 8, 0x17);
            Start(24, 4, 1, 0x94); Start(25, 0, 1, 0xc); Start(26, 0, 1, 0xb);
            Start(27, 0, 1, 0x48); Start(27, 1, 1, 0x1b8);
            foreach (int t in Range(76, 83).Concat(Range(34, 35))) Start(t, 0, 8, 0x3a);
            foreach (int t in Range(61, 66).Concat(Range(85, 93))) Start(t, 0, 8, 0x39);
            return types;
        }
    }
}
