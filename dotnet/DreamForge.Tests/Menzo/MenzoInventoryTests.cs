// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's inventory screen: a click sequence with the party of the delivered saved game, a drink on the doll's
// head, what the game hears of a changed slot, the pack slots a race does not have, and the scrolls for the spell book.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoInventoryTests
    {
        const int Potion = 0x3b, Helm = 0x90, Part = 0x91, Joined = 0x92, Scroll = 0xe1;

        class Hooks : PlainStoryHooks
        {
            public readonly List<string> Heard = new List<string>();
            public override IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled) { Heard.Add($"use {member} {hand} {target}"); yield break; }
            public override void SlotChanged(int member, int slot, int oldItem, int newItem) => Heard.Add($"slot {member} {slot} {oldItem:x} {newItem:x}");
            public override int JoinItems(int inSlot, int held) => inSlot == Helm && held == Part ? Joined : -1;
        }

        // Fighters with made-up pictures in the game's own layout and tables; the screen is open.
        static GameState World(out Hooks hooks)
        {
            var g = InventoryScreenTests.ClickWorld();
            g.ItemTypes = ItemWorld.Types(new ItemWorld.Def(Potion, 0), new ItemWorld.Def(Helm, ItemClass.Helm), new ItemWorld.Def(Part, ItemClass.Helm),
                                          new ItemWorld.Def(Joined, ItemClass.Helm), new ItemWorld.Def(Scroll, 0), new ItemWorld.Def(0x13e, 0));
            g.SetItemTables(MenzoItems.Tables);
            g.InventoryLayout = MenzoInventoryLayout.Layout;
            g.Spells = MenzoSpells.Tables;
            g.Story = hooks = new Hooks();
            InventoryScreenTests.Open(g);
            return g;
        }

        // The middle of a doll slot of member 1 in screen rows and columns, and of a pack slot.
        internal static (int Row, int Col) OnDoll(GameState g, int member, int slot)
        {
            var spot = (PartyInventory.RaceIsMedium(g, member) ? g.Items.DollMedium : g.Items.DollSmall).First(s => s.Slot == slot);
            return ((spot.X0 + spot.X1) / 2, member * 0x50 + (spot.Y0 + spot.Y1) / 2);
        }

        internal static (int Row, int Col) InPack(int member, int slot) => (0x129 + slot / 4 * 0x22 + 0x10, member * 0x50 + 5 + slot % 4 * 0x12 + 8);

        internal static void Click(GameState g, (int Row, int Col) at) => InventoryScreenTests.Click(g, at.Row, at.Col, InventoryScreen.ClickLeft);

        /// <summary>The drop key lays the pointer's item on the floor; what cannot be put down stays on the pointer and raises its event.</summary>
        [TestCase(false)] [TestCase(true)]
        public void TheDropKeyKeepsWhatCannotBePutDown(bool kept)
        {
            var g = World(out _);
            g.Clicks = MenzoScreen.Clicks;
            int item = kept ? MenzoItemRuleTests.Kept : Potion;
            var runner = new SequenceRunner(InventoryScreen.Run(g));
            runner.Advance(0, null);
            g.SetHeldItem(item, 0);
            Keyboard.OnKey(g, System.Array.IndexOf(Keyboard.CodeTable, MenzoInventoryLayout.Layout.DropKey));
            runner.Advance(1, null);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count, g.PendingStoryEvent), Is.EqualTo(kept ? (item, 0, MenzoScreen.Clicks.UndroppableEvent) : (-1, 1, 0)));
        }

        /// <summary>The delivered party: the helmet off and on again, a bag into the off hand, a scroll from the pack into it and back, the bag back to the pointer.</summary>
        [Test]
        public void TheDeliveredPartysThingsMoveAndComeBack()
        {
            const int member = 1, bag = 0, scrollSlot = 2;
            var profile = Menzoberranzan.Profile;
            var g = GameWorld.Create(profile, LevelsFile.Open(GameData.Require("menzo", "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require("menzo", name)));
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave("menzo"), profile.Saves)));
            InventoryScreenTests.Open(g);
            var c = g.Party[member];
            var before = (int[])c.Items.Clone();
            int helmet = before[PartyInventory.SlotHead], scroll = before[scrollSlot];

            Click(g, OnDoll(g, member, PartyInventory.SlotHead));
            Assert.That((c.Items[PartyInventory.SlotHead], g.HeldItem), Is.EqualTo((-1, helmet)), "lifted");
            Click(g, OnDoll(g, member, PartyInventory.SlotHead));
            Assert.That((c.Items[PartyInventory.SlotHead], g.HeldItem), Is.EqualTo((helmet, -1)), "put on");

            g.SetHeldItem(bag, 0);
            Click(g, OnDoll(g, member, PartyInventory.SlotHand1));
            Assert.That((c.Items[PartyInventory.SlotHand1], g.OpenContainers[member].Kind), Is.EqualTo((bag, g.Items.Containers[g.ItemTypes[bag].Sub].Kind)), "the bag's window is open");
            var inBag = (Row: 0xdb + 0x10, Col: member * 0x50 + g.Items.Containers[g.ItemTypes[bag].Sub].SlotY0 + 8);
            Click(g, InPack(member, scrollSlot));
            Click(g, inBag);
            Assert.That((c.Items[scrollSlot], g.HeldItem), Is.EqualTo((-1, -1)), "into the bag");
            Click(g, inBag);
            Assert.That(g.HeldItem, Is.EqualTo(scroll), "out of the bag");
            Click(g, InPack(member, scrollSlot));
            Click(g, OnDoll(g, member, PartyInventory.SlotHand1));
            Assert.That((g.HeldItem, g.OpenContainers[member].Kind), Is.EqualTo((bag, -1)), "the window closed");
            Assert.That(c.Items, Is.EqualTo(before));
        }

        /// <summary>A drink on the head is drunk by that member, without a hand; one who cannot act gets it into the hand.</summary>
        [Test]
        public void ADrinkOnTheHeadIsDrunk()
        {
            var g = World(out var hooks);
            g.SetHeldItem(Potion, 0);
            Click(g, OnDoll(g, 1, PartyInventory.SlotHead));
            Assert.That(hooks.Heard, Is.EqualTo(new[] { "use 1 -1 -1" }));
            hooks.Heard.Clear();
            g.Party[1].Status = 0x1000;
            Click(g, OnDoll(g, 1, PartyInventory.SlotHead));
            Assert.That((hooks.Heard.Any(h => h.StartsWith("use")), g.HeldItem, g.Party[1].Items.Count(i => i == Potion)), Is.EqualTo((false, -1, 1)));
        }

        /// <summary>The game hears of every changed slot once; two parts that go together are one item in the slot, the pointer is empty.</summary>
        [Test]
        public void TheGameHearsOfTheChangedSlot()
        {
            var g = World(out var hooks);
            var head = OnDoll(g, 1, PartyInventory.SlotHead);
            g.SetHeldItem(Helm, 0);
            Click(g, head);
            g.SetHeldItem(Part, 0);
            Click(g, head);
            Assert.That((g.Party[1].Items[PartyInventory.SlotHead], g.HeldItem), Is.EqualTo((Joined, -1)));
            Assert.That(hooks.Heard, Is.EqualTo(new[] { $"slot 1 17 ffffffff {Helm:x}", $"slot 1 17 {Helm:x} {Joined:x}" }));
        }

        /// <summary>The race whose doll covers the upper row has no slots there: nothing is put where it would never be seen again.</summary>
        [Test]
        public void TheCoveredPackSlotsTakeNothing()
        {
            var g = World(out _);
            g.Party[1].Race = 6;
            g.SetHeldItem(Part, 0);
            Click(g, InPack(1, 2));
            Assert.That((g.Party[1].Items[2], g.HeldItem), Is.EqualTo((-1, Part)), "upper row");
            Click(g, InPack(1, 4));
            Assert.That((g.Party[1].Items[4], g.HeldItem), Is.EqualTo((Part, -1)), "second row");
        }

        /// <summary>Two scrolls hold the fifth spell, so the later ones of the first level stand one lower; the next level is not moved.</summary>
        [TestCase(0xe1, 0, 0)] [TestCase(0xe5, 0, 4)] [TestCase(0xe6, 0, 4)] [TestCase(0xec, 0, 10)] [TestCase(0xed, 1, 0)] [TestCase(0x116, 5, 6)]
        public void AScrollsPlaceInTheBook(int scroll, int level, int index)
        {
            var g = World(out _);
            SpellBooks.ScribeCheck(g, 1, scroll, out int l, out int i);
            Assert.That((l, i), Is.EqualTo((level, index)));
        }

        /// <summary>The delivered mage's book: the spells it holds are known, and the last scroll of the first level leaves the first of the second one free.</summary>
        [Test]
        public void TheDeliveredBookHasEighteenCellsALevel()
        {
            const int mage = 1;
            var profile = Menzoberranzan.Profile;
            var g = GameWorld.Create(profile, LevelsFile.Open(GameData.Require("menzo", "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require("menzo", name)));
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave("menzo"), profile.Saves)));
            Assert.That(Enumerable.Range(0xe1, 12).Select(scroll => SpellBooks.ScribeCheck(g, mage, scroll, out _, out _)), Has.Some.EqualTo(SpellBooks.ScribeKnown), "read from the save");
            SpellBooks.ScribeCheck(g, mage, 0xed, out int level, out int index);
            System.Array.Fill(g.Party[mage].MageSpells, (byte)SpellBooks.NotKnown);
            SpellBooks.LearnSpell(g, mage, 0, 10);
            Assert.That((level, index, SpellBooks.ScribeCheck(g, mage, 0xed, out _, out _)), Is.EqualTo((1, 0, SpellBooks.ScribeNew)));
        }

        /// <summary>A scroll that cannot be scribed stays on the pointer, with the message.</summary>
        [Test]
        public void SomeScrollsDoNotGoIntoTheBook()
        {
            var g = World(out _);
            g.Party[1].Items[0] = g.InventoryLayout.SpellBookItem;
            g.SetHeldItem(0x13e, 0);
            Click(g, InPack(1, 0));
            Assert.That((g.HeldItem, g.Party[1].Items[0], g.DescMessageText), Is.EqualTo((0x13e, g.InventoryLayout.SpellBookItem, g.Items.Texts.NotScribable)));
            Assert.That(g.DescMessage, Is.EqualTo(1));
        }
    }
}
