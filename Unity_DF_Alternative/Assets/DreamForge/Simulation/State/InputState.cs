// SPDX-License-Identifier: GPL-3.0-only
// The input part of the game state: the keyboard (held keys, current key, shift bits, Space latch, the handler's
// request queue), the mouse (pointer, buttons, motion counters, held movement zones, the deferred right click) and the
// click ring. revenloft-re src/engine/input/keyread.c, hwevent.c, queue.c, mouse.c, clickq.c, src/engine/core/clock.c.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>A click in the ring: screen row, column (the original's x, y) and the button bits or 8 for a double click.</summary>
    public struct ClickEvent
    {
        public int X, Y, Flags;
        /// <summary>The presentation's hit that came with this click (kind as <see cref="InputState.SightKind"/>, 0 none) and its index.</summary>
        public int SightKind, SightIndex;
        public ClickEvent(int x, int y, int flags, int sightKind = 0, int sightIndex = -1)
        {
            X = x; Y = y; Flags = flags; SightKind = sightKind; SightIndex = sightIndex;
        }
    }

    /// <summary>What a question of the game waits for from the pointer (<see cref="InputState.Asked"/>).</summary>
    public enum PointerQuestion
    {
        None,
        /// <summary>A place on the screen: a button of a question, a member's portrait. Mouse look frees the pointer for it.</summary>
        Place,
        /// <summary>A hostile figure in the view, at any distance: mouse look's pointer can be on it.</summary>
        Figure,
    }

    public sealed class InputState
    {
        /// <summary>Room in the list of held keys (g_kbd_held_keys).</summary>
        public const int HeldMax = 12;
        /// <summary>Entries of the click ring (CLICK_RING_SIZE); it holds one less.</summary>
        public const int ClickRingSize = 20;

        // keyboard
        /// <summary>The held cursor-pad keys, oldest first (scan codes), and how many.</summary>
        public readonly byte[] Held = new byte[HeldMax];
        public int HeldCount;
        /// <summary>The current key: a key that is down or the last one pressed and not yet taken, 0 for none (g_kbd_key).</summary>
        public int Key;
        /// <summary>The last cursor-pad key (g_kbd_last_move_key).</summary>
        public int LastMoveKey;
        /// <summary>Shift bits: 1 left shift, 2 right shift, 4 alt, 8 ctrl (g_kbd_shift).</summary>
        public int Shift;
        /// <summary>The Space latch, read and cleared by pf_key_take_space (g_kbd_space_flag).</summary>
        public int SpaceFlag;
        /// <summary>The handler's pending requests (queue.c q_flags) and movement intent (q_move: 0 none, else 1 + kind * 2 + (sense > 0)).</summary>
        public int QueueFlags, QueueMove;
        /// <summary>System flags: 1 quit requested (g_sys_flags).</summary>
        public int SystemFlags;
        /// <summary>
        /// Text entry is on: a line editor of the game waits for typed keys (TextEntry.Begin, End). The presentation then
        /// sends each typed character as its key code (InputEvent.Key) and neither the game's key table nor the engine's keys.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's keyboard reads every key at all times; the presentation needs to know when keys are text")]
        public bool TextEntry;
        // stage "title, menus and character creation", area 4
        /// <summary>
        /// Escape was pressed since the creation last asked (CODE.1's Esc bit, set by its keyboard's hot key at the press
        /// and kept until a poll finds it, even when the key is let go before): only the creation reads and clears it
        /// (CreationScreen.PollEscape), CODE.2's game never does.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/queue.c", "input_post_esc")]
        [NotOriginal(NotOriginalKind.Addition, "CODE.1's Esc bit beside CODE.2's keyboard: the creation runs in the game's program, whose keyboard handler is CODE.2's and posts no Esc")]
        public bool EscapePressed;
        /// <summary>
        /// Escape was pressed in the wait that has just ended (<see cref="Keyboard.TakeEscape"/>): a new wait forgets it
        /// (<see cref="Mouse.WaitStarts"/>), so an Escape that did something else, or nothing, never opens or leaves anything later.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "Escape opens the menu and leads back from the screens; in CODE.2's game it does neither")]
        public bool EscapeInWait;
        /// <summary>The presses of a key and of a mouse button so far, for a wait that ends with the next one (<see cref="DialogueScreen"/>): one held since before does not count, one let go at once does.</summary>
        [NotOriginal(NotOriginalKind.Addition, "a German line stands until a click or a key")]
        public int KeyPresses, ButtonPresses;

        // mouse
        /// <summary>1: the pointer is shown and clicks; 0: the mouse is captured for looking (g_mouse_pointer_mode).</summary>
        public int PointerMode = 1;
        /// <summary>A request to switch the pointer mode at the end of the frame (g_mouse_toggle_request).</summary>
        public int MouseToggleRequest;
        /// <summary>Where the pointer was when the mouse was captured: row, column (g_mouse_saved_row, g_mouse_saved_col).</summary>
        public int SavedRow, SavedCol;
        /// <summary>The buttons the mouse driver reports now (pf_mouse_read_status).</summary>
        public int Buttons;
        /// <summary>
        /// Where the game puts the pointer when it starts: the middle of the screen, row 0xc8 and column 0xa0
        /// (pf_mouse_set_pos(0xc8, 0xa0), read back as the last event's and the pointer's position). Not at row 0: a
        /// host pointer outside the window keeps this place (Mouse.OutsideWindow) and must not ask for the menu.
        /// </summary>
        public const int StartRow = 0xc8, StartCol = 0xa0;
        /// <summary>The position and buttons of the last mouse event (g_mouse_cb_row, _col, _buttons).</summary>
        [PortedFrom("revenloft-re", "src/engine/input/mouse.c", "mouse_init_cursor")]
        public int CallbackRow = StartRow, CallbackCol = StartCol, CallbackButtons;
        /// <summary>The pointer's position (screen row 0..399, column 0..319) and buttons as the game reads them (pnt->mouse.x, .y, .buttons).</summary>
        [PortedFrom("revenloft-re", "src/engine/input/mouse.c", "mouse_init_cursor")]
        public int PointerRow = StartRow, PointerCol = StartCol, PointerButtons;
        /// <summary>The pointer is drawn (pnt->mouse.on): the mouse event updates the pointer only then.</summary>
        public bool PointerShown = true;
        /// <summary>The motion counters of the captured mouse since they were last read (eng_mouse_get_motion): rows, columns.</summary>
        public int MotionRow, MotionCol;
        /// <summary>Where the host's pointer was at its last event (the driver's position), to tell a move from a button change.</summary>
        public int DriverRow = -1, DriverCol = -1;
        /// <summary>A held click on the movement panel; a held click on the view's border (1, or 3 + the zone) (g_move_panel_active, g_view_zone_active).</summary>
        public int MovePanelActive, ViewZoneActive;
        /// <summary>A right click near the bottom waiting for a second one (g_click_defer_*).</summary>
        public bool ClickDeferPending;
        public uint ClickDeferDeadline;
        public int ClickDeferRow, ClickDeferCol;
        /// <summary>Ticks within which a second right click makes a double click (g_opt_double_click_speed).</summary>
        public int DoubleClickSpeed = 9;
        /// <summary>
        /// The buttons pressed in the one-tick wait between two polls of a wait loop, for the polls after it until the next
        /// wait (<see cref="Mouse.PollButtons"/>); whether the wait now running is such a wait; whether a poll ran since
        /// the last wait began.
        /// </summary>
        public int PressedBetweenPolls;
        public bool BetweenPolls, PolledSinceWait;
        /// <summary>The key pressed in such a wait, for the peeks after it until the next wait (<see cref="Keyboard.Peek"/>).</summary>
        public int KeyBetweenPolls;
        /// <summary>Whether a peek at the key ran since the last wait began; whether the wait now running lies between two polls or peeks, so that a key pressed in it is kept.</summary>
        public bool PeekedSinceWait, KeepsKey;
        /// <summary>Where the last button went down (the host's pointer event), for a loop that polls once a tick: the conversation's answer menu.</summary>
        public int PressRow, PressCol;

        // clicks
        /// <summary>The click ring (g_click_queue): clicks go in at <see cref="ClickHead"/> and are taken at <see cref="ClickTail"/>.</summary>
        public readonly ClickEvent[] ClickRing = new ClickEvent[ClickRingSize];
        public int ClickHead, ClickTail;

        // from the presentation
        /// <summary>The presentation's hit under the press just sent: kind (1 figure, 2 fixture, 3 floor item, 0 none) and index; the next click takes it along.</summary>
        public int SightKind, SightIndex = -1;
        /// <summary>Mouse look's turn not taken over yet, in hundredths of a degree (the facing grows).</summary>
        public int TurnHundredths;
        /// <summary>
        /// Mouse look is on: in the 3D view the left button takes and uses and the right one puts down or throws, in every
        /// game (<see cref="WorldClicks.Click"/>); without it the game's own buttons.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "mouse look; the original has one set of buttons in each game")]
        public bool MouseLook;
        /// <summary>Mouse look's button is held and the mouse looks around: a click meanwhile never walks the party.</summary>
        [NotOriginal(NotOriginalKind.Addition, "mouse look; the original's pointer is always free")]
        public bool Looking;
        /// <summary>The question the game waits with, for mouse look (MouseControls); set and cleared by the question itself.</summary>
        [NotOriginal(NotOriginalKind.Addition, "mouse look; the original's pointer is always free")]
        public PointerQuestion Asked;
    }
}
