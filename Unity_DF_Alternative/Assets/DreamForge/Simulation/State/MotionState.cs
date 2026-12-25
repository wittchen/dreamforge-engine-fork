// SPDX-License-Identifier: GPL-3.0-only
// The movement part of the game state: the velocity of each movement axis, its limits, the intent the keys and the
// mouse set, and the values the main loop hands to the party's motion. revenloft-re src/app/code2/main.c:207-352,
// src/app/code2/main_data.c:82-84, src/game/party/movement.c, src/game/party/move.c.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public sealed class MotionState
    {
        /// <summary>
        /// Movement axes: 0 forward / back, 1 turn, 2 strafe, 3 a second forward axis (the faster start of the movement
        /// panel), 4 and 5 the diagonals (forward or back while turning).
        /// </summary>
        public const int Axes = 6;

        /// <summary>The velocity at which the party walks at its full pace (<see cref="PartyDrive.FullForward"/>); a view zone's lower limit walks slower by its share.</summary>
        public const int FullVelocity = 0x50;
        /// <summary>
        /// Acceleration and deceleration per axis and frame (g_move_accel, g_move_decel): walking is at its full pace in the
        /// second frame and stands in the first without a key.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner, 25.12.2026: walking starts and stops at once in all three games; the original took 13 to 16 frames to its full speed " +
                                               "(10 a frame up to 0xa0, axis 3 0x14) and ran on for about 7 (0x19 a frame, 0x14 for axes 2 and 3). Turning is the original's")]
        public static readonly short[] DefaultAccel = { 0x28, 0xf, 0x28, 0x50, 10, 10 };
        public static readonly short[] DefaultDecel = { 0x50, 0x50, 0x50, 0x50, 0x50, 0x50 };
        /// <summary>The speed limits the main loop sets before it starts and move_reset_limits restores (the original's: 0xa0 for axes 0, 2 and 3).</summary>
        public static readonly short[] DefaultLimits = { FullVelocity, 0x50, FullVelocity, FullVelocity, 0x50, 0x50 };

        /// <summary>The original's own numbers, for <see cref="PlayStyle.Original"/>.</summary>
        [PortedFrom("revenloft-re", "src/app/code2/main_data.c", "g_move_accel, g_move_decel")]
        static readonly short[] OriginalAccel = { 10, 0xf, 10, 0x14, 10, 10 };
        static readonly short[] OriginalDecel = { 0x19, 0x50, 0x14, 0x14, 0x19, 0x19 };
        static readonly short[] OriginalLimits = { 0xa0, 0x50, 0xa0, 0xa0, 0x50, 0x50 };

        /// <summary>The speed limits <see cref="MovePanel.ResetLimits"/> restores in <paramref name="style"/>.</summary>
        public static short[] LimitsOf(PlayStyle style) => style == PlayStyle.Original ? OriginalLimits : DefaultLimits;

        /// <summary>Walks as <paramref name="style"/> does from now on; the party stands first, since the speeds of the two are not the same.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the switch between the original's handling and the fork's (PlayStyle)")]
        public void Use(PlayStyle style)
        {
            bool original = style == PlayStyle.Original;
            System.Array.Copy(original ? OriginalAccel : DefaultAccel, Accel, Axes);
            System.Array.Copy(original ? OriginalDecel : DefaultDecel, Decel, Axes);
            System.Array.Copy(LimitsOf(style), Limit, Axes);
            System.Array.Clear(Velocity, 0, Axes);
            Forward = Turn = Strafe = Slant = 0;
            BothAxes = false;
        }

        /// <summary>Velocity per axis (g_move_vel).</summary>
        public readonly short[] Velocity = new short[Axes];
        /// <summary>Acceleration, deceleration and speed limit per axis (g_move_accel, g_move_decel, g_move_limit..5).</summary>
        public readonly short[] Accel = (short[])DefaultAccel.Clone();
        public readonly short[] Decel = (short[])DefaultDecel.Clone();
        public readonly short[] Limit = (short[])DefaultLimits.Clone();
        /// <summary>The axis the player pushes this frame (-1: none) and its sense, -1 or 1 (gd->move_intent_a / _b).</summary>
        public int IntentA = -1, IntentB;
        /// <summary>What the party's motion gets this frame (g_move_forward, g_move_turn, g_move_strafe).</summary>
        public int Forward, Turn, Strafe;
        /// <summary>Two keys held together walk at a slant, or its last run-out still does: this frame takes the step forward or back and the sidestep (PartyDrive.Accelerate).</summary>
        [NotOriginal(NotOriginalKind.Addition, "two keys together walk at a slant; the original walks by one key")]
        public bool BothAxes;
        /// <summary>What a slant adds to the sidestep's own length (16.16, below 0 to the left), so that it leads 45 degrees off the facing; it comes and goes step by step (PartyMotion.SteerSlant).</summary>
        [NotOriginal(NotOriginalKind.Addition, "two keys together walk at a slant of 45 degrees; the original's sidestep has little more than a third of the speed forward")]
        public int Slant;
        /// <summary>The drag value of the captured mouse with the right button held (g_mouse_turn_accum).</summary>
        public int MouseTurnAccum;
        /// <summary>The turn not yet applied: the party turns by whole twentieths of it (g_turn_accum).</summary>
        public int TurnAccum;
        /// <summary>
        /// The cell the party stood on last (g_party_last_row / _col), the map word saved under it and the position
        /// before the last move (g_party_cell_saved, g_party_prev_row / _col); the party's motion fills them.
        /// </summary>
        public int LastRow = -1, LastCol = -1, SavedCellWord, PreviousX, PreviousY;
    }
}
