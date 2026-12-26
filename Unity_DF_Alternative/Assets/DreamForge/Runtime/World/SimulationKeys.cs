// SPDX-License-Identifier: GPL-3.0-only
// The presentation's half of the input that goes to the simulation and needs no Unity (docs/architecture.md, "Control
// flow"): which Unity key goes in as which of the original's scan codes (the player's, KeyBindings, and the fixed ones),
// the keys and characters that go in as codes while text entry is on, the point a key's click on a portrait goes to,
// mouse look's turn as the hundredths of a degree the rules take over, and a frame's keys, typed keys and pointer as raw
// events. dotnet/DreamForge.Tests checks them.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Settings;
using DreamForge.Simulation;

namespace DreamForge.World
{
    public static class SimulationKeys
    {
        /// <summary>
        /// Unity Input System key names and the scan code each goes in as, while the key is held (the original's keyboard
        /// byte; arrows and keypad share theirs, revenloft-re src/engine/input/keystate_data.c, src/app/code2/main.c), of
        /// the keys the player can't change: the keypad's, Esc and both Shifts. Keypad 7 and 9 turn, as in the original.
        /// </summary>
        public static readonly (string Key, int Scan)[] Fixed =
        {
            ("Numpad7", 0x47), ("Numpad8", 0x48), ("Numpad9", 0x49), ("Numpad4", 0x4B), ("Numpad5", 0x4C), ("Numpad6", 0x4D),
            ("Numpad1", 0x4F), ("Numpad2", 0x50), ("Numpad3", 0x51),
            ("Escape", 0x01), ("LeftShift", 0x2A), ("RightShift", 0x36),
            // ==== Stage "title, menus and character creation", area 4: the keypad's + and - (begin) ====
            // the character creation's review screen and attribute editor raise and lower with them (codes 0x14E, 0x14A)
            ("NumpadPlus", 0x4E), ("NumpadMinus", 0x4A),
            // ==== Stage "title, menus and character creation", area 4: the keypad's + and - (end) ====
        };

        /// <summary>
        /// Every key that goes to the simulation, with its scan code: two places for each action the game takes
        /// (<see cref="KeyBindings"/>; a null key for an empty one), then <see cref="Fixed"/>. The codes and their order
        /// are the same whatever the player has chosen. The engine's own keys (scan code 0) never go in, nor the developer's
        /// in the editor, Tab, L, - and = (SystemKeys.DeveloperKeyboard).
        /// </summary>
        public static (string Key, int Scan)[] Table(KeyBindings bindings)
        {
            var table = new List<(string, int)>();
            for (var what = (GameKey)0; (int)what < KeyBindings.Count; what++)
                for (int slot = 0; KeyBindings.Scan(what) != 0 && slot < KeyBindings.Slots; slot++) table.Add((bindings.Key(what, slot), KeyBindings.Scan(what)));
            table.AddRange(Fixed);
            return table.ToArray();
        }

        /// <summary>
        /// The game has text entry on (InputState.TextEntry, set by SimulationHost each frame): the engine's keys
        /// do nothing, so that letters, digits and Esc go to the game as text.
        /// </summary>
        public static bool TextEntry;

        /// <summary>The menu waits for the key to give an action, or for that key to be let go (set by MenuOverlayView): no key does anything else, neither in the game nor in the engine.</summary>
        public static bool Choosing;

