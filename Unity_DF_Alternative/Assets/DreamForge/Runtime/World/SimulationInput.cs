// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Settings;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
// DreamForge.Simulation has its own Keyboard and Mouse (the original's input); here they are the Input System's.
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;

namespace DreamForge.World
{
    /// <summary>
    /// Unity's input as the simulation's raw events (docs/architecture.md, "Control flow"): the keys of
    /// <see cref="SimulationKeys.Table"/> with the player's own (<see cref="Use"/>) going down and up (never repeats, so a held key stays held across frames), the
    /// pointer in the play screen's pixels with its buttons, a key or button pressed and let go within the frame as a press
    /// and its release, a held one let go and pressed again within it as its release and a press
    /// (<see cref="SimulationFrameInput"/>), Unity's hit on a floor item under a click in the view, the
    /// captured mouse's motion while the game has captured it (Space), mouse look's turn, and a key's click on a portrait
    /// (SimulationHost.OpenInventory). The host collects nothing while the input is locked (the view
    /// from above); a key let go meanwhile goes up at the next collection. While the game has text entry on
    /// (InputState.TextEntry) the keys of the table all go up and stay out, and the characters typed (Unity's text
    /// input) and Backspace, Enter and Esc go in as their codes (<see cref="SimulationKeys.TypedCode"/>,
    /// <see cref="SimulationKeys.TextKeys"/>, <see cref="SimulationFrameInput.Typed"/>); keys still held when it ends
    /// stay out until let go. The pointer goes on as ever. While macOS's command key is held
    /// (<see cref="SystemKeys.CommandHeld"/>) no key and no typed character goes in: Cmd and a key is the system's.
    /// </summary>
    public sealed class SimulationInput : IDisposable
    {
        Key[] keys;
        readonly int[] scans;
        readonly HashSet<int> down = new HashSet<int>();
        readonly HashSet<int> swallowed = new HashSet<int>();
        readonly HashSet<int> now = new HashSet<int>();
        readonly HashSet<int> tapped = new HashSet<int>();
        readonly HashSet<int> repressedKeys = new HashSet<int>();
        readonly LookTurn turn = new LookTurn();
        readonly List<InputEvent> events = new List<InputEvent>();
        readonly Key[] textKeys;
        readonly int[] textCodes;
        readonly Queue<int> typed = new Queue<int>();
        Keyboard textSource;
        bool textEntry;
        (int Col, int Row, int Buttons) pointer = (-1, -1, -1);
        Vector2 capturedRest;

        public SimulationInput(KeyBindings bindings)
        {
            scans = SimulationKeys.Table(bindings).Select(e => e.Scan).ToArray();
            Use(bindings);
            textKeys = new Key[SimulationKeys.TextKeys.Length];
            textCodes = new int[textKeys.Length];
            for (int i = 0; i < textKeys.Length; i++)
            {
                textKeys[i] = SystemKeys.Named(SimulationKeys.TextKeys[i].Key);
                textCodes[i] = SimulationKeys.TextKeys[i].Code;
            }
        }

        /// <summary>From now on these are the keys. One still held goes up by itself, as the game knows it by its scan code.</summary>
        public void Use(KeyBindings bindings) => keys = SimulationKeys.Table(bindings).Select(e => SystemKeys.Named(e.Key)).ToArray();

        /// <summary>Stops listening to the keyboard's text input.</summary>
        public void Dispose()
        {
            if (textSource != null) textSource.onTextInput -= OnText;
            textSource = null;
        }

        // A character of Unity's text input, kept for the frame's collection (dropped there unless text entry is on).
        void OnText(char c)
        {
            if (SystemKeys.CommandHeld(textSource)) return;   // Cmd and a key is the system's
            int code = SimulationKeys.TypedCode(c);
            if (code != 0) typed.Enqueue(code);
        }

        /// <summary>
        /// Keys held now or pressed this frame (one that closed the menu, say, also when let go within the frame) are never
        /// sent, neither down nor up; let go, they count again. Characters typed meanwhile are dropped.
        /// </summary>
        public void Swallow(Keyboard kb)
        {
            var pressed = new List<int>();
            if (kb != null)
                for (int i = 0; i < keys.Length; i++)
                    if (keys[i] != Key.None && (kb[keys[i]].isPressed || kb[keys[i]].wasPressedThisFrame)) pressed.Add(scans[i]);
            SimulationFrameInput.Swallow(swallowed, down, pressed, typed);
        }

