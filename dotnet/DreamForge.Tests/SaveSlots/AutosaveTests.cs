// SPDX-License-Identifier: GPL-3.0-only
// The saves the game makes by itself (Simulation/Saves/Autosave): when, into which slot, and what they never touch.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Menzo;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.SaveSlots
{
    public class AutosaveTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        // The small world in level 3 with what a save needs, autosave on, and a save of the player's in each of the slots 0 to 10.
        static (GameState, MemorySaveStore) World()
        {
            var g = TestWorld.New(Saveable);
            g.SaveLayout = Strahd.Saves;
            g.LevelLayout = Strahd.Levels;
            g.SetItemTables(Strahd.World.Items);
            g.FrameTicks = StrahdMainLoop.FrameTicks;
            g.LevelSource = _ => { var lv = TestWorld.NewLevel(); Saveable(lv); return lv; };
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m] = Zeroed();
            g.NpcTemplates = Enumerable.Range(0, Strahd.Saves.BuiltIns).Select(_ => Zeroed()).ToArray();
            g.UseRules(100, EnemyPace.Normal, false, true);
            var store = new MemorySaveStore();
            for (int slot = SaveGames.QuickSlot; slot <= SaveGames.LastSlot; slot++) store.ReplaceSlot(slot, Own(slot));
            g.SaveStore = store;
            return (g, store);
        }

        static void Saveable(Level lv)
        {
            lv.HeaderBytes = new byte[Strahd.Levels.HeaderSize];
            lv.HeaderBytes[1] = (byte)lv.Header.Width;
            lv.HeaderBytes[3] = (byte)lv.Header.Height;
        }

        static Character Zeroed() => Character.Parse(new byte[Strahd.Saves.RecordSize], 0, Strahd.Saves);
        static Dictionary<string, byte[]> Own(int slot) => new Dictionary<string, byte[]> { [SaveGames.SaveFile] = new[] { (byte)('a' + slot), (byte)0 } };

        static void Rounds(GameState g, int n) { for (int i = 0; i < n; i++) TestWorld.Run(Autosave.EachRound(g)); }

        // The slots of the saves made so far, the last one written last.
        static int[] Made(ISaveStore store) =>
            Enumerable.Range(SaveGames.FirstAuto, 10).Where(store.Exists).OrderBy(s => store.SavedAt(s)).ToArray();

        static void OwnSavesStand(ISaveStore store)
        {
            for (int slot = SaveGames.QuickSlot; slot <= SaveGames.LastSlot; slot++)
                Assert.That(store.ReadFile(slot, SaveGames.SaveFile), Is.EqualTo(Own(slot)[SaveGames.SaveFile]), $"the player's slot {slot}");
        }

        /// <summary>A save in each new area, once it has been drawn, and after 10 minutes in one; three slots by turns, the player's never.</summary>
        [Test]
        public void EveryNewAreaAndEveryTenMinutes()
        {
            var (g, store) = World();
            int ten = Autosave.Interval(g);
            Assert.That(ten * g.FrameTicks * 65536.0 / 1193182, Is.EqualTo(600).Within(1), "seconds");
            Rounds(g, 1);
            Assert.That(Made(store), Is.Empty, "not before the area is drawn");
            Rounds(g, 1);
            Assert.That(Made(store), Is.EqualTo(new[] { 11 }), "the first area");
            Rounds(g, ten - 1);
            Assert.That(Made(store), Is.EqualTo(new[] { 11 }), "not yet 10 minutes");
            Rounds(g, 1);
            Assert.That(Made(store), Is.EqualTo(new[] { 11, 12 }), "10 minutes");
            Rounds(g, 100);
            TestWorld.RunClicking(g, g.EnterLevel(4));
            Rounds(g, 2);
            Assert.That(Made(store), Is.EqualTo(new[] { 11, 12, 13 }), "the next area");
            Rounds(g, ten - 1);
            Assert.That(Made(store), Is.EqualTo(new[] { 11, 12, 13 }), "the 10 minutes begin with each save");
            Rounds(g, 1);
            Assert.That(Made(store), Is.EqualTo(new[] { 12, 13, 11 }), "the oldest replaced");
            Assert.That(SaveGame.Parse(store.ReadFile(11, SaveGames.SaveFile), Strahd.Saves).Level, Is.EqualTo(4));
            OwnSavesStand(store);
        }

        /// <summary>The slot goes by when each was written, not by its number or by what this run of the program wrote; an empty one comes first.</summary>
        [Test]
        public void TheOldestIsReplaced()
        {
            var store = new MemorySaveStore();
            foreach (int slot in new[] { 13, 11 }) store.ReplaceSlot(slot, Own(0));
            Assert.That(Autosave.NextSlot(store), Is.EqualTo(12), "empty");
            store.ReplaceSlot(12, Own(0));
            Assert.That(Autosave.NextSlot(store), Is.EqualTo(13), "written first");
        }

        /// <summary>A disk that is full leaves every save as it was; the message comes once, and the next try at the next time only.</summary>
        [Test]
        public void AFullDiskLeavesTheSaves()
        {
            var (g, store) = World();
            for (int slot = SaveGames.FirstAuto; slot <= SaveGames.LastAuto; slot++) store.ReplaceSlot(slot, Own(slot));
            store.Full = true;
            Rounds(g, 2);
            Assert.That((g.MessagePending, g.MessageText), Is.EqualTo((1, "Could not autosave.")));
            g.MessagePending = 0;
            Rounds(g, Autosave.Interval(g) - 1);
            Assert.That(g.MessagePending, Is.Zero, "no try before the next time");
            for (int slot = SaveGames.FirstAuto; slot <= SaveGames.LastAuto; slot++)
                Assert.That(store.ReadFile(slot, SaveGames.SaveFile), Is.EqualTo(Own(slot)[SaveGames.SaveFile]), $"slot {slot} as it was");
            store.Full = false;
            Rounds(g, 1);
            Assert.That((g.MessagePending, SaveGames.SlotName(store, 11)), Is.EqualTo((0, Autosave.Name)), "the next time");
            OwnSavesStand(store);
        }

        /// <summary>Nothing is saved while an enemy is near, something is about to happen or the party is down; it is made up for right after.</summary>
        [TestCase("enemy")]
        [TestCase("event")]
        [TestCase("drop")]
        [TestCase("down")]
        public void ASaveWaits(string why)
        {
            var (g, store) = World();
            var enemy = g.Here.Monsters[0];
            void Set(bool on)
            {
                switch (why)
                {
                    case "enemy": (enemy.Row, enemy.Col) = on ? (g.PartyY - 0x30000, g.PartyX) : (TestWorld.Fx(30, 0), TestWorld.Fx(30, 0)); break;
                    case "event": g.PendingStoryEvent = on ? 1 : 0; break;
                    case "drop": g.DropToCheck = on ? 5 : -1; break;
                    case "down": foreach (var c in g.Party) c.Status = on ? CombatRules.StatusDead : 0; break;
                }
            }
            enemy.Cell = 6 * TestWorld.W + 1;
            TestWorld.SetWord(g.Here.Data, 6, 1, 0x400);        // a cell seen before
            Set(true);
            Rounds(g, 50);
            Assert.That(Made(store), Is.Empty);
            Set(false);
            Rounds(g, 1);
            Assert.That(Made(store), Is.EqualTo(new[] { 11 }));
        }

        /// <summary>None in the original's style and none with the setting off; both count as no time, so none comes the moment it is on again.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void NeverInTheOriginalsStyleOrSwitchedOff(bool original)
        {
            var (g, store) = World();
            void On(bool on)
            {
                if (original) g.UseStyle(on ? PlayStyle.Modern : PlayStyle.Original);
                else g.UseRules(100, EnemyPace.Normal, false, on);
            }
            On(false);
            Rounds(g, Autosave.Interval(g) + 10);
            Assert.That(Made(store), Is.Empty);
            On(true);
            Rounds(g, Autosave.Interval(g) - 1);
            Assert.That(Made(store), Is.Empty, "the time begins now");
            Rounds(g, 1);
            Assert.That(Made(store), Is.EqualTo(new[] { 11 }));
        }

        /// <summary>
        /// Saved right after arriving on a cell whose trigger has not run yet, the loaded party enters that cell with its first
        /// step; one that has entered it does not again. Loading counts as no new area: it makes no save over an older one.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheArrivalCellWaitsInTheLoadedGame(bool pending)
        {
            var (g, store) = World();
            g.Here = null;
            var there = TestWorld.NewLevel();
            Saveable(there);
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            TestWorld.Record(there, row, col, CellObjects.KindMarker, 1, 2);
            g.LevelSource = _ => there;
            TestWorld.RunClicking(g, g.EnterLevel(4));
            if (pending) PartyMotion.ForgetCell(g);
            Rounds(g, 2);
            Assert.That(Made(store), Is.EqualTo(new[] { 11 }));

            var (next, _) = World();
            next.SaveStore = store;
            next.Autosaving.Rounds = 100;
            var loaded = new Out<bool>();
            TestWorld.RunClicking(next, SaveGames.Load(next, store, 11, loaded));
            Assert.That((loaded.Value, next.Level), Is.EqualTo((true, 4)));
            Assert.That(next.Motion.LastRow == row && next.Motion.LastCol == col, Is.EqualTo(!pending), "stands in the cell already");
            next.PendingStoryEvent = 0;
            Rounds(next, Autosave.Interval(next) - 1);
            Assert.That(Made(store), Is.EqualTo(new[] { 11 }), "no save for the load");
        }

        /// <summary>In each game's own loop: a save in the first area; the time in the menu and in the pause does not count.</summary>
        [TestCase("strahd")]
        [TestCase("menzo")]
        [TestCase("prophet")]
        public void InTheGamesLoop(string game)
        {
            var g = game == "strahd" ? TestWorld.QuickStart() : game == "menzo" ? MenzoSaveTests.Started() : StoneProphetSaveTests.Started();
            var store = new MemorySaveStore();
            g.SaveStore = store;
            g.UseRules(100, EnemyPace.Normal, false, true);
            g.Here.Monsters.Clear();        // near Strahd's start stands one
            var runner = new SequenceRunner(GameProfile.All.First(p => p.Key == game).World.Loop(g), g);
            runner.Advance(0, null);
            void Frames(int n) { for (int i = 0; i < n; i++) runner.Advance(g.FrameTicks, null); }
            void Key(int scan)
            {
                runner.Advance(1, new[] { InputEvent.KeyDown(scan) });
                Frames(3);
                runner.Advance(1, new[] { InputEvent.KeyUp(scan | 0x80) });
                Frames(3);
            }
            Frames(40);
            for (int i = 0; i < 6 && g.Screen.PageOpen; i++)        // a remark at the start
            {
                runner.Advance(1, new[] { InputEvent.Pointer(Mouse.ButtonLeft, 160, 200) });
                Frames(3);
                runner.Advance(1, new[] { InputEvent.Pointer(0, 160, 200) });
                Frames(3);
            }
            Frames(10);
            Assert.That(Made(store), Is.EqualTo(new[] { 11 }), "the first area");

            const int left = 50;
            g.Autosaving.Rounds = Autosave.Interval(g) - left;
            foreach (int scan in new[] { Keyboard.ScanEsc, Keyboard.ScanP })
            {
                Key(scan);
                Frames(3 * left);
                Key(scan);
                Assert.That(Made(store), Is.EqualTo(new[] { 11 }), $"key {scan}");
            }
            Frames(left);
            Assert.That(Made(store), Is.EqualTo(new[] { 11, 12 }), "played on");
        }
    }
}
