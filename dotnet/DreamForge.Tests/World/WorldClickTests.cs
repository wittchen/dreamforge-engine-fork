// SPDX-License-Identifier: GPL-3.0-only
// Clicks while playing, after revenloft-re tests/game/world/t_inter2.c (t_switch, t_wallfar, t_click) and t_inter.c
// (interact_toggle_step_mode, door_play_sound), expected values from tests/expected/code2/inter2.txt and inter.txt. The
// original's switch table scan (B139, B900), its walks after the other button, a drop and a picture and its shifted walk column (B143) are
// fixed here; those cases check the fix. Sounds count from a world sound base of 300, as in the tests.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class WorldClickTests
    {
        const int SoundBase = 300, Width = 40, Height = 24;

        /// <summary>A 40 x 24 level (40 columns: the tests' level width), the party at (5, 7) of t_inter2's click_reset, a view of 0x60 tiles.</summary>
        static GameState World(System.Action<Level> setup = null)
        {
            var g = TestWorld.New(lv =>
            {
                lv.Header.TextureTables = Enumerable.Range(0, 4).Select(_ => new short[64]).ToArray();
                setup?.Invoke(lv);
            }, Width, Height);
            var sintab = TestWorld.Sintab();
            sintab[ViewTables.ShadeCountsAt] = 0x60;
            g.View = ViewTables.Parse(sintab);
            g.Clicks = StrahdsPossession.Profile.Clicks;
            g.Controls = StrahdsPossession.Profile.Screen.Controls;
            g.WorldSoundBase = SoundBase;
            g.PartyX = TestWorld.Fx(5, 0x1234);
            g.PartyY = TestWorld.Fx(7, 0x4321);
            g.Facing = 90;
            g.Rays.Columns = new ViewColumn[256];
            return g;
        }

        static void SetWord(GameState g, int row, int col, int word) => g.Here.Data.SetWordAt(row * Width + col, word);

        static List<GameEvent> Events(GameState g)
        {
            var list = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list;
        }

        // The sound the queue plays at the frame's end (as the main loop flushes it): sample and volume.
        static string Sounds(GameState g)
        {
            SoundQueue.Flush(g);
            return string.Join(" ", Events(g).Where(e => e.Kind == GameEventKind.PlaySample).Select(e => $"{e.Sound.Sample},{e.Sound.Volume}"));
        }

        static int Switch(GameState g, int row, int col, int texture, CellRecord sw)
        {
            var hit = new Out<int>();
            TestWorld.Run(WorldClicks.ClickSwitch(g, row, col, texture, sw, hit));
            return hit.Value;
        }

        // ---- interact_click_switch (inter2: sw.*)

        [Test]
        public void SwitchDisabled()
        {
            var g = World();
            var sw = TestWorld.Record(g.Here.Data, 0, 0, CellObjects.KindSwitch, flags: 0x03);
            Assert.That(Switch(g, 0x20, 0x20, 0x64, sw), Is.EqualTo(0), "sw.disabled -> 0");
            Assert.That(sw.Flags, Is.EqualTo(0x03));
            Assert.That(Events(g), Is.Empty);
        }

        [TestCase(0x64)]
        public void SwitchGrid(int texture)
        {
            int[] rows = { 0x19, 0x1a, 0x25, 0x26 }, cols = { 0x1b, 0x1c, 0x27, 0x28 };
            var g = World();
            var sw = TestWorld.Record(g.Here.Data, 4, 3, CellObjects.KindSwitch);
            string s = "";
            var played = new List<string>();
            foreach (int r in rows)
                foreach (int c in cols)
                {
                    sw.Flags = 0x04;
                    s += Switch(g, r, c, texture, sw);
                    string sound = Sounds(g);       // each click is a frame of its own, whose end plays the queue
                    if (sound != "") played.Add(sound);
                }
            Assert.That(s, Is.EqualTo("0000011001100000"), $"sw.grid tex={texture:x}");
            Assert.That(string.Join(" ", played), Is.EqualTo("303,255 303,255 303,255 303,255"), "one sound a hit");
        }

        // sw.entry k: every entry's centre, texture id + (k & 1), the switch's cell of wall type stypes[k]: bits and sound.
        [TestCase(0, 0x64, 0x05, 303)]
        [TestCase(10, 0xd1, 0x07, 304)]
        [TestCase(13, 0x157, 0x04, 305)]
        [TestCase(16, 0x1bd, 0x05, 305)]
        [TestCase(17, 0x99, 0x04, 303)]
        public void SwitchEntry(int k, int wallType, int bits, int sound)
        {
            var g = World(lv => lv.Header.TextureTables[0][9] = (short)wallType);
            SetWord(g, 5, 7, 0x40 | 9);
            var e = g.Clicks.SwitchHits[k % 17];
            var sw = TestWorld.Record(g.Here.Data, 5, 7, CellObjects.KindSwitch, flags: (byte)(0x04 | (k & 3)), trigger: (sbyte)k);
            int hit = Switch(g, (e.Row0 + e.Row1) / 2, (e.Col0 + e.Col1) / 2, e.Texture + (k & 1), sw);
            Assert.That((hit, sw.Flags), Is.EqualTo((1, (byte)bits)), $"sw.entry k={k}");
            Assert.That(Sounds(g), Is.EqualTo($"{sound},255"));
        }

        // sw.overrun: textures that are no switch. The original's scan ran past the end marker (B139, B900): 0xffff hit the
        // marker's area, 0x195 / 0x196 the door sound table behind it. Fixed: none is a switch.
        [TestCase(0xffff, 0xff, 0xff)]
        [TestCase(0x195, 0, 0x10)]
        [TestCase(0x196, 0, 0x0e)]
        public void SwitchTableEndIsNoSwitch(int texture, int row, int col)
        {
            var g = World();
            var sw = TestWorld.Record(g.Here.Data, 0, 0, CellObjects.KindSwitch, flags: 0x04);
            Assert.That(Switch(g, row, col, texture, sw), Is.EqualTo(0), $"sw.overrun tex={texture:x}");
            Assert.That(sw.Flags, Is.EqualTo(0x04));
            Assert.That(Events(g), Is.Empty);
        }

        // ---- interact_wall_hit_far (inter2: wallfar)

        [Test]
        public void WallHitFarSweep()
        {
            int[] sizes = { 0x2d, 0x40, 0x60, 0x80, 0x100, 0x200 };
            var wide = TestWorld.New(null, 128, 2);
            var narrow = TestWorld.New(null, 40, 2);
            foreach (var w in new[] { wide, narrow })
            {
                w.Rays.Columns = new ViewColumn[256];
                for (int c = 0; c < 256; c++) w.Rays.Columns[c] = new ViewColumn { Wall = 0x100 + c, Position = c * 37, Cell = c * 53 + 7, Height = 999 };
            }
            var values = new List<int>();
            int found = 0;
            var samples = new List<string>();
            for (int s = 0; s < 6; s++)
                for (int v = -40; v < 340; v += 3)
                {
                    int c = (v + 40) & 0xff;
                    var g = (s & 1) != 0 ? narrow : wide;
                    var p = WorldClicks.WallHitFar(g, sizes[s], v, c);
                    int row = p.Row < 0 ? -7777 : p.Row;      // the original leaves the row as it was (B143)
                    if (p.Row >= 0) found++;
                    values.AddRange(new[] { p.Texture, p.Position, row, p.CellX, p.CellY });
                    if (s == 0 && v == 122 || s == 1 && v == 62 || s == 3 && v == -40 || s == 5 && v == 338)
                        samples.Add($"{p.Texture:x} u={p.Position} row={row} cell={p.CellX},{p.CellY}");
                }
            Assert.That(found, Is.EqualTo(713), "wallfar.sweep found");
            Assert.That(Crc(values), Is.EqualTo(0x9c74bc71u), "wallfar.sweep crc");
            Assert.That(samples, Is.EqualTo(new[]
            {
                "1a2 u=93 row=42 cell=17,67", "166 u=58 row=14 cell=13,135", "100 u=0 row=6 cell=7,0", "17a u=70 row=61 cell=33,161",
            }));
        }

        static uint Crc(IEnumerable<int> values)
        {
            uint c = ~0u;
            foreach (int v in values)
                for (int b = 0; b < 4; b++)
                {
                    c ^= (byte)(v >> (8 * b));
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1;
                }
            return ~c;
        }

        // ---- interact_click in the view (inter2: click.view). x is the screen row, y the column; the column record is y - 0x20.

        const int ViewRow = 0x60, ViewCol = 0x80, Column = ViewCol - 0x20;

        static void Click(GameState g, int x, int y, int fl) => TestWorld.Run(WorldClicks.Click(g, x, y, fl));

        /// <summary>A press as the presentation sends it: the hit on floor item <paramref name="hit"/> (-1 none), the click into the ring, then the dispatch.</summary>
        static void Pressed(GameState g, int x, int y, int fl, int hit)
        {
            if (hit >= 0) { g.Input.SightKind = WorldClicks.SightFloorItem; g.Input.SightIndex = hit; }
            TestWorld.AllInSight(g);
            Mouse.ClickPush(g, x, y, fl);
            TestWorld.Run(WorldClicks.Dispatch(g));
        }

        static bool Walked(GameState g) => g.Input.ViewZoneActive != 0;

        /// <summary>
        /// With mouse look on S's view goes by left takes and uses, right puts down: low in the view the left button keeps the
        /// item held and the right one puts it down, high the right one throws it; the right one with an empty hand does
        /// nothing, and the next hand has its key.
        /// </summary>
        [Test]
        public void MouseLookTakesWithTheLeftAndPutsDownWithTheRightButton()
        {
            var g = World();
            g.Input.MouseLook = g.Input.Looking = true;
            g.HeldItem = 5;
            Click(g, 0xc0, ViewCol, Mouse.ButtonLeft);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count, Walked(g)), Is.EqualTo((5, 0, false)), "left keeps it");
            Click(g, 0xc0, ViewCol, Mouse.ButtonRight);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count), Is.EqualTo((-1, 1)), "right puts it down");
            Pressed(g, ViewRow, ViewCol, Mouse.ButtonLeft, 0);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count), Is.EqualTo((5, 0)), "left takes it");
            Click(g, ViewRow, ViewCol, Mouse.ButtonRight);
            Assert.That(g.HeldItem, Is.EqualTo(-1), "right throws it");
            g.ItemTypes = DreamForge.Tests.Items.ItemWorld.Types();
            g.SetItemTables(StrahdItems.Tables);
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m] = DreamForge.Tests.Items.ItemWorld.Member(ItemRules.ClassFighter);
            int hand = g.ActiveHand;
            Click(g, ViewRow, ViewCol, Mouse.ButtonRight);
            Assert.That(g.ActiveHand, Is.EqualTo(hand), "right with an empty hand");
            ((IRunnerHooks)g).Input(InputEvent.NextHand());
            TestWorld.Run(WorldClicks.Dispatch(g));
            Assert.That(g.ActiveHand, Is.Not.EqualTo(hand), "the key");
        }

        /// <summary>A click into nothing walks, but never while the mouse looks around, also when the look begins with a zone held.</summary>
        [Test]
        public void AClickWhileLookingAroundNeverWalks()
        {
            var g = World();
            g.Input.MouseLook = true;
            Click(g, ViewRow, ViewCol, Mouse.ButtonLeft);
            Assert.That(Walked(g), Is.True, "the free pointer");
            g = World();
            g.Input.MouseLook = g.Input.Looking = true;
            Click(g, ViewRow, ViewCol, Mouse.ButtonLeft);
            Assert.That(Walked(g), Is.False, "looking around");
        }

        [Test]
        public void ViewOtherButtonDoesNotWalk()
        {
            var g = World();
            Click(g, ViewRow, ViewCol, 2);
            Assert.That(Walked(g), Is.False, "click.view other-button: the original walks (B143)");
        }

        [Test]
        public void ViewDropDoesNotWalk()
        {
            var g = World();
            g.HeldItem = 0x12;
            g.HeldFlag = 1;
            Click(g, 0xc0, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view held x>bc (drop): the original walks (B143)");
            Assert.That((g.HeldItem, g.HeldFlag), Is.EqualTo((-1, 0)));
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { 0x12 }));
        }

        [Test]
        public void ViewNoWallWalks()
        {
            var g = World();
            Click(g, ViewRow, ViewCol, 1);
            Assert.That(Walked(g), Is.True, "click.view no wall (walk)");
        }

        /// <summary>
        /// The walk's first tick takes the click's own column: the original passes it on less 0x20, so a click at the
        /// view's left edge (column 32 to 48) did not walk and one at 203 to 234 went straight on instead of turning right (B143).
        /// </summary>
        [TestCase(40, 4, -1)]
        [TestCase(220, 4, 1)]
        public void AViewWalkTakesTheClicksColumn(int column, int intent, int sense)
        {
            var g = World();
            Click(g, 50, column, 1);
            Assert.That((g.Motion.IntentA, g.Motion.IntentB), Is.EqualTo((intent, sense)), "forward while turning, to the click's side");
        }

        [Test]
        public void ViewMissWithItemDropsIt()
        {
            var g = World();
            g.Rays.Columns[Column].Height = 0x2c * 8 + 7;
            g.HeldItem = 0x13;
            Click(g, ViewRow, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view wall 0x2c (miss, throw)");
            Assert.That(g.HeldItem, Is.EqualTo(-1));
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { 0x13 }));
        }

        [Test]
        public void ViewFloorItemHitTakesIt()
        {
            var g = World();
            g.Here.FloorItems.Add(new PlacedObject { Type = 0x20 });
            g.Here.FloorItems.Add(new PlacedObject { Type = 0x19 });
            Pressed(g, 100, ViewCol, 1, hit: 1);
            Assert.That(Walked(g), Is.False, "click.view sprite (floor item)");
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { 0x20 }));
            Assert.That((g.HeldItem, g.HeldFlag), Is.EqualTo((0x19, 0)), "the item goes to the cursor");
        }

        [Test]
        public void AHitGoesOnlyWithItsOwnClick()
        {
            var g = World();
            g.Here.FloorItems.Add(new PlacedObject { Type = 0x20 });
            Pressed(g, 100, ViewCol, 2, hit: 0);        // the other button on the item: no take
            Pressed(g, 100, ViewCol, 1, hit: -1);       // then the main button where Unity hit nothing
            Assert.That(g.HeldItem, Is.EqualTo(-1), "the first click's hit stays with the first click");
            Assert.That(g.Here.FloorItems.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// With an item on the cursor a click on a floor item is not taken (DF-E2): the original put the floor item on the
        /// cursor and lost the one held.
        /// </summary>
        [Test]
        public void AFloorItemClickWithAnItemHeldTakesNothing()
        {
            var g = World();
            g.Here.FloorItems.Add(new PlacedObject { Type = 0x20 });
            g.SetHeldItem(0x12, 1);
            Pressed(g, 100, ViewCol, 1, hit: 0);
            Assert.That((g.HeldItem, g.HeldFlag, g.Here.FloorItems.Count, Walked(g)), Is.EqualTo((0x12, 1, 1, false)));
        }

        /// <summary>The item goes to the cursor with its identified flag; an identified item's enchantment follows its name (inter2: sprites.floor ident, "You pick up SWORD +3").</summary>
        [TestCase(true, " +3")]
        [TestCase(false, "")]
        public void APickedUpItemShowsItsKnownEnchantment(bool identified, string plus)
        {
            var g = World();
            g.ItemTypes = DreamForge.Tests.Items.ItemWorld.Types(new DreamForge.Tests.Items.ItemWorld.Def(0x18, 10, ench: 3));
            g.Here.FloorItems.Add(new PlacedObject { Type = 0x18, Identified = identified });
            Pressed(g, 100, ViewCol, 1, hit: 0);
            Assert.That((g.HeldItem, g.HeldFlag), Is.EqualTo((0x18, identified ? 1 : 0)));
            Assert.That(g.MessageText, Is.EqualTo("You pick up " + g.ItemTypes.Name(0x18) + plus));
        }

        /// <summary>Strahd's story events of an item taken to the cursor (floor_item_take).</summary>
        [TestCase(0x49, false, 0x25)]
        [TestCase(0x74, false, 0)]
        [TestCase(0x74, true, 0x2f)]
        [TestCase(0xb0, false, 0x3a)]
        public void TakingAnItemRaisesItsStoryEvent(int type, bool flag51, int ev)
        {
            var g = World();
            if (flag51) g.SetQuestFlag(0x51);
            g.Here.FloorItems.Add(new PlacedObject { Type = type });
            FloorItems.Take(g, 0);
            Assert.That(g.PendingStoryEvent, Is.EqualTo(ev));
        }

        /// <summary>A thrown drop lands 1.5 cells along the facing less a degree per three columns right of 0xa0 (inter2: drop k=12, column 163 at facing 270 goes at 269).</summary>
        [Test]
        public void AThrownDropLandsAlongTheClicksColumn()
        {
            var g = World();
            g.Facing = 270;
            FloorItems.Drop(g, 163, 0x13, 1, g.PartyX, g.PartyY, true, true);
            PartyMotion.StepVector(g, 0x18000, 269, out int colStep, out int rowStep);
            var it = g.Here.FloorItems.Single();
            Assert.That((it.Row, it.Col, it.Identified), Is.EqualTo((g.PartyY + rowStep, g.PartyX + colStep, true)));
        }

        /// <summary>With 300 items on the floor a new one pushes the oldest out and the list stays at 300 (B144: the original counted 301).</summary>
        [Test]
        public void TheFloorListKeepsThreeHundredItems()
        {
            var g = World();
            for (int k = 0; k < FloorItems.Max; k++) g.Here.FloorItems.Add(new PlacedObject { Type = 0x100 + k % 0x40 });
            FloorItems.Drop(g, 0xa0, 0x13, 0, g.PartyX, g.PartyY, false, false);
            var list = g.Here.FloorItems;
            Assert.That((list.Count, list[0].Type, list[FloorItems.Max - 1].Type), Is.EqualTo((FloorItems.Max, 0x101, 0x13)));
        }

        /// <summary>
        /// DF-E8 fixed: the item dropped into a full list is a fresh record. The original wrote it over the copy of the last
        /// record and kept that record's flying, thrower, return and range bits.
        /// </summary>
        [Test]
        public void ADroppedItemCarriesNoOldStateBits()
        {
            var g = World();
            for (int k = 0; k < FloorItems.Max; k++) g.Here.FloorItems.Add(new PlacedObject { Type = 0x100 });
            var last = g.Here.FloorItems[FloorItems.Max - 1];
            last.Flying = true;
            last.Owner = 2;
            last.Top = 1;
            last.Count = 5;
            FloorItems.Drop(g, 0xa0, 0x13, 0, g.PartyX, g.PartyY, false, false);
            var it = g.Here.FloorItems[FloorItems.Max - 1];
            Assert.That((it.Type, it.Flying, it.Owner, it.Top, it.Count), Is.EqualTo((0x13, false, new PlacedObject().Owner, 0, 0)));
        }

        // ---- interact_click_lock with the thieves' tools (inter2: lock.use)

        /// <summary>A seed whose first d20 rolls are <paramref name="rolls"/>.</summary>
        static uint SeedFor(params int[] rolls)
        {
            for (uint s = 1; ; s++)
            {
                var r = new OriginalRandom(s);
                if (rolls.All(x => Dice.Roll(r, 1, 20, 0, 0) == x)) return s;
            }
        }

        /// <summary>The thieves' tools on lock <paramref name="key"/> (keyhole of texture 0x15b) with the d20 rolls <paramref name="rolls"/>.</summary>
        static CellRecord Pick(GameState g, int key, params int[] rolls)
        {
            var lk = TestWorld.Record(g.Here.Data, 7, 5, CellObjects.KindLock, flags: 0x04, trigger: 0x11, arg6: (byte)key);
            g.SetHeldItem(0x32, 0);
            g.Random.Seed(SeedFor(rolls));
            var hit = new Out<int>();
            TestWorld.Run(WorldClicks.ClickLock(g, 0x20, 0x20, 0x15b, lk, hit));
            Assert.That(hit.Value, Is.EqualTo(1));
            return lk;
        }

        /// <summary>
        /// B081 fixed: the pick opens on a d20 of at most the thief's level + 3, a 20 never (level 1: rolls 1 to 4, level
        /// 10: 1 to 13); the original opened on at least level + 3. A failed pick with a second roll of 20 keeps the tools.
        /// </summary>
        [TestCase(1, "1,2,3,4")]
        [TestCase(10, "1,2,3,4,5,6,7,8,9,10,11,12,13")]
        public void ThePickOpensOnAtMostTheThiefsLevelPlusThree(int level, string opens)
        {
            var opened = new List<int>();
            for (int roll = 1; roll <= 20; roll++)
            {
                var g = World();
                g.Party[0] = DreamForge.Tests.Items.ItemWorld.Member(ItemRules.ClassFighter);
                g.Party[1] = DreamForge.Tests.Items.ItemWorld.Member(ItemRules.ClassFighter, ItemRules.ClassThief);
                g.Party[1].Levels[1] = level;
                var lk = Pick(g, 0x91, roll, 20);
                bool open = (lk.Flags & 0x04) == 0;
                if (open) opened.Add(roll);
                Assert.That((g.PendingStoryEvent, g.HeldItem), Is.EqualTo((open ? 0 : 0x40, 0x32)), $"roll {roll}");
            }
            Assert.That(string.Join(",", opened), Is.EqualTo(opens));
        }

        /// <summary>inter2: lock.use k=1 (a lock the tools cannot pick), k=2 and k=3 (no thief: a d20 of 2 breaks the tools, 3 does not).</summary>
        [TestCase(0x10, 0, 0x3f, 0x32)]
        [TestCase(0x6a, 2, 0x41, -1)]
        [TestCase(0x6a, 3, 0x40, 0x32)]
        public void ThePickWithoutAThief(int key, int roll, int ev, int held)
        {
            var g = World();
            var lk = Pick(g, key, roll == 0 ? new int[0] : new[] { roll });
            Assert.That((lk.Flags, g.PendingStoryEvent, g.HeldItem), Is.EqualTo(((byte)0x04, ev, held)));
        }

        /// <summary>The far wall of t_click: column record at cell (5, 7), size 0x80 (0x60 tiles), texture column 0x20.</summary>
        static GameState Far(int texture, int texCol, System.Action<Level> setup)
        {
            var g = World(setup);
            g.Rays.Columns[Column] = new ViewColumn { Height = 0x80 * 8, Cell = 7 * Width + 5, Position = texCol << 6, Wall = texture };
            g.PartyX = TestWorld.Fx(1, 0x8000);         // away from the door cell: the doorway test is real here
            g.PartyY = TestWorld.Fx(1, 0x8000);
            return g;
        }

        [Test]
        public void FarNoObjectWalks()
        {
            var g = Far(0x15b, 0x20, null);
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.True, "click.view far no object");
        }

        [Test]
        public void FarDoorOpens()
        {
            CellRecord door = null;
            var g = Far(0x15b, 0x20, lv => door = TestWorld.Record(lv, 7, 5, CellObjects.KindDoor, flags: 0x05));
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view far door ok");
            Assert.That((door.Arg6, door.Arg7), Is.EqualTo(((byte)0, (byte)1)));
            Assert.That(Sounds(g), Is.EqualTo("314,64"), "door sound: wall type not in the table, 6 cells away");
        }

        [Test]
        public void FarDoorBlockedWalks()
        {
            CellRecord door = null;
            var g = Far(0x15b, 0x20, lv => door = TestWorld.Record(lv, 7, 5, CellObjects.KindDoor, flags: 0x01));
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.True, "click.view far door blocked");
            Assert.That(door.Arg7, Is.EqualTo(0));
        }

        [Test]
        public void FarSwitchFlips()
        {
            CellRecord sw = null;
            var g = Far(0x64, 0x20, lv => sw = TestWorld.Record(lv, 7, 5, CellObjects.KindSwitch, flags: 0x04, trigger: 9));
            int walls = g.WallsChanged;
            Click(g, 67, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view far switch");
            Assert.That(sw.Flags, Is.EqualTo(0x05));
            Assert.That(g.WallsChanged, Is.EqualTo(walls + 1));
            Assert.That(Sounds(g), Is.EqualTo("303,255"));
        }

        [Test]
        public void FarSwitchMissWalks()
        {
            CellRecord sw = null;
            var g = Far(0x65, 0x10, lv => sw = TestWorld.Record(lv, 7, 5, CellObjects.KindSwitch, flags: 0x04, trigger: 9));
            Click(g, 67, ViewCol, 1);
            Assert.That(Walked(g), Is.True, "click.view far switch miss");
            Assert.That(sw.Flags, Is.EqualTo(0x04));
        }

        [TestCase(0x20, false)]
        [TestCase(0x30, true)]
        public void FarLock(int texCol, bool walks)
        {
            CellRecord lk = null;
            var g = Far(0x15b, texCol, lv => lk = TestWorld.Record(lv, 7, 5, CellObjects.KindLock, flags: 0x04, trigger: 0x11, arg6: 0x6a));
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.EqualTo(walks), walks ? "click.view far lock miss" : "click.view far lock");
            Assert.That((lk.Flags, g.PendingStoryEvent), Is.EqualTo(((byte)0x04, 0)), "nothing held: nothing happens");
        }

        [Test]
        public void FarLockOpensWithTheKey()
        {
            CellRecord lk = null;
            var g = Far(0x15b, 0x20, lv => lk = TestWorld.Record(lv, 7, 5, CellObjects.KindLock, flags: 0x04, trigger: 0x11, arg6: 0x6a));
            g.HeldItem = 0x6a;
            Click(g, 0x80, ViewCol, 1);
            Assert.That(lk.Flags, Is.EqualTo(0x00), "the lock stays open");
            Assert.That(Sounds(g), Is.EqualTo("306,255"));
        }

        [Test]
        public void FarPictureShowsAndDoesNotWalk()
        {
            var g = Far(0x15b, 0x20, lv => TestWorld.Record(lv, 7, 5, CellObjects.KindPicture, extra1: 4));
            var runner = new SequenceRunner(WorldClicks.Click(g, 0x80, ViewCol, 1));
            Assert.That(runner.Advance(0, null).Kind, Is.EqualTo(RequestKind.Frame), "the picture waits for a click");
            Assert.That((g.UiScreen, g.Screen.PageOpen), Is.EqualTo((PicturePage.ScreenPicture, true)));
            g.Input.Buttons = 1;
            runner.Advance(1, null);
            g.Input.Buttons = 0;
            Assert.That((runner.Advance(1, null), g.UiScreen, g.Screen.PageOpen), Is.EqualTo((Request.Done, WorldClicks.ScreenView, false)));
            Assert.That(Walked(g), Is.False, "click.view far picture: the original walks after it (B143)");
        }

        [Test]
        public void FarOtherKindDropsTheHeldItem()
        {
            var g = Far(0x15b, 0x20, lv => TestWorld.Record(lv, 7, 5, CellObjects.KindMarker));
            g.HeldItem = 0x12;
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view far kind 3");
            Assert.That(g.HeldItem, Is.EqualTo(-1));
        }

        // ---- the other boxes (inter2: click.box, click.none)

        [Test]
        public void Boxes()
        {
            var g = World();
            g.UseStyle(PlayStyle.Original);                 // else a click in the top rows opens the engine's menu
            Click(g, 0, 0, 1);
            Click(g, 0x190, 0x150, 1);
            Assert.That(Events(g), Is.Empty, "click.none");
            Click(g, 0x123, 0x0b, 1);      // box 1: member 0's first hand (hud_click_hand: the empty hand's attack comes with combat)
            Click(g, 0x15f, 0x1b, 9);      // box 4: member 0's portrait (hud_click_member: the inventory screen)
            Click(g, 0x123, 0x124, 1);     // box 14: member 3's spell panel button (spellpanel_toggle: member 3 casts nothing)
            Click(g, 0x15f, 0x36, 1);      // box 17: the first spell panel (closed: nothing)
            Assert.That(Events(g), Is.Empty, "hands, portraits and the spell panels are the simulation's (SpellPanelTests)");
            Assert.That((g.SpellPanelOpen[0], g.SpellPanelOpen[1]), Is.EqualTo((0, 0)), "click.box 14, 17");
            Click(g, 0x155, 0xa0, 1);      // box 20: the movement panel
            Assert.That(g.Input.MovePanelActive, Is.EqualTo(1), "click.box 20: mouse_click_move");
            Click(g, 0x11a, 0x9f, 1);      // box 19: step mode
            Assert.That((g.StepMovement, g.MessageText), Is.EqualTo((true, "Stepping Mode On")), "click.box 19");
        }

        // ---- interact_click_sprites, view_target_at_cursor: a hostile figure Unity's hit names

        /// <summary>
        /// A main-button click on hostile figure 4 (Unity's hit) with the draw list showing it at size <paramref name="size"/>:
        /// at scale 0x39 (ATTACK_MIN_SCALE, interact.c:905) or more member 0's empty first hand strikes it (1d2 + 1), the
        /// next hand (member 0's second) becomes active and the party does not walk; one step smaller the figure is passed
        /// over, as the original's `continue`, so the click walks. The pointer shows the hostile figure only in reach (B101).
        /// </summary>
        [TestCase(0x1c8, true)]
        [TestCase(0x1c7, false)]
        public void AClickOnAHostileFigureAttacksItOnlyInReach(int size, bool attacks)
        {
            var g = World();
            g.ItemTypes = DreamForge.Tests.Items.ItemWorld.Types();
            g.SetItemTables(StrahdItems.Tables);
            g.Combat = StrahdCombat.Tables;
            for (int m = 0; m < GameState.PartySize; m++) { g.Party[m] = DreamForge.Tests.Items.ItemWorld.Member(ItemRules.ClassFighter); g.Party[m].Thac0 = 15; }
            var figure = DreamForge.Tests.Items.HandUseTests.Target(g, 9);
            DreamForge.Tests.Items.HandUseTests.InView(g, (figure, 0x80, size));
            Assert.That(WorldClicks.PointerTarget(g, WorldClicks.SightFigure, 4), Is.EqualTo(attacks ? 1 : 0), "B101: the attack pointer only in reach");
            g.Input.SightKind = WorldClicks.SightFigure;
            g.Input.SightIndex = 4;
            Mouse.ClickPush(g, ViewRow, ViewCol, 1);
            TestWorld.Run(WorldClicks.Dispatch(g));
            Assert.That((figure.Hp < 50, g.ActiveHand, Walked(g)), Is.EqualTo(attacks ? (true, 1, false) : (false, 0, true)));
            if (attacks) Assert.That(figure.Hp, Is.InRange(47, 48), "1d2 + 1");
        }

        /// <summary>
        /// The same click in reach while the active hand is busy: member_hand_usable says no for a hand with a busy time
        /// (use.c:279-280), so interact_click_sprites calls no item_use_hand, makes the next hand active and takes the
        /// click (interact.c:906-909). So no strike, the party does not walk, member 0's second hand is active and the
        /// clock stack is as before (item_use_hand's push, and B520's missing pop, are not reached).
        /// </summary>
        [Test]
        public void AClickOnAHostileFigureWithTheActiveHandBusyStrikesNothing()
        {
            var g = World();
            g.ItemTypes = DreamForge.Tests.Items.ItemWorld.Types();
            g.SetItemTables(StrahdItems.Tables);
            g.Combat = StrahdCombat.Tables;
            for (int m = 0; m < GameState.PartySize; m++) { g.Party[m] = DreamForge.Tests.Items.ItemWorld.Member(ItemRules.ClassFighter); g.Party[m].Thac0 = 15; }
            g.Party[0].HandCooldown[0] = g.Clock.GameClock + 100;
            var figure = DreamForge.Tests.Items.HandUseTests.Target(g, 9);
            DreamForge.Tests.Items.HandUseTests.InView(g, (figure, 0x80, 0x1c8));
            int running = g.Clock.Running;
            g.Input.SightKind = WorldClicks.SightFigure;
            g.Input.SightIndex = 4;
            Mouse.ClickPush(g, ViewRow, ViewCol, 1);
            TestWorld.Run(WorldClicks.Dispatch(g));
            Assert.That((figure.Hp, g.ActiveHand, Walked(g), g.Clock.Depth, g.Clock.Running), Is.EqualTo((50, 1, false, 0, running)));
        }

        /// <summary>interact_toggle_step_mode: switching step mode on centres the hostile figures on their cells (mon_snap_to_grid), facing rounded to 90 degrees.</summary>
        [Test]
        public void SteppingModeOnCentresTheFigures()
        {
            var g = MonsterTests.World(16, 16);
            g.Clicks = StrahdsPossession.Profile.Clicks;
            g.PartyY = TestWorld.Fx(14, 0x1234);
            g.PartyX = TestWorld.Fx(14, 0x1234);
            var m = new PlacedObject { Row = TestWorld.Fx(3, 0x1234), Col = TestWorld.Fx(4, 0xF000), Type = 1, Face = 3 };
            g.Here.Monsters.Add(m);
            WorldClicks.ToggleStepMode(g);
            Assert.That((m.Row, m.Col, m.Face), Is.EqualTo((TestWorld.Fx(3, 0x8000), TestWorld.Fx(4, 0x8000), 2)));
        }

        // ---- interact_toggle_step_mode (inter: toggle_step_mode k, facing (k / 2) * 37, party at 0x1234, 0x4321)

        [TestCase(4, true, 90, 0x8000, 0x8000, "Stepping Mode On")]
        [TestCase(5, false, 74, 0x1234, 0x4321, "Stepping Mode Off")]
        [TestCase(19, false, 333, 0x1234, 0x4321, "Stepping Mode Off")]
        public void ToggleStepMode(int k, bool step, int facing, int x, int y, string message)
        {
            var g = World();
            g.StepMovement = (k & 1) != 0;
            g.Facing = k / 2 * 37;
            g.PartyX = TestWorld.Fx(3, 0x1234);
            g.PartyY = TestWorld.Fx(5, 0x4321);
            WorldClicks.ToggleStepMode(g);
            Assert.That((g.StepMovement, g.Facing, g.PartyX, g.PartyY), Is.EqualTo((step, facing, TestWorld.Fx(3, x), TestWorld.Fx(5, y))));
            Assert.That((g.MessageText, g.MessagePending, g.MessageExpires), Is.EqualTo((message, 1, g.Clock.Ticks + GameState.MessageTicks)));
        }

        // ---- door_play_sound (inter: door_play_sound k, the party at row 10, column 20; door_play_sound.far)

        [TestCase(-5, -2, 3, 0, 0x195, "")]
        [TestCase(-4, -2, 8, 1, 0x20, "315,128")]
        [TestCase(-3, -2, 0, 1, 0x1c4, "317,159")]
        [TestCase(-2, -2, 8, 0, 0x1fe, "")]
        [TestCase(-1, -2, 3, 1, 0xfd, "")]
        [TestCase(0, -2, 8, 1, 0x15, "314,191")]
        [TestCase(5, -2, 0, 1, 0xfd, "321,96")]
        [TestCase(-5, -1, 8, 1, 0x15, "314,96")]
        [TestCase(7, 0, 8, 1, 0x15, "314,32")]
        [TestCase(0, 7, 8, 1, 0x15, "314,32")]
        [TestCase(8, 0, 8, 1, 0x15, "")]
        [TestCase(0, 12, 8, 1, 0x15, "")]
        public void DoorSound(int rows, int cols, int phase, int step, int wallType, string sound)
        {
            var g = World(lv => lv.Header.TextureTables[0][3] = (short)wallType);
            g.PartyY = TestWorld.Fx(10, 0x8000);
            g.PartyX = TestWorld.Fx(20, 0x8000);
            int row = 10 + rows, col = 20 + cols;
            SetWord(g, row, col, 3);
            var door = new CellRecord { Kind = CellObjects.KindDoor, Y = (byte)row, X = (byte)col, Arg6 = (byte)phase, Arg7 = (byte)step };
            WorldClicks.DoorSound(g, door);
            Assert.That(Sounds(g), Is.EqualTo(sound));
        }
    }
}
