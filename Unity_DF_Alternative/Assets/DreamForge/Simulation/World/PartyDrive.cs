// SPDX-License-Identifier: GPL-3.0-only
// The keys' part of the party's motion: what a main loop does with its movement keys before the party moves. The games'
// main loops share it (Strahd's Possession and Menzoberranzan have the same numbers here).
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class PartyDrive
    {
        /// <summary>
        /// The forward value (below 0 ahead, above 0 back) and the strafe value of the full pace: 0.44 cells a frame ahead
        /// (0x96 a unit), which is 4 cells a second, and four fifths of it back and to the side (0x64 a unit).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner, 25.12.2026: 4 cells a second ahead and 80 % of it back and aside, in all three games; " +
                                               "the original walked 6.3 ahead, 5.6 back and 2.2 aside")]
        public const int FullForward = 192, FullBack = 230, FullStrafe = 230;

        /// <summary>The player's walking pace in percent (<see cref="GameState.WalkingPaceNow"/>); step movement goes whole cells and has none.
        /// On a field that pushes it is no less than the engine's: below 57 % the party came to no way against one, and Stone Prophet has some it must cross.</summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: the player sets how fast the party walks, 50 to 150 % of the engine's pace")]
        public static int Pace(GameState g) => g.StepMovement ? 100 : g.Story is { PartyPushed: true } ? Math.Max(100, g.WalkingPaceNow) : g.WalkingPaceNow;

        /// <summary><paramref name="full"/>, a value of the full pace, at the player's walking pace.</summary>
        public static int AtPace(GameState g, int full) => full * Pace(g) / 100;

        /// <summary>This frame's key: the axis <paramref name="a"/> it drives (0 forward and back, 1 turn, 2 sidestep, 4 and 5 forward and back while turning) and its sense.</summary>
        public static void Intent(MotionState m, int a, int b)
        {
            m.IntentA = a;
            m.IntentB = b;
        }

        /// <summary>
        /// A main loop begins: in <see cref="PlayStyle.Original"/> a key tapped before is forgotten. Else it counts, for the
        /// level is entered and drawn before the loop, and a tap while that takes long would be lost; what was pressed
        /// before the level was entered is forgotten there (GameState.EnterSavedLevel).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 27.12.2026: a key tapped while a game loads counts; the original's loop forgets it as it begins")]
        public static void LoopBegins(GameState g)
        {
            if (g.Style == PlayStyle.Original) g.Motion.IntentA = -1;
        }

        /// <summary>
        /// The loop's velocity part: the intent's axis accelerates (going forward or back while turning drives the forward
        /// and turn axes together), the others brake towards 0 (axis 5 never brakes), then this frame's motion values: the
        /// mouse's when it moved, else the velocities' share of the full pace. A key held down for the other walking axis
        /// (<see cref="SecondAxis"/>) accelerates that axis too. Going while turning drives the forward axis as going alone does
        /// (the original took the turn's speed for it). In <see cref="PlayStyle.Original"/> all of it is the original's: one key
        /// alone walks, at the original's speeds.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_main_loop")]
        [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: a key for forward or back and one for a sidestep held together walk at a slant of 45 degrees; " +
                                               "in the original the key pressed last walks alone. One key alone walks as in the original")]
        public static void Accelerate(GameState g)
        {
            var m = g.Motion;
            var v = m.Velocity;
            int a = m.IntentA, b = m.IntentB, i = 0;
            bool original = g.Style == PlayStyle.Original;
            int sense = 0, second = original ? -1 : SecondAxis(g, a, out sense);
            if (a > -1)
            {
                if (a == 4 && v[4] == 0) v[4] = (short)(Math.Abs((int)v[0]) * b);
                if (a == 5 && v[5] == 0) v[5] = (short)(Math.Abs((int)v[5]) * b);   // B761: the original reads v[5], not v[0]
                v[a] = (short)(v[a] + b * m.Accel[a]);
                MovePanel.ClampAxis(g, a);
                if (a == 4)
                {
                    v[0] = (short)(original ? -Math.Abs((int)v[4]) : v[0] - m.Accel[0]);
                    v[1] = v[4];
                    MovePanel.ClampAxis(g, 0);
                    i = 2;
                    MovePanel.ClampAxis(g, 1);
                }
                if (a == 5)
                {
                    v[0] = (short)(original ? Math.Abs((int)v[5]) : v[0] + m.Accel[0]);
                    v[1] = v[5];
                    MovePanel.ClampAxis(g, 0);
                    i = 2;
                    MovePanel.ClampAxis(g, 1);
                }
            }
            if (second > -1)
            {
                v[second] = (short)(v[second] + sense * m.Accel[second]);
                MovePanel.ClampAxis(g, second);
            }
            for (; i < 5; i++)
            {
                if (i == a && b * v[i] >= 0 || i == second && sense * v[i] >= 0) continue;
                if (v[i] > 0)
                {
                    v[i] = (short)(v[i] - m.Decel[i]);
                    if (v[i] < 0) v[i] = 0;
                }
                else if (v[i] < 0)
                {
                    v[i] = (short)(v[i] + m.Decel[i]);
                    if (v[i] > 0) v[i] = 0;
                }
            }
            int forward = AtPace(g, FullForward), back = AtPace(g, FullBack);
            bool keys = m.Forward == 0 && m.Turn == 0 && m.Strafe == 0;     // not the captured mouse
            unchecked
            {
                if (m.Forward != 0 || m.Turn != 0 || m.Strafe != 0)
                {
                    m.Turn = (short)((uint)(m.Turn * 10) >> 3);
                    m.Forward = AtPace(g, (short)((uint)(m.Forward * 20) >> 3));
                }
                else if (original)
                {
                    m.Strafe = v[2];
                    m.Turn = (short)((uint)(v[1] * 20) >> 3);
                    m.Forward = (short)((uint)((v[3] + v[0]) * 20) >> 3);
                }
                else
                {
                    int ahead = Math.Clamp(v[3] + v[0], -MotionState.FullVelocity, MotionState.FullVelocity);
                    m.Strafe = v[2] * AtPace(g, FullStrafe) / MotionState.FullVelocity;
                    m.Turn = (short)((uint)(v[1] * 20) >> 3);
                    m.Forward = ahead * (ahead < 0 ? forward : back) / MotionState.FullVelocity;
                }
                if (original) return;
                m.Forward = Math.Clamp(m.Forward, -forward, back);     // the captured mouse walks no faster
            }
            // let go of one of the two keys, the party still runs out on its axis: both steps until one axis stands
            PartyMotion.SteerSlant(g, second < 0 ? 0 : a == 2 ? b : sense);
            m.BothAxes = keys && (second > -1 || m.BothAxes && !g.StepMovement && m.Forward != 0 && (m.Strafe != 0 || m.Slant != 0));
        }

        /// <summary>
        /// The other walking axis, when a key for it is held down too: 2 (sidestep) while <paramref name="axis"/> is 0
        /// (forward and back), 0 while it is 2, with the sense of the newest such key; else -1. Always -1 in step movement,
        /// whose steps are whole cells.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the second of two keys held together; the original reads only the key pressed last")]
        static int SecondAxis(GameState g, int axis, out int sense)
        {
            sense = 0;
            if (axis != 0 && axis != 2 || g.StepMovement) return -1;
            for (int i = g.Input.HeldCount - 1; i >= 0; i--)
            {
                int key = g.Input.Held[i];
                if (axis == 2) sense = key == Keyboard.ScanUp ? -1 : key == Keyboard.ScanDown ? 1 : 0;
                else sense = key == Keyboard.ScanLeft || key == Keyboard.ScanEnd ? -1 : key == Keyboard.ScanRight || key == Keyboard.ScanPageDown ? 1 : 0;
                if (sense != 0) return 2 - axis;
            }
            return -1;
        }
    }
}
