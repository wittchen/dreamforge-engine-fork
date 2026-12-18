// SPDX-License-Identifier: GPL-3.0-only
// The inventory screen (Simulation/Screens/InventoryScreen.cs): the description bar's pieces against the original's
// cases (revenloft-re tests/game/ui/t_inv1.c, tests/expected/code2/inv1.txt, its made-up font f_inv.c: 6 columns a
// character), the pack grid's slot under a click (t_inv2.c, inv2.txt), the container window on the doll (B061, DF-E4),
// and the screen of the quick-start party composed from the game's files (size and checksum in goldens.local.json).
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
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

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
        static GameState WithMadeUpArt(GameState g)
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

        [TestCase(0, 5, new[] { 0, 1, 5 }, 148, Description = "inv1 title_bar.0: the start column corrected off a multiple of 8")]
        [TestCase(20, 25, new[] { 0, 4, 4, 3, 2, 2, 4, 4, 1, 2, 3, 4, 2, 4, 4, 2, 5 }, 92, Description = "inv1 title_bar.20: the random pieces, the column border's piece")]
        [TestCase(52, 57, new[] { 0, 1, 2, 2, 3, 4, 2, 4, 3, 2, 3, 1, 4, 4, 4, 2, 2, 2, 2, 2, 2, 1, 4, 2, 4, 3, 2, 4, 4, 4, 4, 1, 2, 2, 2, 2, 4, 2, 4, 3, 2, 1, 5 }, -12,
                  Description = "inv1 title_bar.52: the second correction off a column border, past both edges")]
        public void TheBarsPiecesAreTheOriginals(int length, int seed, int[] frames, int start)
        {
            var g = WithMadeUpArt(TestWorld.New());
            g.Random.Seed((uint)seed);
            InventoryScreen.DrawTitleBar(g, new string('x', length));
            var pieces = g.Screen.Full.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES2").ToList();
            Assert.That(pieces.Select(o => o.Picture.Frame), Is.EqualTo(frames), "the pieces");
            Assert.That(pieces.Select(o => o.X), Is.EqualTo(Enumerable.Range(0, frames.Length).Select(k => start + 8 * k)), "their columns");
            Assert.That(pieces.All(o => o.Y == 0x62), "all at row 98");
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

        [Test]
        public void TheWindowCountsTheOpenContainerItemsOwnWeight()
        {
            var g = ClickWorld(bagWeight: 10, swordWeight: 16, maxWeight: 4);
            Open(g);
            g.SetHeldItem(Bag, 0);
            Click(g, 0x80, 0x40, InventoryScreen.ClickLeft);
            g.SetHeldItem(Sword, 1);
            Click(g, 0xdb + 1, 0x10 + 1, InventoryScreen.ClickLeft);
            Assert.That((g.Containers[0].Slots[0], g.HeldItem), Is.EqualTo((Sword, -1)),
                        "DF-E4: 0 - 10 (the bag 0x9c) + 16 <= 2 x 4, the sword goes into the window's first slot");
        }

        /// <summary>DF-E57 (review N16): after the drop key laid the held item on the floor, the description bar shows what it showed on entering (the kept rows), not the item.</summary>
        [Test]
        public void DfE57TheDropKeyClearsTheBar()
        {
            var g = ClickWorld();
            var runner = new SequenceRunner(InventoryScreen.Run(g));
            runner.Advance(0, null);
            var l = StrahdInventoryLayout.Layout;
            byte[] Bar() => Enumerable.Range(l.BarRow * g.Screen.Full.Width, l.BarRows * g.Screen.Full.Width).Select(i => (byte)g.Screen.Full.Px[i]).ToArray();
            var entered = Bar();
            g.Party[1].Items[5] = Sword;
            Click(g, 331, 0x50 + 23, InventoryScreen.ClickLeft);
            Assert.That((g.HeldItem, Bar()), Is.Not.EqualTo((-1, entered)), "the sword on the cursor, described");
            int scan = Array.IndexOf(Keyboard.CodeTable, l.DropKey);
            Keyboard.OnKey(g, scan);
            runner.Advance(1, null);
            Assert.That((g.HeldItem, Bar()), Is.EqualTo((-1, entered)), "DF-E57: dropped, the bar cleared");
        }

        /// <summary>DF-E58 (review N17): an exchange in the container window draws the member's load badge again.</summary>
        [Test]
        public void DfE58TheWindowsExchangeDrawsTheBadge()
        {
            var g = ClickWorld(bagWeight: 10, swordWeight: 16, maxWeight: 0x7f);
            var empty = Array.Empty<byte>();
            var res2 = Enumerable.Repeat(empty, 0x12).ToArray();
            res2[3] = Sprites(6, 16);
            res2[0x10] = Sprites(1, 8);
            res2[0x11] = Sprites(4, 8);
            var files = new Dictionary<string, byte[]>
            {
                ["RES2"] = Res(res2),
                ["RES0"] = Res(empty, Sprites(GameFont.Characters, 8, Enumerable.Repeat((byte)6, GameFont.Characters).ToArray())),
            };
            g.Art = new ScreenArt(name => files.TryGetValue(name, out var f) ? f : throw new FileNotFoundException(name));
            Open(g);
            g.SetHeldItem(Bag, 0);
            Click(g, 0x80, 0x40, InventoryScreen.ClickLeft);
            int Badges() => g.Screen.Full.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES2" && o.Picture.Entry == 0x11);
            int before = Badges();
            g.SetHeldItem(Sword, 1);
            Click(g, 0xdb + 1, 0x10 + 1, InventoryScreen.ClickLeft);
            Assert.That((g.Containers[0].Slots[0], Badges() - before), Is.EqualTo((Sword, 1)), "DF-E58: the sword in the window, the badge drawn");
        }

        // ---- the screen from the game's files

        /// <summary>
        /// Smoke test: the quick-start party's inventory screen composed from Strahd's files, size and checksum against
        /// goldens.local.json (written on the first run), with the second member's character sheet open.
        /// </summary>
        [Test]
        public void TheQuickStartPartysScreen()
        {
            var levels = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(Strahd, levels, name => File.ReadAllBytes(GameData.Require(Strahd.Key, name)));
            var save = SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);
            TestWorld.RunClicking(g, GameWorld.Start(g, save));
            Assert.That(g.Art.ItemPictureBase, Is.Positive, "the doll's item pictures are read from INIT (entry 1)");
            g.SheetMode[1] = 1;
            Open(g);
            var full = g.Screen.Full;
            var bytes = full.Px.SelectMany(p => BitConverter.GetBytes(p)).ToArray();
            GameData.MatchGoldens("inventory.screen", new Dictionary<string, string>
            {
                ["size"] = $"{full.Width}x{full.Height}",
                ["pixels"] = GameData.Hash(bytes),
                ["drawn"] = full.Px.Count(p => p >= 0).ToString(),
            });
        }
    }
}
