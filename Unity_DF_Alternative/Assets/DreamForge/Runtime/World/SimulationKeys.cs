// SPDX-License-Identifier: GPL-3.0-only
// The presentation's half of the input that goes to the simulation and needs no Unity (docs/architecture.md, "Control
// flow"): the one table that says which Unity key goes in as which of the original's scan codes (to be set anew later),
// the point a key's click on a portrait goes to, and mouse look's turn as the hundredths of a degree the rules take over.
// dotnet/DreamForge.Tests checks them.
using System;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.World
{
    public static class SimulationKeys
    {
        /// <summary>
        /// Unity Input System key names and the scan code each goes in as, while the key is held (the original's keyboard
        /// byte; arrows and keypad share theirs, revenloft-re src/engine/input/keystate_data.c, src/app/code2/main.c).
        /// The arrows walk and strafe and keypad 7 and 9 turn, as in the original. W, S, A, D walk as the arrows do. T
        /// (the time of day), R (quick load with Shift), Esc, Space and both Shifts are the original's own; B pauses and Q
        /// quick saves, going in as the original's P and S, which the engine keeps (P the party strip) or walks with (S).
        /// Delete drops the held item in the inventory, going in as the original's D (scan 0x20, code 0x44, the
        /// inventory's drop key), which the engine walks with.
        /// </summary>
        public static readonly (string Key, int Scan)[] Table =
        {
            ("UpArrow", 0x48), ("DownArrow", 0x50), ("LeftArrow", 0x4B), ("RightArrow", 0x4D),
            ("Numpad7", 0x47), ("Numpad8", 0x48), ("Numpad9", 0x49), ("Numpad4", 0x4B), ("Numpad5", 0x4C), ("Numpad6", 0x4D),
            ("Numpad1", 0x4F), ("Numpad2", 0x50), ("Numpad3", 0x51),
            ("T", 0x14), ("R", 0x13), ("Escape", 0x01), ("Space", 0x39), ("LeftShift", 0x2A), ("RightShift", 0x36),
            ("W", 0x48), ("S", 0x50), ("A", 0x4B), ("D", 0x4D), ("B", 0x19), ("Q", 0x1F), ("Delete", 0x20),
        };

        /// <summary>
        /// Keys with an engine function that never go to the simulation: Tab (view from above), M (mouse look), I, [ and ]
        /// (the engine's inventory), G (its drop), L (log), H (frame), O (portrait test), C and 1 to 4 (character sheet),
        /// - and = (texel aspect), left Alt (free pointer), P (party strip), E (the engine's use). With the simulation
        /// (S) E, G, I, [ and ] do nothing (the game's inventory opens with a click on a portrait), and C and 1 to 4
        /// click the portrait of the first member or of member 1 to 4 (<see cref="PortraitPoint"/>, PartyPanel).
        /// </summary>
        public static readonly string[] EngineKeys =
        {
            "Tab", "M", "I", "LeftBracket", "RightBracket", "G", "L", "H", "O", "C", "Digit1", "Digit2", "Digit3", "Digit4",
            "Minus", "Equals", "LeftAlt", "P", "E",
        };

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
