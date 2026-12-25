// SPDX-License-Identifier: GPL-3.0-only
// The original's mouse: the callback that runs on every mouse event (mouse_on_event: held zones end, the deferred
// right click, clicks into the ring, the pointer, the menu edge), the pointer kept inside a held zone, the button poll
// and the motion counters of the captured mouse. revenloft-re src/engine/input/mouse.c, clickq.c, mousesvc.c,
// src/platform/dos/services.c.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class Mouse
    {
        public const int ButtonLeft = 1, ButtonRight = 2;
        /// <summary>The event mask of the mouse driver's callback: moved, left down, left up, right down, right up.</summary>
        public const int EventMoved = 1, EventLeftDown = 2, EventLeftUp = 4, EventRightDown = 8, EventRightUp = 16;
        /// <summary>The flags of a double click in the click ring.</summary>
        public const int ClickDouble = 8;
        /// <summary>The flags of mouse look's key for the next hand in the click ring.</summary>
        [NotOriginal(NotOriginalKind.Addition, "with mouse look on the right button puts down, so the next hand has a key")]
        public const int ClickNextHand = 16;
        /// <summary>A right click below this screen row (the party panels) waits for a second one.</summary>
        public const int DeferBelowRow = 0x113;

        /// <summary>The event mask the mouse driver hands its callback, from the buttons before and now.</summary>
        [NotOriginal(NotOriginalKind.Inferred, "the mouse driver (INT 33h function 0Ch) computes the mask; here it comes from the button change and the move")]
        public static int EventMask(int before, int buttons, bool moved)
        {
            int mask = moved ? EventMoved : 0;
            if ((buttons & ButtonLeft) != 0 && (before & ButtonLeft) == 0) mask |= EventLeftDown;
            if ((buttons & ButtonLeft) == 0 && (before & ButtonLeft) != 0) mask |= EventLeftUp;
            if ((buttons & ButtonRight) != 0 && (before & ButtonRight) == 0) mask |= EventRightDown;
            if ((buttons & ButtonRight) == 0 && (before & ButtonRight) != 0) mask |= EventRightUp;
            return mask;
        }

        /// <summary>The host's pointer event: the driver's state changes, then the callback runs.</summary>
        public static void OnPointer(GameState g, int buttons, int col, int row)
        {
            var s = g.Input;
            int mask = EventMask(s.Buttons, buttons, row != s.DriverRow || col != s.DriverCol);
            if (s.BetweenPolls) s.PressedBetweenPolls |= buttons & ~s.Buttons & 3;     // for the polls after it (PollButtons)
            if ((buttons & ~s.Buttons & 3) != 0) { s.PressRow = row; s.PressCol = col; s.ButtonPresses++; }   // where it went down (PollButtons, DialogueScreen.AnswerMenu)
            s.Buttons = buttons;
            s.DriverRow = row;
            s.DriverCol = col;
            OnEvent(g, mask, buttons, row, col);
        }

        /// <summary>
        /// The point the host gives the game while its pointer lies outside the window, <paramref name="col"/> and
        /// <paramref name="row"/> held at the screen's edges. With no button held the game keeps its own pointer, so
        /// nothing changes and no event reaches it: held at the edge, a pointer above the window would be row 0 and ask
        /// for the menu at every move. A press dragged out goes on at the held point and is let go at the game's
        /// pointer, where a held zone kept it. While a spell book's list stands, a pointer right of or below the window
        /// counts as the screen's right column or bottom row (<see cref="SpellBookScreen.EdgeCol"/>,
        /// <see cref="SpellBookScreen.EdgeRow"/>), so the bright picture shows when the pointer leaves past that edge.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the lead, 17.12.2026 (Thomas: ignore the outside): the original's mouse never leaves the screen; " +
                                               "a pointer outside the window keeps the game's place and asks for no menu")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 18.12.2026 (the outside counts as the edge): while a spell book's list stands, a pointer right of or " +
                                               "below the window counts as the right column or the bottom row, where the screen shows its bright picture; " +
                                               "the original's mouse stops at the edge")]
        public static void OutsideWindow(GameState g, int buttons, ref int col, ref int row)
        {
            if (buttons != 0) return;
            int heldCol = col, heldRow = row;
            col = g.Input.PointerCol;
            row = g.Input.PointerRow;
            if (g.SpellBook.Rows[0] == null) return;    // no list stands (SpellBookScreen.Menu)
            if (heldCol == SpellBookScreen.EdgeCol) col = heldCol;
            if (heldRow == SpellBookScreen.EdgeRow) row = heldRow;
        }

        /// <summary>
        /// The mouse callback at screen row <paramref name="row"/> (0..399), column <paramref name="col"/> (0..319). With no
        /// button held the held zones end; a right click below the party panels' top waits for a second one (a double
        /// click); a click goes into the ring; the pointer follows (kept in a held zone) and the top row asks for the menu.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/mouse.c", "mouse_on_event")]
        [NotOriginal(NotOriginalKind.Placeholder, "the SWIFT 3D mouse's position and axes are not read; the pointer's show count is a flag " +
                                                  "(nested shows and the cursor-busy flag of cursor_hide/cursor_show are not modelled: the pointer always follows)")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation's hit that no click took along is dropped after the event")]
        public static void OnEvent(GameState g, int eventMask, int buttons, int row, int col)
        {
            var s = g.Input;
            if ((buttons & 3) == 0)
            {
                s.MovePanelActive = 0;
                s.ViewZoneActive = 0;
                MovePanel.ResetLimits(g);    // g_pointer_game_ops.held_click_ended
            }
            if (g.UiScreen == 0 && s.PointerMode == 1 && (eventMask & EventRightDown) != 0 && row > (g.Controls?.DeferBelowRow ?? DeferBelowRow))
            {
                int rest = eventMask & ~EventRightDown;
                if (!s.ClickDeferPending)
                {
                    s.ClickDeferPending = true;
                    eventMask = rest;
                    s.ClickDeferRow = row;
                    s.ClickDeferCol = col;
                    s.ClickDeferDeadline = g.Clock.Ticks + (uint)s.DoubleClickSpeed;
                }
                else if (g.Clock.Ticks < s.ClickDeferDeadline)
                {
                    ClickPush(g, s.ClickDeferRow, s.ClickDeferCol, ClickDouble);
                    s.ClickDeferPending = false;
                    eventMask = rest;
                }
            }
            if (s.PointerMode == 1 && (eventMask & (EventLeftDown | EventRightDown)) != 0) ClickPush(g, row, col, buttons);
            s.SightKind = 0;
            s.SightIndex = -1;
            if (s.PointerShown && s.PointerMode == 1)
            {
                if (s.PointerRow != row || s.PointerCol != col)
                {
                    s.CallbackButtons = buttons;
                    s.CallbackRow = row;
                    s.CallbackCol = col;
                    GetClamped(g, out s.PointerRow, out s.PointerCol, out s.PointerButtons);   // cursor_hide, cursor_show
                }
                s.CallbackButtons = buttons;
                if (s.PointerRow <= (g.Controls?.MenuEdgeRow ?? 0)) g.MenuRequest = 1;
            }
        }

        /// <summary>
        /// The pointer's position and buttons of the last event. While the movement panel or a view zone is held the
        /// position is kept inside it (returns true then); on another screen the held zones end.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/mouse.c", "mouse_get_clamped")]
        [NotOriginal(NotOriginalKind.Placeholder, "the original also puts the driver's pointer back (pf_mouse_set_pos); the host's pointer is not, the next event is clamped again")]
        public static bool GetClamped(GameState g, out int row, out int col, out int buttons)
        {
            var s = g.Input;
            bool clamped = false;
            if (g.UiScreen == 0)
            {
                if (s.MovePanelActive != 0)
                {
                    var panel = MovePanel.PanelBox(g);
                    if (s.CallbackRow < panel.Y) s.CallbackRow = panel.Y;
                    else if (s.CallbackRow >= panel.Y + panel.H) s.CallbackRow = panel.Y + panel.H - 1;
                    if (s.CallbackCol < panel.X) s.CallbackCol = panel.X;
                    else if (s.CallbackCol >= panel.X + panel.W) s.CallbackCol = panel.X + panel.W - 1;
                    clamped = true;
                }
                if (s.ViewZoneActive != 0)
                {
                    int x = s.CallbackRow, y = s.CallbackCol;
                    if (x < MovePanel.ViewRow0) x = MovePanel.ViewRow0;
                    else if (x >= MovePanel.ViewRowEnd) x = MovePanel.ViewRowEnd - 1;
                    if (y < MovePanel.ViewCol0) y = MovePanel.ViewCol0;
                    else if (y >= MovePanel.ViewColEnd) y = MovePanel.ViewColEnd - 1;
                    s.CallbackRow = x;
                    s.CallbackCol = y;
                    clamped = true;
                }
            }
            else
            {
                s.MovePanelActive = 0;
                s.ViewZoneActive = 0;
                MovePanel.ResetLimits(g);    // g_pointer_game_ops.held_click_ended
            }
            row = s.CallbackRow;
            col = s.CallbackCol;
            buttons = s.CallbackButtons;
            return clamped;
        }

        /// <summary>
        /// The buttons the driver reports now, kept as the pointer's buttons; returns the left and right bits. A button
        /// pressed in the one-tick wait right after a poll counts as pressed even when it was let go again, for every poll
        /// until the next wait begins (<see cref="WaitStarts"/>). Such a press already let go is read where it went down: the
        /// pointer stands at the press's place (<see cref="InputState.PressRow"/>, <see cref="InputState.PressCol"/>) for the
        /// caller that reads it after the poll, until the next pointer event moves it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/mouse.c", "mouse_poll_buttons")]
        [NotOriginal(NotOriginalKind.Addition, "the original's wait loops poll the buttons without pause (while (mouse_poll_buttons()), hud.c:139-141), " +
                                               "the simulation's once a tick; so a press let go within the tick between two polls is kept for the polls " +
                                               "after it and a quick click answers the wait. Only a press in a one-tick wait right after a poll counts: " +
                                               "a press before the wait began does not end it")]
        [NotOriginal(NotOriginalKind.Addition, "the session's fix, 20.12.2026, of the port's own deviation (found in the owner's check of the automap in the app): a press kept between two polls and already let go is " +
                                               "read at the place it went down, not where the pointer was moved before the poll, as the original's poll without pause " +
                                               "reads it right after the press (automap.c:693-694); a press still held is read where the pointer is")]
        public static int PollButtons(GameState g)
        {
            Keyboard.Drain(g);      // sys_poll_quit
            var s = g.Input;
            s.PointerButtons = s.Buttons;
            s.PolledSinceWait = true;
            if ((s.PressedBetweenPolls & ~s.Buttons & 3) != 0 && s.PointerShown && s.PointerMode == 1)
            {
                s.PointerRow = s.PressRow;      // the click's place, as the original reads it right after the press
                s.PointerCol = s.PressCol;
            }
            return (s.Buttons | s.PressedBetweenPolls) & 3;
        }

        /// <summary>
        /// A wait of <paramref name="ticks"/> begins (the runner's StartWait): it lies between two polls of a wait loop when
        /// it is one tick long and a poll ran since the last wait began; only then does a press of a button or a key in it
        /// count for the polls and peeks after it (<see cref="PollButtons"/>, <see cref="Keyboard.Peek"/>). For a key a peek
        /// is enough, for the loops that ask only the keyboard. The presses kept from before are dropped.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the press of a button or a key kept between two polls (PollButtons, Keyboard.Peek); the original polls without pause")]
        public static void WaitStarts(GameState g, int ticks)
        {
            var s = g.Input;
            s.BetweenPolls = s.PolledSinceWait && ticks == 1;
            s.KeepsKey = (s.PolledSinceWait || s.PeekedSinceWait) && ticks == 1;
            s.PolledSinceWait = s.PeekedSinceWait = false;
            s.PressedBetweenPolls = 0;
            s.KeyBetweenPolls = 0;
            s.EscapeInWait = false;
        }

        /// <summary>The captured mouse's motion since the last read, rows and columns; the counters start again.</summary>
        [PortedFrom("revenloft-re", "src/engine/input/mousesvc.c", "eng_mouse_get_motion")]
        public static void GetMotion(GameState g, out int rows, out int cols)
        {
            rows = (short)g.Input.MotionRow;
            cols = (short)g.Input.MotionCol;
            g.Input.MotionRow = 0;
            g.Input.MotionCol = 0;
        }

        /// <summary>Queues a click (x row, y column, flags) while the 3D view, the inventory or the automap is on screen; dropped when the ring is full.</summary>
        [PortedFrom("revenloft-re", "src/engine/input/clickq.c", "ui_click_push")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation's hit under the press goes into the queued click and is cleared, so a later click never takes it; " +
                                               "the original finds its sprite when it handles the click")]
        public static void ClickPush(GameState g, int x, int y, int flags)
        {
            var s = g.Input;
            int kind = s.SightKind, index = s.SightIndex;
            s.SightKind = 0;
            s.SightIndex = -1;
            if (g.UiScreen != ScreenView && g.UiScreen != ScreenInventory && g.UiScreen != ScreenAutomap) return;
            int next = (s.ClickHead + 1) % InputState.ClickRingSize;
            if (next == s.ClickTail) return;
            s.ClickRing[s.ClickHead] = new ClickEvent(x, y, flags, kind, index);
            s.ClickHead = next;
        }

        // g_ui_screen values (include/codes.h UI_SCREEN_*).
        public const int ScreenView = 0, ScreenInventory = 1, ScreenAutomap = 4;

        /// <summary>
        /// Switches between the pointer and the captured mouse (Space, or a request). Back to the pointer, it stands where it
        /// was when the mouse was captured; capturing keeps that place. The motion counters start again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/mouse.c", "mouse_toggle_capture")]
        [NotOriginal(NotOriginalKind.Placeholder, "the driver's pointer is not put back (pf_mouse_set_pos): the host's pointer stays where it is and its next event " +
                                                  "moves the game's pointer there; while the mouse is captured the presentation locks and hides its pointer (SimulationHost.Captured)")]
        public static void ToggleCapture(GameState g)
        {
            var s = g.Input;
            s.PointerMode ^= 1;
            if (s.PointerMode == 1)
            {
                s.PointerRow = s.SavedRow;
                s.PointerCol = s.SavedCol;
            }
            else
            {
                s.SavedRow = s.PointerRow;
                s.SavedCol = s.PointerCol;
            }
            GetMotion(g, out _, out _);
        }

        /// <summary>
        /// Takes mouse look's turn over in whole degrees: the facing grows by the whole degrees of the pending hundredths,
        /// the rest waits for the next frame.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "mouse look turns the picture at once; the rules take the facing over in the next frame in whole degrees")]
        public static void TakeTurn(GameState g)
        {
            int degrees = g.Input.TurnHundredths / 100;
            if (degrees == 0) return;
            g.Input.TurnHundredths -= degrees * 100;
            g.Facing = ((g.Facing + degrees) % 360 + 360) % 360;
        }
    }
}
