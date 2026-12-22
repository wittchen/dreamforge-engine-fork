// SPDX-License-Identifier: GPL-3.0-only
// The item and inventory rules (revenloft-re src/game/ui/inventory.c, src/game/items/use.c, invrules.c, itemrule.c,
// hands.c, src/game/script/dialogue.c, src/game/party/order.c) on items made here; the expected values are worked out
// from the original's code in each test.
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.Items.ItemWorld;

namespace DreamForge.Tests.Items
{
    public class ItemRuleTests
    {
        const int LongSword = 0x25, ShortSword = 0x27, SwordSix = 0x28, BroadSword = 0x29, Mace = 0x2A, Club = 0x24,
                  Dagger = 0x2B, Dagger2 = 0x59, TwoHandedSword = 0x2C, Spear = 0x2E, Sling = 0x31, Bow = 0x30,
                  Leather = 0x0C, Helm = 0x1A, Shield = 0x21, Cloak = 0x10B, Bracers = 0x51, ProtectionRing = 0x46;

        static ItemTypes Weapons() => Types(
            new Def(LongSword, ItemClass.Edged, weight: 8, grip: 1), new Def(ShortSword, ItemClass.Edged, weight: 6),
            new Def(SwordSix, ItemClass.Edged, weight: 6), new Def(BroadSword, ItemClass.Edged, weight: 10),
            new Def(Mace, ItemClass.Blunt, weight: 12, grip: 1), new Def(Club, ItemClass.Blunt, weight: 4),
            new Def(Dagger, ItemClass.Edged, weight: 2), new Def(Dagger2, ItemClass.Edged, weight: 2),
            new Def(TwoHandedSword, ItemClass.Edged, weight: 30, grip: 2), new Def(Spear, ItemClass.Thrown, weight: 10),
            new Def(Sling, ItemClass.Blunt), new Def(Bow, 0, weight: 6, grip: 2),
            new Def(Leather, ItemClass.Armour, weight: 30, ac: -2), new Def(Helm, ItemClass.Helm, weight: 4, ac: -1, ench: 1),
            new Def(Shield, ItemClass.Shield, weight: 20, ac: -1), new Def(Cloak, ItemClass.Cloak, ench: 2),
            new Def(Bracers, ItemClass.Gloves, ac: -2), new Def(ProtectionRing, ItemClass.Ring, ac: -1),
            new Def(1, 0, weight: 200), new Def(2, 0, weight: 200), new Def(3, 0, weight: 140), new Def(4, 0, weight: 2), new Def(5, 0, weight: 250));

