// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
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
    /// <see cref="SimulationKeys.Table"/> going down and up (never repeats, so a held key stays held across frames), the
    /// pointer in the play screen's pixels with its buttons, Unity's hit on a floor item under a click in the view, the
    /// captured mouse's motion while the game has captured it (Space), mouse look's turn, and a key's click on a portrait
    /// (SimulationHost.OpenInventory). The host collects nothing while the input is locked (menu, view
    /// from above); a key let go meanwhile goes up at the next collection.
    /// </summary>
    public sealed class SimulationInput
    {
        readonly Key[] keys;
        readonly int[] scans;
        readonly HashSet<int> down = new HashSet<int>();
        readonly HashSet<int> swallowed = new HashSet<int>();
        readonly HashSet<int> now = new HashSet<int>();
        readonly LookTurn turn = new LookTurn();
        readonly List<InputEvent> events = new List<InputEvent>();
        Vector2Int pointer = new Vector2Int(-1, -1);
        int buttons = -1;
        Vector2 capturedRest;

        public SimulationInput()
        {
            keys = new Key[SimulationKeys.Table.Length];
            scans = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = (Key)Enum.Parse(typeof(Key), SimulationKeys.Table[i].Key);
                scans[i] = SimulationKeys.Table[i].Scan;
            }
        }

        /// <summary>Keys held now (one that closed the menu, say) are never sent, neither down nor up; let go, they count again.</summary>
        public void Swallow(Keyboard kb)
        {
            if (kb == null) return;
            for (int i = 0; i < keys.Length; i++)
                if (kb[keys[i]].isPressed && !down.Contains(scans[i])) swallowed.Add(scans[i]);
        }

        /// <summary>
        /// This frame's events: keys up, then keys down; Unity's sprite hit (<paramref name="sightKind"/>, 0 for none, and
        /// <paramref name="sightIndex"/>) just before the pointer that presses the button; the pointer at
        /// <paramref name="at"/> (play screen pixels) with <paramref name="newButtons"/> when either changed; the captured mouse's motion <paramref name="captured"/> (screen
        /// pixels, y up) as the driver's counters, one per pixel, rows growing downwards; the turn of <paramref name="lookYaw"/>
        /// degrees; then, while no button is held, a click at <paramref name="click"/> (a key's click on a portrait; the
        /// pointer goes there with the main button and back up, and the real pointer is sent again in the next frame).
        /// </summary>
        public List<InputEvent> Collect(Keyboard kb, Vector2Int at, int newButtons, int sightKind, int sightIndex, Vector2 captured,
                                        float lookYaw, bool clockwise, Vector2Int? click = null)
        {
            events.Clear();
            now.Clear();
            if (kb != null)
                for (int i = 0; i < keys.Length; i++)
                    if (kb[keys[i]].isPressed) now.Add(scans[i]);
            swallowed.RemoveWhere(sc => !now.Contains(sc));
            for (int i = 0; i < scans.Length; i++)
                if (down.Contains(scans[i]) && !now.Contains(scans[i])) { events.Add(InputEvent.KeyUp(scans[i])); down.Remove(scans[i]); }
            for (int i = 0; i < scans.Length; i++)
                if (now.Contains(scans[i]) && !swallowed.Contains(scans[i]) && down.Add(scans[i])) events.Add(InputEvent.KeyDown(scans[i]));

            if (at != pointer || newButtons != buttons)
            {
                if (sightKind != 0 && sightIndex >= 0 && (newButtons & ~Math.Max(buttons, 0)) != 0) events.Add(InputEvent.SightHit(sightKind, sightIndex));
                events.Add(InputEvent.Pointer(newButtons, at.x, at.y));
                pointer = at;
                buttons = newButtons;
            }
            capturedRest += new Vector2(captured.x, -captured.y);
            int cols = (int)capturedRest.x, rows = (int)capturedRest.y;
            if (cols != 0 || rows != 0)
            {
                events.Add(InputEvent.Motion(cols, rows));
                capturedRest -= new Vector2(cols, rows);
            }
            int hundredths = turn.Add(lookYaw, clockwise);
            if (hundredths != 0) events.Add(InputEvent.Turn(hundredths));
            if (click is Vector2Int c && buttons == 0)
            {
                events.Add(InputEvent.Pointer(1, c.x, c.y));   // Simulation.Mouse.ButtonLeft
                events.Add(InputEvent.Pointer(0, c.x, c.y));
                pointer = new Vector2Int(-1, -1);
            }
            return events;
        }
    }
}