        /// <summary>
        /// This frame's events: keys up, then keys down (a held key let go and pressed again within the frame goes up and
        /// down again), then keys pressed and let go within the frame as a press and its release; Unity's sprite hit (<paramref name="sightKind"/>, 0 for none, and <paramref name="sightIndex"/>) just
        /// before the pointer that presses a button; the pointer at <paramref name="at"/> (play screen pixels) with
        /// <paramref name="newButtons"/> and the buttons <paramref name="taps"/> pressed and let go within the frame when
        /// either changed, and for a tap the pointer again without them; before that, for the held buttons
        /// <paramref name="repressed"/> let go and pressed again within the frame, the pointer without them
        /// (<see cref="SimulationFrameInput"/>); the captured
        /// mouse's motion <paramref name="captured"/> (screen pixels, y up) as the driver's counters, one per pixel, rows
        /// growing downwards; the turn of <paramref name="lookYaw"/> degrees; then, while no button is held, a click at
        /// <paramref name="click"/> (a key's click on a portrait; the pointer goes there with the main button and back up,
        /// and the real pointer is sent again in the next frame). With <paramref name="textEntryOn"/> (the game's
        /// InputState.TextEntry) the keys of the table go up instead and the next typed key goes in, unless the game has
        /// a key left unread (<paramref name="keyPending"/>, InputState.Key not 0).
        /// </summary>
        public List<InputEvent> Collect(Keyboard kb, Vector2Int at, int newButtons, int taps, int repressed, int sightKind, int sightIndex, Vector2 captured,
                                        float lookYaw, bool clockwise, Vector2Int? click = null, bool textEntryOn = false, bool keyPending = false)
        {
            events.Clear();
            now.Clear();
            tapped.Clear();
            repressedKeys.Clear();
            if (kb != textSource)
            {
                Dispose();
                textSource = kb;
                if (kb != null) kb.onTextInput += OnText;
            }
            if (textEntry && !textEntryOn) Swallow(kb);   // the key that ended the text (Esc) stays out until let go
            textEntry = textEntryOn;
            bool command = SystemKeys.CommandHeld(kb);
            if (textEntryOn)
            {
                if (kb != null && !command)
                    for (int i = 0; i < textKeys.Length; i++)
                        if (kb[textKeys[i]].wasPressedThisFrame) typed.Enqueue(textCodes[i]);
            }
            else
            {
                typed.Clear();
                if (kb != null)
                    for (int i = 0; i < keys.Length; i++)
                    {
                        if (keys[i] == Key.None) continue;
                        var key = kb[keys[i]];
                        if (key.isPressed)
                        {
                            now.Add(scans[i]);
                            if (key.wasReleasedThisFrame) repressedKeys.Add(scans[i]);   // held at the end, so pressed again after the release
                        }
                        else if (key.wasPressedThisFrame) tapped.Add(scans[i]);
                    }
            }
            SimulationFrameInput.Keys(events, scans, down, swallowed, now, tapped, repressedKeys, command);
            if (textEntryOn) SimulationFrameInput.Typed(events, typed, keyPending);
            SimulationFrameInput.Pointer(events, ref pointer, at.x, at.y, newButtons, taps, sightKind, sightIndex, repressed);
            capturedRest += new Vector2(captured.x, -captured.y);
            int cols = (int)capturedRest.x, rows = (int)capturedRest.y;
            if (cols != 0 || rows != 0)
            {
                events.Add(InputEvent.Motion(cols, rows));
                capturedRest -= new Vector2(cols, rows);
            }
            int hundredths = turn.Add(lookYaw, clockwise);
            if (hundredths != 0) events.Add(InputEvent.Turn(hundredths));
            if (click is Vector2Int c && pointer.Buttons == 0)
            {
                events.Add(InputEvent.Pointer(1, c.x, c.y));   // Simulation.Mouse.ButtonLeft
                events.Add(InputEvent.Pointer(0, c.x, c.y));
                pointer = (-1, -1, 0);
            }
            return events;
        }
    }

