// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's clicks: the area of a switch or lock in its cell record, the wall point under a click, a lock with
// the wrong and the right key, and an item taken from the floor, put down and moved in the pack by the pointer.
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
    public class MenzoClickTests
    {
        const int Key = 0x3b, Other = 0x3c, Wall = 9, Centre = 5;
        // the textures of the walls' halves, on every side the same
        const int UpperLeft = 11, UpperRight = 12, LowerLeft = 13, LowerRight = 14;

        /// <summary>A cell at (5, 5) with walls all round, the eye in its middle looking along <paramref name="facing"/> (a multiple of 90).</summary>
        static GameState World(int facing = 0)
        {
            var g = ItemWorld.New(ItemWorld.Types(new ItemWorld.Def(Key, 0), new ItemWorld.Def(Other, 0)), MenzoItems.Tables);
            var lv = g.Here.Data;
            var type = new WallType();
            for (int f = 0; f < 4; f++) type.Faces[f] = new WallFace { UpperLeft = UpperLeft, UpperRight = UpperRight, LowerLeft = LowerLeft, LowerRight = LowerRight };
            lv.Header.WallTypes = Enumerable.Range(0, 64).Select(_ => type).ToArray();
            foreach (var (row, col) in new[] { (4, 5), (6, 5), (5, 4), (5, 6) }) TestWorld.SetWord(lv, row, col, 0x40 | Wall);
            g.Clicks = MenzoScreen.Clicks;
            g.Controls = MenzoScreen.Layout.Controls;
            g.WorldSoundBase = 300;
            g.Facing = facing;
            g.PartyX = g.PartyY = TestWorld.Fx(Centre, 0x8000);
            g.View = ViewTables.ParseAngles(System.IO.File.ReadAllBytes(GameData.Require("menzo", "SINTAB")));
            g.ViewLayout = MenzoView.Layout;
            SightCast.Cast(g);
            return g;
        }

        static CellRecord Lock(GameState g, int row, int col)
        {
            var lk = TestWorld.Record(g.Here.Data, row, col, CellObjects.KindLock, flags: 0x04, trigger: -1, arg6: Key);
            lk.ClickRow = 20; lk.ClickRows = 10;
            lk.ClickColumn = 8; lk.ClickColumns = 16;
            lk.Row = 3;     // the lower right half
            g.Here = g.Levels[g.Level] = new LevelState(g.Level, g.Here.Data);      // which sorts the records by cell
            return lk;
        }

        /// <summary>The rectangle's edges count (first row and column, and as many rows and columns on), one beyond does not; only the texture of the record's half does.</summary>
        [TestCase(20, 8, LowerRight, true)] [TestCase(30, 24, LowerRight, true)]
        [TestCase(19, 8, LowerRight, false)] [TestCase(31, 24, LowerRight, false)]
        [TestCase(20, 7, LowerRight, false)] [TestCase(30, 25, LowerRight, false)]
        [TestCase(25, 16, LowerLeft, false)] [TestCase(25, 16, UpperRight, false)]
        public void TheRecordsRectangleIsTheArea(int row, int column, int texture, bool hit)
        {
            var g = World();
            Assert.That(RecordClicks.Hit(g, Lock(g, 6, Centre), texture, row, column), Is.EqualTo(hit));
        }

        /// <summary>Whichever way the party looks: the wall before it, its left half left on the screen and the upper row above the lower.</summary>
        [Test]
        public void AClickMeetsTheWallBeforeTheParty([Values(0, 90, 180, 270)] int facing)
        {
            var g = World(facing);
            (int, int) cell = facing == 0 ? (6, 5) : facing == 90 ? (5, 4) : facing == 180 ? (4, 5) : (5, 6);
            int[] rows = { 20, 20, 200, 200 }, columns = { 100, 156, 100, 156 };
            for (int k = 0; k < 4; k++)
            {
                Assert.That(RecordClicks.PointAt(g, rows[k], columns[k], out var p), Is.True);
                Assert.That((p.CellY, p.CellX), Is.EqualTo(cell), "the cell ahead");
                Assert.That(p.Texture, Is.EqualTo(UpperLeft + k), $"half {k}");
            }
        }

        // The view point (screen row, screen column) of the lock's area.
        static (int Row, int Col) PointOn(GameState g, CellRecord lk)
        {
            for (int row = 4; row < 260; row++)
                for (int col = 0; col < 256; col++)
                    if (RecordClicks.PointAt(g, row, col, out var p) && RecordClicks.Hit(g, lk, p.Texture, p.Row, p.Position)) return (row, col + WorldClicks.ViewColumn0);
            Assert.Fail("the lock's area is nowhere in the view");
            return default;
        }

        /// <summary>A lock is used by the left button: the wrong key raises its event only; the right one opens with the sound, stays on the pointer, and the lock can be used again.</summary>
        [Test]
        public void ALockWithTheWrongAndTheRightKey()
        {
            var g = World();
            var lk = Lock(g, 6, Centre);
            var (row, col) = PointOn(g, lk);

            g.SetHeldItem(Other, 0);
            TestWorld.Run(WorldClicks.Click(g, row, col, Mouse.ButtonLeft));
            Assert.That(g.PendingStoryEvent, Is.EqualTo(MenzoScreen.Clicks.WrongKeyEvent), "wrong key");
            Assert.That(Sounds(g), Is.Empty);

            g.PendingStoryEvent = 0;
            g.SetHeldItem(Key, 0);
            for (int use = 0; use < 2; use++)
            {
                TestWorld.Run(WorldClicks.Click(g, row, col, Mouse.ButtonLeft));
                Assert.That(Sounds(g), Is.EqualTo("306"), $"use {use + 1}");
                Assert.That((g.PendingStoryEvent, g.HeldItem, lk.Enabled), Is.EqualTo((0, Key, true)));
            }
        }

        /// <summary>The story's items set their flag as they are taken from the floor and put it back as they are put down.</summary>
        [TestCase(0x5a, 0x4a, 0x4a)] [TestCase(0x147, 0x3d, 0x3c)]
        public void TakingAndPuttingDownAStoryItemIsNoted(int item, int taken, int cleared)
        {
            var g = World();
            g.Story = new MenzoHooks(g);
            TestWorld.Run(FloorItems.DropChecked(g, 160, item, 0, g.PartyX, g.PartyY, true, true));
            TestWorld.AllInSight(g);
            TestWorld.Run(WorldClicks.Click(g, 200, 160, Mouse.ButtonRight, WorldClicks.SightFloorItem, 0));
            Assert.That((g.HeldItem, g.TestQuestFlag(taken) != 0), Is.EqualTo((item, true)), "taken");
            g.SetQuestFlag(cleared);
            TestWorld.Run(WorldClicks.Click(g, MenzoScreen.Clicks.DropRow + 1, 160, Mouse.ButtonRight));
            Assert.That((g.HeldItem, g.TestQuestFlag(cleared) != 0), Is.EqualTo((-1, false)), "put down");
        }

        static string Sounds(GameState g)
        {
            SoundQueue.Flush(g);
            string s = "";
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample) s += e.Sound.Sample;
            return s;
        }

        /// <summary>With mouse look on the left button takes the item and never puts it down, the right one puts it down and never takes; the crosshair's click into nothing does not walk.</summary>
        [Test]
        public void MouseLookTakesWithTheLeftAndPutsDownWithTheRightButton()
        {
            var g = World();
            g.Input.MouseLook = g.Input.Crosshair = true;
            TestWorld.Run(FloorItems.DropChecked(g, 160, Other, 0, g.PartyX, g.PartyY, true, true));
            TestWorld.AllInSight(g);
            void Click(int button) => TestWorld.Run(WorldClicks.Click(g, MenzoScreen.Clicks.DropRow + 1, 160, button, WorldClicks.SightFloorItem, 0));
            Click(Mouse.ButtonRight);
            Assert.That(g.HeldItem, Is.EqualTo(-1), "right takes nothing");
            Click(Mouse.ButtonLeft);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count), Is.EqualTo((Other, 0)), "left takes it");
            Click(Mouse.ButtonLeft);
            Assert.That((g.HeldItem, g.Input.ViewZoneActive), Is.EqualTo((Other, 0)), "left keeps it, no walk");
            Click(Mouse.ButtonRight);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count), Is.EqualTo((-1, 1)), "right puts it down");
        }

        /// <summary>What the crosshair points at exactly goes before a sprite beside it: a lock's own area does, the wall around it and a lock put out of use do not.</summary>
        [Test]
        public void TheLocksAreaIsUsableAndTheWallBesideItIsNot()
        {
            var g = World();
            var lk = Lock(g, 6, Centre);
            var (row, col) = PointOn(g, lk);
            Assert.That((WorldClicks.WallUsableAt(g, row, col), WorldClicks.WallUsableAt(g, row - 1, col)), Is.EqualTo((true, false)));
            lk.Flags &= unchecked((byte)~0x04);
            Assert.That((lk.Enabled, WorldClicks.WallUsableAt(g, row, col)), Is.EqualTo((false, false)));
        }

        /// <summary>The right button takes an item from the floor to the pointer and puts it down again low in the view, the left one does neither; the identified flag goes with it.</summary>
        [Test]
        public void TheRightButtonTakesAndPutsDown()
        {
            var g = World();
            TestWorld.Run(FloorItems.DropChecked(g, 160, Other, 1, g.PartyX, g.PartyY, true, true));
            Assert.That(g.Here.FloorItems.Count, Is.EqualTo(1));
            TestWorld.AllInSight(g);

            TestWorld.Run(WorldClicks.Click(g, 200, 160, Mouse.ButtonLeft, WorldClicks.SightFloorItem, 0));
            Assert.That((g.HeldItem, g.Here.FloorItems.Count), Is.EqualTo((-1, 1)), "left: nothing taken");
            TestWorld.Run(WorldClicks.Click(g, 200, 160, Mouse.ButtonRight, WorldClicks.SightFloorItem, 0));
            Assert.That((g.HeldItem, g.HeldFlag, g.Here.FloorItems.Count), Is.EqualTo((Other, 1, 0)), "right: taken");
            TestWorld.Run(WorldClicks.Click(g, MenzoScreen.Clicks.DropRow + 1, 160, Mouse.ButtonRight));
            Assert.That((g.HeldItem, g.Here.FloorItems.Count), Is.EqualTo((-1, 1)), "right: put down");
            Assert.That((int)g.Here.FloorItems[0].Type, Is.EqualTo(Other));
            Assert.That(g.Here.FloorItems[0].Flying, Is.False);
        }

        /// <summary>What cannot be put down stays on the pointer, low in the view and high, and raises its event.</summary>
        [TestCase(true)] [TestCase(false)]
        public void TheRightButtonKeepsWhatCannotBePutDown(bool low)
        {
            var g = World();
            g.SetHeldItem(MenzoItemRuleTests.Kept, 0);
            TestWorld.Run(WorldClicks.Click(g, low ? MenzoScreen.Clicks.DropRow + 1 : 100, 160, Mouse.ButtonRight));
            Assert.That((g.HeldItem, g.Here.FloorItems.Count, g.PendingStoryEvent), Is.EqualTo((MenzoItemRuleTests.Kept, 0, MenzoScreen.Clicks.UndroppableEvent)));
        }

        /// <summary>The pointer's item and the one in a pack slot change places with their identified flags by a click on the slot.</summary>
        [Test]
        public void ThePointerSwapsWithTheSlots()
        {
            var g = InventoryScreenTests.WithMadeUpArt(World());
            g.InventoryLayout = MenzoInventoryLayout.Layout;
            InventoryScreenTests.Open(g);
            var c = g.Party[0];
            c.Items[4] = Key;
            PartyInventory.SetSlotIdentified(g, 0, 4, 1);
            g.SetHeldItem(Other, 0);

            MenzoInventoryTests.Click(g, MenzoInventoryTests.InPack(0, 4));
            Assert.That((g.HeldItem, g.HeldFlag, c.Items[4], PartyInventory.SlotIdentified(g, 0, 4)), Is.EqualTo((Key, 1, Other, 0)));
            MenzoInventoryTests.Click(g, MenzoInventoryTests.InPack(0, 4));
            Assert.That((g.HeldItem, g.HeldFlag, c.Items[4], PartyInventory.SlotIdentified(g, 0, 4)), Is.EqualTo((Other, 0, Key, 1)));
        }
    }
}
