// SPDX-License-Identifier: GPL-3.0-only
// The save and load screens (Simulation/Saves/SaveScreens, revenloft-re src/game/save/save.c): the name editor against
// the readable cases of revenloft-re's tests/expected/code2/svgame1.txt (edit.0 to edit.8, edit_wide.0; key script ks[]
// of tests/game/save/t_save1.c), the click grid against its screen cases, the screen's random draws, the right button
// and Escape; the message panel that waits (DF-E61).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.SaveSlots
{
    public class SaveScreensTests
    {
        static SaveScreenLayout L => StrahdSaves.Layout;

        // Runs the editor over `keys` from `text`; returns what it gave (1 Enter, 0 Escape), the text it gave back, the keys used and the edit buffer.
        static (int, string, int, string) Edit(string text, int[] keys, int widthPerChar = 0)
        {
            var e = new NameEditor(text, L.MaxChars, L.MaxWidth, s => s.Length * widthPerChar);
            int used = 0;
            foreach (int k in keys)
            {
                used++;
                int done = e.Key(k);
                if (done == NameEditor.Entered) return (1, e.Text, used, e.Text);
                if (done == NameEditor.Escaped) return (0, text, used, e.Text);
            }
            Assert.Fail("the keys ran out");
            return default;
        }

        /// <summary>svgame1.txt edit.0 to edit.8 and edit_wide.0: returned, text, keys used, edit buffer; and a cursor and a function key, which append their code's low byte (revenloft-re link/modular/layoutaudit-ow2.txt:40, save.c:316-318).</summary>
        [TestCase("ELD", new[] { 'a', 'b', 'c', 0xd }, 0, 1, "abc", 4, "abc", TestName = "edit.0")]
        [TestCase("ELD", new[] { 'x', 8, 8, 8, 'q', 'r', 0xd }, 0, 1, "qr", 7, "qr", TestName = "edit.1")]
        [TestCase("ELD", new[] { 0x1b }, 0, 0, "ELD", 1, "ELD", TestName = "edit.2")]
        [TestCase("ELD", new[] { 8, 8, 0xd }, 0, 1, "E", 3, "E", TestName = "edit.3")]
        [TestCase("ELD", new[] { ' ', 'M', '!', 0x7f, 1, '9', 0xd }, 0, 1, " M!9", 7, " M!9", TestName = "edit.4")]
        [TestCase("OLD NAME", new[] { 'a', 'b', 0xd }, 0, 1, "ab", 3, "ab", TestName = "edit.5")]
        [TestCase("KEEP", new[] { 0xd }, 0, 1, "KEEP", 1, "KEEP", TestName = "edit.6")]
        [TestCase("ABC", new[] { 8, 'k', 0x1b }, 0, 0, "ABC", 3, "ABk", TestName = "edit.8")]
        [TestCase("", new[] { 'a', 'b', 'c', 'd', 0xd }, 70, 1, "abc", 5, "abc", TestName = "edit_wide.0")]
        [TestCase("ELD", new[] { 0x148, 0x13b, 0xd }, 0, 1, "H;", 3, "H;", TestName = "high codes by their low byte")]
        [TestCase("ELD", new[] { 0x7f, 0xd }, 0, 1, "", 2, "", TestName = "B037: a refused first key clears the name")]
        public void TheNameEditorAsTheOriginal(string text, int[] keys, int widthPerChar, int returned, string result, int used, string buffer)
        {
            Assert.That(Edit(text, keys, widthPerChar), Is.EqualTo((returned, result, used, buffer)));
        }

        /// <summary>svgame1.txt edit.7: a name of 64 characters takes no key, but Enter keeps it.</summary>
        [Test]
        public void AFullNameTakesNoKey()
        {
            string full = new string('W', 0x40);
            var keys = Enumerable.Repeat((int)'a', 11).Append(0xd).ToArray();
            Assert.That(Edit(full, keys), Is.EqualTo((1, full, 12, full)));
        }

        /// <summary>The click grid of save_screen_save and save_screen_load (svgame1.txt screen.*.1 to .5): rows and columns at the edges.</summary>
        [TestCase(0x14, 0x20, -1)]                         // above the first button
        [TestCase(0x15, 0x13, -1)]                         // left of the buttons
        [TestCase(0x17b, 0x20, -1)]                        // below the last
        [TestCase(0x15 + 0x1a, 0x20, -1)]                  // the gap under the first button
        [TestCase(0x15 + 0x19, 0x20, 0)]                   // the row below the first button counts to it
        [TestCase(0x15, 0x5c, -1)]                         // right of the buttons
        [TestCase(0x15 + 0x25 * 3 + 2, 0x30, 3)]
        [TestCase(0x15 + 0x25 * 9 + 0x18, 0x5b, 9)]
        public void TheClickGrid(int row, int col, int slot)
        {
            Assert.That(SaveScreens.SlotAt(L, row, col), Is.EqualTo(slot));
        }

        /// <summary>The screen draws its tiles from the game's random numbers, 1122 of them, and names an empty slot as the original.</summary>
        [Test]
        public void TheScreenDrawsTheOriginalsRandomNumbers()
        {
            var g = TestWorld.New();
            g.Random.Seed(7);
            var list = SaveScreens.DrawSlotScreen(g, L, new MemorySaveStore(), L.SaveButtons);
            var expected = new OriginalRandom(7);
            for (int k = 0; k < SaveScreens.TileDraws; k++) expected.Next();
            Assert.That(g.Random.Next(), Is.EqualTo(expected.Next()), "1122 draws");
            Assert.That(list.Names, Is.EqualTo(new[] { "QUICKSAVE" }.Concat(Enumerable.Repeat("EMPTY", 10))));
            Assert.That(g.Screen.FullOpen, Is.True);
        }

        /// <summary>
        /// The tiles each position draws, against save_draw_slot_screen's loops (save.c:247-261): the fill row by row,
        /// the top and bottom edge, the sides, the corners, each picture from the game's random numbers (real pictures).
        /// </summary>
        [Test]
        public void TheScreensTilesAsTheOriginals()
        {
            var g = TestWorld.QuickStart();
            g.Random.Seed(7);
            SaveScreens.DrawSlotScreen(g, L, new MemorySaveStore(), L.SaveButtons);
            var drawn = g.Screen.Full.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Entry == g.Art.HudBase + L.Stones.Entry)
                                         .Select(o => (o.Picture.Frame, o.Y, o.X)).ToList();
            var rng = new OriginalRandom(7);
            var expected = new List<(int, int, int)>();
            for (int row = 0; row < 400; row += 16)
                for (int col = 0; col < 320; col += 8) expected.Add(((int)((uint)rng.Next() * 4 >> 15), row, col));
            for (int col = 8; col < 0x138; col += 8)
            {
                expected.Add(((int)((uint)rng.Next() * 2 >> 15) + 9, 0, col));
                expected.Add(((int)((uint)rng.Next() * 2 >> 15) + 5, 0x180, col));
            }
            for (int row = 0x10; row < 0x180; row += 0x10)
            {
                expected.Add(((int)((uint)rng.Next() * 2 >> 15) + 0xc, row, 0));
                expected.Add(((int)((uint)rng.Next() * 2 >> 15) + 0xe, row, 0x138));
            }
            expected.AddRange(new[] { (8, 0, 0), (0xb, 0, 0x138), (4, 0x180, 0), (7, 0x180, 0x138) });
            Assert.That(drawn, Is.EqualTo(expected));
        }

        // Runs `sequence` on the state; `step` gives the input at each wait (its number from 1).
        static void RunScreen(GameState g, IEnumerable<Request> sequence, System.Func<int, Request, IReadOnlyList<InputEvent>> step)
        {
            var runner = new SequenceRunner(sequence, g);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done;)
            {
                if (++waits > 2000) Assert.Fail("the screen never ends");
                r = runner.Advance(1, step(waits, r));
            }
        }

        // A click on slot `slot`'s button at the first wait (pressed, then let go), then the keys of `scans` one per wait.
        static System.Func<int, Request, IReadOnlyList<InputEvent>> ClickThenKeys(GameState g, int slot, params int[] scans)
        {
            return (w, r) =>
            {
                if (w == 1) { (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (L.FirstRow + slot * L.SlotRows + 2, L.ButtonCol + 4, 1); return null; }
                g.Input.Buttons = 0;
                int k = w - 3;
                return k >= 0 && k < scans.Length ? new[] { InputEvent.KeyDown(scans[k]), InputEvent.KeyUp(scans[k] | 0x80) } : null;
            };
        }

        /// <summary>The right button ends both screens with 2; the screen stays open for the caller.</summary>
        [Test]
        public void TheRightButtonEndsTheScreens()
        {
            foreach (bool save in new[] { true, false })
            {
                var g = TestWorld.New();
                var result = new Out<int>();
                var store = new MemorySaveStore();
                RunScreen(g, save ? SaveScreens.Save(g, L, store, result) : SaveScreens.Load(g, L, store, result),
                          (w, r) => { g.Input.Buttons = w == 1 ? Mouse.ButtonRight : 0; return null; });
                Assert.That((result.Value, g.Screen.FullOpen, store.Exists(2)), Is.EqualTo((SaveScreens.RightButton, true, false)), save ? "save" : "load");
            }
        }

        /// <summary>
        /// Escape in the name editor leaves the save screen with 0 and writes nothing; the slot's name stays. Text entry is
        /// on while the name waits for its keys and off again after (TextEntry.Begin and End).
        /// </summary>
        [Test]
        public void EscapeSavesNothing()
        {
            var g = TestWorld.New();
            var result = new Out<int>();
            var store = new MemorySaveStore();
            var keys = ClickThenKeys(g, 1, 0x1e, Keyboard.ScanEsc);
            bool textEntryAtTheKeys = false;
            RunScreen(g, SaveScreens.Save(g, L, store, result), (w, r) => { if (w == 3) textEntryAtTheKeys = g.Input.TextEntry; return keys(w, r); });
            Assert.That((result.Value, store.Exists(2), store.ReadSlot(2)), Is.EqualTo((SaveScreens.Done, false, (IReadOnlyDictionary<string, byte[]>)null)));
            Assert.That((textEntryAtTheKeys, g.Input.TextEntry), Is.EqualTo((true, false)), "text entry while the name is edited, off after");
        }

        /// <summary>DF-E61: the message panel stands until a click (the original's went at once), then its page closes.</summary>
        [Test]
        public void TheMessagePanelWaitsForAClick()
        {
            var g = TestWorld.New();
            int shownWaits = 0;
            RunScreen(g, MessagePanel.Show(g, L.RestoreFailed), (w, r) =>
            {
                if (g.Screen.PageOpen) shownWaits++;
                g.Input.Buttons = w == 40 ? 1 : 0;
                return null;
            });
            Assert.That(shownWaits, Is.GreaterThanOrEqualTo(40), "the panel stood until the click");
            Assert.That(g.Screen.PageOpen, Is.False, "its page closed after the click");
        }
    }
}
