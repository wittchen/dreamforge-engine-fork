// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the item numbers and tables the item rules read, thirst, and what the oil does. The addresses are the
// original program's (prophet-code2).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetItems
    {
        /// <summary>The companions' races with rules of their own: one with an animal's body, one that wears next to nothing, and one of the dead.</summary>
        public const int AnimalRace = 7, WrappedRace = 9, DeadRace = 10;
        /// <summary>A skin of water; the light pellet and the gland that glows; the spell book.</summary>
        public const int Water = 0xcd, Pellet = 0x25, Gland = 0xd2, SpellBook = 0x26;
        const int AnimalQuiver = 0xd1, SecondBag = 0x162, AnimalQuiverType = 85;

        /// <summary>The item numbers and tables of the item rules. The tables all games share are Strahd's Possession's.</summary>
        [PortedFrom("prophet-code2", "0x00044dd8, 0x00045164, 0x00043a4c, 0x00043c10, 0x00043c2c, 0x00043b4c, 0x000437f4, 0x000438a4, 0x00043948, 0x00028bb4, " +
                                     "0x000450e4, 0x00046090, 0x0004623c, 0x00024c54, 0x00025018, 0x00025cf0, 0x00027868, 0x00028c28, 0x00027d24, 0x000382a4, " +
                                     "0x00037f28, 0x00083388, 0x00084458")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages is the engine's own")]
        [OriginalBug("DF-E353", "the animal companion's quiver names no container of its own, so it shared all it held with the bag of holding; and two pairs of containers lay on the same list",
                     "Thomas, 22.12.2026: it gets the quiver no item uses, and every container a list of its own", "0x00084458, OBJECTS.DAT")]
        [OriginalBug("DF-E359", "what container goes into which is Strahd's Possession's table with the other games' numbers: the pouch took a quiver, but no pouch of stones, and the sack no key case",
                     "Thomas, 22.12.2026: all that went in still does, and those two as well", "0x00027868")]
        public static readonly ItemTables Tables = new ItemTables
        {
            // Who uses what.
            Bows = new[] { 0x22 }, Slings = new[] { 0x23, 0x0c }, AimingSlings = new[] { 0x0c }, AttackItems = new[] { 0x23, 0x0c },
            Ammunition = new[] { new BowAmmunition { Bow = 0x22, Never = new[] { 0x0a } } },
            Daggers = new[] { 0x0e, 0x1d, 0x21, 0xb7, 0x1a1, 0x1a2, 0x1a7, 0x1d4, 0x1d7 },
            ThrowableItems = new[] { 0x0d, 0x0e, 0x0f, 0x20, 0x21, 0x33, 0x1a6, 0x1a7 },
            ThiefWeapons = Range(0x195, 0x19e).Concat(new[] { 0x0c, 0x18, 0x19, 0x1a, 0x1b, 0x22, 0x23, 0xbd, 0xbf, 0x1d5 }).ToArray(),
            MageWeapons = new[] { 0x0c, 0x18, 0x23, 0xc0, 0x182, 0x183, 0x195, 0x196, 0x197 },
            Wields = new WeaponLists
            {
                FighterForbids = new[] { 0xc0, 0x182, 0x183 }, ClericClasses = new[] { ItemClass.Blunt, ItemClass.Bullet }, ClericItems = new[] { 0x23, 0x0c },
                ThiefThrows = new[] { 0x0d, 0x21, 0x33, 0x1a7 },
            },
            ShortBlades = new[] { 0x19, 0x198, 0x199, 0x19a, 0xbd },
            RearRankItems = new[] { 0x4e }, ReachesFromBehindRace = WrappedRace, StatusNoHands = 0x7200, NotUsedBy = new[] { (Water, DeadRace) },
            HandSpellFirst = 0x4d, HandSpellLast = 0x57, WeaponSpellFirst = 0x4d, WeaponSpellLast = 0x57,
            MageScrollFirst = 0xdc, MageScrollLast = 0x112, PriestScrollFirst = 0x113, PriestScrollLast = 0x13a, FreeScrolls = new[] { 0x94, 0xa3 },

            // Slots, armour and weight.
            KeySlotItems = Range(0x175, 0x17d).Concat(new[] { 6, AnimalQuiver, 0x169 }).ToArray(),
            DrunkAtHead = new[] { 0x2d, 0x2e, 0x2f, 0x30, 0x31, 0x32, 0x34, 0x3b, 0xa6, 0xa7, 0xa8, Water }, NotDrunkBy = new[] { (Water, WrappedRace), (Water, DeadRace) },
            ElvenChain = new[] { 0x81 }, ThiefArmour = new[] { 0x7b, 0x7c, 0x81, 0x1bb, 0x1bc, 0x1bd },
            RaceRules = new[]
            {
                new RaceWear { Race = AnimalRace, OnlyArmour = new[] { 0xcf }, OwnArmour = new[] { 0xcf }, OwnArmourForAnyClass = true, NoCloak = true, BarredSlots = new[] { PartyInventory.SlotHead } },
                new RaceWear
                {
                    Race = WrappedRace, OnlyArmour = new[] { 0xd0 }, OwnArmour = new[] { 0xd0 }, OwnArmourForAnyClass = true, NoCloak = true,
                    BarredSlots = Range(PartyInventory.PackSlots, PartyInventory.Slots - 1).Where(s => s != PartyInventory.SlotBody).ToArray(),
                },
            },
            SmallRaces = new[] { PartyInventory.RaceHalfling, PartyInventory.RaceGnome, PartyInventory.RaceDwarf, AnimalRace },
            DoubleLoadRaces = new[] { AnimalRace, WrappedRace }, ShortPackRace = WrappedRace,
            Bracers = 0x42, DexterityGloves = 0x43, StrengthGloves = 0x44, SpellSlotRing = 0x3a, WardedArmour = 0,
            RankedRings = new[] { (0xd9, 4), (0xc9, 3), (0xc8, 2), (0x38, 1) },
            HandEffectItem = 0x10, HandItemEffect = 0x400000, HandEffectBesideOneHanded = true,
            HeadEffects = new[] { (0x90, 42), (0x91, 43), (0x8e, 44) }, CuresDiseaseItem = 0xb6, MageItem = SpellBook,
            SeeHiddenItem = 0xb3, SeeHiddenHelm = 0x90,
            Joins = new[]
            {
                new ItemJoin(0x1ea, 0x1ea, 0x1eb), new ItemJoin(0x1ea, 0x1eb, 0x1ec), new ItemJoin(0x1ea, 0x1ec, 0x1ed), new ItemJoin(0x1eb, 0x1eb, 0x1ed),
                new ItemJoin(0x1ee, 0x1ee, 0x1ef), new ItemJoin(0x1ee, 0x1ef, 0x1f0), new ItemJoin(0x1ee, 0x1f0, 0x1f1), new ItemJoin(0x1ef, 0x1ef, 0x1f1),
            },
            DexAdjust = MenzoItems.Tables.DexAdjust, EncumbranceLimits = StrahdItems.Tables.EncumbranceLimits, XpTable = StrahdItems.Tables.XpTable,
            DollMedium = StrahdItems.Tables.DollMedium, DollSmall = StrahdItems.Tables.DollSmall,

            // Containers, charges, taking away.
            KindArrows = Quiver, KindStones = Stones, KindScrolls = Scrolls, KindKeys = Keys,
            KindHolds = new[] { new[] { Quiver, Scrolls, Stones }, new[] { Pouch, Quiver, Stones, Scrolls, Keys }, new[] { Pouch, Sack, Quiver, Stones, Scrolls, Keys } },
            Containers = BuildContainers(), AnyContainerType = 0, AnyContainerItem = 8, AnyContainerTakesAny = true, MoreAnyContainers = new[] { SecondBag },
            ContainerWeightOffLimit = false, ContainerOf = new[] { (AnimalQuiver, AnimalQuiverType) },
            StartCharges = Enumerable.Repeat(12, 33).ToArray(),
            RemovesFirstOnly = true,

            // Throwing.
            ReturningWeapons = new[] { 0x0e, 0x0f }, ReturnBeforeLeaving = true, ReturnEndsAtOnce = true, ReturningRange = 15, ReturningReach = 14, ThrowsOneStepOn = true,
            GoneOnHit = new[] { 0x0d, Water }, FieryOil = 0x33, OilBursts = OilBursts, ThrowSound = 0x46,

            LightItems = new[] { Pellet, Gland }, LightOnlyInHands = true, LightHelm = 0x91,
            FireResistancePotion = 0x2f, GiantStrengthPotion = 0x30, SpeedPotion = 0x32, SpeedInOwnByte = true,
            StrengthStaysAway = c => c.Water == 0 && Drinks(c),
            OintmentCures = OintmentCures,

            Texts = new ItemTexts
            {
                InventoryFull = "The pack is full",
                NoQuiver = "No quiver at hand",
                NoArrows = "The quiver has nothing for this bow",
                NoStones = "The pouch is out of stones",
                NeedSlingStone = "A sling needs a stone, or a pouch of them, in the other hand",
                NoHealingNeeded = "{0} needs no healing",
                FeelsBetter = "The draught does {0} good",
                NoOintmentNeeded = "The ointment would do nothing for {0}",
                SpellKnown = "{0} has nothing to learn from this",
                NoRoomToFly = "Nobody could rise into the air here",
            },
        };

        static int[] Range(int first, int last) => Enumerable.Range(first, last - first + 1).ToArray();

        // The kinds of container, as the program numbers them.
        const int Pouch = 0, Sack = 1, Chest = 2, Quiver = 3, Stones = 4, Scrolls = 5, Keys = 6;

        /// <summary>The 94 container types: the kind gives the size, and mostly the weight. The quivers and the pouches of stones start full, a few others with single items.</summary>
        [PortedFrom("prophet-code2", "0x00084458")]
        static ContainerType[] BuildContainers()
        {
            var types = new ContainerType[94];
            void Fill(int kind, int maxWeight, params (int First, int Last)[] numbers)
            {
                int capacity = kind == Pouch ? 4 : kind == Scrolls || kind == Keys ? 6 : 8;
                foreach (var (first, last) in numbers)
                    for (int t = first; t <= last; t++)
                        types[t] = new ContainerType
                        {
                            Kind = kind, Capacity = capacity, SlotsPerColumn = capacity / 2, MaxWeight = maxWeight, SlotY0 = capacity == 8 ? 5 : 14,
                            StartSlots = Enumerable.Repeat(-1, capacity).ToArray(),
                        };
            }
            void Start(int type, params int[] items) => items.CopyTo(types[type].StartSlots, 0);

            Fill(Sack, 0xff, (0, 0), (40, 40));
            Fill(Pouch, 8, (1, 6), (84, 84));
            Fill(Sack, 30, (10, 16), (71, 75));
            Fill(Sack, 100, (19, 20));
            Fill(Chest, 100, (7, 9), (17, 18), (21, 30), (39, 39));
            Fill(Stones, 0x7f, (31, 38), (76, 83));
            Fill(Scrolls, 0x7f, (41, 47), (49, 50));
            Fill(Keys, 0x7f, (51, 60));
            Fill(Quiver, 0x7f, (48, 48), (61, 70), (85, 93));

            Start(7, Enumerable.Repeat(0x2e, 8).ToArray());
            Start(8, Enumerable.Repeat(Water, 8).ToArray());
            Start(9, Water, Water, Water, Water, 0x34, 0x34, 0x33);
            Start(10, Water, Water, Water, Water, Water, 0x34, 0x1a1, 0x36);
            Start(17, 0x2e, 0x2e, 0x2e, 0x2e, 0x2e);
            Start(18, 0x77, 0x1c0, 0x1b7, 0x139, 0x12e, 0x12e, 0x17);
            Start(19, 0x10e, Water, Water, Water, Water, Water, 0x2f, 0x2f);
            Start(20, 0x139, 0x139, 0x136, 0x136, 0x32, 0x33, 0x33, 0x33);
            int[] pieces = { 0x1e2, 0x1e4, 0x1e6, 0x1e3, 0x1e7, 0x1e8, 0x1e5, 0x1e9 };
            for (int i = 0; i < pieces.Length; i++) Start(21 + i, pieces[i]);
            Start(29, 0x31, 0x31, 0x2e, 0x32, Water, Water);
            Start(30, 0x79, 0x79, 0x79, 0x79, 0x79, 0x79, 0x79, 0x1ca);
            foreach (int t in Range(33, 38)) Start(t, Enumerable.Repeat(0x2c, 8).ToArray());
            Start(39, 0x88, 0x76, 0x1a0, 0x12c, 0x12e, 0x12e);
            Start(40, Enumerable.Repeat(Water, 8).ToArray());
            foreach (int t in Range(64, 70).Concat(new[] { 48, 61, 85 })) Start(t, Enumerable.Repeat(0x2b, 8).ToArray());
            Start(71, Water, Water, Water, Water, Water, 0x34, 0x34, 0x34);
            return types;
        }

        /// <summary>The oil burns where it lands, and the webs round it catch fire.</summary>
        [PortedFrom("prophet-code2", "0x00037f28")]
        static void OilBursts(GameState g, PlacedObject oil)
        {
            SoundQueue.Queue(g, g.WorldSoundBase + 0x4d, SoundQueue.FullVolume, 1, 3);
            ProphetMissiles.Place(g, ProphetMissiles.Fire, 0, 0x24, oil.Row, oil.Col);
            ProphetMissiles.Ignite(g, ProphetMissiles.Fire, oil.Col >> 16, oil.Row >> 16);
        }

        const int StatusCreeping = 0x10, StatusFromFight = 0x100, StatusCompanion = 0x80, CreepingFace = 0x2e;

        /// <summary>
        /// What the ointment cures: disease, poison, an ailment of the fight and the creeping poison. One companion has the creeping
        /// poison for good.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0001bde8, 0x00055c44")]
        [OriginalBug("DF-E352", "the ointment was used up for the creeping poison, but cleared it only from a member with that companion's face who was no companion, so practically never",
                     "Thomas, 22.12.2026: it cures it; the companion who has it for good keeps it, as when the original cures it elsewhere", "0x0001bf5b")]
        static int OintmentCures(Character c)
        {
            int cures = ItemRules.StatusDiseased | ItemRules.StatusPoisoned | StatusFromFight;
            return (c.Status & StatusCompanion) != 0 && c.Portrait == CreepingFace ? cures : cures | StatusCreeping;
        }

        // ------------------------------------------------------------------ water

        /// <summary>The hours a skin of water lasts, and the flag of the story that ends all thirst.</summary>
        public const int HoursOfWater = 0x30;
        const int NoThirstFlag = 0x62, WeakStrength = 4, ThirstHarm = 3;
        const string Thirsts = "{0} grows weak with thirst.";

        /// <summary>Whether member <paramref name="c"/> needs water at all.</summary>
        internal static bool Drinks(Character c) => c.Race != WrappedRace && c.Race != DeadRace;

        /// <summary>
        /// An hour of member <paramref name="member"/> without water, the hour before being <paramref name="hour"/>: it drinks one of the
        /// party's skins by itself. Without one it loses a point of strength every twelve hours, and at a strength below 4
        /// it takes harm every hour.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00055c44")]
        [OriginalBugKept("DF-E363", "session, 22 December 2026: with the story's flag against thirst set, strength lost before does not come back until the member drinks", "0x0001a2b4")]
        [NotOriginal(NotOriginalKind.Placeholder, "what the party says of its thirst and of the last skin comes with the story (events 5 and 6, 0x00038e98); until then two lines in the engine's own words tell of it")]
        internal static IEnumerable<Request> Thirst(GameState g, int member, int hour)
        {
            var c = g.Party[member];
            if (PartyInventory.HasItem(g, Water))
            {
                PartyInventory.RemoveItem(g, Water);
                c.Water = HoursOfWater;
                if (g.TestQuestFlag(NoThirstFlag) == 0 && !PartyInventory.HasItem(g, Water)) g.PostMessage(string.Format("{0} empties the last skin of water.", c.Name));
                yield break;
            }
            if (g.TestQuestFlag(NoThirstFlag) != 0) yield break;
            if (PartyInventory.BaseStrength(g, member) < WeakStrength)
            {
                g.PostMessage(string.Format(Thirsts, c.Name));
                yield return Request.Call(CombatFlow.DamageMember(g, member, ThirstHarm));
            }
            else if (hour % 12 == 0)
            {
                g.PostMessage(string.Format(Thirsts, c.Name));
                PartyInventory.AddStrength(g, member, -1);
                c.StrengthDrainTick = 1;
            }
        }
    }
}
