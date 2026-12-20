// SPDX-License-Identifier: GPL-3.0-only
// The automap screen's run (revenloft-re src/game/ui/automap.c): its buttons (template tests/game/ui/t_amap4.c click.*),
// leaving with a world step, the map after the detect enemies item, the note input (t_amap3.c edit.*) and the delete
// area (B032).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Automap
{
    public class AutomapFlowTests
    {
        // The test world with the game's automap layout, the automap screen on show; with `art` the game's pictures.
        static GameState World(bool art = false)
        {
            var g = TestWorld.New();
            g.Automap.Layout = StrahdAutomap.Layout;
            g.Automap.IsAlly = StrahdAutomap.IsAlly;
            g.Automap.Level = g.Level;
            g.Automap.Live = true;
            if (art)
            {
                System.Func<string, byte[]> read = name => System.IO.File.ReadAllBytes(GameData.Require(StrahdsPossession.Profile.Key, name));
                g.Art = new ScreenArt(read);
                g.Art.ReadBases(read("INIT"), 0, 2, 14);
            }
            AutomapCells.Load(g, g.Level);
            g.Screen.Pages.Open();
            g.UiScreen = WorldClicks.ScreenAutomap;
            return g;
        }

        // Runs `flow`; `step` sets the input at each wait (its number from 1, the request); returns how many waits it had.
        static int Run(GameState g, IEnumerable<Request> flow, System.Action<int, Request> step = null, System.Func<int, InputEvent[]> keys = null)
        {
            var runner = new SequenceRunner(flow, g);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, keys?.Invoke(waits)))
            {
                if (++waits > 2000) Assert.Fail("the flow never ends");
                step?.Invoke(waits, r);
            }
            return waits;
        }

        static (int row, int col) Middle(int button)
        {
            var b = StrahdAutomap.Layout.ButtonBoxes[button];
            return ((b.Row0 + b.Row1) / 2, (b.Col0 + b.Col1) / 2);
        }

        static void Queue(GameState g, int row, int col, int buttons)
        {
            var s = g.Input;
            s.ClickRing[s.ClickHead] = new ClickEvent(row, col, buttons);
            s.ClickHead = (s.ClickHead + 1) % InputState.ClickRingSize;
        }

        static int Click(GameState g, int row, int col, int buttons, System.Action<int, Request> step = null) =>
            Run(g, AutomapScreen.Click(g, row, col, buttons), step);

        /// <summary>click.b0-b3: a left click on an arrow scrolls by 4 cells, a right click by a page (bits 4 to 7).</summary>
        [Test]
        public void TheArrowsScrollByFourCellsAndARightClickByAPage()
        {
            for (int button = 0; button < 4; button++)
            {
                var g = World();
                var (row, col) = Middle(button);
                Click(g, row, col, 1);
                Assert.That(g.Automap.ScrollCommand, Is.EqualTo(1 << button), $"left on arrow {button}");
                Click(g, row, col, 2);
                Assert.That(g.Automap.ScrollCommand, Is.EqualTo(1 << (button + 4)), $"right on arrow {button}");
            }
        }

        /// <summary>click.b4-b11 right, click.outside: a right click on any other button or outside them leaves; a left click outside does nothing.</summary>
        [Test]
        public void ARightClickOffTheArrowsLeavesALeftClickOutsideDoesNothing()
        {
            for (int button = 4; button <= AutomapScreen.ButtonExit + 1; button++)
            {
                var g = World();
                var (row, col) = button <= AutomapScreen.ButtonExit ? Middle(button) : (100, 300);
                Click(g, row, col, 2);
                Assert.That((g.UiScreen, g.Screen.FullOpen), Is.EqualTo((WorldClicks.ScreenView, false)), $"right on {button}");
            }
            var h = World();
            Assert.That(Click(h, 100, 300, 1), Is.Zero);
            Assert.That((h.UiScreen, h.Automap.ScrollCommand), Is.EqualTo((WorldClicks.ScreenAutomap, 0)), "left outside");
        }

        /// <summary>click.b4, click.b5 left: the note buttons run their mode (until clicked again) only on the party's level with the notes shown.</summary>
        [TestCase(AutomapScreen.ButtonAddNote)]
        [TestCase(AutomapScreen.ButtonDeleteNote)]
        public void TheNoteButtonsWorkOnlyOnThePartysLevelWithNotesShown(int button)
        {
            foreach (var (live, notes) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                var g = World();
                (g.Automap.Live, g.Automap.ShowNotes) = (live, notes);
                var (row, col) = Middle(button);
                int waits = Click(g, row, col, 1, (w, r) =>
                {
                    g.Input.Buttons = w == 1 ? 0 : 1;               // let go, then click the button again
                    (g.Input.PointerRow, g.Input.PointerCol) = (row, col);
                });
                Assert.That(waits > 0, Is.EqualTo(live && notes), $"live {live}, notes {notes}");
            }
        }

        /// <summary>click.b6, b7: the next and the previous level go round levels 0 to the last, past levels not visited; another level's origin is (-4, -4), the party's centred on it.</summary>
        [Test]
        public void TheLevelButtonsSkipLevelsNotVisitedAndGoRound()
        {
            var g = World();
            int live = g.Level, other = (live + 3) % (StrahdAutomap.Layout.LastLevel + 1);
            g.Levels[other] = g.Here;
            var (row, col) = Middle(AutomapScreen.ButtonNextLevel);
            Click(g, row, col, 1);
            var a = g.Automap;
            Assert.That((a.Level, a.Live, a.OriginX, a.OriginY), Is.EqualTo((other, false, -4, -4)), "next: the visited level");
            Click(g, row, col, 1);
            AutomapCells.CentreOnParty(g);
            int x = a.OriginX, y = a.OriginY;
            Assert.That((a.Level, a.Live), Is.EqualTo((live, true)), "next again: round to the party's level");
            (row, col) = Middle(AutomapScreen.ButtonPreviousLevel);
            a.OriginX = a.OriginY = 0;
            Click(g, row, col, 1);
            Click(g, row, col, 1);
            Assert.That((a.Level, a.Live, a.OriginX, a.OriginY), Is.EqualTo((live, true, x, y)), "previous twice: back round, centred on the party");
        }

        /// <summary>click.b8, b9, b10: notes on and off; save writes the file on the party's level only, print the same file.</summary>
        [Test]
        public void NotesGoOnAndOffAndSaveWritesOnlyOnThePartysLevel()
        {
            var g = World();
            var (row, col) = Middle(AutomapScreen.ButtonToggleNotes);
            Click(g, row, col, 1);
            Assert.That(g.Automap.ShowNotes, Is.False);
            Click(g, row, col, 1);
            Assert.That(g.Automap.ShowNotes, Is.True);

            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "automap-flow-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                g.Automap.FileFolder = folder;
                (row, col) = Middle(AutomapScreen.ButtonSaveFile);
                g.Automap.Live = false;
                Click(g, row, col, 1);
                Assert.That(System.IO.Directory.Exists(folder), Is.False, "not on another level");
                g.Automap.Live = true;
                Click(g, row, col, 1);
                Assert.That(System.IO.Directory.GetFiles(System.IO.Path.Combine(folder, "AUTOMAPS")), Has.Length.EqualTo(1), "the party's level");
                System.IO.Directory.Delete(folder, true);
                (row, col) = Middle(AutomapScreen.ButtonPrint);
                Click(g, row, col, 1);
                Assert.That(System.IO.Directory.GetFiles(System.IO.Path.Combine(folder, "AUTOMAPS")), Has.Length.EqualTo(1), "print writes the same file (W1 B)");
            }
            finally
            {
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        // Runs `flow` until the automap shows: `atOpen` then, then a right click outside the buttons.
        static void RunScreenAndLeave(GameState g, IEnumerable<Request> flow, System.Action atOpen)
        {
            bool opened = false;
            Run(g, flow, (w, r) =>
            {
                if (opened || g.UiScreen != WorldClicks.ScreenAutomap) return;
                opened = true;
                atOpen();
                Queue(g, 100, 300, 2);
            });
            Assert.That(opened, Is.True, "the automap was shown");
        }

        /// <summary>Leaving draws the view again (view_redraw_screen) with a world step: the scene is taken again.</summary>
        [Test]
        public void LeavingDrawsTheViewAgainWithAWorldStep()
        {
            var g = TestWorld.QuickStart();
            var running = g.Clock.Running;
            RunScreenAndLeave(g, AutomapScreen.Screen(g), () => g.Scene.Level = -1);
            Assert.That((g.UiScreen, g.Screen.FullOpen, g.Scene.Level), Is.EqualTo((WorldClicks.ScreenView, false, g.Level)));
            Assert.That(g.Clock.Running, Is.EqualTo(running), "the clock as before");
        }

        /// <summary>The detect enemies item (0x4B) opens the map at once, the detection counted.</summary>
        [Test]
        public void TheDetectEnemiesItemOpensTheMapWithTheDetectionOn()
        {
            var g = TestWorld.QuickStart();
            var c = g.Party[0];
            c.Items[PartyInventory.SlotHand0] = 0x4B;
            g.ItemCharges[g.ItemTypes[0x4B].Sub] = 3;
            int detecting = -1;
            RunScreenAndLeave(g, StrahdItemUse.Use(g, 0, 0, -1, new Out<int>()), () => detecting = g.DetectEnemies);
            Assert.That(detecting, Is.GreaterThan(0), "the map shows all enemies");
            Assert.That(g.UiScreen, Is.EqualTo(WorldClicks.ScreenView));
        }

        // The note input at screen row 100, column `col` with `lines` lines, fed one key per wait; returns the chain.
        static byte[] Type(GameState g, int col, int lines, params int[] codes)
        {
            var kept = new ScreenBox(0, 100, ScreenLayers.Width, lines * AutomapScreen.NoteLineRows);
            Run(g, AutomapScreen.EditNote(g, 100, col, lines, new IndexedCanvas(ScreenLayers.Width, ScreenLayers.Height), kept),
                keys: w => w - 1 < codes.Length ? new[] { InputEvent.Key(codes[w - 1]) } : null);
            Assert.That(g.Input.TextEntry, Is.False, "text entry off again");
            return g.Here.Notes;
        }

        static string Text(byte[] notes, int note) =>
            new string(notes.Skip(note + AutomapNotes.HeadSize).Take(AutomapNotes.Length(notes, note)).Select(b => (char)b).ToArray());

        /// <summary>edit: letters are added, Backspace takes the last away, Escape ends; the place is the click plus the origin (8 rows, 5 columns a cell).</summary>
        [Test]
        public void TypingAddsBackspaceTakesAwayEscapeEnds()
        {
            var g = World();
            (g.Automap.OriginX, g.Automap.OriginY) = (2, 3);
            var notes = Type(g, 50, 4, 'A', 'B', TextEntry.Backspace, 'C', 'a', TextEntry.Escape);
            Assert.That((Text(notes, 0), AutomapNotes.X(notes, 0), AutomapNotes.Y(notes, 0)), Is.EqualTo(("AC", 100 + 16, 50 + 15)), "no key gives a small letter");
        }

        /// <summary>edit: Enter starts a line while lines remain and ends the input on the last; an empty note is taken out.</summary>
        [Test]
        public void EnterStartsALineAndEndsOnTheLastAndAnEmptyNoteGoes()
        {
            var g = World();
            var notes = Type(g, 50, 2, 'A', TextEntry.Enter, 'B', TextEntry.Enter);
            Assert.That(Text(notes, 0), Is.EqualTo("A\rB"), "the second Enter ended it");
            int size = AutomapNotes.Size(notes);
            Type(g, 50, 2, TextEntry.Escape);
            Assert.That(AutomapNotes.Size(notes), Is.EqualTo(size), "the empty note was taken out");
        }

        /// <summary>edit: a character is added only while the chain has room (fewer than 0x7EE bytes).</summary>
        [Test]
        public void TheChainsRoomEndsTheText()
        {
            var g = World();
            var notes = g.Here.Notes;
            int first = AutomapNotes.Start(notes, 0, 0);
            while (AutomapNotes.Tail(notes) < AutomapNotes.Room - 7) AutomapNotes.Add(notes, first, (byte)'X');
            Type(g, 50, 4, 'A', 'B', TextEntry.Escape);
            int note = AutomapNotes.Room - 7;
            Assert.That(Text(notes, note), Is.EqualTo("A"), "the second letter found no room");
        }

        /// <summary>edit: a character is added only while the text so far ends left of column 227.</summary>
        [Test]
        public void TheTextStaysLeftOfColumn227()
        {
            var g = World(art: true);
            var font = g.Art.Font(StrahdAutomap.Layout.Font);
            var codes = Enumerable.Repeat((int)'M', 20).Append(TextEntry.Escape).ToArray();
            var notes = Type(g, 0xC0, 4, codes);
            int width = AutomapScreen.StringWidth(font, notes, AutomapNotes.HeadSize);
            int last = font.Advance('M');
            Assert.That(width - last + 0xC0 < AutomapScreen.NoteTextColLimit && width + 0xC0 >= AutomapScreen.NoteTextColLimit, Is.True,
                        $"the text so far was left of the limit before its last letter ({width} wide)");
        }

        /// <summary>B032: a note at the window's top edge (row 10) is deleted by a click on it there, without scrolling.</summary>
        [Test]
        public void B032ANoteAtTheTopEdgeIsDeletedWhereItStands()
        {
            var g = World(art: true);
            var notes = g.Here.Notes;
            int note = AutomapNotes.Start(notes, 10, 50);
            AutomapNotes.Add(notes, note, (byte)'A');
            AutomapNotes.Add(notes, note, (byte)'B');
            var (row, col) = Middle(AutomapScreen.ButtonDeleteNote);
            Run(g, AutomapScreen.DeleteNoteMode(g), (w, r) =>
            {
                if (w == 1) g.Input.Buttons = 0;
                else if (w == 2) (g.Input.Buttons, g.Input.PointerRow, g.Input.PointerCol) = (1, 12, 52);
                else (g.Input.Buttons, g.Input.PointerRow, g.Input.PointerCol) = (1, row, col);
            });
            Assert.That(AutomapNotes.Size(notes), Is.Zero, "deleted");
        }
        /// <summary>delmode: a click hits the last note of the chain whose first line holds it, the edges left out.</summary>
        [Test]
        public void ADeleteClickHitsTheLastNoteOverItsFirstLine()
        {
            var g = World(art: true);
            var notes = g.Here.Notes;
            int first = AutomapNotes.Start(notes, 10, 50);
            foreach (char c in "AB") AutomapNotes.Add(notes, first, (byte)c);
            int second = AutomapNotes.Start(notes, 10, 50);
            foreach (char c in "ABCD") AutomapNotes.Add(notes, second, (byte)c);
            Assert.That(AutomapScreen.NoteAt(g, notes, 12, 52), Is.EqualTo(second), "both hold the point: the last wins");
            Assert.That((AutomapScreen.NoteAt(g, notes, 10, 52), AutomapScreen.NoteAt(g, notes, 21, 52), AutomapScreen.NoteAt(g, notes, 12, 50)),
                        Is.EqualTo((-1, -1, -1)), "the place's row, 11 rows below it and the place's column are outside");
            Assert.That(AutomapScreen.NoteAt(g, notes, 20, 51), Is.EqualTo(second), "the last row and column inside");
        }

        /// <summary>
        /// notemode: a click opens the input with the lines that fit above row 392 (1 at row 380); none at row 387 or right
        /// of column 206, which leave the mode on; the input's end ends the mode (the owner's decision, 20.12.2026).
        /// </summary>
        [Test]
        public void TheAddModeOpensTheInputWhereItFits()
        {
            var g = World();
            (int row, int col)[] clicks = { (0x183, 50), (100, 0xCF), (0x17C, 50) };
            int click = 0, opened = 0;
            bool typing = false;
            var keys = new Queue<int>();
            Run(g, AutomapScreen.NoteMode(g), (w, r) =>
            {
                if (g.Input.TextEntry)
                {
                    if (!typing) { opened++; keys.Enqueue('A'); keys.Enqueue(TextEntry.Enter); }
                    typing = true;
                    g.Input.Buttons = 0;
                    return;
                }
                typing = false;
                if (click < clicks.Length) (g.Input.Buttons, g.Input.PointerRow, g.Input.PointerCol) = (1, clicks[click].row, clicks[click++].col);
            }, keys: w => g.Input.TextEntry && keys.Count > 0 ? new[] { InputEvent.Key(keys.Dequeue()) } : null);
            var notes = g.Here.Notes;
            Assert.That((click, opened, Text(notes, 0), AutomapNotes.Size(notes)), Is.EqualTo((clicks.Length, 1, "A", AutomapNotes.HeadSize + 1)),
                        "one input of one line, opened by the last click: its Enter ended it and the mode");
        }

        // The automap screen of the quick start, run on its own until the map shows.
        static SequenceRunner OpenScreen(GameState g)
        {
            var runner = new SequenceRunner(AutomapScreen.Screen(g), g);
            runner.Advance(0, null);
            Assert.That(g.UiScreen, Is.EqualTo(WorldClicks.ScreenAutomap), "the map is shown");
            return runner;
        }

        // A click as the host gives it: pressed, two ticks, let go, two ticks.
        static void PointerClick(SequenceRunner runner, int row, int col)
        {
            runner.Advance(0, new[] { InputEvent.Pointer(1, col, row) });
            runner.Advance(2, null);
            runner.Advance(0, new[] { InputEvent.Pointer(0, col, row) });
            runner.Advance(2, null);
        }

        static string TempFolder() => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "automap-flow-" + System.Guid.NewGuid().ToString("N"));

        /// <summary>
        /// The owner's decision, 20.12.2026: the quill, a click in the window, "BAUM" and Escape end the add mode, so SAVE
        /// right after writes the map with the note, without the quill clicked again (the original's mode went on).
        /// </summary>
        [Test]
        public void ANoteDoneEndsTheAddModeSoSaveWritesItAtOnce()
        {
            var g = TestWorld.QuickStart();
            string folder = TempFolder();
            g.Automap.FileFolder = folder;
            try
            {
                var runner = OpenScreen(g);
                var (row, col) = Middle(AutomapScreen.ButtonAddNote);
                PointerClick(runner, row, col);
                PointerClick(runner, 200, 100);
                Assert.That(g.Input.TextEntry, Is.True, "the click in the window opened the input");
                foreach (int code in new[] { 'B', 'A', 'U', 'M', TextEntry.Escape }) runner.Advance(1, new[] { InputEvent.Key(code) });
                runner.Advance(2, null);
                (row, col) = Middle(AutomapScreen.ButtonSaveFile);
                PointerClick(runner, row, col);
                string path = AutomapPrint.FilePath(g.Automap, g.Level);
                Assert.That(System.IO.File.Exists(path) && System.IO.File.ReadAllText(path).Contains("BAUM"), Is.True, "SAVE wrote the map with the note");
            }
            finally
            {
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        /// <summary>
        /// The owner's decision, 20.12.2026: SAVE, the file written, shows the notice in the title's place on the screen
        /// shown, for about a second (18 ticks), then the title again; not written (no folder), nothing shows.
        /// </summary>
        [Test]
        public void SaveShowsItsNoticeInTheTitlesPlaceForASecond()
        {
            var g = TestWorld.QuickStart();
            string folder = TempFolder();
            g.Automap.FileFolder = null;
            try
            {
                var runner = OpenScreen(g);
                var title = TitleBand(g);
                var (row, col) = Middle(AutomapScreen.ButtonSaveFile);
                PointerClick(runner, row, col);
                Assert.That((g.Automap.Notice, TitleBand(g).SequenceEqual(title)), Is.EqualTo(("", true)), "not written: no notice");
                g.Automap.FileFolder = folder;
                PointerClick(runner, row, col);
                Assert.That((g.Automap.Notice, TitleBand(g).SequenceEqual(title)), Is.EqualTo((StrahdAutomap.Layout.SavedNotice, false)),
                            "written: the notice stands in the title's place");
                runner.Advance(AutomapScreen.NoticeTicks, null);
                Assert.That((g.Automap.Notice, TitleBand(g).SequenceEqual(title)), Is.EqualTo(("", true)), "after its ticks the title again");
            }
            finally
            {
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        // The rows of the screen shown around the title (row 0x26), across the window.
        static short[] TitleBand(GameState g)
        {
            var full = g.Screen.Full;
            var w = AutomapScreen.Window;
            var band = new List<short>();
            for (int r = 0x20; r < 0x38; r++)
                for (int c = w.X; c < w.X + w.W; c++) band.Add(full.Px[r * full.Width + c]);
            return band.ToArray();
        }
    }
}
