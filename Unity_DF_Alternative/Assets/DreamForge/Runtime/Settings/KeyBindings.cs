// SPDX-License-Identifier: GPL-3.0-only
// Which key does what in play: the section "keys" of settings.json (EngineSettings), one for all three games, without
// Unity, so dotnet/DreamForge.Tests can run it. The menu's page changes it (World.MenuOverlayView); the game gets the keys
// through World.SimulationKeys, the engine asks World.SimulationHost.Pressed.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using Newtonsoft.Json.Linq;

namespace DreamForge.Settings
{
    /// <summary>What a key can do in play, in the order of the menu's page.</summary>
    public enum GameKey
    {
        Forward, Back, StepLeft, StepRight, TurnLeft, TurnRight,
        MouseLook, NextHand, CaptureMouse,
        Pause, QuickSave, QuickLoad, TimeOfDay, Drop,
        Inventory, Inventory1, Inventory2, Inventory3, Inventory4,
        Give1, Give2, Give3, Give4,
        Frame, PartyStrip, OriginalMode,
        Raise, Lower,
    }

    /// <summary>What becomes of a key pressed for an action (<see cref="KeyBindings.Ask"/>).</summary>
    public enum KeyAnswer
    {
        /// <summary>It is free, or the action's own.</summary>
        Free,
        /// <summary>Another action's, which gets the key replaced here for it.</summary>
        Swap,
        /// <summary>Another action's, which keeps its other key, or needs none.</summary>
        GivenUp,
        /// <summary>Another action's only one, and there is none to give it instead: refused.</summary>
        OnlyKey,
        /// <summary>An arrow for something else than moving: refused.</summary>
        OnlyMoves,
        /// <summary>No key that can be chosen: refused.</summary>
        Fixed,
    }

    /// <summary>
    /// Up to two keys for each action, by the Input System's names (its enum Key), which name a key's place, not the
    /// letter on it. A key belongs to one action at most, and an action that has a key by default always keeps one, so
    /// that nobody locks himself out.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: every key can be changed on a page of the menu; the original's are fixed")]
    public sealed class KeyBindings
    {
        /// <summary>The keys an action can have.</summary>
        public const int Slots = 2;

        // By GameKey: the name in settings.json, the scan code it goes to the game as (0: the engine's own, never sent), and its keys by default.
        // B pauses and Q quick saves as the original's P and S, which the engine keeps (P the party strip) or walks with (S); Delete is the
        // original's D, the inventory's drop key. Quick load goes with Shift. F1 to F4 give the held item to a member (P; S and M don't ask for them).
        static readonly (string Name, int Scan, string[] Keys)[] Actions =
        {
            ("forward", 0x48, new[] { "W", "UpArrow" }), ("back", 0x50, new[] { "S", "DownArrow" }),
            ("stepLeft", 0x4B, new[] { "A", "LeftArrow" }), ("stepRight", 0x4D, new[] { "D", "RightArrow" }),
            ("turnLeft", 0x47, new string[0]), ("turnRight", 0x49, new string[0]),
            ("mouseLook", 0, new[] { "M" }), ("nextHand", 0, new[] { "X" }), ("captureMouse", 0x39, new[] { "Space" }),
            ("pause", 0x19, new[] { "B" }), ("quickSave", 0x1F, new[] { "Q" }), ("quickLoad", 0x13, new[] { "R" }),
            ("timeOfDay", 0x14, new[] { "T" }), ("drop", 0x20, new[] { "Delete" }),
            ("inventory", 0, new[] { "C" }), ("inventory1", 0, new[] { "Digit1" }), ("inventory2", 0, new[] { "Digit2" }),
            ("inventory3", 0, new[] { "Digit3" }), ("inventory4", 0, new[] { "Digit4" }),
            ("give1", 0x3B, new[] { "F1" }), ("give2", 0x3C, new[] { "F2" }), ("give3", 0x3D, new[] { "F3" }), ("give4", 0x3E, new[] { "F4" }),
            ("frame", 0, new[] { "H" }), ("partyStrip", 0, new[] { "P" }), ("originalMode", 0, new[] { "O" }),
            ("raise", 0x4E, new string[0]), ("lower", 0x4A, new string[0]),
        };

        static readonly string[] Arrows = { "UpArrow", "DownArrow", "LeftArrow", "RightArrow" };

        /// <summary>
        /// The keys that can be chosen. Not Esc, Enter and Backspace (the menu's, and a text's), Shift (quick load's), the
        /// command key (the system's), the keypad's that do something already (SimulationKeys.Fixed) and the locks.
        /// </summary>
        public static readonly string[] Choosable = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(c => c.ToString())
            .Concat(Enumerable.Range(0, 10).Select(n => "Digit" + n)).Concat(Enumerable.Range(1, 12).Select(n => "F" + n)).Concat(Arrows)
            .Concat(new[]
            {
                "Space", "Tab", "Backquote", "Quote", "Semicolon", "Comma", "Period", "Slash", "Backslash", "LeftBracket", "RightBracket", "Minus", "Equals",
                "LeftAlt", "RightAlt", "LeftCtrl", "RightCtrl", "ContextMenu", "PageDown", "PageUp", "Home", "End", "Insert", "Delete",
                "Numpad0", "NumpadDivide", "NumpadMultiply", "NumpadPeriod", "NumpadEquals", "OEM1", "OEM2", "OEM3", "OEM4", "OEM5",
            }).ToArray();

