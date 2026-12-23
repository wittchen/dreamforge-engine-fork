// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's inventory screen with the game's files: from the play screen into it and out again, every way an item
// can go without one being lost or doubled, the shorter pack of the wrapped companion, the renaming, and the F keys.
using System;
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

namespace DreamForge.Tests
{
    public class StoneProphetInventoryTests
    {
        // ------------------------------------------------------------------ helpers

        static readonly GameProfile Prophet = StoneProphet.Profile;
        static readonly InventoryLayout Layout = ProphetInventoryLayout.Layout;
        const int Sword = 0x19, Dagger = 0x0e, Arrow = 0x2b, Stone = 0x2c, Quiver = 6, Bag = 8, Vessel = 0xd6, Pile = 0x1ea, OtherPile = 0x1ee, Beside = 0x50, WindowSound = 0x50, SwapSound = 0x53;

        /// <summary>The game's hooks as far as the screen asks them: two that go together become one, by the game's own list.</summary>
        sealed class Hooks : PlainStoryHooks
        {
            readonly GameState g;
            /// <summary>How often the item on the cursor was used on a member (drunk at the head).</summary>
            public int Used;
            public Hooks(GameState state) => g = state;
            public override IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled) { Used++; yield break; }
            public override int JoinItems(int inSlot, int held)
            {
                foreach (var j in g.Items.Joins) if (inSlot == j.A && held == j.B || inSlot == j.B && held == j.A) return j.Result;
                return -1;
            }
        }

        /// <summary>Four fighters with nothing on them, their inventory open.</summary>
        static GameState Opened(int cls = ItemRules.ClassFighter)
        {
            var g = StoneProphetItemTests.Party(cls);
            g.Story = new Hooks(g);
            g.Spells = ProphetInventoryLayout.Scribing;
            InventoryScreenTests.Open(g);
            while (g.Events.TryTake(out _)) { }
            return g;
        }

        static (int Row, int Col) OnDoll(GameState g, int member, int slot)
        {
            var spot = (PartyInventory.RaceIsMedium(g, member) ? g.Items.DollMedium : g.Items.DollSmall).First(s => s.Slot == slot);
            return ((spot.X0 + spot.X1) / 2, member * 0x50 + (spot.Y0 + spot.Y1) / 2);
        }

        static (int Row, int Col) InPack(int member, int slot) => (0x129 + slot / 4 * 0x22 + 0x10, member * 0x50 + 5 + slot % 4 * 0x12 + 8);
        static (int Row, int Col) InWindow(GameState g, int member, int slot)
        {
            var type = g.Items.Containers[g.OpenContainers[member].Type];
            return (0xd6 + slot / type.SlotsPerColumn * 0x22 + 0x10, member * 0x50 + type.SlotY0 + slot % type.SlotsPerColumn * 0x12 + 8);
        }

        static void Click(GameState g, (int Row, int Col) at) => InventoryScreenTests.Click(g, at.Row, at.Col, InventoryScreen.ClickLeft);

        static int TypeOf(GameState g, int container) => g.ItemTypes[container].Sub;
        static int ItemOf(GameState g, Func<ItemType, bool> which) => Enumerable.Range(0, g.ItemTypes.Count).First(i => g.ItemTypes[i] != null && which(g.ItemTypes[i]));
        static int PouchOfStones(GameState g) => ItemOf(g, t => t.Kind == ItemClass.Container && t.Sub >= 0 && g.Items.Containers[t.Sub].Kind == g.Items.KindStones);
        static void Empty(GameState g, int container) => Array.Fill(g.Containers[TypeOf(g, container)].Slots, -1);

