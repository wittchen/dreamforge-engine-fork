// SPDX-License-Identifier: GPL-3.0-only
// The inventory screen (Simulation/Screens/InventoryScreen.cs): the pack grid's slot under a click against the original's
// cases (revenloft-re tests/game/ui/t_inv2.c, tests/expected/code2/inv2.txt) and the container window on the doll (B061, DF-E4).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Items
{
    public class InventoryScreenTests
    {
        // ---- made-up pictures, no game data

        // A RES file of the given entries (an empty array: an entry no picture comes from).
        internal static byte[] Res(params byte[][] entries)
        {
            var b = new List<byte>();
            b.AddRange(BitConverter.GetBytes(entries.Length));
            int offset = 4 + 4 * entries.Length;
            foreach (var e in entries) { b.AddRange(BitConverter.GetBytes(offset)); offset += e.Length; }
            foreach (var e in entries) b.AddRange(e);
            return b.ToArray();
        }

        // A sprite entry of count sprites, 8 columns and rows rows each; widths given: a font with those advances.
        internal static byte[] Sprites(int count, int rows, byte[] widths = null)
        {
            var e = new List<byte> { (byte)'E', (byte)'H', (byte)(widths == null ? SpriteSheet.Type : SpriteSheet.TableType) };
            int headerLength = (widths?.Length ?? 0) + SpriteSheet.HeaderSize;
            e.Add((byte)headerLength); e.Add((byte)(headerLength >> 8));
            if (widths != null) e.AddRange(widths);
            e.AddRange(new byte[] { (byte)count, (byte)(count >> 8), (byte)rows, 0, 1, 0xFF, ResCompression.None, 0 });
            e.AddRange(Enumerable.Repeat((byte)1, count * 8 * rows));
            return e.ToArray();
        }

        // The bar's six pieces in RES2 entry 3, font 1 with 6 columns a character (the original test's text_width
        // gives 6 a character and 1 more; for the three cases below that changes no column).
        internal static GameState WithMadeUpArt(GameState g)
        {
            var empty = Array.Empty<byte>();
            var files = new Dictionary<string, byte[]>
            {
                ["RES2"] = Res(empty, empty, empty, Sprites(6, 16)),
                ["RES0"] = Res(empty, Sprites(GameFont.Characters, 8, Enumerable.Repeat((byte)6, GameFont.Characters).ToArray())),
            };
            g.Art = new ScreenArt(name => files.TryGetValue(name, out var f) ? f : throw new FileNotFoundException(name));
            g.InventoryLayout = StrahdInventoryLayout.Layout;
            return g;
        }

        // ---- clicks, no game data

        const int Bag = 0x9c, Dagger = 0x20, Sword = 0x21;

        // Fighters with the original's doll boxes of the off hand; one container type (kind 1, four slots) in item 0x9c,
        // whose number is above 0x7F (DF-E4).
        internal static GameState ClickWorld(int bagWeight = 2, int swordWeight = 8, int maxWeight = 0x7f)
        {
            var tables = new ItemTables
            {
                Containers = new[] { new ContainerType { Capacity = 4, SlotsPerColumn = 2, MaxWeight = maxWeight, SlotY0 = 0x10, Kind = 1,
                                                          StartSlots = new[] { -1, -1, -1, -1 } } },
                DollMedium = new[] { new DollHotspot(PartyInventory.SlotHand1, 1, 0x72, 0x29, 0xc0, 0x4d) },
                XpTable = new int[6, 20],
                EncumbranceLimits = StrahdItems.Tables.EncumbranceLimits,
                DexAdjust = StrahdItems.Tables.DexAdjust,
            };
            var g = ItemWorld.New(ItemWorld.Types(new ItemWorld.Def(Bag, ItemClass.Container, bagWeight, sub: 0),
                                                  new ItemWorld.Def(Dagger, ItemClass.Edged, 2), new ItemWorld.Def(Sword, ItemClass.Edged, swordWeight)), tables);
            return WithMadeUpArt(g);
        }

        // Opens the screen: its loop up to its first frame.
        internal static void Open(GameState g) => Assert.That(new SequenceRunner(InventoryScreen.Run(g)).Advance(0, null).Kind, Is.Not.EqualTo(RequestKind.Done));

        /// <summary>The drop key pressed and let go within the tick between two peeks lays the item on the cursor down, and only that one.</summary>
        [Test]
        public void AQuickDropKeyDropsOnce()
        {
            var g = ClickWorld();
            (g.HeldItem, g.HeldFlag) = (Dagger, 0);
            var runner = new SequenceRunner(InventoryScreen.Run(g), g);
            runner.Advance(0, null);
            runner.Advance(0, new[] { InputEvent.KeyDown(ScanD), InputEvent.KeyUp(ScanD) });
            runner.Advance(1, null);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count), Is.EqualTo((-1, 1)), "the dagger lies on the floor");
            (g.HeldItem, g.HeldFlag) = (Sword, 0);
            runner.Advance(3, null);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count), Is.EqualTo((Sword, 1)), "the sword stays on the cursor");
        }

        const int ScanD = 0x20;

        internal static void Click(GameState g, int row, int col, int mode) => TestWorld.RunClicking(g, InventoryScreen.Click(g, row, col, mode));

        [Test]
        public void ThePackGridTakesTheSlotUnderTheClick()
        {
            var g = ClickWorld();
            Open(g);
            g.Party[1].Items[5] = Sword;
            g.SetHeldItem(Dagger, 1);
            Click(g, 331, 0x50 + 23, InventoryScreen.ClickLeft);
            Assert.That((g.Party[1].Items[5], PartyInventory.SlotIdentified(g, 1, 5), g.HeldItem), Is.EqualTo((Dagger, 1, Sword)),
                        "inv2 click_pack_grid.1: row 331, column 23 is slot 5; the dagger goes in, the sword to the cursor");
            g.Input.ClickHead = (g.Input.ClickTail + 1) % InputState.ClickRingSize;
            g.Input.LastMoveKey = 0x48;
            Click(g, 297, 0x50 + 5, InventoryScreen.ClickLeft | InventoryScreen.ClickRight);
            Assert.That((g.Party[1].Items[0], g.HeldItem), Is.EqualTo((-1, Sword)), "inv2 click_pack_grid.5: with the right button nothing changes");
            Assert.That((g.UiScreen, g.Screen.FullOpen), Is.EqualTo((WorldClicks.ScreenView, false)), "and the right button leaves the screen");
            Assert.That((WorldClicks.Pending(g), g.Input.Key), Is.EqualTo((false, 0x48)), "view_redraw_screen: the queued clicks dropped, the held move key current again");
        }

        [Test]
        public void TheOffHandOpensAndClosesTheContainerWindow()
        {
            var g = ClickWorld();
            Open(g);
            g.SetHeldItem(Bag, 0);
            Click(g, 0x80, 0x40, InventoryScreen.ClickLeft);
            var open = g.OpenContainers[0];
            Assert.That((g.Party[0].Items[PartyInventory.SlotHand1], g.HeldItem), Is.EqualTo((Bag, -1)), "the bag goes to the off hand");
            Assert.That((open.Kind, open.Type, open.State, open.Item), Is.EqualTo((1, 0, 3, Bag)), "its window is open, with the bag's full number (DF-E4)");
            Click(g, 0x80, 0x40, InventoryScreen.ClickLeft);
            open = g.OpenContainers[0];
            Assert.That((g.Party[0].Items[PartyInventory.SlotHand1], g.HeldItem), Is.EqualTo((-1, Bag)), "with an empty hand the doll's box gives the bag back");
            Assert.That((open.Kind, open.Type, open.Item), Is.EqualTo((-1, -1, -1)), "the window closed; the empty hand is no container (B061)");
        }
    }
}
