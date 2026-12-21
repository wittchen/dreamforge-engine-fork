// SPDX-License-Identifier: GPL-3.0-only
// The keyboard handler and its readers, the request queue, the clock's tick hook and stack, the movement zones, and
// the runner on a game state. The cases follow revenloft-re's kbdev, queue and clock1 drivers.
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class InputTests
    {
        [Test]
        public void KeyEventsGiveTheCurrentKeyHeldKeysAndIntent()
        {
            var g = new GameState();
            string After(int scan)
            {
                Keyboard.OnKey(g, scan);
                int code = Keyboard.Peek(g);
                return $"{code:x}:{g.Input.HeldCount}:{g.Motion.IntentA},{g.Motion.IntentB}:{g.Input.LastMoveKey:x}";
            }
            Assert.That(After(0x1e), Is.EqualTo("41:0:-1,0:0"), "A down");
            Assert.That(After(0x9e), Is.EqualTo("0:0:-1,0:0"), "A up: the last move key, none");
            Assert.That(After(0x48), Is.EqualTo("148:1:3,-1:48"), "Up down");
            Assert.That(After(0x4b), Is.EqualTo("14b:2:2,-1:4b"), "Left down");
            Assert.That(After(0xcb), Is.EqualTo("148:1:2,-1:48"), "Left up: Up again, the intent stays");
            Assert.That(After(0xc8), Is.EqualTo("0:0:2,-1:0"), "Up up");
            Assert.That((After(0x39), g.Input.SpaceFlag), Is.EqualTo(("20:0:2,-1:0", 1)), "Space latches");
            Assert.That(After(0xb9), Is.EqualTo("0:0:2,-1:0"), "Space up");
            Assert.That((After(0x19), g.PauseRequested), Is.EqualTo(("50:0:2,-1:0", 1)), "P requests the pause");
            Assert.That(After(0x01), Is.EqualTo("1b:0:2,-1:0"), "Esc");

            Keyboard.OnKey(g, 0x2a);
            Keyboard.OnKey(g, 0x1f);
            Assert.That((Keyboard.Take(g), g.Input.Key, Keyboard.ShiftState(g, 3)), Is.EqualTo((0x53, 0, 1)), "shift S taken");
            Keyboard.OnKey(g, 0x38);
            Keyboard.OnKey(g, 0x10);
            Assert.That((g.Input.Key, g.Input.SystemFlags & Keyboard.SystemQuit), Is.EqualTo((0, 0)), "Alt+Q: requested, not yet applied");
            Keyboard.Drain(g);
            Assert.That(g.Input.SystemFlags & Keyboard.SystemQuit, Is.EqualTo(1), "Alt+Q quits");
        }

        [Test]
        public void RestoreAndClearTheHeldKeys()
        {
            var g = new GameState();
            Keyboard.OnKey(g, 0x48);
            Keyboard.OnKey(g, 0x1e);
            Keyboard.OnKey(g, 0x39);
            Keyboard.Drain(g);
            Keyboard.RestoreLast(g);
            Assert.That((g.Input.Key, g.Input.SpaceFlag), Is.EqualTo((0x48, 0)), "restore: the move key, Space cleared");
            Keyboard.ClearHeld(g);
            Assert.That((g.Input.HeldCount, g.Input.LastMoveKey, Keyboard.IsDown(g, 0x48)), Is.EqualTo((0, 0, false)), "cleared");
        }

        /// <summary>B163: the 13th held key is not stored behind the list; a held key pressed again moves to the end.</summary>
        [Test]
        public void TheHeldListKeepsTwelveKeys()
        {
            var g = new GameState();
            for (int k = 0; k < 13; k++) Keyboard.HeldAdd(g, 0x47 + k);
            Assert.That((g.Input.HeldCount, g.Input.Held[11], g.Input.Key), Is.EqualTo((12, 0x52, 0x53)), "12 held, the 13th is the key");
            Keyboard.HeldAdd(g, 0x47);
            Assert.That((g.Input.HeldCount, g.Input.Held[0], g.Input.Held[11]), Is.EqualTo((12, 0x48, 0x47)), "moved to the end");
        }

        [TestCase(0x48, 3, -1)]
        [TestCase(0x47, 1, -1)]
        [TestCase(0x49, 1, 1)]
        [TestCase(0x4b, 2, -1)]
        [TestCase(0x4d, 2, 1)]
        [TestCase(0x50, 0, 1)]
        [TestCase(0x4c, 9, 9)]
        [TestCase(0x19, 9, 9)]
        public void AMoveKeyRequestsItsIntent(int key, int a, int b)
        {
            var g = new GameState();
            g.Motion.IntentA = 9;
            g.Motion.IntentB = 9;
            Keyboard.PostMove(g, key);
            Keyboard.Drain(g);
            Assert.That((g.Motion.IntentA, g.Motion.IntentB), Is.EqualTo((a, b)));
        }

        [Test]
        public void TheQueueKeepsTheLastMoveAndTheOtherBits()
        {
            var g = new GameState();
            g.Input.SystemFlags = 0x84;
            Keyboard.PostMove(g, 0x48);
            Keyboard.PostMove(g, 0x50);
            Keyboard.OnKey(g, 0x39);
            Keyboard.OnKey(g, 0x38);
            Keyboard.OnKey(g, 0x10);
            Keyboard.Drain(g);
            Assert.That((g.Motion.IntentA, g.Motion.IntentB, g.Input.SystemFlags, g.Input.SpaceFlag), Is.EqualTo((0, 1, 0x85, 1)));
        }

        [Test]
        public void TheTickHookPushesTheDeferredClickAndCountsTheClock()
        {
            var g = new GameState();
            g.Input.ClickDeferPending = true;
            g.Input.ClickDeferDeadline = 100;
            g.Input.ClickDeferRow = 77;
            g.Input.ClickDeferCol = 88;
            g.Clock.Ticks = 99;
            Ticks.Tick(g);
            Assert.That(g.Input.ClickHead, Is.EqualTo(0), "at the deadline: not yet");
            Ticks.Tick(g);
            var c = g.Input.ClickRing[0];
            Assert.That((g.Input.ClickHead, c.X, c.Y, c.Flags, g.Input.ClickDeferPending), Is.EqualTo((1, 77, 88, 2, false)), "after it: a right click");

            g.Input.ClickDeferPending = true;
            g.Input.ClickDeferDeadline = 0xFFFFFFF0;
            Ticks.Tick(g);
            Assert.That(g.Input.ClickDeferPending, Is.True, "compared unsigned");

            g.Clock.GameClock = int.MaxValue;
            Ticks.Tick(g);
            Assert.That(g.Clock.GameClock, Is.EqualTo(int.MinValue), "the game clock wraps");
            g.Clock.Running = 0;
            Ticks.Tick(g);
            Assert.That(g.Clock.GameClock, Is.EqualTo(int.MinValue), "stopped");
        }

        [Test]
        public void TheClockStackKeepsFourteenBytes()
        {
            var g = new GameState();
            for (int v = 0; v < 16; v++) Ticks.Push(g, v);
            Assert.That((g.Clock.Depth, g.Clock.Running, g.Clock.Stack[13]), Is.EqualTo((14, 13, 12)), "full at 14");
            g = new GameState();
            g.Clock.Running = 254;
            Ticks.Push(g, 0);
            Ticks.Pop(g);
            Assert.That(g.Clock.Running, Is.EqualTo(254), "a byte, widened unsigned");
        }

        [TestCase(292, 149, 1, 3, -1)]
        [TestCase(309, 126, 1, 1, -1)]
        [TestCase(389, 171, 1, 0, 1)]
        [TestCase(300, 127, 1, -1, 0)]
        public void ThePanelSetsTheIntent(int row, int col, int active, int a, int b)
        {
            var g = new GameState { Controls = StrahdsPossession.Profile.Screen.Controls };
            g.Motion.IntentA = -1;
            MovePanel.ClickMove(g, row, col);
            Assert.That((g.Input.MovePanelActive, g.Motion.IntentA, g.Motion.IntentB), Is.EqualTo((active, a, b)));
        }

        [TestCase(4, 17, 3, 4, -1, 86, 101, 0xa0)]
        [TestCase(88, 116, 3, 4, -1, 2, 2, 0xa0)]
        [TestCase(4, 117, 4, 0, -1, 86, 0x50, 0xa0)]
        [TestCase(88, 17, 3, 4, -1, 2, 101, 0xa0)]
        [TestCase(175, 117, 9, 0, 1, 1, 0x50, 0xa0)]
        [TestCase(175, 203, 10, 2, 1, 0xa0, 0x50, 1)]
        public void AViewZoneSetsTheIntentAndLimits(int row, int col, int active, int a, int b, int lim0, int lim1, int lim2)
        {
            var g = new GameState { Controls = StrahdsPossession.Profile.Screen.Controls };
            MovePanel.BeginViewClick(g);
            MovePanel.ClickMove(g, row, col);
            var l = g.Motion.Limit;
            Assert.That((g.Input.ViewZoneActive, g.Motion.IntentA, g.Motion.IntentB, (int)l[0], (int)l[1], (int)l[2]),
                        Is.EqualTo((active, a, b, lim0, lim1, lim2)));
        }

        [Test]
        public void ARightClickBelowThePanelsWaitsForASecond()
        {
            var g = new GameState();
            g.Clock.Ticks = 10;
            Mouse.OnPointer(g, 2, 100, 300);
            Assert.That((g.Input.ClickDeferPending, g.Input.ClickHead), Is.EqualTo((true, 0)), "deferred");
            Mouse.OnPointer(g, 0, 100, 300);
            g.Clock.Ticks = 15;
            Mouse.OnPointer(g, 2, 100, 300);
            var c = g.Input.ClickRing[0];
            Assert.That((g.Input.ClickHead, c.X, c.Y, c.Flags, g.Input.ClickDeferPending), Is.EqualTo((1, 300, 100, 8, false)), "a double click");
            Mouse.OnPointer(g, 1, 50, 0);
            Assert.That((g.Input.ClickHead, g.MenuRequest, g.Input.PointerRow, g.Input.PointerCol), Is.EqualTo((2, 1, 0, 50)), "a left click at the top");
        }

        // ---- the host's pointer outside the window (Mouse.OutsideWindow, NotOriginal: the original's mouse never leaves the screen)

        /// <summary>
        /// The host as the presentation's is (MouseControls, SimulationInput): the point held at the screen's edges, outside
        /// the window through Mouse.OutsideWindow, sent only when it or the buttons change.
        /// </summary>
        sealed class Host
        {
            readonly GameState g;
            int col = -1, row = -1, buttons = -1;

            public Host(GameState g) { this.g = g; }

            public void Give(int buttons, int col, int row, bool outside = false)
            {
                if (outside) Mouse.OutsideWindow(g, buttons, ref col, ref row);
                if (col == this.col && row == this.row && buttons == this.buttons) return;
                Mouse.OnPointer(g, buttons, col, row);
                (this.col, this.row, this.buttons) = (col, row, buttons);
            }
        }

        /// <summary>Above, beside or below the window the game keeps its place and asks for no menu; back in, the pointer follows again.</summary>
        [TestCase(50, 0, TestName = "above")]
        [TestCase(80, 0, TestName = "above, moved along")]
        [TestCase(319, 120, TestName = "right")]
        [TestCase(0, 120, TestName = "left")]
        [TestCase(160, 399, TestName = "below")]
        public void OutsideTheWindowTheGameKeepsItsPlace(int col, int row)
        {
            var g = new GameState();
            var host = new Host(g);
            host.Give(0, 50, 100);
            host.Give(0, col, row, outside: true);
            Assert.That((g.MenuRequest, g.Input.PointerCol, g.Input.PointerRow), Is.EqualTo((0, 50, 100)), "outside");
            host.Give(0, 60, 120);
            Assert.That((g.MenuRequest, g.Input.PointerCol, g.Input.PointerRow), Is.EqualTo((0, 60, 120)), "back in");
        }

        /// <summary>
        /// A game started while the host's pointer lies outside the window (the app started from elsewhere) keeps the
        /// pointer where mouse_init_cursor put it, the middle of the screen, and asks for no menu: from row 0 the first
        /// page closed (the line said on arriving) would open the menu.
        /// </summary>
        [Test]
        public void StartedWithThePointerOutsideTheGameAsksForNoMenu()
        {
            var g = new GameState();
            var host = new Host(g);
            host.Give(0, 0, 0, outside: true);
            Assert.That((g.MenuRequest, g.Input.PointerCol, g.Input.PointerRow), Is.EqualTo((0, 0xa0, 0xc8)), "outside from the start");
        }

        /// <summary>
        /// Row 0 in the window asks for the menu as in the original. Left above the window after the menu closed (Esc), the
        /// pointer moving along there asks for no new one; back in at row 0 it asks again.
        /// </summary>
        [Test]
        public void RowZeroInTheWindowAsksOnceNotAgainFromAbove()
        {
            var g = new GameState();
            var host = new Host(g);
            host.Give(0, 50, 0);
            Assert.That(g.MenuRequest, Is.EqualTo(1), "row 0 in the window");
            g.MenuRequest = 0;   // the main loop opens the menu (StrahdMainLoop.GameMenu); Esc closes it
            host.Give(0, 80, 0, outside: true);
            host.Give(0, 140, 0, outside: true);
            Assert.That((g.MenuRequest, g.Input.PointerCol, g.Input.PointerRow), Is.EqualTo((0, 50, 0)), "above the window");
            host.Give(0, 90, 0);
            Assert.That(g.MenuRequest, Is.EqualTo(1), "back in at row 0");
        }

        /// <summary>
        /// A press in a view zone dragged out above the window goes on (the zone keeps the pointer in the view) and ends
        /// when it is let go out there, at the game's pointer: no menu.
        /// </summary>
        [Test]
        public void APressDraggedOutEndsWhereItsZoneKeptIt()
        {
            var g = new GameState();
            var host = new Host(g);
            host.Give(1, 100, 150);
            g.Input.ViewZoneActive = 1;   // the main loop took the press as a view zone (MovePanel.ClickMove)
            host.Give(1, 100, 0, outside: true);
            Assert.That((g.Input.ViewZoneActive, g.Input.PointerCol, g.Input.PointerRow, g.MenuRequest),
                        Is.EqualTo((1, 100, MovePanel.ViewRow0, 0)), "held outside: the pointer follows within the view");
            host.Give(0, 100, 0, outside: true);
            Assert.That((g.Input.ViewZoneActive, g.Input.PointerCol, g.Input.PointerRow, g.MenuRequest),
                        Is.EqualTo((0, 100, MovePanel.ViewRow0, 0)), "let go outside");
        }

        /// <summary>
        /// Thomas, 18.12.2026 (the outside counts as the edge): while a spell book's list stands, the pointer leaving right
        /// of or below the window shows the bright picture, as at the screen's right column or bottom row; left of or
        /// above the window the game keeps its place and the list stays dimmed. Back in, the list is dimmed again. With no
        /// list the outside keeps the game's place (<see cref="OutsideTheWindowTheGameKeepsItsPlace"/>).
        /// </summary>
        [TestCase(319, 120, false, TestName = "book: right is bright")]
        [TestCase(160, 399, false, TestName = "book: below is bright")]
        [TestCase(319, 0, false, TestName = "book: above right is bright, no menu")]
        [TestCase(0, 120, true, TestName = "book: left stays dimmed")]
        [TestCase(160, 0, true, TestName = "book: above stays dimmed")]
        public void OnASpellBookTheOutsideRightOrBelowIsTheEdge(int col, int row, bool dimmed)
        {
            var g = new GameState { Spells = StrahdSpells.Tables };
            for (int i = 0; i < GameState.PartySize; i++) g.Party[i] = new DreamForge.Formats.Character();   // no casters: "done" only
            var host = new Host(g);
            host.Give(0, 100, 100);
            var runner = new SequenceRunner(SpellBookScreen.Menu(g, SpellBooks.Mage, 1, 4, 11, new byte[80], new byte[8], 0x42, new Out<int>()), g);
            var r = runner.Advance(0, null);
            while (r.WaitTicks != 1) r = runner.Advance(r.WaitTicks, null);   // the fades
            Assert.That(g.ScreenPaletteDimmed, Is.True, "in the window: dimmed");
            host.Give(0, col, row, outside: true);
            r = runner.Advance(1, null);
            Assert.That((g.ScreenPaletteDimmed, g.MenuRequest), Is.EqualTo((dimmed, 0)), "outside");
            host.Give(0, 100, 100);
            r = runner.Advance(1, null);
            Assert.That(g.ScreenPaletteDimmed, Is.True, "back in: dimmed");
        }

        // ---- a click between two polls of a wait (Mouse.PollButtons, NotOriginal: the original polls without pause)

        static readonly InputEvent[] QuickClick = { InputEvent.Pointer(1, 160, 132), InputEvent.Pointer(0, 160, 132) };

        /// <summary>Pressed and let go within the tick between two polls of a sentence: the press is kept, answers it, and the ring is dropped.</summary>
        [Test]
        public void AQuickClickBetweenTwoTicksClosesThePage()
        {
            var g = new GameState();
            var runner = new SequenceRunner(PartySay.Say(g, -1, 0), g);
            runner.Advance(0, null);
            Assert.That(runner.Advance(9, null).Kind, Is.EqualTo(RequestKind.Frame), "after the 9 ticks it waits for a click");
            runner.Advance(0, QuickClick);
            Assert.That(g.Input.ClickHead - g.Input.ClickTail, Is.EqualTo(1), "the click is queued");
            Assert.That((runner.Advance(1, null).Kind, runner.Advance(1, null), g.Screen.PageOpen, g.Input.ClickTail),
                        Is.EqualTo((RequestKind.Frame, Request.Done, false, g.Input.ClickHead)),
                        "the press counts as held for the tick after it; then the page goes, the click with it");
        }

        /// <summary>
        /// After a wait that ended on a press (as the lens's does), a quick click in the frame before a sentence (the click
        /// that brings it) and one in its first 9 ticks don't close it; the next quick click does.
        /// </summary>
        [Test]
        public void APressBeforeThePageDoesNotCloseIt()
        {
            var g = new GameState();
            var runner = new SequenceRunner(PressThenFrameThenSay(g), g);
            runner.Advance(0, null);
            runner.Advance(0, new[] { InputEvent.Pointer(1, 160, 132) });
            Assert.That(runner.Advance(1, null).Kind, Is.EqualTo(RequestKind.Frame), "the press ended the first wait; the frame runs");
            runner.Advance(0, new[] { InputEvent.Pointer(0, 160, 132) });
            runner.Advance(0, QuickClick);
            runner.Advance(2, null);
            Assert.That(g.Screen.PageOpen, Is.True, "the sentence is up");
            runner.Advance(0, QuickClick);
            Assert.That((runner.Advance(9, null).Kind, runner.Advance(2, null).Kind, g.Screen.PageOpen), Is.EqualTo((RequestKind.Frame, RequestKind.Frame, true)),
                        "neither click closes it");
            runner.Advance(0, QuickClick);
            Assert.That((runner.Advance(2, null), g.Screen.PageOpen), Is.EqualTo((Request.Done, false)), "the next quick click does");
        }

        /// <summary>
        /// A wait that begins with waiting for a press, polled twice in a row as the lens's (Magnifier.Run): a quick click
        /// in the frame before it does not end it; one within it does, for both polls.
        /// </summary>
        [Test]
        public void AQuickClickEndsALensLikeWaitButNotOneBeforeIt()
        {
            var g = new GameState();
            var ended = new Out<bool>();
            var runner = new SequenceRunner(FrameThenLens(g, ended), g);
            runner.Advance(0, null);
            runner.Advance(0, QuickClick);
            Assert.That((runner.Advance(2, null).Kind, runner.Advance(3, null).Kind, ended.Value), Is.EqualTo((RequestKind.Frame, RequestKind.Frame, false)),
                        "the click before the wait does not end it");
            runner.Advance(0, QuickClick);
            Assert.That((runner.Advance(1, null), ended.Value), Is.EqualTo((Request.Done, true)), "the quick click within it does");
        }

        static System.Collections.Generic.IEnumerable<Request> FrameThenLens(GameState g, Out<bool> ended)
        {
            yield return Request.Frame(2);
            while (Mouse.PollButtons(g) == 0)
            {
                while (true)
                {
                    yield return Request.Frame(1);
                    if (Mouse.PollButtons(g) != 0) break;
                }
            }
            ended.Value = true;
        }

        /// <summary>
        /// A press let go and the pointer moved away within the tick between two polls (the owner's decision, 20.12.2026):
        /// the poll after it reads the place the button went down, as the original's poll without pause does.
        /// </summary>
        [Test]
        public void AQuickClickBetweenTwoPollsIsReadWhereItWentDown()
        {
            var g = new GameState();
            var at = new Out<(int, int)>();
            var runner = new SequenceRunner(WaitForAPressThenRead(g, at), g);
            runner.Advance(0, null);
            runner.Advance(0, new[] { InputEvent.Pointer(1, 160, 132), InputEvent.Pointer(0, 160, 132), InputEvent.Pointer(0, 230, 300) });
            Assert.That((runner.Advance(1, null), at.Value), Is.EqualTo((Request.Done, (132, 160))), "the press's row and column, not the pointer's after it");
        }

        static System.Collections.Generic.IEnumerable<Request> WaitForAPressThenRead(GameState g, Out<(int, int)> at)
        {
            while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
            at.Value = (g.Input.PointerRow, g.Input.PointerCol);
        }

        static System.Collections.Generic.IEnumerable<Request> PressThenFrameThenSay(GameState g)
        {
            while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
            yield return Request.Frame(2);
            yield return Request.Call(PartySay.Say(g, -1, 0));
        }

        static readonly InputEvent[] QuickKey = { InputEvent.KeyDown(0x1e), InputEvent.KeyUp(0x1e) };

        /// <summary>A key pressed and let go within the tick between two peeks of a picture: it is kept, answers it, and the picture goes.</summary>
        [Test]
        public void AQuickKeyBetweenTwoTicksClosesThePicture()
        {
            var g = new GameState();
            var runner = new SequenceRunner(PicturePage.Show(g, 0), g);
            Assert.That(runner.Advance(0, null).Kind, Is.EqualTo(RequestKind.Frame), "waits for a button or a key");
            runner.Advance(0, QuickKey);
            Assert.That((runner.Advance(1, null).Kind, runner.Advance(1, null), g.Screen.PageOpen), Is.EqualTo((RequestKind.Frame, Request.Done, false)),
                        "the key counts as held for the tick after it; then the picture goes");
        }

        /// <summary>A quick key in the frame before a picture does not close it; the next quick key does.</summary>
        [Test]
        public void AKeyBeforeThePictureDoesNotCloseIt()
        {
            var g = new GameState();
            var runner = new SequenceRunner(FrameThenPicture(g), g);
            runner.Advance(0, null);
            runner.Advance(0, QuickKey);
            Assert.That((runner.Advance(2, null).Kind, runner.Advance(3, null).Kind, g.Screen.PageOpen), Is.EqualTo((RequestKind.Frame, RequestKind.Frame, true)),
                        "the key before the picture does not close it");
            runner.Advance(0, QuickKey);
            Assert.That((runner.Advance(2, null), g.Screen.PageOpen), Is.EqualTo((Request.Done, false)), "the next quick key does");
        }

        static System.Collections.Generic.IEnumerable<Request> FrameThenPicture(GameState g)
        {
            yield return Request.Frame(2);
            yield return Request.Call(PicturePage.Show(g, 0));
        }

        [Test]
        public void TheRunnerOnTheStateWaitsAsTheOriginal()
        {
            var g = new GameState();
            var got = new[] { new Out<int>(), new Out<int>(), new Out<int>(), new Out<int>() };
            var runner = new SequenceRunner(Waits(got), g);
            Assert.That(runner.Advance(0, null).Kind, Is.EqualTo(RequestKind.WaitInput), "waits for a key");
            runner.Advance(3, new[] { InputEvent.KeyDown(0x1c), InputEvent.KeyUp(0x1c) });
            Assert.That((got[0].Value, g.Clock.Ticks), Is.EqualTo((0x0d, 3u)), "Enter's code");

            runner.Advance(0, new[] { InputEvent.Pointer(1, 10, 10), InputEvent.KeyDown(0x1e) });
            Assert.That(got[1].Value, Is.EqualTo(0), "the button is held; the key waits");
            g.Clock.FrameMark = 2;
            var r = runner.Advance(0, new[] { InputEvent.Pointer(0, 10, 10) });
            Assert.That(got[1].Value, Is.EqualTo(0x1f9), "0x1f8 + the left button after the release");
            Assert.That(got[2].Value, Is.EqualTo(0x41), "the pending key ends the next wait at once");
            Assert.That(got[3].Value, Is.EqualTo(SequenceRunner.ReturnAtOnceResult), "B096: return at once");
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Frame), "the frame waits");
            Assert.That((runner.Advance(1, null).Kind, g.Clock.FrameMark), Is.EqualTo((RequestKind.Frame, 0u)), "the waits before cleared the mark");
            Assert.That(runner.Advance(1, null).Kind, Is.EqualTo(RequestKind.Done), "two ticks from the frame's start");
        }

        /// <summary>Without a game state the runner ignores flag 4, as before (the original's B096 behaviour).</summary>
        [Test]
        public void TheRunnerWithoutStateIgnoresReturnAtOnce()
        {
            var got = new Out<int> { Value = -1 };
            var runner = new SequenceRunner(new[] { Request.WaitInput(InputMask.ReturnAtOnce, 5, got) });
            runner.Advance(0, null);
            Assert.That(runner.Advance(4, null).Kind, Is.EqualTo(RequestKind.WaitInput), "still waiting");
            Assert.That((runner.Advance(1, null).Kind, got.Value), Is.EqualTo((RequestKind.Done, 0)), "timed out");
        }

        /// <summary>
        /// Alt+Q during the frame wait is applied in the wait, but the loop goes on: the quit question of sys_poll_quit is
        /// left out (Thomas, 19.12.2026; the game menu's quit asks).
        /// </summary>
        [Test]
        public void QuitDuringTheFrameWaitIsAppliedButTheLoopGoesOn()
        {
            var g = new GameState();
            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            runner.Advance(0, null);
            var r = runner.Advance(0, new[] { InputEvent.KeyDown(0x38), InputEvent.KeyDown(0x10) });
            Assert.That((g.Input.SystemFlags & Keyboard.SystemQuit, r.Kind), Is.EqualTo((1, RequestKind.Frame)), "applied in the wait");
            Assert.That(runner.Advance(2, null).Kind, Is.EqualTo(RequestKind.Frame), "the loop goes on");
        }

        static System.Collections.Generic.IEnumerable<Request> Waits(Out<int>[] got)
        {
            yield return Request.WaitInput(InputMask.Key, 100, got[0]);
            yield return Request.WaitInput(InputMask.Mouse, 100, got[1]);
            yield return Request.WaitInput(InputMask.Key, 100, got[2]);
            yield return Request.WaitInput(InputMask.ReturnAtOnce, 100, got[3]);
            yield return Request.Frame(2);
        }
    }
}