        [Test]
        public void ArmourClassCountsWornItemsDexterityUsableHandsBandsAndEffects()
        {
            var g = New(Weapons());
            var c = g.Party[0];
            c.Ability[PartyInventory.Dexterity] = 16;                 // dex_adjust[15] = -2
            c.Items[PartyInventory.SlotBody] = Leather;                // -2
            c.Items[PartyInventory.SlotHead] = Helm;                   // -1, enchantment 1: -2
            c.Items[PartyInventory.SlotHand1] = Shield;                // -1
            c.Items[PartyInventory.SlotRing0] = ProtectionRing;        // -1
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(10 - 2 - 2 - 2 - 1 - 1), "worn items, dexterity, shield, ring");
            c.Items[PartyInventory.SlotHand0] = Bow;
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(3), "the two-handed bow makes the shield's hand unusable");
            c.Items[PartyInventory.SlotHand0] = -1;
            c.Items[0] = 1; c.Items[1] = 2;                            // 400 half pounds = 200 pounds > 195 at strength 16: band 4
            Assert.That(PartyInventory.EncumbranceLevel(g, 0), Is.EqualTo(4));
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(2 + 3), "severe encumbrance +3");
            c.Items[PartyInventory.SlotBody] = -1;
            c.Effects |= PartyInventory.EffectArmour;                  // 10 - 2 - 2 - 1 + 3 = 8, capped at 6, ring -1
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(5), "the armor spell caps at 6 without body armour");
            c.Effects |= PartyInventory.EffectDragonScales;
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(3), "dragon scales -2");
        }

        /// <summary>DF-E1: the bracers cap at 5 and add their own enchantment (0); the original added the cloak's +2 a second time (3).</summary>
        [Test]
        public void BracersAddTheirOwnEnchantment()
        {
            var g = New(Weapons());
            var c = g.Party[0];
            c.Items[PartyInventory.SlotBody] = Cloak;
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(8), "the cloak +2 alone");
            c.Items[PartyInventory.SlotGloves] = Bracers;
            Assert.That(PartyInventory.ArmourClass(g, 0), Is.EqualTo(5), "capped at 5, the cloak's -2 not again");
        }

        static (bool, bool) Hands(GameState g, int member) => (HandRules.Usable(g, member, 0), HandRules.Usable(g, member, 1));

        static (bool, bool) Hold(GameState g, int member, int item0, int item1)
        {
            g.Party[member].Items[PartyInventory.SlotHand0] = item0;
            g.Party[member].Items[PartyInventory.SlotHand1] = item1;
            return Hands(g, member);
        }

        [Test]
        public void TwoWeaponsFollowGripWeightAndClass()
        {
            var g = New(Weapons());
            Assert.That(Hold(g, 0, LongSword, ShortSword), Is.EqualTo((true, true)), "fighter, grip 1 before grip 0, the off hand lighter: both");
            Assert.That(Hold(g, 0, ShortSword, SwordSix), Is.EqualTo((true, false)), "same grip and weight: the off hand is blocked");
            Assert.That(Hold(g, 0, ShortSword, LongSword), Is.EqualTo((true, true)), "grip 0 before grip 1, weights differ: both");
            Assert.That(Hold(g, 0, Dagger, Dagger2), Is.EqualTo((true, true)), "two daggers");
            Assert.That(Hold(g, 0, TwoHandedSword, Dagger), Is.EqualTo((false, false)), "a two-handed weapon blocks both");
            g.Party[1] = Member(ItemRules.ClassCleric);
            Assert.That(Hold(g, 1, Mace, Club), Is.EqualTo((false, true)), "a cleric wields one: the heavier is blocked");
            Hold(g, 0, LongSword, ShortSword);
            g.Party[0].HandCooldown[1] = 50;
            Assert.That(Hands(g, 0), Is.EqualTo((true, false)), "a hand with a cooldown");
            g.Party[0].HandCooldown[1] = 0;
            Assert.That(HandRules.Usable(g, 0, 2), Is.False, "B084: a hand other than 0 and 1");
            g.Party[0].Status = ItemRules.StatusDead;
            Assert.That(Hands(g, 0), Is.EqualTo((false, false)), "dead");
        }

        static bool CanUse(GameState g, int member, int item) => ItemRules.CanUseItem(g, member, item, out _);

        [Test]
        public void ClassesScrollsAndTheRearRankDecideWhoUsesAnItem()
        {
            var g = New(Weapons());
            g.Party[0] = Member(ItemRules.ClassMage);
            Assert.That((CanUse(g, 0, LongSword), CanUse(g, 0, Dagger), CanUse(g, 0, Sling)), Is.EqualTo((false, true, true)), "mage");
            g.Party[0] = Member(ItemRules.ClassMage, ItemRules.ClassThief);
            Assert.That((CanUse(g, 0, BroadSword), CanUse(g, 0, LongSword)), Is.EqualTo((true, false)), "mage-thief: the thief's list too");
            g.Party[0] = Member(ItemRules.ClassFighter, ItemRules.ClassCleric);
            Assert.That((CanUse(g, 0, LongSword), CanUse(g, 0, Mace)), Is.EqualTo((false, true)), "a cleric no edged weapon");
            Assert.That(ItemRules.CanUseItem(g, 0, Mace, out int kind) && kind == 1, Is.True, "a weapon is kind 1");

            g.Party[0] = Member(ItemRules.ClassFighter);
            Assert.That(CanUse(g, 0, 0xA7), Is.False, "a fighter no mage scroll");
            g.Party[0] = Member(ItemRules.ClassThief);
            g.Party[0].Levels[0] = 10;
            Assert.That(CanUse(g, 0, 0xA7), Is.True, "a thief of level 10 reads it");
            g.Party[0].Levels[0] = 9;
            Assert.That(CanUse(g, 0, 0xCA), Is.False, "of level 9 not");
            g.Party[0] = Member(ItemRules.ClassCleric);
            Assert.That(CanUse(g, 0, 0x12D), Is.True, "the extra priest scroll");

            Assert.That(CanUse(g, 2, LongSword), Is.True, "rear rank under the sky");
            g = New(Weapons(), dungeon: true);
            Assert.That((CanUse(g, 2, LongSword), CanUse(g, 2, TwoHandedSword), CanUse(g, 2, Spear)), Is.EqualTo((false, true, true)),
                "rear rank in a dungeon: two-handed or thrown only");
            Assert.That(CanUse(g, 1, LongSword), Is.True, "the front rank");
            g.Party[0].Status = g.Party[1].Status = ItemRules.StatusGone;
            Assert.That(CanUse(g, 2, LongSword), Is.True, "no front rank");
        }

        const int Sack = 0x100, Quiver = 0x101, ScrollCase = 0x102, Pouch = 0x103, Arrow = 0x39, Scroll = 0x36, Refused = 0x114, Heavy = 0x40, HighChest = 0x112;

        static ItemTables ContainerTables() => new ItemTables
        {
            Containers = new[]
            {
                new ContainerType { Capacity = 3, MaxWeight = 10, Kind = 1, StartSlots = new[] { -1, -1, -1 } },      // the sack: 10 pounds
                new ContainerType { Capacity = 2, MaxWeight = 0x7F, Kind = StrahdItems.Tables.KindArrows, StartSlots = new[] { -1, -1 } },
                new ContainerType { Capacity = 2, MaxWeight = 0x7F, Kind = StrahdItems.Tables.KindScrolls, StartSlots = new[] { -1, -1 } },
                new ContainerType { Capacity = 2, MaxWeight = 0x7F, Kind = 0, StartSlots = new[] { -1, -1 } },
            },
            ScrollCaseRefuses = new[] { Refused },
            KindStones = StrahdItems.Tables.KindStones, KindScrolls = StrahdItems.Tables.KindScrolls, KindKeys = StrahdItems.Tables.KindKeys,
            KindArrows = StrahdItems.Tables.KindArrows, KindHolds = StrahdItems.Tables.KindHolds,
            EncumbranceLimits = StrahdItems.Tables.EncumbranceLimits,
            DexAdjust = StrahdItems.Tables.DexAdjust,
        };

        static ItemTypes ContainerItems() => Types(
            new Def(Sack, ItemClass.Container, weight: 6, sub: 0), new Def(Quiver, ItemClass.Container, weight: 2, sub: 1),
            new Def(ScrollCase, ItemClass.Container, weight: 1, sub: 2), new Def(Pouch, ItemClass.Container, weight: 2, sub: 3),
            new Def(Arrow, ItemClass.Arrow), new Def(Scroll, ItemClass.Scroll, weight: 1), new Def(Refused, ItemClass.Scroll, weight: 1),
            new Def(ShortSword, ItemClass.Edged, weight: 6), new Def(LongSword, ItemClass.Edged, weight: 8, grip: 1),
            new Def(TwoHandedSword, ItemClass.Edged, weight: 4, grip: 2), new Def(Heavy, 0, weight: 24), new Def(0x77, 0, weight: 2),
            new Def(HighChest, ItemClass.Container, weight: 40, sub: 0), new Def(HighChest & 0xFF, 0));

        /// <summary>
        /// The sack (10 pounds, weighs 6 half pounds itself) takes the 24 half pound item: 0 - 6 + 24 = 18 <= 20. The original
        /// subtracted the weight of item 0 (the sack's type), 0, and refused it (24 > 20): B060.
        /// </summary>
        /// <summary>
        /// DF-E4: the open container keeps the full number of a container item above 0x7F, and a save's low byte comes back
        /// as the off hand's item. A chest of the sack's type weighing 40 half pounds takes 24 more (0 - 40 + 24 <= 20); the original kept
        /// the low byte, item 0x12 weighing 0, and refused them (24 > 20).
        /// </summary>
        [Test]
        public void AnOpenContainerKeepsItsWholeItemNumber()
        {
            var g = New(ContainerItems(), ContainerTables());
            int kept = OpenContainer.StoredItem(HighChest);
            Assert.That((kept, Containers.ExchangeFits(g, 0, kept, -1, Heavy)), Is.EqualTo((HighChest, true)), "its own weight");
            Assert.That(OpenContainer.Restore(HighChest & 0xFF, HighChest), Is.EqualTo(HighChest), "loaded: the off hand's item");
            Assert.That((OpenContainer.Restore(-1, HighChest), OpenContainer.Restore(0x12, ShortSword)), Is.EqualTo((-1, 0x12)), "closed or another item: as read");
        }

        [Test]
        public void ACarriedContainerFollowsItsKindGripWeightAndSlots()
        {
            var g = New(ContainerItems(), ContainerTables());
            Assert.That(Containers.PutSlot(g, 0, Sack, Heavy), Is.EqualTo(0), "B060: the sack's own weight is subtracted");
            Assert.That((Containers.PutSlot(g, 1, Quiver, ShortSword), Containers.PutSlot(g, 1, Quiver, Arrow)), Is.EqualTo((-1, 0)), "a quiver takes arrows");
            Assert.That((Containers.PutSlot(g, 2, ScrollCase, Refused), Containers.PutSlot(g, 2, ScrollCase, Scroll)), Is.EqualTo((-1, 0)), "the scroll case's refused items");
            Assert.That((Containers.PutSlot(g, 0, Sack, LongSword), Containers.WindowAccepts(g, 1, LongSword)), Is.EqualTo((0, true)),
                "DF-E3: grip 1 goes in both ways, the original's carried container took grip 0 only");
            Assert.That((Containers.PutSlot(g, 0, Sack, TwoHandedSword), Containers.WindowAccepts(g, 1, TwoHandedSword)), Is.EqualTo((-1, false)), "no grip 2");
            Assert.That((Containers.PutSlot(g, 0, Sack, Pouch), Containers.PutSlot(g, 3, Pouch, Sack), Containers.PutSlot(g, 0, Sack, Quiver)),
                Is.EqualTo((0, -1, -1)), "containers in containers by kind");

            g.Party[0].Items[0] = Sack;
            Assert.That(Containers.PutItem(g, 0, 0, ShortSword, 1), Is.True);
            Assert.That((g.Containers[0].Slots[0], Containers.SlotIdentified(g, 0, 0)), Is.EqualTo((ShortSword, 1)), "stored, identified");
            g.Containers[0].Slots[1] = g.Containers[0].Slots[2] = 0x77;
            Assert.That(Containers.PutSlot(g, 0, Sack, 0x77), Is.EqualTo(-1), "full");
        }

        [Test]
        public void WeightsCountNestedContentsAndTheBandsComeFromStrength()
        {
            var tables = ContainerTables();
            var g = New(ContainerItems(), tables);
            g.Containers[0].Slots[0] = Pouch;
            g.Containers[3].Slots[0] = ShortSword;
            Assert.That(Containers.Weight(g, 0), Is.EqualTo(2 + 6), "the pouch and the sword in it");
            g.Party[0].Items[5] = Sack;
            Assert.That(PartyInventory.CarriedWeight(g, 0), Is.EqualTo((6 + 8) / 2), "pounds");
            tables.AnyContainerType = 3; tables.AnyContainerItem = Pouch;
            Assert.That(Containers.Weight(g, 3), Is.EqualTo(2), "the any-container type weighs its item");

            g = New(Weapons());
            var c = g.Party[0];
            c.Items[0] = 3;                                            // 70 pounds: strength 16's first limit
            Assert.That(PartyInventory.EncumbranceLevel(g, 0), Is.EqualTo(0));
            c.Items[1] = 4;                                            // 71
            Assert.That(PartyInventory.EncumbranceLevel(g, 0), Is.EqualTo(1));
            c.Items[2] = 5;                                            // 196 > 195
            Assert.That(PartyInventory.EncumbranceLevel(g, 0), Is.EqualTo(4));

            c.BaseAbility[PartyInventory.Strength] = 18;
            c.Ability[PartyInventory.Strength] = 18; c.ExceptionalStrength = 100;
            Assert.That((PartyInventory.MaxCarry(g, 0), PartyInventory.CurrentMaxCarry(g, 0)), Is.EqualTo((255, 480)),
                "the original's rolled 18 against the band's current 18/00 (B064: the display takes the second)");
            c.Ability[PartyInventory.Strength] = 25; c.BaseAbility[PartyInventory.Strength] = 25;
            Assert.That((PartyInventory.EncumbranceLevel(g, 0), PartyInventory.MaxCarry(g, 0)), Is.EqualTo((0, 480)), "B162: strength 25 reads the last row");
        }

        [Test]
        public void ThePartyHasAndGivesUpItemsInHandsSlotsAndContainers()
        {
            var g = New(ContainerItems(), ContainerTables());
            g.Party[1].Items[0] = Sack;
            g.Containers[0].Slots[1] = 0x77;
            Assert.That(PartyInventory.HasItem(g, 0x77), Is.True, "in a carried sack");
            g.Party[1].Status = ItemRules.StatusGone;
            Assert.That(PartyInventory.HasItem(g, 0x77), Is.False, "not with a member who is gone");
            g.SetHeldItem(Sack, 0);
            Assert.That(PartyInventory.HasItem(g, 0x77), Is.True, "in the held sack");
            PartyInventory.RemoveItem(g, 0x77);
            Assert.That((g.Containers[0].Slots[1], g.HeldItem), Is.EqualTo((-1, Sack)), "taken out of the held sack");

            g.SetHeldItem(-1, 0);
            var c = g.Party[0];
            c.Items[0] = c.Items[3] = 0x77;
            c.Identified = 0b1001;
            PartyInventory.RemoveItem(g, 0x77);
            Assert.That((c.Items[0], c.Items[3], c.Identified), Is.EqualTo((-1, -1, 0b1001)), "as the original: every slot emptied, the bits kept");
        }

        [Test]
        public void ThePiecesCountTheHeldItemOnceAndEveryCarriedCopy()
        {
            var g = New(Types(new Def(StrahdParty.Piece, 0)));
            for (int k = 0; k < PartyInventory.PackSlots; k++) g.Party[0].Items[k] = StrahdParty.Piece;
            g.Party[1].Items[0] = g.Party[1].Items[1] = StrahdParty.Piece;
            Assert.That(StrahdParty.HasAllItemPieces(g), Is.False, "14");
            g.SetHeldItem(StrahdParty.Piece, 0);
            Assert.That(StrahdParty.HasAllItemPieces(g), Is.True, "15");
        }

        /// <summary>B083: the ointment is used on a hurt, diseased or poisoned member and kept for a healthy one (the original inverted the second test).</summary>
        [Test]
        public void TheOintmentHelpsTheHurtTheDiseasedAndThePoisoned()
        {
            var g = New(Weapons());
            g.Party[0].HitPoints = 5;
            g.Party[1].Status = ItemRules.StatusDiseased;
            g.Party[2].Status = ItemRules.StatusPoisoned;
            Assert.That((ItemRules.OintmentHelps(g, 0), ItemRules.OintmentHelps(g, 1), ItemRules.OintmentHelps(g, 2), ItemRules.OintmentHelps(g, 3)),
                Is.EqualTo((true, true, true, false)));
        }

        [Test]
        public void TheDialoguesGiveAndDropItems()
        {
            var g = New(Weapons());
            StrahdParty.GiveItem(g, 0x90);
            Assert.That(g.HeldItem, Is.EqualTo(0x94), "0x90 becomes 0x94, onto the empty cursor");
            StrahdParty.GiveItem(g, 0x78);
            StrahdParty.GiveItem(g, 0x78);
            Assert.That((g.Party[0].Items[0], g.Party[0].Items[1]), Is.EqualTo((0x78, -1)), "then into a pack slot, 0x78 only once");
            g.Party[1].Items[0] = ShortSword;
            g.Party[1].Items[1] = StrahdParty.KeptOnDrop;
            int before = g.Here.FloorItems.Count;
            StrahdParty.DropPack(g, 1);
            Assert.That(g.Here.FloorItems.Count - before, Is.EqualTo(1), "all but 0xA6");
            Assert.That(g.Here.FloorItems[g.Here.FloorItems.Count - 1].Type, Is.EqualTo(ShortSword));
        }

        [Test]
        public void SwappedMembersKeepTheirThrownItems()
        {
            var g = New(Weapons());
            var (one, two) = (g.Party[1], g.Party[2]);
            var missile = new PlacedObject { StateBits = 1 << 11 };
            var floor = new PlacedObject { StateBits = 2 << 11 | 1 };
            var other = new PlacedObject { StateBits = 3 << 11 };
            var spent = new PlacedObject { StateBits = 1 << 11 };   // past the count: no longer in flight
            g.Missiles.Add(missile);
            g.Missiles.Add(spent);
            g.MissileCount = 1;
            g.Here.FloorItems.Add(floor);
            g.Here.FloorItems.Add(other);
            PartyInventory.SwapMembers(g, 1, 2);
            Assert.That((g.Party[1], g.Party[2]), Is.EqualTo((two, one)));
            Assert.That((missile.StateBits, floor.StateBits, other.StateBits), Is.EqualTo((2 << 11, 1 << 11 | 1, 3 << 11)));
            Assert.That(spent.StateBits, Is.EqualTo(1 << 11), "only the counted missiles");
        }

        [Test]
        public void StrengthGlovesHoldTheStrengthAndChargesRunOut()
        {
            var g = New(Types(new Def(0x4D, 0, sub: 3)));
            var c = g.Party[0];
            Assert.That((PartyInventory.AddStrength(g, 0, 10), c.Ability[0]), Is.EqualTo((4, 20)), "at most 20");
            c.Ability[0] = 16;
            c.Items[PartyInventory.SlotGloves] = 0x54;
            PartyInventory.GloveItemEffects(g, 0, -1, 0x54);
            Assert.That((c.Ability[0], c.ItemStrengthSaved[0]), Is.EqualTo((20, 16)), "the gloves on");
            Assert.That((PartyInventory.AddStrength(g, 0, 3), c.Ability[0], PartyInventory.BaseStrength(g, 0)), Is.EqualTo((3, 20, 19)), "the change goes to the saved strength");
            c.Items[PartyInventory.SlotGloves] = -1;
            PartyInventory.GloveItemEffects(g, 0, 0x54, -1);
            Assert.That(c.Ability[0], Is.EqualTo(19), "the gloves off");
            c.Ability[0] = 0;
            Assert.That((PartyInventory.AddStrength(g, 0, -1), c.Ability[0]), Is.EqualTo((0, 0)), "B1104: never below 0");

            g.ItemCharges[3] = 1;
            Assert.That((ItemRules.ChargeLeft(g, 0x4D), ItemRules.SpendCharge(g, 0x4D), ItemRules.ChargeLeft(g, 0x4D)), Is.EqualTo((true, true, false)));
            Assert.That((ItemRules.SpendCharge(g, 0x4D), g.ItemCharges[3]), Is.EqualTo((false, 255)), "an unsigned byte");
            Assert.That(StrahdItems.RelicsComplete(g), Is.False);
            Assert.That(g.PendingStoryEvent, Is.EqualTo(0x35), "a relic missing");
        }

        /// <summary>DF-E52: a second potion of giant strength while the first works keeps the first's boost; the end takes all of it back.</summary>
        [Test]
        public void ASecondGiantStrengthPotionEndsWithTheStrengthFromBefore()
        {
            var g = New(Weapons());
            var c = g.Party[0];
            TimedPotions.Drink(g, 0, TimedPotions.GiantStrength);
            TimedPotions.Drink(g, 0, TimedPotions.GiantStrength);
            Assert.That((c.Ability[PartyInventory.Strength], c.GiantStrengthSaved), Is.EqualTo((20, 4)), "16 + 4 = 20; the second adds nothing and keeps the 4");
            MemberEffects.EffectExpire(g, 0, MemberEffects.EffectGiantStrength);
            Assert.That(c.Ability[PartyInventory.Strength], Is.EqualTo(16), "the effect ends with the strength from before");
        }
    }
}
