// SPDX-License-Identifier: GPL-3.0-only
// The second game's item rules on item records made here (no game data): armour class, load, putting into containers and
// joining against values worked out by running the original's own code on made-up items; who uses and wears what; the helm;
// taking away, handing over and throwing.
using System;
using System.Linq;
using System.Reflection;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;
using Def = DreamForge.Tests.Items.ItemWorld.Def;

namespace DreamForge.Tests.Menzo
{
    public class MenzoItemRuleTests
    {
        const int Helm1 = 0xa3, Helm2 = 0xa4, Helm3 = 0xa5, Bracers = 0x51, Ring = 0x46, AnyBox = 8;
        const int Fighter = ItemRules.ClassFighter, Ranger = ItemRules.ClassRanger, Cleric = ItemRules.ClassCleric, Mage = ItemRules.ClassMage, Thief = ItemRules.ClassThief;
        const int PackRace = 6, SmallRace = 7, BladesRace = 8;
        const int Head = PartyInventory.SlotHead, Body = PartyInventory.SlotBody, Hand0 = PartyInventory.SlotHand0, Hand1 = PartyInventory.SlotHand1;

        // Item numbers of this file's own, away from those the rules name.
        const int Plain = 0x20, Load = 0x21, Box = 0x22, Armour = 0x23, Cloak = 0x24, Shield = 0x25, Blade = 0x26, OtherHelm = 0x27;

        static ItemTypes Types(params Def[] defs)
        {
            const int count = 0x210;
            var b = new byte[4 + count * ItemTypes.RecordSize];
            BitConverter.GetBytes(count).CopyTo(b, 0);
            foreach (var d in defs)
            {
                int o = 4 + d.Item * ItemTypes.RecordSize;
                b[o + 0x2F] = (byte)d.Kind; b[o + 0x30] = (byte)d.Weight; b[o + 0x31] = (byte)d.Sub;
                b[o + 0x34] = (byte)(sbyte)d.Ac; b[o + 0x35] = (byte)d.Grip; b[o + 0x37] = (byte)d.Ench;
            }
            return ItemTypes.Parse(b);
        }

        static GameState World(ItemTables tables = null, bool dungeon = false, params Def[] defs)
        {
            var own = new[]
            {
                new Def(Helm1, ItemClass.Helm), new Def(Helm2, ItemClass.Helm), new Def(Helm3, ItemClass.Helm), new Def(OtherHelm, ItemClass.Helm),
                new Def(AnyBox, ItemClass.Container), new Def(0x1c, ItemClass.Thrown, weight: 20), new Def(0x1b, ItemClass.Thrown, weight: 20),
            };
            var g = ItemWorld.New(Types(own.Concat(defs).ToArray()), tables ?? MenzoItems.Tables, dungeon);
            g.Numbers = MenzoWorld.Rules.Numbers;
            g.Clicks = MenzoScreen.Clicks;
            g.PartyHeight = g.Numbers.HeightOnFloor;
            g.Story = new MenzoHooks(g);
            foreach (var c in g.Party) MenzoItemUseTests.GiveBooks(c);
            g.PartyY = TestWorld.Fx(2, 0x8000);
            g.PartyX = TestWorld.Fx(6, 0x8000);
            g.Facing = 0;
            return g;
        }

        // A copy of the game's tables with other containers.
        static ItemTables With(params ContainerType[] containers)
        {
            var t = (ItemTables)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(MenzoItems.Tables, null);
            t.Containers = containers;
            return t;
        }

        static void Strength(Character c, int strength, int exceptional = 0)
        {
            c.Ability[PartyInventory.Strength] = strength;
            c.ExceptionalStrength = exceptional;
        }

        static void FillPack(GameState g, int member, int item = Plain)
        {
            for (int k = 0; k < PartyInventory.PackSlots; k++) g.Party[member].Items[k] = item;
        }

        // ---- Armour class ----

        /// <summary>One worn item of the armour class cases: slot, class, armour value, enchantment, item number (0: one of the case's own).</summary>
        static (int Slot, int Kind, int Ac, int Ench, int Item) Worn(int slot, int kind, int ac, int ench, int item = 0) => (slot, kind, ac, ench, item);

        static TestCaseData Case(string name, int expected, int natural = 10, int dexterity = 10, int effects = 0, int effects2 = 0, int bark = 0, int pounds = 0, int race = 0,
                                 int cooldown = 0, int member = 0, params (int, int, int, int, int)[] worn) =>
            new TestCaseData(natural, dexterity, effects, effects2, bark, pounds, race, cooldown, member, worn).Returns(expected).SetArgDisplayNames(name);

