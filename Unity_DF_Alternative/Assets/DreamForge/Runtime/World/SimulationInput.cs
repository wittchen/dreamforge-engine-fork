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
    /// pointer in the play screen's pixels with its buttons, a key or button pressed and let go within the frame as a press
    /// and its release, a held one let go and pressed again within it as its release and a press
    /// (<see cref="SimulationFrameInput"/>), Unity's hit on a floor item under a click in the view, the
    /// captured mouse's motion while the game has captured it (Space), mouse look's turn, and a key's click on a portrait
    /// (SimulationHost.OpenInventory). The host collects nothing while the input is locked (the list of saves, the view
    /// from above); a key let go meanwhile goes up at the next collection.
    /// </summary>
    public sealed class SimulationInput
    {
        readonly Key[] keys;
        readonly int[] scans;
        readonly HashSet<int> down = new HashSet<int>();
        readonly HashSet<int> swallowed = new HashSet<int>();
        readonly HashSet<int> now = new HashSet<int>();
        readonly HashSet<int> tapped = new HashSet<int>();
        readonly HashSet<int> repressedKeys = new HashSet<int>();
        readonly LookTurn turn = new LookTurn();
        readonly List<InputEvent> events = new List<InputEvent>();
        (int Col, int Row, int Buttons) pointer = (-1, -1, -1);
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

        /// <summary>
        /// Keys held now or pressed this frame (one that closed the menu, say, also when let go within the frame) are never
        /// sent, neither down nor up; let go, they count again.
        /// </summary>
        public void Swallow(Keyboard kb)
        {
            if (kb == null) return;
            for (int i = 0; i < keys.Length; i++)
                if ((kb[keys[i]].isPressed || kb[keys[i]].wasPressedThisFrame) && !down.Contains(scans[i])) swallowed.Add(scans[i]);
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
        /// and the real pointer is sent again in the next frame).
        /// </summary>
        public List<InputEvent> Collect(Keyboard kb, Vector2Int at, int newButtons, int taps, int repressed, int sightKind, int sightIndex, Vector2 captured,
                                        float lookYaw, bool clockwise, Vector2Int? click = null)
        {
            events.Clear();
            now.Clear();
            tapped.Clear();
            repressedKeys.Clear();
            if (kb != null)
                for (int i = 0; i < keys.Length; i++)
                {
                    var key = kb[keys[i]];
                    if (key.isPressed)
                    {
                        now.Add(scans[i]);
                        if (key.wasReleasedThisFrame) repressedKeys.Add(scans[i]);   // held at the end, so pressed again after the release
                    }
                    else if (key.wasPressedThisFrame) tapped.Add(scans[i]);
                }
            SimulationFrameInput.Keys(events, scans, down, swallowed, now, tapped, repressedKeys);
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
}