        /// <summary>
        /// The keys that go in as their codes while text entry is on (InputState.TextEntry), when pressed: Backspace,
        /// Enter (both), Esc and Tab, the codes of the original's keys 0x0e, 0x1c, 0x01 and 0x0f. The typed characters
        /// come from the keyboard's text (<see cref="TypedCode"/>).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the cursor keys, the keypad's and the function keys do not go in while text entry is on; the original gives them codes " +
                                               "from 0x13b up, which the line editors' filters refuse, but the save's name is cleared by such a first key")]
        public static readonly (string Key, int Code)[] TextKeys =
        {
            ("Backspace", 8), ("Enter", 0x0d), ("NumpadEnter", 0x0d), ("Escape", 0x1b), ("Tab", 9),
        };

        /// <summary>
        /// The key code a typed character goes in as while text entry is on: a small letter as its capital (the original's
        /// keys give capitals only), a capital, digit, space or punctuation mark when one of the original's keys gives it
        /// (Keyboard.CodeTable), a German letter as its code of code page 437 (ä, ö, ü as their capitals; only a German game
        /// takes them, TextEntry.Typed), else 0 (not sent: ?, ! and the like, and control characters).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the character comes by the player's keyboard layout, not by the key's place: on a German keyboard Z gives Z, " +
                                               "where the original's scan code would give Y; Shift gives no other character (Shift and 1 give 1 in the original, ! here is not sent)")]
        public static int TypedCode(char c)
        {
            switch (c)
            {
                case 'ä': case 'Ä': return 0x8e;
                case 'ö': case 'Ö': return 0x99;
                case 'ü': case 'Ü': return 0x9a;
                case 'ß': return 0xe1;
            }
            if (c >= 'a' && c <= 'z') c = (char)(c - 'a' + 'A');
            if (c < ' ' || c > '~') return 0;
            return Array.IndexOf(Keyboard.CodeTable, (int)c) > 0 ? c : 0;
        }

        /// <summary>
        /// The play screen point (column, row) a click on member <paramref name="member"/>'s portrait goes to: the middle
        /// of its click area; (-1, -1) when the controls have none.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the engine's keys C and 1 to 4 click a portrait; the original opens the inventory only by the click")]
        public static (int Col, int Row) PortraitPoint(PlayScreenControls controls, int member)
        {
            if (controls != null)
                foreach (var a in controls.Areas)
                    if (a.Action == ScreenAction.Portrait && a.Member == member)
                        return (a.Box.X + a.Box.W / 2, a.Box.Y + a.Box.H / 2);
            return (-1, -1);
        }

        /// <summary>
        /// The camera's yaw for the party's <paramref name="facing"/> plus mouse look's turn the rules have not taken over
        /// yet (<paramref name="pendingHundredths"/>, GameState.Input.TurnHundredths): so the picture follows the mouse at
        /// once, and the rules' whole degrees replace it without a jump.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "mouse look turns the picture at once; the rules take the facing over in the next frame")]
        public static float CameraYaw(int facing, int pendingHundredths, bool clockwise)
        {
            double angle = facing + pendingHundredths / 100.0;
            double yaw = clockwise ? angle : 360 - angle;
            return (float)(((yaw % 360) + 360) % 360);
        }
    }

    /// <summary>
    /// One Unity frame's keys and pointer as the simulation's raw events (SimulationInput): what went down, up or moved
    /// since the frame before, and what was pressed and let go within the frame. Unity only reports the state at the end
    /// of a frame (30 a second in the editor), while the original's interrupt handlers see every press; a press let go
    /// within the frame (a tap on the trackpad, a quick key) goes in as a press and its release, so the simulation keeps it
    /// as it keeps a quick click (Simulation.Mouse.WaitStarts), a held key or button let go and pressed again within
    /// the frame (the second click of a quick double click) as its release and a press, and one let go, pressed and let
    /// go again as its release, a press and its release.
    /// </summary>
    public static class SimulationFrameInput
    {
        /// <summary>
        /// The keys' events: up for each scan in <paramref name="down"/> no longer in <paramref name="held"/>, then down for
        /// each scan newly in <paramref name="held"/> that is not <paramref name="swallowed"/>, followed by up and down again
        /// when it is in <paramref name="repressed"/> (let go and pressed again within the frame; a held scan only goes up
        /// and down again), then down and up again for each scan in <paramref name="tapped"/> (pressed and let go within the
        /// frame) that is neither held, down nor swallowed; in the order of <paramref name="scans"/> (the key table), each
        /// scan once. Updates <paramref name="down"/>; a swallowed scan counts again once it is let go. With
        /// <paramref name="command"/> (macOS's command key held, SystemKeys.CommandHeld) the scans held or tapped that are
        /// not down for the game are swallowed first, and a held one pressed again stays held: Cmd and a key is the
        /// system's (Cmd+Q quits, it does not quick save), and the key stays out until let go, also when Cmd is let go first.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the session's fix, 20.12.2026 (found in the owner's check of the player build: Cmd+Q quick-saved): a key pressed " +
                                               "while macOS's command key is held never goes to the game; the original knows no command key")]
        public static void Keys(List<InputEvent> events, int[] scans, HashSet<int> down, HashSet<int> swallowed, HashSet<int> held, HashSet<int> tapped,
                                HashSet<int> repressed = null, bool command = false)
        {
            if (command)
            {
                foreach (int sc in held)
                    if (!down.Contains(sc)) swallowed.Add(sc);
                swallowed.UnionWith(tapped);   // pressed and let go within the frame: never sent, and counts again at once
                repressed?.Clear();
            }
            tapped.ExceptWith(swallowed);   // a quick key that closed the menu or the view from above stays with them
            tapped.ExceptWith(held);        // another key with the same scan code is held: that one counts
            swallowed.RemoveWhere(sc => !held.Contains(sc));
            for (int i = 0; i < scans.Length; i++)
                if (down.Contains(scans[i]) && !held.Contains(scans[i])) { events.Add(InputEvent.KeyUp(scans[i])); down.Remove(scans[i]); }
            for (int i = 0; i < scans.Length; i++)
            {
                if (!held.Contains(scans[i]) || swallowed.Contains(scans[i])) continue;
                bool again = repressed != null && repressed.Remove(scans[i]);
                if (down.Add(scans[i])) events.Add(InputEvent.KeyDown(scans[i]));
                if (again)
                {
                    events.Add(InputEvent.KeyUp(scans[i]));
                    events.Add(InputEvent.KeyDown(scans[i]));
                }
            }
            for (int i = 0; i < scans.Length; i++)
                if (tapped.Remove(scans[i]) && !down.Contains(scans[i]))
                {
                    events.Add(InputEvent.KeyDown(scans[i]));
                    events.Add(InputEvent.KeyUp(scans[i]));
                }
        }

        /// <summary>
        /// Text entry ends, or nothing was pumped for a while: the keys of the table that are pressed now
        /// (<paramref name="pressed"/>) and not down for the game go into <paramref name="swallowed"/>, so they go in
        /// neither down nor up until let go (the Esc that ended a note does not reach the screen behind it), and the
        /// characters still waiting in <paramref name="typed"/> are dropped.
        /// </summary>
        public static void Swallow(HashSet<int> swallowed, HashSet<int> down, IEnumerable<int> pressed, Queue<int> typed)
        {
            typed.Clear();
            foreach (int sc in pressed)
                if (!down.Contains(sc)) swallowed.Add(sc);
        }

        /// <summary>
        /// While text entry is on: the next typed key of <paramref name="typed"/> (codes in the order typed) as
        /// InputEvent.Key, one a frame and only when the game has no key left unread (<paramref name="keyPending"/>,
        /// InputState.Key), since the original's keyboard holds one current key and a second one would replace it while
        /// the game draws.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "typed keys wait in the presentation until the game has read the one before; the original's keyboard keeps only the current key")]
        public static void Typed(List<InputEvent> events, Queue<int> typed, bool keyPending)
        {
            if (!keyPending && typed.Count > 0) events.Add(InputEvent.Key(typed.Dequeue()));
        }

        /// <summary>
        /// The pointer's events at (<paramref name="col"/>, <paramref name="row"/>, play screen pixels): first, for the
        /// buttons of <paramref name="held"/> also in <paramref name="repressed"/> (let go and pressed again within the
        /// frame), the pointer with them pressed (when they were not held before) and then let go; then, for the buttons of
        /// <paramref name="tapped"/> held before (let go, pressed and let go again within the frame), the pointer with them
        /// let go; then, when the point or the buttons changed since the last one (<paramref name="last"/>; buttons -1 before the first), the pointer with
        /// <paramref name="held"/> and <paramref name="tapped"/> (pressed and let go within the frame); then, for a tap, the
        /// pointer again with <paramref name="held"/> alone. Unity's sight hit (<paramref name="sightKind"/>, 0 for none,
        /// and <paramref name="sightIndex"/>) goes just before each pointer that presses a button. Updates
        /// <paramref name="last"/> to the point and the buttons the game has now.
        /// </summary>
        public static void Pointer(List<InputEvent> events, ref (int Col, int Row, int Buttons) last, int col, int row, int held, int tapped,
                                   int sightKind, int sightIndex, int repressed = 0)
        {
            tapped &= ~held;
            repressed &= held;
            if (repressed != 0)
            {
                int before = Math.Max(last.Buttons, 0) & held;   // what was let go this frame goes up with the first event
                Send(events, ref last, col, row, before | repressed, sightKind, sightIndex);
                Send(events, ref last, col, row, before & ~repressed, sightKind, sightIndex);
            }
            int retapped = tapped & Math.Max(last.Buttons, 0);   // held before, let go, pressed and let go again: its release first
            if (retapped != 0) Send(events, ref last, col, row, last.Buttons & held, sightKind, sightIndex);
            Send(events, ref last, col, row, held | tapped, sightKind, sightIndex);
            if (tapped != 0) events.Add(InputEvent.Pointer(held, col, row));
            last = (col, row, held);
        }

        // The pointer with buttons, when it differs from the last one; the sight hit before it when it presses a button.
        static void Send(List<InputEvent> events, ref (int Col, int Row, int Buttons) last, int col, int row, int buttons, int sightKind, int sightIndex)
        {
            if (col == last.Col && row == last.Row && buttons == last.Buttons) return;
            if (sightKind != 0 && sightIndex >= 0 && (buttons & ~Math.Max(last.Buttons, 0)) != 0) events.Add(InputEvent.SightHit(sightKind, sightIndex));
            events.Add(InputEvent.Pointer(buttons, col, row));
            last = (col, row, buttons);
        }
    }

    /// <summary>Mouse look's turn as whole hundredths of a degree of the game's facing (InputEvent.Turn); the rest is kept.</summary>
    public sealed class LookTurn
    {
        double rest;

        /// <summary>The hundredths to send for a turn of the view by <paramref name="yawDegrees"/> (clockwise seen from above).</summary>
        public int Add(double yawDegrees, bool clockwise)
        {
            rest += (clockwise ? yawDegrees : -yawDegrees) * 100;
            int whole = (int)Math.Truncate(rest);
            rest -= whole;
            return whole;
        }
    }
}