        static List<int> Samples(GameState g)
        {
            var played = new List<int>();
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample) played.Add(e.Sound.Sample - g.WorldSoundBase);
            return played;
        }

        /// <summary>Every item there is: with the members, in what they and the floor hold, on the floor and on the cursor; a pile counts as its single pieces.</summary>
        static List<int> Everything(GameState g)
        {
            var found = new List<int>();
            void Add(int item)
            {
                if (item == -1) return;
                if (item >= Pile && item < Pile + 4) found.AddRange(Enumerable.Repeat(Pile, item - Pile + 1));
                else if (item >= OtherPile && item < OtherPile + 4) found.AddRange(Enumerable.Repeat(OtherPile, item - OtherPile + 1));
                else found.Add(item);
                if (PartyInventory.IsContainer(g, item)) foreach (int inside in g.Containers[TypeOf(g, item)].Slots) Add(inside);
            }
            foreach (var c in g.Party) foreach (int item in c.Items) Add(item);
            foreach (var f in g.Here.FloorItems) Add(f.Type);
            Add(g.HeldItem);
            found.Sort();
            return found;
        }

        // ------------------------------------------------------------------ the way in and out through the main loop

        /// <summary>
        /// The game's main loop with its first save: a click on a portrait opens the screen, what the member wears comes off
        /// and goes on again, then into the pack; the drop key lays it before the party; the right button leaves.
        /// </summary>
        [Test]
        public void OpenedFromThePlayScreenWornStowedPutDownAndClosed()
        {
            var g = StoneProphetItemTests.Party();
            const int member = 1;
            var c = g.Party[member];
            int helm = ItemOf(g, t => t.Kind == ItemClass.Helm);
            c.Items[3] = helm;
            var runner = new SequenceRunner(Prophet.World.Loop(g), g);
            void Frames(int n, params InputEvent[] events) { for (int i = 0; i < n; i++) { runner.Advance(4, i == 0 ? events : null); while (g.Events.TryTake(out _)) { } } }
            void ClickAt(int row, int col, int button = Mouse.ButtonLeft)
            {
                Frames(2, InputEvent.Pointer(0, col, row));
                Frames(2, InputEvent.Pointer(button, col, row));
                Frames(12, InputEvent.Pointer(0, col, row));       // past the time in which a second click would make it a double one
            }
            Frames(5);
            var box = g.Art.Layout.PortraitBoxes[member];
            ClickAt(box.Y + 20, box.X + 20);
            Assert.That((g.UiScreen, g.Screen.FullOpen), Is.EqualTo((WorldClicks.ScreenInventory, true)), "open");

            var head = OnDoll(g, member, PartyInventory.SlotHead);
            var pack = InPack(member, 3);
            ClickAt(pack.Row, pack.Col);
            Assert.That((c.Items[3], g.HeldItem), Is.EqualTo((-1, helm)), "taken up");
            ClickAt(head.Row, head.Col);
            Assert.That((c.Items[PartyInventory.SlotHead], g.HeldItem), Is.EqualTo((helm, -1)), "put on");
            ClickAt(head.Row, head.Col);
            var free = InPack(member, 7);
            ClickAt(free.Row, free.Col);
            Assert.That((c.Items[PartyInventory.SlotHead], c.Items[7], g.HeldItem), Is.EqualTo((-1, helm, -1)), "taken off and stowed");
            ClickAt(free.Row, free.Col);
            int lying = g.Here.FloorItems.Count;
            Frames(3, InputEvent.KeyDown(Array.IndexOf(Keyboard.CodeTable, Layout.DropKey)));
            Assert.That((g.HeldItem, g.Here.FloorItems.Count, g.Here.FloorItems.Last().Type), Is.EqualTo((-1, lying + 1, helm)), "put down");
            ClickAt(0x100, member * 0x50 + 0x28, Mouse.ButtonRight);
            Assert.That((g.UiScreen, g.Screen.FullOpen), Is.EqualTo((WorldClicks.ScreenView, false)), "closed");
        }

        /// <summary>In the play screen a right click low in the view lays the cursor's item down, one higher up throws it: once it has come to rest it lies there, once, with its mark.</summary>
        [Test]
        public void AnItemPutDownOrThrownIntoTheViewLiesThere([Values(0x40, 0xf0)] int row)
        {
            var g = StoneProphetItemTests.Party();
            g.Here.FloorItems.Clear();
            g.SetHeldItem(Sword, 1);
            var runner = new SequenceRunner(Prophet.World.Loop(g), g);
            runner.Advance(4, null);
            TestWorld.RunClicking(g, WorldClicks.Click(g, row, 0xa0, Mouse.ButtonRight));
            Assert.That(g.HeldItem, Is.EqualTo(-1), "gone from the cursor");
            for (int frame = 0; frame < 200; frame++) runner.Advance(4, null);
            Assert.That(Everything(g), Is.EqualTo(new[] { Sword }));
            Assert.That(g.Here.FloorItems.Select(f => (f.Type, f.Identified)), Is.EqualTo(new[] { (Sword, true) }));
        }

        // ------------------------------------------------------------------ nothing is lost or doubled

        /// <summary>
        /// Thousands of clicks anywhere on the four columns, F keys, double clicks on portraits, items put down and taken up
        /// again: after each one there is exactly what there was at the beginning. The things are many enough to fill every pack.
        /// </summary>
        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void NoItemIsLostOrDoubledOnAnyWay(int seed)
        {
            var g = Opened();
            g.Party[2].Race = ProphetItems.AnimalRace;
            g.Party[3].Race = ProphetItems.WrappedRace;
            var random = new System.Random(seed);
            foreach (var type in g.Containers) Array.Fill(type.Slots, -1);
            g.Here.FloorItems.Clear();
            int pouch = PouchOfStones(g), armour = ItemOf(g, t => t.Kind == ItemClass.Armour), ring = ItemOf(g, t => t.Kind == ItemClass.Ring), helm = ItemOf(g, t => t.Kind == ItemClass.Helm);
            // Of each container one: two of the same number would share what they hold.
            var things = new List<int> { Quiver, Bag, Vessel, pouch, 0xd1, 0xcf, 0xd0, armour, ring, ring, helm, Sword, Dagger, 0x22, 0x23, 0x44, 0x43, 0xb6, ProphetItems.SpellBook };
            for (int i = 0; i < 6; i++) things.AddRange(new[] { Arrow, Stone, Pile, OtherPile });
            var places = Enumerable.Range(0, 3).SelectMany(m => Enumerable.Range(0, PartyInventory.PackSlots).Select(s => (Member: m, Slot: s))).Concat(Enumerable.Range(4, 8).Select(s => (Member: 3, Slot: s))).ToList();
            foreach (int thing in things)
            {
                var at = places[random.Next(places.Count)];
                places.Remove(at);
                PartyInventory.Put(g, at.Member, at.Slot, thing, 0);
            }
            var before = Everything(g);
            Assert.That(before, Has.Count.EqualTo(things.Count));

            int opened = 0, joined = 0, stowed = 0, refused = 0;
            for (int step = 0; step < 1500; step++)
            {
                int member = random.Next(GameState.PartySize), row = random.Next(0x61, Layout.ScreenRows), col = member * Beside + random.Next(Beside), held = g.HeldItem;
                string what = $"{seed}/{step}: ";
                switch (random.Next(12))
                {
                    case 0:
                        PartyInventory.StowHeld(g, member);
                        what += "F" + (member + 1);
                        if (held != -1 && g.HeldItem == -1) stowed++;
                        else if (held != -1) refused++;
                        break;
                    case 1:
                        if (held == -1) break;
                        TestWorld.RunClicking(g, HandUse.ClickMember(g, member, 0, 0, HandUse.DoubleClick));
                        what += "double click";
                        break;
                    case 2:
                        if (held != -1)
                        {
                            TestWorld.RunClicking(g, FloorItems.DropChecked(g, Layout.DropColumn, held, g.HeldFlag, g.PartyX, g.PartyY, true, true));
                            what += "put down";
                        }
                        else if (g.Here.FloorItems.Count > 0)
                        {
                            FloorItems.Take(g, random.Next(g.Here.FloorItems.Count));
                            what += "taken up";
                        }
                        break;
                    case 3:
                        g.Input.PointerCol = random.Next(GameState.PartySize) * Beside;
                        InventoryScreenTests.Click(g, 0x20, member * Beside + 0x10, InventoryScreen.ClickLeft);
                        what += "places changed";
                        break;
                    default:
                        InventoryScreenTests.Click(g, row, col, InventoryScreen.ClickLeft);
                        what += $"click {row:x}, {col:x}";
                        break;
                }
                Assert.That(Everything(g), Is.EqualTo(before), what + $", the cursor held {held:x}");
                for (int s = 0; s < 4; s++) Assert.That(g.Party.Where(c => c.Race == ProphetItems.WrappedRace).All(c => c.Items[s] == -1), what + ": slots the wrapped companion does not have");
                if (g.OpenContainers.Any(o => o.Kind != -1)) opened++;
                if (g.Party.Any(c => c.Items.Any(i => i > Pile && i < Pile + 4 || i > OtherPile && i < OtherPile + 4))) joined++;
            }
            Assert.That(new[] { opened, joined, stowed, refused }.Min(), Is.GreaterThan(0), $"every way was gone: windows {opened}, piles {joined}, stowed {stowed}, refused {refused}");
        }

        // ------------------------------------------------------------------ the container window

        static void OpenWindow(GameState g, int member, int container)
        {
            Empty(g, container);
            g.SetHeldItem(container, 0);
            Click(g, OnDoll(g, member, PartyInventory.SlotHand1));
            Assert.That((g.HeldItem, g.OpenContainers[member].State), Is.EqualTo((-1, 3)), "the window is open");
        }

        /// <summary>DF-E357: the top rows of the window's lower slots are the lower slots; the original took them for the upper ones.</summary>
        [Test]
        public void AClickInTheWindowTakesTheSlotItIsOn()
        {
            var g = Opened();
            OpenWindow(g, 1, Bag);
            var slots = g.Containers[TypeOf(g, Bag)].Slots;
            slots[0] = Sword;
            slots[4] = Dagger;
            int col = InWindow(g, 1, 0).Col;
            Click(g, (0xf7, col));
            Assert.That(g.HeldItem, Is.EqualTo(Sword), "the last row of the upper slot");
            Click(g, (0xf7, col));
            Click(g, (0xf8, col));
            Assert.That(g.HeldItem, Is.EqualTo(Dagger), "the first row of the lower one");
        }

        /// <summary>Two piles become one in the pack and in the window, up to four pieces; more change places. The cursor's piece is then gone.</summary>
        [Test]
        public void PilesJoinInThePackAndInTheWindow([Values] bool window)
        {
            var g = Opened();
            var at = InPack(0, 5);
            if (window) { OpenWindow(g, 0, Bag); at = InWindow(g, 0, 2); }
            int In() => window ? g.Containers[TypeOf(g, Bag)].Slots[2] : g.Party[0].Items[5];
            g.SetHeldItem(Pile, 1);
            Click(g, at);
            g.SetHeldItem(Pile + 1, 1);
            Click(g, at);
            Assert.That((In(), g.HeldItem), Is.EqualTo((Pile + 2, -1)), "one and two");
            g.SetHeldItem(Pile + 1, 1);
            Click(g, at);
            Assert.That((In(), g.HeldItem), Is.EqualTo((Pile + 1, Pile + 2)), "three and two are too many");
            g.SetHeldItem(OtherPile, 1);
            Click(g, at);
            Assert.That((In(), g.HeldItem), Is.EqualTo((OtherPile, Pile + 1)), "nor do different things");
        }

        /// <summary>The vessel stays shut in one place, with a beep, for what goes in and what comes out; elsewhere its first opening is told to the story.</summary>
        [Test]
        public void TheVesselStaysShutInOnePlace()
        {
            var g = Opened();
            OpenWindow(g, 0, Vessel);
            var slots = g.Containers[TypeOf(g, Vessel)].Slots;
            slots[1] = Dagger;
            (g.Level, g.PartyX, g.PartyY) = (0x28, 0x1f << 16 | 0x8000, 0x2a << 16 | 0x8000);
            while (g.Events.TryTake(out _)) { }
            Click(g, InWindow(g, 0, 1));
            Assert.That((slots[1], g.HeldItem, g.TestQuestFlag(0x31)), Is.EqualTo((Dagger, -1, 0)));
            Assert.That(g.Events.TryTake(out var e) && e.Kind == GameEventKind.Beep, "a beep, no other sound");
            Assert.That(Samples(g), Is.Empty);
            g.PartyX = 0x20 << 16;
            Click(g, InWindow(g, 0, 1));
            Assert.That((slots[1], g.HeldItem, g.TestQuestFlag(0x31) != 0, g.TestQuestFlag(0x71) != 0), Is.EqualTo((-1, Dagger, true, true)));
        }

        /// <summary>DF-E360: the window of a container that rustles does so when it closes too, whatever is on the cursor.</summary>
        [Test]
        public void TheWindowSoundsAsItOpensAndCloses()
        {
            var g = Opened();
            const int loud = 0x151;
            Assert.That(g.ItemTypes[loud].Kind, Is.EqualTo(ItemClass.Container));
            OpenWindow(g, 2, loud);
            Assert.That(Samples(g), Is.EqualTo(new[] { SwapSound, WindowSound }));
            Click(g, OnDoll(g, 2, PartyInventory.SlotHand1));
            Assert.That(g.HeldItem, Is.EqualTo(loud));
            Assert.That(Samples(g), Is.EqualTo(new[] { WindowSound }), "the exchange's sound is lost while the window's plays (DF-E643)");
            g.Clock.Ticks += 1000;
            OpenWindow(g, 2, Bag);
            g.Clock.Ticks += 1000;
            Click(g, OnDoll(g, 2, PartyInventory.SlotHand1));
            Assert.That(Samples(g), Is.EqualTo(new[] { SwapSound, SwapSound }), "a bag makes none of its own");
        }

        /// <summary>What does not fit stays on the cursor and what lies there stays inside.</summary>
        [Test]
        public void AFullPouchTakesNothingMore()
        {
            var g = Opened();
            int pouch = PouchOfStones(g);
            OpenWindow(g, 0, pouch);
            var slots = g.Containers[TypeOf(g, pouch)].Slots;
            Array.Fill(slots, Stone);
            g.SetHeldItem(Sword, 1);
            Click(g, InWindow(g, 0, 0));
            Assert.That((g.HeldItem, slots[0]), Is.EqualTo((Sword, Stone)), "a sword is no stone");
            g.Party[1].Items[0] = pouch;
            g.SetHeldItem(Stone, 1);
            Click(g, InPack(1, 0));
            Assert.That((g.HeldItem, g.Party[1].Items[0]), Is.EqualTo((pouch, Stone)), "a full pouch in the pack changes places");
        }

        // ------------------------------------------------------------------ the doll and the pack of the companions

        /// <summary>The wrapped companion has eight pack slots, on every way into the pack; nothing goes into its hands or comes out of them.</summary>
        [Test]
        public void TheWrappedCompanionsPackIsShorter()
        {
            var g = Opened();
            var c = g.Party[1];
            c.Race = ProphetItems.WrappedRace;
            g.SetHeldItem(Sword, 1);
            for (int s = 0; s < 4; s++) Click(g, InPack(1, s));
            Click(g, OnDoll(g, 1, PartyInventory.SlotHand0));
            Click(g, OnDoll(g, 1, PartyInventory.SlotHand1));
            Assert.That((g.HeldItem, c.Items.All(i => i == -1)), Is.EqualTo((Sword, true)));
            for (int s = 4; s < PartyInventory.PackSlots; s++)
            {
                PartyInventory.StowHeld(g, 1);
                Assert.That((c.Items[s], g.HeldItem), Is.EqualTo((Sword, -1)), "slot " + s);
                g.SetHeldItem(Sword, 1);
            }
            PartyInventory.StowHeld(g, 1);
            Assert.That((g.HeldItem, g.MessageText), Is.EqualTo((Sword, g.Items.Texts.InventoryFull)), "full");
            g.SetHeldItem(-1, 0);
            c.Items[PartyInventory.SlotHand0] = Dagger;
            Click(g, OnDoll(g, 1, PartyInventory.SlotHand0));
            Assert.That((g.HeldItem, c.Items[PartyInventory.SlotHand0]), Is.EqualTo((-1, Dagger)));
        }

        /// <summary>A quiver goes to its slot from column 0x1a on, left of it into the hand; the companions wear their own armour, whatever their class, and nobody else does.</summary>
        [Test]
        public void TheDollPutsThingsWhereTheyBelong()
        {
            var g = Opened(ItemRules.ClassThief);
            g.Party[2].Race = ProphetItems.AnimalRace;
            g.Party[3].Race = ProphetItems.WrappedRace;
            g.SetHeldItem(Quiver, 0);
            Click(g, (0xa0, 0x19));
            Assert.That((g.Party[0].Items[PartyInventory.SlotHand0], g.HeldItem), Is.EqualTo((Quiver, -1)));
            g.SetHeldItem(Quiver, 0);
            Click(g, (0xa0, 0x1a));
            Assert.That((g.Party[0].Items[PartyInventory.SlotKey], g.HeldItem), Is.EqualTo((Quiver, -1)));
            foreach (var (member, own) in new[] { (2, 0xcf), (3, 0xd0) })
            {
                g.SetHeldItem(own, 0);
                Click(g, OnDoll(g, 0, PartyInventory.SlotBody));
                Assert.That(g.HeldItem, Is.EqualTo(own), "not for others");
                Click(g, OnDoll(g, member, PartyInventory.SlotBody));
                Assert.That((g.Party[member].Items[PartyInventory.SlotBody], g.HeldItem), Is.EqualTo((own, -1)));
            }
        }

        /// <summary>A skin of water held to the head is drunk, but not by one who never drinks; those drink other things.</summary>
        [TestCase(ProphetItems.WrappedRace)] [TestCase(ProphetItems.DeadRace)]
        public void TheDeadDrinkNoWater(int race)
        {
            var g = Opened();
            var hooks = (Hooks)g.Story;
            g.SetHeldItem(ProphetItems.Water, 0);
            Click(g, OnDoll(g, 0, PartyInventory.SlotHead));
            Assert.That(hooks.Used, Is.EqualTo(1), "one of the living drinks");
            g.Party[0].Race = race;
            g.SetHeldItem(ProphetItems.Water, 0);
            var before = Everything(g);
            Assert.That(before.Count(i => i == ProphetItems.Water), Is.EqualTo(1 + g.Here.FloorItems.Count(f => f.Type == ProphetItems.Water)), "the cursor's and the level's own");
            Click(g, OnDoll(g, 0, PartyInventory.SlotHead));
            Assert.That(hooks.Used, Is.EqualTo(race == ProphetItems.WrappedRace ? 2 : 1), "no water for this one, but one of the two is heard on it");
            Assert.That(Everything(g), Is.EqualTo(before), "the skin is still there, once");
            g.SetHeldItem(g.Items.DrunkAtHead[0], 0);
            Click(g, OnDoll(g, 0, PartyInventory.SlotHead));
            Assert.That(hooks.Used, Is.EqualTo(race == ProphetItems.WrappedRace ? 3 : 2), "but something else");
        }

        /// <summary>A mage writes a scroll into the book: level and place by the game's own ranges, the scroll is used up; a second one of it stays.</summary>
        [Test]
        public void AScrollGoesIntoTheSpellBook()
        {
            var g = Opened(ItemRules.ClassMage);
            var c = g.Party[0];
            c.SpellsPerLevel = Prophet.Saves.SpellsPerLevel;
            c.MageSpells = Enumerable.Repeat((byte)0xff, SpellTables.Levels * c.SpellsPerLevel).ToArray();
            c.Items[2] = ProphetItems.SpellBook;
            g.SetHeldItem(0x101, 1);
            Click(g, InPack(0, 2));
            Assert.That((g.HeldItem, c.Items[2]), Is.EqualTo((-1, ProphetItems.SpellBook)));
            Assert.That(Enumerable.Range(0, c.MageSpells.Length).Where(i => c.MageSpells[i] != 0xff), Is.EqualTo(new[] { 3 * c.SpellsPerLevel }), "the first of the fourth level");
            g.SetHeldItem(0x101, 1);
            Click(g, InPack(0, 2));
            Assert.That(g.HeldItem, Is.EqualTo(0x101), "known already");
        }

        // ------------------------------------------------------------------ renaming

        static void Rename(GameState g, int member, params int[] codes)
        {
            var runner = new SequenceRunner(InventoryScreen.Click(g, 4, member * Beside + 0x28, InventoryScreen.ClickLeft), g);
            var r = runner.Advance(0, null);
            foreach (int code in codes)
            {
                if (r.Kind == RequestKind.Done) break;
                r = runner.Advance(1, new[] { InputEvent.Key(code) });
            }
            Assert.That((r.Kind, g.Input.TextEntry), Is.EqualTo((RequestKind.Done, false)), "ended");
        }

        static int[] Codes(string text) => text.Select(c => (int)c).ToArray();

        /// <summary>DF-E351: the name changes and nothing else, the status least of all; Escape leaves even the name.</summary>
        [Test]
        public void RenamingChangesOnlyTheName()
        {
            var g = Opened();
            var c = g.Party[1];
            c.Status = 0x5c;
            c.Items[4] = Sword;
            g.SetHeldItem(Dagger, 1);
            var before = c.Copy();
            Rename(g, 1, Codes("ANNA").Append(TextEntry.Escape).ToArray());
            Assert.That((c.Name, c.Status), Is.EqualTo((before.Name, 0x5c)));
            Rename(g, 1, new[] { TextEntry.Enter, 'A', '1', 'B', TextEntry.Backspace, 'C', TextEntry.Enter });
            Assert.That(c.Name, Is.EqualTo("AC"), "Enter needs a letter first, a digit is none");
            Rename(g, 1, Codes("ABCDEFGHIJKLM"));
            Assert.That(c.Name, Is.EqualTo("ABCDEFGHIJKL"), "the twelfth letter ends it");
            Assert.That((c.Status, c.Items, c.HitPoints, c.Ability, g.HeldItem), Is.EqualTo((before.Status, before.Items, before.HitPoints, before.Ability, Dagger)));
            Assert.That(new[] { 0, 2, 3 }.Select(m => g.Party[m].Name), Is.EqualTo(new[] { "M0", "M2", "M3" }));
        }

        /// <summary>A companion keeps its name.</summary>
        [Test]
        public void ACompanionIsNotRenamed()
        {
            var g = Opened();
            g.Party[1].Status = Companions.Guest;
            Rename(g, 1);
            Assert.That(g.Party[1].Name, Is.EqualTo("M1"));
        }

        // ------------------------------------------------------------------ the F keys

        /// <summary>In the main loop F2 gives the item on the cursor to the second member: arrows into the quiver, stones into a pouch in a hand (DF-E356), the rest into the pack, each with its mark and bonus (DF-E364).</summary>
        [Test]
        public void AnFKeyStowsTheCursorsItem()
        {
            var g = StoneProphetItemTests.Party();
            int pouch = PouchOfStones(g);
            Empty(g, Quiver);
            Empty(g, pouch);
            var c = g.Party[1];
            c.Items[PartyInventory.SlotKey] = Quiver;
            c.Items[PartyInventory.SlotHand1] = pouch;
            c.SlotBonus[0] = 3;
            var runner = new SequenceRunner(Prophet.World.Loop(g), g);
            runner.Advance(4, null);
            void F2(int item, int bonus)
            {
                g.SetHeldItem(item, 1);
                g.HeldBonus = bonus;
                runner.Advance(4, new[] { InputEvent.KeyDown(0x3c) });
                for (int i = 0; i < 4; i++) runner.Advance(4, null);
                runner.Advance(4, new[] { InputEvent.KeyUp(0x3c) });
                Assert.That(g.HeldItem, Is.EqualTo(-1));
            }
            F2(Arrow, 0);
            F2(Stone, 0);
            F2(Sword, 1);
            Assert.That((g.Containers[TypeOf(g, Quiver)].Slots[0], g.Containers[TypeOf(g, pouch)].Slots[0]), Is.EqualTo((Arrow, Stone)));
            Assert.That((c.Items[0], c.SlotBonus[0], PartyInventory.SlotIdentified(g, 1, 0)), Is.EqualTo((Sword, 1, 1)));
            Assert.That(new[] { 0, 2, 3 }.All(m => g.Party[m].Items.All(i => i == -1)), "nobody else got anything");
        }

        /// <summary>Whoever is gone gets nothing.</summary>
        [Test]
        public void NothingIsStowedWithOneWhoIsGone()
        {
            var g = Opened();
            g.Party[1].Status = ItemRules.StatusGone | Companions.Guest;
            g.SetHeldItem(Sword, 1);
            PartyInventory.StowHeld(g, 1);
            Assert.That((g.HeldItem, g.Party[1].Items[0]), Is.EqualTo((Sword, -1)));
        }

        // ------------------------------------------------------------------ what is drawn

        /// <summary>
        /// The bar lies over the dolls' heads and leaves nothing behind: after things were lifted, windows opened, the sheets
        /// shown and all put back, the screen is as it was, whoever stands in the four columns.
        /// </summary>
        [Test]
        public void TheScreenIsTheSameWhenAllIsBack()
        {
            var g = StoneProphetItemTests.Party();
            g.Party[1].Race = ProphetItems.WrappedRace;
            g.Party[2].Race = ProphetItems.AnimalRace;
            g.Party[3].Sex = 1;
            foreach (int m in new[] { 0, 3 }) g.Party[m].Items[PartyInventory.SlotHead] = ItemOf(g, t => t.Kind == ItemClass.Helm);
            g.Party[1].Items[5] = ProphetItems.SpellBook;
            InventoryScreenTests.Open(g);
            var before = (short[])g.Screen.Full.Px.Clone();
            foreach (int m in new[] { 0, 3 })
            {
                Click(g, OnDoll(g, m, PartyInventory.SlotHead));
                Assert.That(g.Screen.Full.Px, Is.Not.EqualTo(before));
                Click(g, OnDoll(g, m, PartyInventory.SlotHead));
                Assert.That(g.Screen.Full.Px, Is.EqualTo(before), "helm " + m);
            }
            for (int m = 0; m < GameState.PartySize; m++) for (int k = 0; k < 2; k++) Click(g, (0x50, m * Beside + 0x40));
            Assert.That(g.Screen.Full.Px, Is.EqualTo(before), "the sheets");
            Click(g, (0x18, 0x48));
            Assert.That(g.Screen.Full.Px, Is.EqualTo(before), "the load");
            g.Input.PointerCol = 0;
            Click(g, (0x20, 0x10));
            Assert.That(g.Screen.Full.Px, Is.EqualTo(before), "picked for a change of places and let be");
            OpenWindow(g, 0, Bag);
            Click(g, OnDoll(g, 0, PartyInventory.SlotHand1));
            g.SetHeldItem(-1, 0);
            Click(g, (0x18, 0x48));
            Assert.That(g.Screen.Full.Px, Is.EqualTo(before), "the window");
        }

        /// <summary>The sheet shows no experience where there is none, and hides the race that passes for another.</summary>
        [Test]
        public void TheSheetHidesWhatItShould()
        {
            short[] Sheet(int race, uint experience)
            {
                var g = StoneProphetItemTests.Party();
                g.Party[0].Race = race;
                g.Party[0].Experience[0] = experience;
                g.SheetMode[0] = 1;
                InventoryScreenTests.Open(g);
                return g.Screen.Full.Px;
            }
            bool Same(short[] a, short[] b, int row, int rows) => Enumerable.Range(row, rows).All(y => Enumerable.Range(0, Beside).All(x => a[y * 320 + x] == b[y * 320 + x]));
            var plain = Sheet(0, 1000);
            var hidden = Sheet(6, 1000);
            Assert.That((Same(plain, hidden, 0xa2, 10), Same(plain, hidden, 0x7b, 10), Same(plain, hidden, 0x88, 10)), Is.EqualTo((true, false, false)), "race, class, level");
            var none = Sheet(0, 0xfffffffe);
            Assert.That((Same(plain, none, 0x130, 0x20), Same(plain, none, 0x165, 0x20)), Is.EqualTo((false, false)));
            var wrapped = Sheet(ProphetItems.WrappedRace, 1000);
            Assert.That((Same(plain, wrapped, 0x130, 0x20), Same(plain, wrapped, 0x165, 0x20)), Is.EqualTo((true, false)), "no next level");
        }
    }
}
