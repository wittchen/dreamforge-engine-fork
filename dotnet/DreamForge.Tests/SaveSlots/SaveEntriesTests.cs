// SPDX-License-Identifier: GPL-3.0-only
// The game menu's save and load entries (Simulation/Screens/GameMenu) and Strahd's quick save and quick load
// (Games/Strahd/StrahdMainLoop): each runs what only it runs, and DF-E70. The tests marked NeedsArea1 need the bodies of SaveGames (the stage's area 1)
// and run once both areas are joined.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.SaveSlots
{
    public class SaveEntriesTests
    {
        /// <summary>The tests that need SaveGames' bodies (stage saves, area 1).</summary>
        public const string NeedsArea1 = "NeedsArea1";

        static SaveScreenLayout L => StrahdSaves.Layout;
        static GameMenuLayout Menu => StrahdSpells.Tables.Menu;

        // The test world with the game's menu and save screens, the slots in memory and the pointer on the menu's entry `entry`.
        static GameState World(int entry, GameState g = null)
        {
            g ??= TestWorld.New();
            g.Spells = StrahdSpells.Tables;
            g.SaveScreen = L;
            g.SaveStore = new MemorySaveStore();
            (g.Input.PointerRow, g.Input.PointerCol) = (10, entry * Menu.EntryCols + 5);
            return g;
        }

        // Runs `sequence` on the state, a tick per wait; `step` gives the input at each wait (its number from 1).
        static int Run(GameState g, IEnumerable<Request> sequence, System.Func<int, Request, IReadOnlyList<InputEvent>> step)
        {
            var runner = new SequenceRunner(sequence, g);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done;)
            {
                if (++waits > 3000) Assert.Fail("it never ends");
                r = runner.Advance(1, step(waits, r));
            }
            return waits;
        }

        static IReadOnlyList<InputEvent> Key(int scan) => new[] { InputEvent.KeyDown(scan), InputEvent.KeyUp(scan | 0x80) };

        static int SlotRow(int slot) => L.FirstRow + slot * L.SlotRows + 2;

        /// <summary>
        /// Without slots the load and save entries only wait for the buttons to be let go: the menu does not run the entry
        /// again and again without a wait (which hung the simulation inside one advance), and ends when the pointer leaves.
        /// </summary>
        [TestCase(GameMenu.Load)]
        [TestCase(GameMenu.Save)]
        public void WithoutSlotsTheEntriesWait(int entry)
        {
            var g = World(entry);
            g.SaveStore = null;
            var run = System.Threading.Tasks.Task.Run(() => Run(g, GameMenu.Run(g), (w, r) =>
            {
                if (w == 1) g.Input.Buttons = 1;
                else if (w > 5) { g.Input.Buttons = 0; g.Input.PointerRow = 100; }
                return null;
            }));
            Assert.That(run.Wait(10000), Is.True, "the menu ended instead of spinning");
            Assert.That(g.MenuOpen, Is.False);
        }

        // ---- with SaveGames' bodies (area 1) ----

        static GameState QuickStart() => World(GameMenu.Save, TestWorld.QuickStart());

        // Through the menu: `entry` clicked, then slot `slot`'s button; for save the keys `scans` (name, Enter) one per wait; then the pointer leaves.
        static void MenuSlot(GameState g, int entry, int slot, params int[] scans)
        {
            (g.Input.PointerRow, g.Input.PointerCol) = (10, entry * Menu.EntryCols + 5);
            int clickedAt = 0, key = 0;
            Run(g, GameMenu.Run(g), (w, r) =>
            {
                if (w == 1) { g.Input.Buttons = 1; return null; }
                if (w == 2) { g.Input.Buttons = 0; return null; }
                if (g.Screen.FullOpen && clickedAt == 0) { (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (SlotRow(slot), L.ButtonCol + 4, 1); clickedAt = w; return null; }
                g.Input.Buttons = 0;
                if (clickedAt != 0 && w > clickedAt + 1 && key < scans.Length) return Key(scans[key++]);
                if (clickedAt != 0 && !g.Screen.FullOpen) g.Input.PointerRow = 100;
                return null;
            });
        }

        /// <summary>The smoke test: save into slot 2 under a typed name through the menu (text entry off again after Enter), change the game, load slot 2: back as saved.</summary>
        [Test, Category(NeedsArea1)]
        public void SaveThenLoadThroughTheMenu()
        {
            var g = QuickStart();
            int x = g.PartyX, y = g.PartyY;
            MenuSlot(g, GameMenu.Save, 1, 0x1e, 0x30, 0x1c);                 // A, B, Enter
            Assert.That((g.SaveStore.Exists(2), SaveGames.SlotName(g.SaveStore, 2), g.Input.TextEntry), Is.EqualTo((true, "AB", false)), "saved, text entry off after Enter");
            g.PartyX += 0x10000;
            MenuSlot(g, GameMenu.Load, 1);
            Assert.That((g.PartyX, g.PartyY, g.Screen.FullOpen), Is.EqualTo((x, y, false)));
        }

        /// <summary>DF-E60 on the screen: an empty slot clicked says "Could not restore game." over the load screen; the visited levels stay as they were.</summary>
        [Test, Category(NeedsArea1)]
        public void AnEmptySlotLeavesTheGame()
        {
            var g = QuickStart();
            var levels = g.Levels.ToDictionary(e => e.Key, e => e.Value);
            var result = new Out<int>();
            bool panelOverScreen = false;
            Run(g, SaveScreens.Load(g, L, g.SaveStore, result), (w, r) =>
            {
                if (w == 1) (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (SlotRow(2), L.ButtonCol + 4, 1);
                else g.Input.Buttons = 0;
                return null;
            });
            Assert.That((result.Value, g.Screen.FullOpen), Is.EqualTo((SaveScreens.Failed, true)));
            Assert.That(g.Levels, Is.EqualTo(levels), "the same levels, untouched");
            Run(g, MessagePanel.Show(g, L.RestoreFailed), (w, r) => { panelOverScreen |= g.Screen.FullOpen && !g.Screen.PageOpen; g.Input.Buttons = w == 3 ? 1 : 0; return null; });
            Assert.That(panelOverScreen, Is.True, "the panel lies on the load screen");
        }

        // The key the quick save reads: code 0x53, S in the original's table (the presentation puts the engine's Q there).
        const int ScanQuickSave = 0x1f, ScanR = 0x13;

        // The main loop with `scans` pressed, then let go.
        static void PressInTheMainLoop(GameState g, params int[] scans)
        {
            g.PendingStoryEvent = 0;                                         // the arrival's remark (9999) would wait for a click first
            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            var r = runner.Advance(0, null);
            r = runner.Advance(r.WaitTicks, scans.Select(InputEvent.KeyDown).ToList());
            for (int k = 0; k < 4; k++) r = runner.Advance(r.WaitTicks, scans.Select(s => InputEvent.KeyUp(s | 0x80)).ToList());
        }

        /// <summary>Q saves into SAVE00 under QUICKSAVE, Shift+R loads it back; a slot that cannot be written says "Could not quick save".</summary>
        [Test, Category(NeedsArea1)]
        public void QuickSaveAndQuickLoad()
        {
            var g = QuickStart();
            int x = g.PartyX;
            void Press(params int[] scans) => PressInTheMainLoop(g, scans);
            Press(ScanQuickSave);
            Assert.That(SaveGames.SlotName(g.SaveStore, SaveGames.QuickSlot), Is.EqualTo(L.QuickName));
            g.PartyX += 0x10000;
            Press(Keyboard.ScanLeftShift, ScanR);
            Assert.That(g.PartyX, Is.EqualTo(x), "loaded back");
            ((MemorySaveStore)g.SaveStore).Full = true;
            Press(ScanQuickSave);
            Assert.That(g.MessageText, Is.EqualTo(L.QuickSaveFailed));
        }

        /// <summary>
        /// DF-E63, the loss the original's inhibit caused: after a quick save a level is changed and left; a later save
        /// and load keep the change (the original's level came back as at the quick save).
        /// </summary>
        [Test, Category(NeedsArea1)]
        public void ALevelLeftAfterAQuickSaveKeepsItsChange()
        {
            var g = QuickStart();
            PressInTheMainLoop(g, ScanQuickSave);
            Assert.That(g.SaveStore.Exists(SaveGames.QuickSlot), Is.True, "quick saved through the key");
            int level = g.Level;
            var figure = g.Here.Monsters.First();
            int hp = figure.Hp;
            figure.Hp = 7;
            TestWorld.RunClicking(g, g.EnterLevel(level == 0x16 ? 0x15 : 0x16));
            Assert.That(SaveGames.Save(g, g.SaveStore, 3, "AFTER"), Is.True);
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, g.SaveStore, 3, loaded));
            Assert.That((loaded.Value, g.Levels[level].Monsters.First().Hp), Is.EqualTo((true, 7)), $"the change survives (was {hp})");
        }

        /// <summary>
        /// A slot without its own level, whose level file throws while it is read, is not loaded and leaves the game as it
        /// was: nothing comes out of the load, which would end the running game (SimulationHost.BrokeOff).
        /// </summary>
        [Test, Category(NeedsArea1)]
        public void AReaderThatThrowsLeavesTheGame()
        {
            var g = QuickStart();
            Assert.That(SaveGames.Save(g, g.SaveStore, 3, "THIRD"), Is.True);
            g.SaveStore.ReplaceSlot(3, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = g.SaveStore.ReadSlot(3)[SaveGames.SaveFile] });
            g.LevelSource = _ => throw new System.IndexOutOfRangeException();
            var here = g.Here;
            var loaded = new Out<bool> { Value = true };
            TestWorld.RunClicking(g, SaveGames.Load(g, g.SaveStore, 3, loaded));
            Assert.That((loaded.Value, g.Here, g.Levels.Count), Is.EqualTo((false, here, 1)));
        }

        /// <summary>The slot list names a saved slot by its name and an empty one EMPTY.</summary>
        [Test, Category(NeedsArea1)]
        public void TheSlotListNamesTheSlots()
        {
            var g = QuickStart();
            Assert.That(SaveGames.Save(g, g.SaveStore, 4, "FOURTH"), Is.True);
            var list = SaveScreens.DrawSlotScreen(g, L, g.SaveStore, L.SaveButtons);
            Assert.That((list.Names[0], list.Names[3], list.Names[4]), Is.EqualTo(("QUICKSAVE", "EMPTY", "FOURTH")));
        }
    }
}