        static TestCaseData[] ArmourClassCases()
        {
            var mail = Worn(Body, 4, -6, 0);
            var cloak = Worn(Body, 8, -1, 1);
            var bracers = Worn(PartyInventory.SlotGloves, 7, 0, 0, Bracers);
            var hands = new[] { Worn(Hand0, 2, -2, 1), Worn(Hand1, 9, -4, 2) };
            var ring0 = Worn(PartyInventory.SlotRing0, 5, 0, 0, Ring);
            var ring1 = Worn(PartyInventory.SlotRing1, 5, 0, 0, Ring);
            return new[]
            {
                Case("01 nothing", 10), Case("02 armour", 4, worn: mail), Case("03 enchanted armour", 4, worn: Worn(Body, 4, -4, 2)),
                Case("04 cloak", 8, worn: cloak), Case("05 helm", 8, worn: Worn(Head, 3, -1, 1)),
                Case("06 both hands", 3, worn: hands), Case("07 no hand usable", 10, cooldown: 3, worn: hands),
                Case("08 the first hand usable", 7, cooldown: 2, worn: hands), Case("09 the second hand usable", 6, cooldown: 1, worn: hands),
                Case("10 a weapon's enchantment", 10, worn: Worn(Hand0, 10, 0, 3)),
                Case("11 bracers", 5, worn: bracers), Case("12 bracers, 5", 5, natural: 5, worn: bracers), Case("13 bracers, 3", 3, natural: 3, worn: bracers),
                Case("14 bracers with a cloak (the original: 4, DF-E1)", 5, worn: new[] { bracers, cloak }),
                Case("15 bracers with armour", 4, worn: new[] { bracers, mail }), Case("16 other gloves", 10, worn: Worn(PartyInventory.SlotGloves, 7, -2, 1)),
                Case("17 heavy load", 11, pounds: 90), Case("18 severe load", 13, pounds: 100), Case("19 half the load counts", 10, pounds: 100, race: PackRace),
                Case("20 armour spell", 6, effects: 1), Case("21 armour spell, 7", 6, natural: 7, effects: 1), Case("22 armour spell, 6", 6, natural: 6, effects: 1),
                Case("23 armour spell, 2", 2, natural: 2, effects: 1), Case("24 armour spell with armour", 6, natural: 12, effects: 1, worn: mail),
                Case("25 first word 0x80", 8, effects: 0x80), Case("26 second word 0x80", 7, effects2: 0x80),
                Case("27 bark 5", 5, effects2: 0x400, bark: 5), Case("28 bark 5, better armour", 4, effects2: 0x400, bark: 5, worn: mail),
                Case("29 bark as good as the armour", 4, effects2: 0x400, bark: 6, worn: mail), Case("30 bark 9, worse armour", 1, effects2: 0x400, bark: 9, worn: mail),
                Case("31 bark without its bit", 10, bark: 9),
                Case("32 ring", 9, worn: ring0), Case("33 ring on the other hand", 9, worn: ring1), Case("34 two rings", 9, worn: new[] { ring0, ring1 }),
                Case("35 all together", -15, dexterity: 18, effects: 0x81, effects2: 0x80, worn: new[] { mail, Worn(Head, 3, -1, 1), ring0 }.Concat(hands).ToArray()),
                Case("36 the last member", 4, member: 3, worn: mail),
            };
        }

        /// <summary>The armour class of a fighter of strength 10 by what it wears, carries and what works on it.</summary>
        [TestCaseSource(nameof(ArmourClassCases))]
        public int ArmourClass(int natural, int dexterity, int effects, int effects2, int bark, int pounds, int race, int cooldown, int member, (int Slot, int Kind, int Ac, int Ench, int Item)[] worn)
        {
            const int first = 0x60;
            var defs = worn.Select((w, k) => new Def(w.Item != 0 ? w.Item : first + k, w.Kind, ac: w.Ac, ench: w.Ench)).Append(new Def(Load, 0, weight: pounds * 2)).ToArray();
            var g = World(defs: defs);
            var c = g.Party[member];
            Strength(c, 10);
            c.BaseArmourClass = natural;
            c.Ability[PartyInventory.Dexterity] = dexterity;
            (c.Effects, c.Effects2, c.BarkSkin, c.Race) = (effects, effects2, bark, race);
            for (int k = 0; k < worn.Length; k++) c.Items[worn[k].Slot] = defs[k].Item;
            for (int hand = 0; hand < 2; hand++) c.HandCooldown[hand] = cooldown >> hand & 1;
            if (pounds != 0) c.Items[5] = Load;
            return PartyInventory.ArmourClass(g, member);
        }

        [Test]
        public void ArmourClassByDexterity()
        {
            var g = World();
            var got = Enumerable.Range(1, 25).Select(d => { g.Party[0].Ability[PartyInventory.Dexterity] = d; return PartyInventory.ArmourClass(g, 0); });
            Assert.That(got, Is.EqualTo(new[] { 15, 15, 14, 13, 12, 11, 10, 10, 10, 10, 10, 10, 10, 10, 9, 8, 7, 6, 6, 6, 5, 5, 5, 4, 4 }));
        }

        // ---- Load ----

        /// <summary>The load level by the strength now (18 with its percentage), race and pounds.</summary>
        [TestCase(10, 0, 0, 0, 0)] [TestCase(10, 0, 0, 40, 0)] [TestCase(10, 0, 0, 41, 1)] [TestCase(10, 0, 0, 58, 1)] [TestCase(10, 0, 0, 59, 2)]
        [TestCase(10, 0, 0, 76, 2)] [TestCase(10, 0, 0, 77, 3)] [TestCase(10, 0, 0, 96, 3)] [TestCase(10, 0, 0, 97, 4)] [TestCase(10, 0, 0, 110, 4)]
        [TestCase(10, 0, 0, 111, 4)] [TestCase(10, 0, 0, 300, 4)]
        [TestCase(10, 0, 6, 80, 0)] [TestCase(10, 0, 6, 81, 0)] [TestCase(10, 0, 6, 82, 1)] [TestCase(10, 0, 7, 81, 3)]
        [TestCase(18, 0, 0, 111, 1)] [TestCase(18, 1, 0, 111, 0)] [TestCase(18, 100, 0, 160, 0)] [TestCase(18, 50, 0, 135, 0)] [TestCase(18, 75, 0, 161, 1)]
        [TestCase(18, 90, 0, 186, 1)] [TestCase(18, 99, 0, 236, 1)] [TestCase(10, 100, 0, 41, 1)] [TestCase(19, 0, 0, 136, 1)]
        public void LoadLevel(int strength, int exceptional, int race, int pounds, int level)
        {
            var g = World(defs: new[] { new Def(Load, 0, weight: 200), new Def(Plain, 0, weight: pounds % 100 * 2) });
            var c = g.Party[0];
            Strength(c, strength, exceptional);
            c.Race = race;
            for (int k = 0; k < pounds / 100; k++) c.Items[4 + k] = Load;
            c.Items[11] = Plain;
            Assert.That(PartyInventory.CarriedWeight(g, 0), Is.EqualTo(pounds), "pounds carried");
            Assert.That(PartyInventory.EncumbranceLevel(g, 0), Is.EqualTo(level));
        }