        public static int Count => Actions.Length;

        /// <summary>The scan code <paramref name="what"/> goes to the game as; 0 for the engine's own.</summary>
        public static int Scan(GameKey what) => Actions[(int)what].Scan;

        readonly List<string>[] keys = Actions.Select(_ => new List<string>()).ToArray();

        public KeyBindings() => FillUp();

        /// <summary>The first (0) or second key of <paramref name="what"/>; null: none.</summary>
        public string Key(GameKey what, int slot = 0) => slot < keys[(int)what].Count ? keys[(int)what][slot] : null;

        /// <summary>It has a key by default and none now: the player gave that key to another action before this one was there.</summary>
        public bool Lacks(GameKey what) => keys[(int)what].Count == 0 && Actions[(int)what].Keys.Length > 0;

        static bool MayHave(GameKey what, string key) => what <= GameKey.TurnRight || !Arrows.Contains(key);

        /// <summary>What <see cref="Set"/> does with <paramref name="key"/> in place of the key <paramref name="slot"/> of <paramref name="what"/>, and whose it is now.</summary>
        public (KeyAnswer Answer, GameKey Owner) Ask(GameKey what, int slot, string key)
        {
            if (!Choosable.Contains(key)) return (KeyAnswer.Fixed, what);
            if (!MayHave(what, key)) return (KeyAnswer.OnlyMoves, what);
            int at = Array.FindIndex(keys, k => k.Contains(key));
            if (at < 0 || at == (int)what) return (KeyAnswer.Free, what);
            var owner = (GameKey)at;
            string replaced = Key(what, slot);
            if (replaced != null && MayHave(owner, replaced)) return (KeyAnswer.Swap, owner);
            return (CanLose(owner) ? KeyAnswer.GivenUp : KeyAnswer.OnlyKey, owner);
        }

        /// <summary>Gives <paramref name="what"/> the key, as <see cref="Ask"/> says; false: refused, nothing has changed. A second key without a first becomes the first.</summary>
        public bool Set(GameKey what, int slot, string key)
        {
            var (answer, owner) = Ask(what, slot, key);
            if (answer > KeyAnswer.GivenUp) return false;
            string replaced = Key(what, slot);
            var theirs = keys[(int)owner];
            int at = theirs.IndexOf(key);
            if (at >= 0 && replaced == null && owner == what) return true;      // its other key, pressed for the empty place
            if (at >= 0)
            {
                if (replaced != null && (owner == what || answer == KeyAnswer.Swap)) theirs[at] = replaced;
                else theirs.RemoveAt(at);
            }
            var mine = keys[(int)what];
            if (replaced != null) mine[slot] = key;
            else mine.Add(key);
            FillUp();
            return true;
        }

        // The last key of an action can only be replaced, unless it has none by default.
        bool CanLose(GameKey what) => keys[(int)what].Count > 1 || Actions[(int)what].Keys.Length == 0;

        /// <summary>Takes a key away; false: there is none, or it is the last one of an action that needs one.</summary>
        public bool Clear(GameKey what, int slot)
        {
            if (Key(what, slot) == null || !CanLose(what)) return false;
            keys[(int)what].RemoveAt(slot);
            FillUp();
            return true;
        }

        /// <summary>All as by default.</summary>
        public void Reset()
        {
            foreach (var k in keys) k.Clear();
            FillUp();
        }

        // What has no key gets those of its default that nobody has taken.
        void FillUp()
        {
            for (int i = 0; i < keys.Length; i++)
                if (keys[i].Count == 0) keys[i].AddRange(Actions[i].Keys.Where(key => !keys.Any(k => k.Contains(key))));
        }

        /// <summary>Takes over the section of settings.json: first the player's keys, each once, then the defaults of what has none. What can't be used is passed over and reported.</summary>
        internal void Read(JToken section, Action<string> log)
        {
            foreach (var k in keys) k.Clear();
            for (int i = 0; i < keys.Length; i++)
            {
                var entry = (section as JObject)?[Actions[i].Name];
                if (entry == null) continue;
                foreach (var token in entry as JArray ?? new JArray(entry))
                {
                    string key = token.Type == JTokenType.String ? Array.Find(Choosable, k => string.Equals(k, (string)token, StringComparison.OrdinalIgnoreCase)) : null;
                    if (key != null && MayHave((GameKey)i, key) && keys[i].Count < Slots && !keys.Any(k => k.Contains(key))) keys[i].Add(key);
                    else log?.Invoke($"{EngineSettings.FileName}: {entry.Path} '{token}' is unknown, taken or no key for it, passed over");
                }
            }
            FillUp();
        }

        /// <summary>Puts what differs from the defaults into the section; names this engine doesn't know stay in it.</summary>
        internal void Write(JObject section)
        {
            for (int i = 0; i < keys.Length; i++)
                if (keys[i].Count == 0 || keys[i].SequenceEqual(Actions[i].Keys)) section.Remove(Actions[i].Name);
                else section[Actions[i].Name] = new JArray(keys[i]);
        }
    }
}
