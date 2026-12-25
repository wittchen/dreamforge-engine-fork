// SPDX-License-Identifier: GPL-3.0-only
// The original's keyboard: the handler that runs on every key byte (kbd_on_key), the list of held cursor-pad keys,
// the current key, the shift bits, the Space latch, the queue of the handler's requests and the readers the game
// calls (peek, wait, is-down, shift state). revenloft-re src/engine/input/keyread.c, hwevent.c, queue.c, keyev.c,
// events.c, keystate_data.c; include/keys.h. The original's quit check in the readers (pf_host_poll) is not here:
// the quit prompt is not ported.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class Keyboard
    {
        // Scan codes and shift bits (include/keys.h).
        public const int ScanEsc = 1, ScanQ = 0x10, ScanP = 0x19, ScanCtrl = 0x1d, ScanLeftShift = 0x2a, ScanRightShift = 0x36,
                         ScanAlt = 0x38, ScanSpace = 0x39, ScanF9 = 0x43, ScanHome = 0x47, ScanUp = 0x48, ScanPageUp = 0x49,
                         ScanLeft = 0x4b, ScanRight = 0x4d, ScanEnd = 0x4f, ScanDown = 0x50, ScanPageDown = 0x51,
                         KeypadFirst = 0x47, KeypadLast = 0x51;
        public const int ShiftLeft = 1, ShiftRight = 2, ShiftAlt = 4, ShiftCtrl = 8;
        /// <summary>The quit bit of <see cref="InputState.SystemFlags"/> (SYS_FLAG_QUIT).</summary>
        public const int SystemQuit = 1;

        // The bits of the request queue (queue.c Q_*); the Space latch and the pause request are dropped for typed text (TextEntry.Typed).
        const int QueueQuit = 1;
        internal const int QueueSpace = 2, QueueKey = 4;

        /// <summary>
        /// Key code per scan code (g_kbd_code_table, CODE.2): ASCII for letters (upper case), digits and punctuation,
        /// 0x100 + scan code for function and cursor-pad keys, 0 for keys without a code.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/keystate_data.c", "g_kbd_code_table")]
        public static readonly int[] CodeTable =
        {
            0, 0x1b, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x30, 0x2d, 0x3d, 8, 9,
            0x51, 0x57, 0x45, 0x52, 0x54, 0x59, 0x55, 0x49, 0x4f, 0x50, 0x5b, 0x5d, 0xd, 0x11d, 0x41, 0x53,
            0x44, 0x46, 0x47, 0x48, 0x4a, 0x4b, 0x4c, 0x3b, 0x27, 0x60, 0x12a, 0x5c, 0x5a, 0x58, 0x43, 0x56,
            0x42, 0x4e, 0x4d, 0x2c, 0x2e, 0x2f, 0x136, 0x2a, 0x138, 0x20, 0x13a, 0x13b, 0x13c, 0x13d, 0x13e, 0x13f,
            0x140, 0x141, 0x142, 0x143, 0x144, 0x145, 0x146, 0x147, 0x148, 0x149, 0x14a, 0x14b, 0x14c, 0x14d, 0x14e, 0x14f,
            0x150, 0x151, 0x152, 0x153, 0, 0x154, 0, 0x157, 0x158,
        };

        /// <summary>The code of scan code <paramref name="key"/>; a key behind the table (above 0x58) has none.</summary>
        [OriginalBug("B1064", "presses 0x59 to 0x80 read behind the 89 entries of the code table", "they have code 0", "src/engine/input/keyread.c:144")]
        static int Code(int key) => (key & UmlautKey) != 0 ? key & 0xff : key >= 0 && key < CodeTable.Length ? CodeTable[key] : 0;

        // A current key with this bit is a German letter, its code in the low byte.
        const int UmlautKey = 0x200;

        /// <summary>A German letter's key goes down (<see cref="TextEntry.Typed"/>): it becomes the current key.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the German program has a code table of the German keyboard, where these letters stand on the keys of - [ ; and '; the typed " +
                                               "character comes by the player's keyboard layout here, so the letters have keys of their own beside the one table")]
        public static void OnUmlaut(GameState g, int code) => g.Input.Key = UmlautKey | code;

        /// <summary>
        /// Removes <paramref name="key"/> from the held keys (closing the gap); the newest remaining held key, or none,
        /// becomes the current key and the last move key.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_held_remove")]
        public static void HeldRemove(GameState g, int key)
        {
            var s = g.Input;
            for (int k = 0; k < s.HeldCount; k++)
            {
                if (s.Held[k] != key) continue;
                System.Array.Copy(s.Held, k + 1, s.Held, k, s.HeldCount - k - 1);
                s.HeldCount--;
                break;
            }
            s.Key = s.HeldCount == 0 ? 0 : s.Held[s.HeldCount - 1];   // B098: the newest remaining held key
            s.LastMoveKey = s.Key;
        }

        /// <summary>
        /// Adds <paramref name="key"/> as the newest held key (moving it to the end if it is held already); it becomes the
        /// current key and the last move key.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_held_add")]
        [OriginalBug("B163", "a 13th held key was stored behind the list of 12", "a key that finds the list full is not added",
                     "src/engine/input/keyread.c:57")]
        public static void HeldAdd(GameState g, int key)
        {
            var s = g.Input;
            for (int k = 0; k < s.HeldCount; k++)
            {
                if (s.Held[k] != key) continue;
                HeldRemove(g, key);
                break;
            }
            if (s.HeldCount < InputState.HeldMax) s.Held[s.HeldCount++] = (byte)key;
            s.Key = key;
            s.LastMoveKey = key;
        }

        /// <summary>Whether <paramref name="key"/> is held; then the handler's requests are applied.</summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_is_down")]
        public static bool IsDown(GameState g, int key)
        {
            bool down = false;
            for (int i = 0; i < g.Input.HeldCount; i++)
                if (g.Input.Held[i] == key) { down = true; break; }
            Drain(g);
            return down;
        }

        /// <summary>The shift bits of <paramref name="mask"/> that are set; then the handler's requests are applied.</summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_shift_state")]
        public static int ShiftState(GameState g, int mask)
        {
            int bits = g.Input.Shift & mask;
            Drain(g);
            return bits;
        }

        /// <summary>The Space latch, cleared (the handler's requests applied first).</summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_take_space")]
        public static int TakeSpace(GameState g)
        {
            Drain(g);
            int flag = g.Input.SpaceFlag;
            g.Input.SpaceFlag = 0;
            return flag;
        }

        /// <summary>Whether a key is pending; then the handler's requests are applied.</summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_pending")]
        public static bool Pending(GameState g)
        {
            bool pending = g.Input.Key != 0;
            Drain(g);
            return pending;
        }

        /// <summary>
        /// The code of the current key, which stays (0: none), or else of the key pressed in the one-tick wait right after
        /// a poll or a peek (<see cref="Mouse.WaitStarts"/>); then the handler's requests are applied.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_peek")]
        [NotOriginal(NotOriginalKind.Addition, "the original's wait loops peek at the key without pause (ui_show_picture, the documents), the " +
                                               "simulation's once a tick; so a key pressed in the one-tick wait right after a poll or a peek and let go within it " +
                                               "counts for the peeks after it until the next wait (Mouse.WaitStarts), as a quick click does. " +
                                               "A key pressed before the wait began does not count")]
        public static int Peek(GameState g)
        {
            int code = Code(g.Input.Key != 0 ? g.Input.Key : g.Input.KeyBetweenPolls);
            g.Input.PeekedSinceWait = true;
            Drain(g);
            return code;
        }

        /// <summary>
        /// Takes the current key and returns its code, so no peek after it sees that key again; then the handler's requests are applied. The original waits for a
        /// key here; the caller asks <see cref="Pending"/> first (the runner's wait does).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_wait")]
        public static int Take(GameState g)
        {
            int code = Code(g.Input.Key);
            g.Input.Key = 0;
            g.Input.KeyBetweenPolls = 0;
            Drain(g);
            return code;
        }

        /// <summary>Whether Escape was pressed in the wait that has just ended; it counts once.</summary>
        [NotOriginal(NotOriginalKind.Addition, "Escape opens the menu and leads back from the screens; in CODE.2's game it does neither")]
        public static bool TakeEscape(GameState g)
        {
            bool pressed = g.Input.EscapeInWait;
            g.Input.EscapeInWait = false;
            return pressed;
        }

        /// <summary>
        /// Escape as the way back out of a screen, for its loop to ask right after each wait, beside the right button or the
        /// click that leaves it. Never in <see cref="PlayStyle.Original"/>.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: Escape leads back from every screen of the original; there only the mouse does")]
        public static bool Back(GameState g) => g.Style != PlayStyle.Original && TakeEscape(g);

        /// <summary>The key that ended a wait does nothing after it: Escape leaves no screen, Space does not capture the mouse, P does not pause, an arrow does not move the party.</summary>
        [NotOriginal(NotOriginalKind.Addition, "a German line goes on with any key; in the original only a click ends a line")]
        public static void Answered(GameState g)
        {
            Take(g);
            TakeEscape(g);
            TakeSpace(g);
            g.PauseRequested = 0;
            g.Motion.IntentA = -1;
        }

        /// <summary>Forgets the held keys and the last move key; then the handler's requests are applied.</summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_clear_held")]
        public static void ClearHeld(GameState g)
        {
            g.Input.HeldCount = 0;
            g.Input.LastMoveKey = 0;
            Drain(g);
        }

        /// <summary>The last move key becomes the current key again and the Space latch is cleared (the requests applied between).</summary>
        [PortedFrom("revenloft-re", "src/engine/input/keyread.c", "pf_key_restore_last")]
        public static void RestoreLast(GameState g)
        {
            g.Input.Key = g.Input.LastMoveKey;
            Drain(g);
            g.Input.SpaceFlag = 0;
        }

        /// <summary>
        /// The next key event: its code, 0 when no key is pending. A peek leaves the key, a wait takes it (and is only
        /// asked when a key is pending, see <see cref="Take"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/events.c", "eng_next_event")]
        [PortedFrom("revenloft-re", "src/engine/input/keyev.c", "pf_input_poll")]
        public static int NextEvent(GameState g, bool wait) => wait ? Take(g) : Peek(g);

        /// <summary>
        /// One byte from the keyboard. A release (bit 7 set; 0x80 itself counts as a press) clears a shift bit, removes a
        /// cursor-pad key from the held keys, or makes the last move key current again; a press sets a shift bit or becomes
        /// the current key (a cursor-pad key is also held, requests its movement intent and becomes the last move key).
        /// Then the hot keys: Alt+Q requests quitting and drops the key, F9 is dropped, Space requests the Space latch,
        /// P requests the pause; Escape is kept for the character creation (<see cref="InputState.EscapePressed"/>, CODE.1's hot key)
        /// and for whoever waits (<see cref="TakeEscape"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/hwevent.c", "kbd_on_key")]
        public static void OnKey(GameState g, int scan)
        {
            var s = g.Input;
            bool keySet = false;
            if (scan > 0x80)
            {
                scan &= 0x7f;
                if (scan == ScanLeftShift) s.Shift &= ~ShiftLeft;
                else if (scan == ScanRightShift) s.Shift &= ~ShiftRight;
                else if (scan == ScanAlt) s.Shift &= ~ShiftAlt;
                else if (scan == ScanCtrl) s.Shift &= ~ShiftCtrl;
                else if (scan >= KeypadFirst && scan <= KeypadLast) HeldRemove(g, scan);
                else s.Key = s.LastMoveKey;
            }
            else
            {
                if (scan == ScanLeftShift) s.Shift |= ShiftLeft;
                else if (scan == ScanRightShift) s.Shift |= ShiftRight;
                else if (scan == ScanAlt) s.Shift |= ShiftAlt;
                else if (scan == ScanCtrl) s.Shift |= ShiftCtrl;
                else
                {
                    if (scan >= KeypadFirst && scan <= KeypadLast)
                    {
                        HeldAdd(g, scan);
                        PostMove(g, scan);
                        s.LastMoveKey = scan;
                    }
                    s.Key = scan;
                    keySet = true;
                }
                // stage "title, menus and character creation", area 4: CODE.1's hot key, Escape kept at the press for the creation
                if (scan == ScanEsc) s.EscapePressed = s.EscapeInWait = true;           // kbd_hot_key: input_post_esc
            }
            if (s.Key == ScanQ && (s.Shift & ShiftAlt) != 0)
            {
                s.QueueFlags |= QueueQuit;      // input_post_quit
                s.Key = 0;
            }
            else if (s.Key == ScanF9) s.Key = 0;
            else if (s.Key == ScanSpace) s.QueueFlags |= QueueSpace;    // input_post_space
            else if (s.Key == ScanP) s.QueueFlags |= QueueKey;          // kbd_hot_key: input_post_pause
            if (keySet && s.Key != 0) s.KeyPresses++;
            if (keySet && s.KeepsKey && s.Key != 0) s.KeyBetweenPolls = s.Key;     // for the peeks after it (Peek)
        }

        /// <summary>
        /// A cursor-pad key went into the held keys: request its movement intent, the kind of move (3 Up, 0 Down, 2 Left
        /// and Right, 1 Home and PgUp) and its sense (-1, 1). Other keys request nothing; a later request replaces an earlier one.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/queue.c", "input_post_move")]
        public static void PostMove(GameState g, int key)
        {
            switch (key)
            {
                case ScanUp: g.Input.QueueMove = 1 + 3 * 2; break;
                case ScanHome: g.Input.QueueMove = 1 + 1 * 2; break;
                case ScanPageUp: g.Input.QueueMove = 1 + 1 * 2 + 1; break;
                case ScanLeft: g.Input.QueueMove = 1 + 2 * 2; break;
                case ScanRight: g.Input.QueueMove = 1 + 2 * 2 + 1; break;
                case ScanDown: g.Input.QueueMove = 1 + 0 * 2 + 1; break;
            }
        }

        /// <summary>Applies the handler's pending requests: quit bit, pause request, movement intent, Space latch.</summary>
        [PortedFrom("revenloft-re", "src/engine/input/queue.c", "input_drain")]
        public static void Drain(GameState g)
        {
            var s = g.Input;
            int f = s.QueueFlags, m = s.QueueMove;
            s.QueueFlags = 0;
            s.QueueMove = 0;
            if ((f & QueueQuit) != 0) s.SystemFlags |= SystemQuit;
            if ((f & QueueKey) != 0) g.PauseRequested = 1;
            if (m != 0)
            {
                g.Motion.IntentA = (m - 1) >> 1;
                g.Motion.IntentB = ((m - 1) & 1) != 0 ? 1 : -1;
            }
            if ((f & QueueSpace) != 0) s.SpaceFlag = 1;
        }
    }
}