        // ---- Containers ----

        /// <summary>
        /// Putting one item into a container of kind <paramref name="kind"/>, carried by a box of 4 half pounds that holds the
        /// items <paramref name="before"/>: where it lies then (-1: refused) and which slots are identified.
        /// </summary>
        [TestCase(0x78, 1, 0x7f, "120,-1,-1", 0, 1, 1, 2, TestName = "Put 01")] [TestCase(0x78, 1, 0x7f, "120,-1,-1", 7, 0, 1, 5, TestName = "Put 02")]
        [TestCase(0x79, 0, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 03 (the original refused grip 1, DF-E3)")]
        [TestCase(0x7a, 1, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 04")] [TestCase(0x7a, 2, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 05")]
        [TestCase(0x7b, 3, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 06")] [TestCase(0x7c, 3, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 07")]
        [TestCase(0x7c, 4, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 08")] [TestCase(0x7d, 4, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 09")]
        [TestCase(0x7d, 5, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 10")] [TestCase(0x7e, 5, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 11")]
        [TestCase(0x7e, 6, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 12")] [TestCase(0x7b, 6, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 13")]
        [TestCase(0x6e, 1, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 14")] [TestCase(0x6f, 1, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 15")]
        [TestCase(0x72, 0, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 16")] [TestCase(0x6f, 0, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 17")]
        [TestCase(0x70, 2, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 18")] [TestCase(0x6e, 3, 0x7f, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 19")]
        [TestCase(AnyBox, 0, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 20 the box that fits anywhere")]
        [TestCase(0x70, 2, 0x7f, "120,-1,-1", 0, 0, 1, 0, AnyBox, TestName = "Put 21 into the box that takes any")]
        [TestCase(0x13e, 5, 0x7f, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 23")] [TestCase(0x78, 1, 0x7f, "120,120,120", 0, 0, -1, 0, TestName = "Put 24")]
        [TestCase(-1, 1, 0x7f, "120,-1", 0, 0, 1, 0, TestName = "Put 25")]
        [TestCase(0x78, 1, 6, "120,-1,-1", 0, 0, 1, 0, TestName = "Put 26")] [TestCase(0x7f, 1, 6, "120,-1,-1", 0, 0, -1, 0, TestName = "Put 27")]
        [TestCase(0x80, 2, 0x7f, "-1", 0, 0, 0, 0, TestName = "Put 28")] [TestCase(0x81, 2, 0x7f, "-1", 0, 0, 0, 0, TestName = "Put 29")]
        [TestCase(0x80, 2, 0x7f, "120,-1", 0, 0, -1, 0, TestName = "Put 30")] [TestCase(0x83, 2, 0x7f, "120,-1", 0, 0, 1, 0, TestName = "Put 31")]
        [TestCase(0x84, 2, 0x7f, "120,-1", 0, 0, -1, 0, TestName = "Put 32")]
        [TestCase(0x6e, 2, 7, "-1", 0, 0, -1, 0, Box, "120,120", TestName = "Put 33")] [TestCase(0x6e, 2, 8, "-1", 0, 0, 0, 0, Box, "120,120", TestName = "Put 34")]
        public void PuttingIntoAContainer(int item, int kind, int maxWeight, string before, int mask, int identified, int slot, int maskAfter, int carrier = Box, string inner = "-1")
        {
            int[] Slots(string s) => s.Split(',').Select(int.Parse).ToArray();
            ContainerType Type(int k, int max, int[] slots) => new ContainerType { Kind = k, Capacity = slots.Length, SlotsPerColumn = 4, MaxWeight = max, StartSlots = slots };
            // Type 0 is the weightless one of the box that fits anywhere, 1 the container asked, 10 + n an inner one of kind n.
            var types = Enumerable.Range(0, 17).Select(t => t == 1 ? Type(kind, maxWeight, Slots(before)) : Type(t < 10 ? 1 : t - 10, 0x7f, Slots(inner))).ToArray();
            var g = World(With(types), false,
                new Def(Box, 1, weight: 4, sub: 1), new Def(AnyBox, 1, weight: 6, sub: carrier == AnyBox ? 1 : 0),
                new Def(0x78, 11, weight: 8), new Def(0x79, 11, weight: 8, grip: 1), new Def(0x7a, 11, weight: 8, grip: 2), new Def(0x7b, 15, weight: 2), new Def(0x7c, 13, weight: 2),
                new Def(0x7d, 14, weight: 2), new Def(0x7e, 12, weight: 2), new Def(0x7f, 11, weight: 9), new Def(0x80, 11, weight: 254), new Def(0x81, 11, weight: 255),
                new Def(0x83, 11, weight: 250), new Def(0x84, 11, weight: 251), new Def(0x13e, 14, weight: 2),
                new Def(0x6e, 1, weight: 3, sub: 10), new Def(0x6f, 1, weight: 3, sub: 11), new Def(0x70, 1, weight: 3, sub: 12), new Def(0x72, 1, weight: 3, sub: 14));
            g.Containers[1].Mask = mask;
            g.Party[0].Items[5] = carrier;
            var expected = Slots(before);
            if (slot != -1) expected[slot] = item;
            Assert.That(Containers.PutItem(g, 0, 5, item, identified), Is.EqualTo(slot != -1));
            Assert.That(g.Containers[1].Slots, Is.EqualTo(expected));
            Assert.That(g.Containers[1].Mask, Is.EqualTo(slot != -1 ? maskAfter : mask));
        }

        /// <summary>Which kind of container goes into which: a row for each outer kind, a digit for each inner one.</summary>
        [Test]
        public void ContainersInContainers()
        {
            var g = World();
            var rows = Enumerable.Range(0, 7).Select(outer => string.Concat(Enumerable.Range(0, 7).Select(inner => Containers.AcceptsKind(g, outer, inner) ? "1" : "0")));
            Assert.That(rows, Is.EqualTo(new[] { "0000110", "1000111", "1101111", "0000000", "0000000", "0000000", "0000000" }));
        }

        /// <summary>
        /// The table of containers as a whole: how many of each kind, all slots and all weight limits together, what they hold
        /// at the start; and a few single ones.
        /// </summary>
        [Test]
        public void TheContainerTable()
        {
            var types = MenzoItems.Tables.Containers;
            Assert.That(Enumerable.Range(0, 7).Select(k => types.Count(t => t.Kind == k)), Is.EqualTo(new[] { 11, 16, 10, 19, 18, 10, 10 }), "of each kind");
            Assert.That(types.Sum(t => t.Capacity), Is.EqualTo(11 * 4 + (16 + 10 + 19 + 18) * 8 + 20 * 6), "slots");
            Assert.That(types.All(t => t.StartSlots.Length == t.Capacity), Is.True, "a start for each slot");
            Assert.That(types.Sum(t => t.StartSlots.Count(i => i != -1)), Is.EqualTo(8 + 7 + 7 + 8 + 5 + 10 * 8 + 15 * 8), "items at the start");
            Assert.That(new[] { 0, 1, 11, 21, 31, 41, 51, 61, 84 }.Select(t => (types[t].Kind, types[t].MaxWeight)), Is.EqualTo(new[]
                { (1, 0xff), (0, 8), (1, 30), (2, 100), (4, 0x7f), (5, 0x7f), (6, 0x7f), (3, 0x7f), (0, 8) }), "(kind, limit)");
            Assert.That((types[24].StartSlots[4], types[14].StartSlots[5], types[15].StartSlots[6], types[27].StartSlots[1]), Is.EqualTo((0x94, 0x3f, 0x42, 0x1b8)), "single items");
        }

        // ---- Joining ----

        /// <summary>What becomes of the item in the slot when the held one is put on it (-1: nothing).</summary>
        [TestCase(0xa3, 0x7a, 0xa4)] [TestCase(0x7a, 0xa3, 0xa4)] [TestCase(0xa4, 0x11, 0xa5)] [TestCase(0x11, 0xa4, 0xa5)] [TestCase(0xa3, 0x11, -1)]
        [TestCase(0xa4, 0x7a, -1)] [TestCase(0x7a, 0x7a, -1)] [TestCase(0xa3, 0xa3, -1)] [TestCase(0x11, 0x7a, -1)] [TestCase(0xa5, 0x11, -1)]
        [TestCase(-1, 0xa3, -1)] [TestCase(0xa3, -1, -1)] [TestCase(-1, -1, -1)]
        public void JoiningTwoItems(int inSlot, int held, int result) => Assert.That(World().Story.JoinItems(inSlot, held), Is.EqualTo(result));

        // ---- Who uses what ----

        /// <summary>The special cases of who may use an item; place 0 stands behind in a dungeon, place 1 in front.</summary>
        [TestCase(1, false, 0x26, 10, new[] { Cleric }, false, TestName = "Use: a cleric, an edged weapon")]
        [TestCase(1, false, 0x19, 9, new[] { Cleric }, false, TestName = "Use: a cleric, a weapon barred by number")]
        [TestCase(1, false, 0x1c, 11, new[] { Cleric }, false, TestName = "Use: a cleric, a returning weapon")]
        [TestCase(1, false, 0x26, 9, new[] { Cleric }, true, TestName = "Use: a cleric, a blunt weapon")]
        [TestCase(1, false, 0x26, 10, new[] { Cleric, Fighter }, true, TestName = "Use: a cleric with a second class, an edged weapon")]
        [TestCase(1, false, 0x19, 9, new[] { Fighter, Cleric }, true, TestName = "Use: a fighter and cleric, a weapon barred to clerics")]
        [TestCase(0, true, 0x26, 10, new[] { Fighter }, false, TestName = "Use: behind, a sword")]
        [TestCase(0, true, 0x19, 9, new[] { Fighter }, true, TestName = "Use: behind, the bow for the rear")]
        [TestCase(0, true, 0x1a, 9, new[] { Fighter }, false, TestName = "Use: behind, a sling")]
        [TestCase(0, true, 0x7d, 0, new[] { Fighter }, true, TestName = "Use: behind, the spell item for the rear")]
        [TestCase(0, true, 0x7c, 0, new[] { Fighter }, false, TestName = "Use: behind, another spell item")]
        [TestCase(1, false, 0x108, 14, new[] { Fighter }, true, TestName = "Use: a fighter, the free scroll")]
        [TestCase(1, false, 0x109, 14, new[] { Fighter }, false, TestName = "Use: a fighter, a mage's scroll")]
        [TestCase(1, false, 0x109, 14, new[] { Mage }, true, TestName = "Use: a mage, a mage's scroll")]
        [TestCase(1, false, 0x117, 14, new[] { Mage }, false, TestName = "Use: a mage, a priest's scroll")]
        [TestCase(1, false, 0x117, 14, new[] { Cleric }, true, TestName = "Use: a cleric, a priest's scroll")]
        [TestCase(1, false, 0x13e, 14, new[] { Fighter }, true, TestName = "Use: a fighter, a scroll past the ranges")]
        public void WhoMayUseWhat(int member, bool dungeon, int item, int kind, int[] classes, bool may)
        {
            var g = World(dungeon: dungeon, defs: new Def(item, kind));
            g.Party[member] = ItemWorld.Member(classes);
            Assert.That(ItemRules.CanUseItem(g, member, item, out _), Is.EqualTo(may));
        }

        /// <summary>The two ranges of spell items: the first three attack from a hand but are no weapons; a sling attacks without being one either.</summary>
        [Test]
        public void SpellItemsAndSlingsAttack()
        {
            var g = World();
            Assert.That(new[] { 0x7a, 0x7b, 0x7d, 0x7e, 0x86, 0x87 }.Select(i => (ItemRules.IsHandSpell(g, i), ItemRules.IsWeapon(g, i))), Is.EqualTo(new[]
                { (false, false), (true, false), (true, false), (true, true), (true, true), (false, false) }), "(from a hand, a weapon)");
            bool Attacks(int item) { g.Party[1].Items[Hand0] = item; return HandRules.CanAttack(g, 1, 0); }
            Assert.That(new[] { 0x19, 0x1a, 0x7b, Plain }.Select(Attacks), Is.EqualTo(new[] { true, true, true, false }), "attacks");
        }

        /// <summary>Which slot of the doll takes the item by the member's race and class (-1: none); the click is in the upper half.</summary>
        [TestCase(PackRace, Fighter, 0xde, 4, Body)] [TestCase(PackRace, Fighter, Armour, 4, -1)] [TestCase(PackRace, Thief, 0xde, 4, -1)] [TestCase(PackRace, Fighter, Cloak, 8, -1)]
        [TestCase(PackRace, Fighter, OtherHelm, 3, Head)] [TestCase(PackRace, Fighter, 0x19b, 0, PartyInventory.SlotKey)]
        [TestCase(SmallRace, Fighter, 0xe0, 4, Body)] [TestCase(SmallRace, Thief, 0xe0, 4, Body)] [TestCase(SmallRace, Mage, 0xe0, 4, -1)] [TestCase(SmallRace, Fighter, 0xde, 4, -1)]
        [TestCase(SmallRace, Fighter, Cloak, 8, -1)] [TestCase(SmallRace, Fighter, OtherHelm, 3, -1)] [TestCase(SmallRace, Fighter, 0x19b, 0, -1)] [TestCase(SmallRace, Fighter, Plain, 0, Hand0)]
        [TestCase(0, Fighter, 0xe0, 4, -1)] [TestCase(0, Fighter, 0xde, 4, Body)] [TestCase(0, Fighter, Armour, 4, Body)] [TestCase(0, Fighter, Cloak, 8, Body)]
        [TestCase(0, Thief, Armour, 4, -1)] [TestCase(0, Thief, 0xbc, 4, Body)] [TestCase(0, Mage, Armour, 4, -1)]
        public void WhoWearsWhat(int race, int cls, int item, int kind, int slot)
        {
            var g = World(defs: new Def(item, kind));
            g.Party[0] = ItemWorld.Member(cls);
            g.Party[0].Race = race;
            Assert.That(ItemRules.DollSlotForItem(g, 0, item, 0x20), Is.EqualTo(slot));
        }

        // The member of place m with the two blades in its hands.
        static void GiveBlades(GameState g, int m, int cls = Ranger, int race = BladesRace, int status = 0x80, int first = 0x15)
        {
            var c = g.Party[m] = ItemWorld.Member(cls);
            (c.Race, c.Status) = (race, status);
            c.Items[Hand0] = first;
            c.Items[Hand1] = 0x15 + 0x16 - first;
        }

        static (bool, bool) Hands(GameState g, int m) => (HandRules.Usable(g, m, 0), HandRules.Usable(g, m, 1));

        /// <summary>The companion's two blades work from both hands in either order; with any of its marks missing the heavier or second one is blocked as for everybody.</summary>
        [TestCase(Ranger, BladesRace, 0x80, 0x15, true)] [TestCase(Ranger, BladesRace, 0x80, 0x16, true)]
        [TestCase(Fighter, BladesRace, 0x80, 0x15, false)] [TestCase(Ranger, 0, 0x80, 0x15, false)] [TestCase(Ranger, BladesRace, 0, 0x15, false)]
        public void TheTwoBladesOfTheCompanion(int cls, int race, int status, int first, bool both)
        {
            var g = World(defs: new[] { new Def(0x15, ItemClass.Edged, weight: 8, grip: 1), new Def(0x16, ItemClass.Edged, weight: 8, grip: 1) });
            GiveBlades(g, 1, cls, race, status, first);
            Assert.That(Hands(g, 1), Is.EqualTo((true, both)));
        }

        /// <summary>DF-E270, DF-E271: behind, the blades are blocked only while somebody in front can act; a paralysed companion uses none; a hand that recovers waits.</summary>
        [Test]
        public void TheTwoBladesBehindAndHeld()
        {
            var g = World(dungeon: true, defs: new[] { new Def(0x15, ItemClass.Edged, weight: 8, grip: 1), new Def(0x16, ItemClass.Edged, weight: 8, grip: 1) });
            GiveBlades(g, 0);
            Assert.That(Hands(g, 0), Is.EqualTo((false, false)), "behind");
            g.Party[1].Status = g.Party[2].Status = ItemRules.StatusDead;
            Assert.That(Hands(g, 0), Is.EqualTo((true, true)), "nobody in front can act");
            g.Party[0].HandCooldown[1] = 5;
            Assert.That(Hands(g, 0), Is.EqualTo((true, false)), "one hand recovers");
            g.Party[0].Status |= 0x200;
            Assert.That(Hands(g, 0), Is.EqualTo((false, false)), "paralysed");
        }

        /// <summary>DF-E373: a sword behind is of use once nobody in front lives.</summary>
        [Test]
        public void ASwordBehindWithTheFrontRankDead()
        {
            var g = World(dungeon: true, defs: new Def(0x20, ItemClass.Edged, weight: 8, grip: 1));
            g.Party[0] = ItemWorld.Member(Fighter);
            g.Party[0].Items[Hand0] = 0x20;
            Assert.That(Hands(g, 0).Item1, Is.False, "behind");
            g.Party[1].Status = g.Party[2].Status = ItemRules.StatusDead;
            Assert.That(Hands(g, 0).Item1, Is.True, "nobody in front lives");
        }

        /// <summary>Behind, beside an empty hand, the rank blocks a spell item, but not the one made for the rear.</summary>
        [TestCase(0x7d, true)] [TestCase(0x7c, false)]
        public void SpellItemsFromTheRear(int item, bool usable)
        {
            var g = World(dungeon: true);
            g.Party[0].Items[Hand0] = item;
            Assert.That(Hands(g, 0), Is.EqualTo((usable, false)));
        }

        // ---- The helm ----

        // Strength, dexterity.
        static (int, int) Powers(GameState g, int m) => (g.Party[m].Ability[PartyInventory.Strength], g.Party[m].Ability[PartyInventory.Dexterity]);

        /// <summary>DF-E274: each level's powers come with the helm and exactly they go with it, also at the highest strength, which it does not raise.</summary>
        [TestCase(Helm1, 16, 16, 14)] [TestCase(Helm2, 16, 17, 14)] [TestCase(Helm3, 16, 17, 16)] [TestCase(Helm2, 20, 20, 14)] [TestCase(Helm3, 20, 20, 16)] [TestCase(OtherHelm, 16, 16, 14)]
        public void TheHelmGivesAndTakes(int helm, int strength, int strengthOn, int dexterityOn)
        {
            var g = World();
            Strength(g.Party[1], strength);
            for (int time = 0; time < 2; time++)
            {
                PartyInventory.Put(g, 1, Head, helm, 1);
                Assert.That(Powers(g, 1), Is.EqualTo((strengthOn, dexterityOn)), "on");
                PartyInventory.Put(g, 1, Head, -1, 0);
                Assert.That(Powers(g, 1), Is.EqualTo((strength, 14)), "off");
            }
        }

        /// <summary>DF-E358: the helm's point of strength is not the member's own, so one drained while it is worn comes back; -1 and 0 are the record's marks for none and for the original's one point.</summary>
        [TestCase(16, null)] [TestCase(16, 0)] [TestCase(20, null)]
        public void StrengthDrainedUnderTheHelmComesBack(int strength, int? recorded)
        {
            var g = World();
            var c = g.Party[1];
            Strength(c, strength);
            c.BaseAbility[PartyInventory.Strength] = strength;
            PartyInventory.Put(g, 1, Head, Helm2, 1);
            if (recorded != null) c.ItemStrengthSaved[1] = recorded.Value;
            PartyInventory.AddStrength(g, 1, -1);
            for (int i = 0; i < 3; i++)
            {
                c.StrengthDrainTick = 1;
                g.Clock.GameClock++;
                MemberEffects.ExpireEffects(g);
            }
            PartyInventory.Put(g, 1, Head, -1, 0);
            Assert.That(Powers(g, 1), Is.EqualTo((strength, 14)));
        }

        /// <summary>The helm works on the head only; one helm for another takes the old one's powers and gives the new one's.</summary>
        [Test]
        public void TheHelmWorksOnTheHeadOnly()
        {
            var g = World();
            PartyInventory.Put(g, 1, Hand0, Helm3, 1);
            PartyInventory.Put(g, 1, 0, Helm3, 1);
            Assert.That(Powers(g, 1), Is.EqualTo((16, 14)), "in the hand and in the pack");
            PartyInventory.Put(g, 1, Head, Helm3, 1);
            PartyInventory.Put(g, 1, Head, Helm2, 1);
            Assert.That(Powers(g, 1), Is.EqualTo((17, 14)), "exchanged");
        }

        /// <summary>Every way off the head outside the inventory screen takes the powers along: exchanged with the pointer, taken from the party, left with the pack.</summary>
        [TestCase("pointer")] [TestCase("taken")] [TestCase("pack")]
        public void EveryWayOffTheHeadTakesThePowers(string way)
        {
            var g = World();
            PartyInventory.Put(g, 1, Head, Helm3, 1);
            Assert.That(Powers(g, 1), Is.EqualTo((17, 16)), "on");
            if (way == "pointer") PartyItems.SwapWithPointer(g, 1, Head, false, out _);
            if (way == "taken") PartyInventory.RemoveItem(g, Helm3);
            if (way == "pack") PartyInventory.DropPack(g, 1, -1);
            Assert.That((g.Party[1].Items[Head], Powers(g, 1)), Is.EqualTo((-1, (16, 14))), "off");
        }

        /// <summary>A member stored away with the helm on its head is stored without the powers, the items going another way; the member itself keeps them.</summary>
        [Test]
        public void AMemberStoredAwayIsStoredWithoutTheHelmsPowers()
        {
            var g = World();
            g.Party[1].Name = "Test";
            g.NpcTemplates = new[] { g.Party[1].Copy() };
            PartyInventory.Put(g, 1, Head, Helm3, 1);
            Companions.StoreTemplate(g, 1);
            var stored = g.NpcTemplates[0];
            Assert.That((stored.Items[Head], stored.Ability[PartyInventory.Strength], stored.Ability[PartyInventory.Dexterity]), Is.EqualTo((-1, 16, 14)), "stored");
            Assert.That(Powers(g, 1), Is.EqualTo((17, 16)), "the member");
        }

        /// <summary>DF-E273: a helm a leaving member cannot keep goes on the first other member's free head and works there; a head with a helm keeps it and the one handed over goes into the pack.</summary>
        [Test]
        public void TheHelmIsHandedOver([Values(-1, Helm2, OtherHelm)] int worn)
        {
            var g = World();
            if (worn != -1) PartyInventory.Put(g, 0, Head, worn, 1);
            PartyInventory.Put(g, 1, Head, Helm3, 1);
            PartyInventory.DropPack(g, 1, -1);
            var first = g.Party[0];
            Assert.That((first.Items[Head], first.Items[0]), Is.EqualTo(worn == -1 ? (Helm3, -1) : (worn, Helm3)), "(head, pack)");
            Assert.That(Powers(g, 0), Is.EqualTo(worn == -1 ? (17, 16) : worn == Helm2 ? (17, 14) : (16, 14)));
            Assert.That(g.Here.FloorItems, Is.Empty);
        }

        /// <summary>A race without a head slot takes the helm into the pack; with every pack full it lies at the party instead of being lost.</summary>
        [Test]
        public void TheHelmHandedOverFindsAPlace()
        {
            var g = World();
            g.Party[0].Race = SmallRace;
            PartyInventory.HandOverHelm(g, 1, Helm1, 1);
            Assert.That((g.Party[0].Items[Head], g.Party[0].Items[0]), Is.EqualTo((-1, Helm1)), "no head slot");
            FillPack(g, 0);
            FillPack(g, 2);
            PartyInventory.HandOverHelm(g, 1, Helm2, 1);
            Assert.That(g.Party[3].Items[0], Is.EqualTo(Helm2), "the next with room");
            FillPack(g, 3);
            PartyInventory.HandOverHelm(g, 1, Helm3, 1);
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { Helm3 }), "no room anywhere");
        }

        /// <summary>What a companion hands over goes into the slots the race has; the helm among it to another member's head.</summary>
        [Test]
        public void ReceivingWhatACompanionHandsOver()
        {
            var g = World();
            g.Party[1].Race = PackRace;
            for (int k = 0; k < Character.ItemSlots; k++) g.Dialogue.HandoverItems[k] = -1;
            g.Dialogue.HandoverItems[0] = Plain;
            g.Dialogue.HandoverItems[Head] = Helm2;
            TestWorld.Run(Companions.ReceiveHandedItems(g, 1));
            Assert.That((g.Party[1].Items[0], g.Party[1].Items[4]), Is.EqualTo((-1, Plain)), "the pack from slot 4 on");
            Assert.That((g.Party[0].Items[Head], Powers(g, 0)), Is.EqualTo((Helm2, (17, 14))), "the helm");
            Assert.That(g.Here.FloorItems, Is.Empty);
        }

        // ---- Taking, giving, dropping ----

        /// <summary>Taking an item from the party ends at the first one: the hand, then the members in order; the others keep theirs.</summary>
        [Test]
        public void TakingAwayEndsAtTheFirst()
        {
            var g = World();
            g.Party[1].Items[3] = g.Party[1].Items[7] = g.Party[2].Items[0] = Plain;
            int Left() => g.Party.Sum(c => c.Items.Count(i => i == Plain));
            PartyInventory.RemoveItem(g, Plain);
            Assert.That((g.Party[1].Items[3], Left()), Is.EqualTo((-1, 2)));
            PartyInventory.RemoveItem(g, Plain);
            Assert.That((g.Party[1].Items[7], Left()), Is.EqualTo((-1, 1)));
        }

        /// <summary>Asked for one member, the search sees the pointer and that member only.</summary>
        [Test]
        public void SearchingOneMember()
        {
            var g = World();
            g.Party[2].Items[4] = Plain;
            Assert.That((PartyInventory.HasItem(g, Plain), PartyInventory.HasItem(g, Plain, 1), PartyInventory.HasItem(g, Plain, 2)), Is.EqualTo((true, false, true)));
            g.SetHeldItem(Plain, 0);
            Assert.That(PartyInventory.HasItem(g, Plain, 1), Is.True, "on the pointer");
        }

        /// <summary>DF-E272: given to the party or come back from a throw, an item goes to the first slot the race's pack has; a pack with only the missing four free is full.</summary>
        [Test]
        public void GivingToTheShortPack()
        {
            var g = World();
            g.Party[0].Race = PackRace;
            g.Party[0].Items[Hand0] = g.Party[0].Items[Hand1] = Plain;
            g.SetHeldItem(OtherHelm, 0);     // with an empty pointer the item goes there
            PartyInventory.Give(g, Plain);
            PartyInventory.MemberGive(g, Load, 1, 0);
            Assert.That((g.Party[0].Items[0], g.Party[0].Items[4], g.Party[0].Items[5]), Is.EqualTo((-1, Plain, Load)));
            for (int k = 4; k < PartyInventory.PackSlots; k++) g.Party[0].Items[k] = Plain;
            PartyInventory.Give(g, Load);
            Assert.That((g.Party[0].Items[0], g.Party[1].Items[0]), Is.EqualTo((-1, Load)), "the next member");
        }

        // An item that cannot be put down and is no helm.
        internal static readonly int Kept = MenzoScreen.Clicks.Undroppable.First(i => Array.IndexOf(MenzoItems.Tables.Helms, i) < 0);

        /// <summary>What cannot be put down raises its event when it is thrown or its member empties the pack, and stays where it was; other items lie there.</summary>
        [TestCase("thrown")] [TestCase("pack")]
        public void WhatCannotBePutDown(string way)
        {
            int kept = Kept;
            foreach (int item in new[] { Plain, kept })
            {
                var g = World(defs: new[] { new Def(Plain, 0, weight: 20), new Def(kept, 0, weight: 20) });
                g.Party[1].Items[2] = item;
                if (way == "thrown") TestWorld.Run(ThrownItems.Throw(g, item, 0, g.Numbers.AheadColumn, -1));
                if (way == "pack") PartyInventory.DropPack(g, 1, -1);
                Assert.That((g.Here.FloorItems.Count, g.PendingStoryEvent), Is.EqualTo(item == Plain ? (1, 0) : (0, MenzoScreen.Clicks.UndroppableEvent)), $"item {item:x}");
                Assert.That(g.Party[1].Items[2], Is.EqualTo(item), "the slot");
            }
        }

        /// <summary>DF-E297: with no slot free it lies on the floor instead of being lost, and nothing is said about it.</summary>
        [TestCase("replaced")] [TestCase("given")] [TestCase("returned")] [TestCase("figure")]
        public void WhatCannotBePutDownLiesDownWithoutRoom(string way)
        {
            var g = World(defs: new[] { new Def(Plain, 0), new Def(Kept, 0) });
            for (int m = 0; m < GameState.PartySize; m++)
            {
                FillPack(g, m);
                g.Party[m].Items[Hand0] = g.Party[m].Items[Hand1] = Plain;
            }
            g.SetHeldItem(Plain, 0);
            if (way == "replaced")
            {
                for (int k = 0; k < Character.ItemSlots; k++) g.Dialogue.HandoverItems[k] = -1;
                g.Dialogue.HandoverItems[0] = Kept;
                TestWorld.Run(Companions.ReceiveHandedItems(g, 1));
            }
            if (way == "given") PartyInventory.Give(g, Kept);
            if (way == "returned") PartyInventory.MemberGive(g, Kept, 0, 1);
            if (way == "figure")
            {
                var m = new PlacedObject { Row = g.PartyY, Col = g.PartyX, Walk = new FigureWalkState() };
                m.Walk.Carried[0] = Kept;
                g.Here.Monsters.Add(m);
                FigureWalk.Die(g, g.Here.Monsters.Count - 1);
            }
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { Kept }));
            Assert.That(g.PendingStoryEvent, Is.Zero);
        }

        /// <summary>The flag of a story item goes out when it leaves the party on a way that is no sequence too, and when it is thrown.</summary>
        [TestCase("pack")] [TestCase("thrown")]
        public void LeavingAStoryItemIsNotedOnEveryWay(string way)
        {
            const int item = 0x5a, flag = 0x4a;
            var g = World(defs: new Def(item, 0, weight: 20));
            g.SetQuestFlag(flag);
            g.Party[1].Items[2] = item;
            if (way == "pack") PartyInventory.DropPack(g, 1, -1);
            if (way == "thrown") TestWorld.Run(ThrownItems.Throw(g, item, 0, g.Numbers.AheadColumn, -1));
            Assert.That((g.Here.FloorItems.Count, g.TestQuestFlag(flag) != 0), Is.EqualTo((1, false)));
        }

        // ---- Throwing ----

        /// <summary>A thrown item flies as high as the party is above the floor and lies on the floor when it lands.</summary>
        [Test]
        public void AThrownItemFliesAtThePartysHeight()
        {
            var g = World(defs: new Def(Plain, 0, weight: 20));
            g.PartyHeight = g.Numbers.HeightOnFloor + 40;
            g.Here.Monsters.Clear();
            TestWorld.Run(ThrownItems.Throw(g, Plain, 0, g.Numbers.AheadColumn, -1));
            var it = g.Here.FloorItems.Single();
            Assert.That((it.Flying, it.Raise), Is.EqualTo((true, 40)), "in flight");
            for (int k = 0; k < 100 && it.Flying; k++) TestWorld.Run(WorldStep.Step(g));
            Assert.That((it.Flying, it.Raise), Is.EqualTo((false, 0)), "landed");
        }

        /// <summary>The one thrown weapon breaks at what it hits; others lie there.</summary>
        [TestCase(0x1b, 0)] [TestCase(Plain, 1)]
        public void TheWeaponThatIsGoneAfterAHit(int item, int left)
        {
            var g = World(defs: new[] { new Def(0x1b, ItemClass.Thrown, weight: 4), new Def(Plain, ItemClass.Thrown, weight: 4) });
            g.Numbers = new WorldNumbers();     // here thrown items hit figures already; in the second game with its combat
            g.PartyHeight = 0;
            g.Combat = StrahdCombat.Tables;
            g.MonsterTypes = Enumerable.Range(0, 0x60).Select(k => new MonsterType { Radius = 0x8000, HitDice = 3, Hostile = true }).ToArray();
            var figure = TestWorld.Figure(TestWorld.Fx(5, 0x8000), TestWorld.Fx(6, 0x8000), Combat.CombatFlowTests.Blows);
            figure.Hp = 50;
            figure.Walk = new FigureWalkState { ActsAt = uint.MaxValue };     // it stands still
            g.Here.Monsters.Clear();
            g.Here.Monsters.Add(figure);
            TestWorld.Run(ThrownItems.Throw(g, item, 0, g.Numbers.AheadColumn, 1));
            for (int k = 0; k < 100 && g.Here.FloorItems.Any(i => i.Flying); k++) TestWorld.Run(WorldStep.Step(g));
            Assert.That(g.Here.FloorItems.Count, Is.EqualTo(left));
        }

        /// <summary>A returning weapon still in flight is back in the thrower's hand before the party leaves the level; what else flies stays.</summary>
        [Test]
        public void AReturningWeaponIsBackBeforeThePartyLeaves()
        {
            var g = World(defs: new Def(Plain, 0, weight: 20));
            TestWorld.Run(ThrownItems.Throw(g, 0x1c, 1, g.Numbers.AheadColumn, 2));
            TestWorld.Run(ThrownItems.Throw(g, Plain, 0, g.Numbers.AheadColumn, 2));
            Assert.That(g.Here.FloorItems.Count(i => i.Flying), Is.EqualTo(2), "both in flight");
            g.Story.Leaving(3, 4);
            Assert.That((g.Party[2].Items[Hand0], PartyInventory.SlotIdentified(g, 2, Hand0)), Is.EqualTo((0x1c, 1)));
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { Plain }));
        }
    }
}