    /// <summary>
    /// macOS's command key: while it is held, the keys belong to the system (Cmd+Q quits, Cmd+Tab switches, Cmd+H hides,
    /// Cmd+M minimises, Cmd+W closes) and reach neither the game (<see cref="SimulationInput"/>) nor the engine's keys
    /// (<see cref="EngineKeyboard"/>). Elsewhere the Input System's command key is the Windows key, which stays as it was.
    /// </summary>
    [DreamForge.Core.NotOriginal(DreamForge.Core.NotOriginalKind.Addition, "the session's fix, 20.12.2026 (found in the owner's check of the player build: " +
                                 "Cmd+Q quick-saved): keys pressed with macOS's command key go neither to the game nor to the engine")]
    public static class SystemKeys
    {
        static bool Mac => Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;

        /// <summary>On macOS, a command key of <paramref name="kb"/> is held.</summary>
        public static bool CommandHeld(Keyboard kb) => Mac && kb != null && (kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed);

        /// <summary>The keyboard for the engine's keys (M, H, C and the like): none while the command key is held, or while the menu waits for a key to give an action.</summary>
        public static Keyboard EngineKeyboard => SimulationKeys.Choosing || CommandHeld(Keyboard.current) ? null : Keyboard.current;

        /// <summary>The Input System's key of that name; None for null.</summary>
        public static Key Named(string key) => key == null ? Key.None : (Key)Enum.Parse(typeof(Key), key);

        // What stands on the keys that give no letter.
        static readonly Dictionary<string, (string English, string German)> Names = new Dictionary<string, (string, string)>
        {
            ["UpArrow"] = ("\u2191", "\u2191"), ["DownArrow"] = ("\u2193", "\u2193"), ["LeftArrow"] = ("\u2190", "\u2190"), ["RightArrow"] = ("\u2192", "\u2192"),
            ["Space"] = ("Space", "Leertaste"), ["Tab"] = ("Tab", "Tab"), ["Delete"] = ("Del", "Entf"), ["Insert"] = ("Ins", "Einfg"), ["Home"] = ("Home", "Pos1"), ["End"] = ("End", "Ende"),
            ["PageUp"] = ("Page up", "Bild auf"), ["PageDown"] = ("Page down", "Bild ab"), ["ContextMenu"] = ("Menu", "Menü"),
            ["LeftAlt"] = ("Left Alt", "Alt links"), ["RightAlt"] = ("Right Alt", "Alt rechts"), ["LeftCtrl"] = ("Left Ctrl", "Strg links"), ["RightCtrl"] = ("Right Ctrl", "Strg rechts"),
            ["Numpad0"] = ("Num 0", "Num 0"), ["NumpadDivide"] = ("Num /", "Num /"), ["NumpadMultiply"] = ("Num *", "Num *"), ["NumpadPeriod"] = ("Num .", "Num ,"), ["NumpadEquals"] = ("Num =", "Num ="),
        };

        /// <summary>What stands on a key, for the player: the letter the keyboard's language gives it, which changes with that language while the key keeps its place; a dash for none.</summary>
        public static string Label(string key)
        {
            if (key == null) return "\u2013";
            if (Names.TryGetValue(key, out var name)) return ProgramText.In(name.English, name.German);
            string shown = key[0] == 'F' && key.Length > 1 ? null : Keyboard.current?[Named(key)].displayName;
            return string.IsNullOrWhiteSpace(shown) || char.IsControl(shown[0]) ? key : shown.ToUpperInvariant();
        }

        /// <summary>The key of an action, for the player; quick load's with the Shift it needs.</summary>
        public static string Label(KeyBindings bindings, GameKey what, int slot = 0) =>
            (what == GameKey.QuickLoad && bindings.Key(what, slot) != null ? ProgramText.In("Shift + ", "Umschalt + ") : "") + Label(bindings.Key(what, slot));

        /// <summary>
        /// The developer's helps are on: in the editor only. Off, the lines of the on-screen log don't show (OnScreenLog; its
        /// notice does) and their keys do nothing (<see cref="DeveloperKeyboard"/>).
        /// </summary>
        [DreamForge.Core.NotOriginal(DreamForge.Core.NotOriginalKind.Addition, "a key pressed by mistake changed a player's picture; the helps are off in every player build (owner, 23.12.2026)")]
        public static bool DeveloperHelps => Application.isEditor;

        /// <summary>The keyboard for the developer's keys, Tab (view from above), - and = (texel aspect) and L (on-screen log): <see cref="EngineKeyboard"/> in the editor, none in a player build.</summary>
        public static Keyboard DeveloperKeyboard => DeveloperHelps ? EngineKeyboard : null;
    }
}
