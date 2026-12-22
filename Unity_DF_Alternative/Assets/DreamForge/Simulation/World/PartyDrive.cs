// SPDX-License-Identifier: GPL-3.0-only
// The keys' part of the party's motion: what a main loop does with its movement keys before the party moves. The games'
// main loops share it (Strahd's Possession and Menzoberranzan have the same numbers here).
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class PartyDrive
    {
        /// <summary>This frame's key: the axis <paramref name="a"/> it drives (0 forward and back, 1 turn, 2 sidestep, 4 and 5 forward and back while turning) and its sense.</summary>
        public static void Intent(MotionState m, int a, int b)
        {
            m.IntentA = a;
            m.IntentB = b;
        }

        /// <summary>
        /// The loop's velocity part: the intent's axis accelerates (going forward or back while turning drives the forward
        /// and turn axes together), the others brake towards 0 (axis 5 never brakes), then this frame's motion values: the
        /// mouse's when it moved, else the velocities'.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_main_loop")]
        public static void Accelerate(GameState g)
        {
            var m = g.Motion;
            var v = m.Velocity;
            int a = m.IntentA, b = m.IntentB, i = 0;
            if (a > -1)
            {
                if (a == 4 && v[4] == 0) v[4] = (short)(Math.Abs((int)v[0]) * b);
                if (a == 5 && v[5] == 0) v[5] = (short)(Math.Abs((int)v[5]) * b);   // B761: the original reads v[5], not v[0]
                v[a] = (short)(v[a] + b * m.Accel[a]);
                MovePanel.ClampAxis(g, a);
                if (a == 4)
                {
                    v[0] = (short)-Math.Abs((int)v[4]);
                    v[1] = v[4];
                    MovePanel.ClampAxis(g, 0);
                    i = 2;
                    MovePanel.ClampAxis(g, 1);
                }
                if (a == 5)
                {
                    v[0] = (short)Math.Abs((int)v[5]);
                    v[1] = v[5];
                    MovePanel.ClampAxis(g, 0);
                    i = 2;
                    MovePanel.ClampAxis(g, 1);
                }
            }
            for (; i < 5; i++)
            {
                if (i == a && b * v[i] >= 0) continue;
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
            unchecked
            {
                if (m.Forward != 0 || m.Turn != 0 || m.Strafe != 0)
                {
                    m.Turn = (short)((uint)(m.Turn * 10) >> 3);
                    m.Forward = (short)((uint)(m.Forward * 20) >> 3);
                }
                else
                {
                    m.Strafe = v[2];
                    m.Turn = (short)((uint)(v[1] * 20) >> 3);
                    m.Forward = (short)((uint)((v[3] + v[0]) * 20) >> 3);
                }
            }
        }
    }
}
