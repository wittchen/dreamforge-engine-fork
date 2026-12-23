// SPDX-License-Identifier: GPL-3.0-only
// The game's facing angle (whole degrees, as saves, exits and the compass use it) against the engine's yaw. Yaw is
// degrees clockwise seen from above, 0 = towards y + 1 (the presentation's +Z; x is the column, y the row). A game
// counts its angle either the same way (clockwise) or the other way; the profile says which (GameProfile.AnglesClockwise).
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class Facing
    {
        /// <summary>
        /// The yaw for the game's <paramref name="angle"/>: the angle itself when the game counts clockwise,
        /// otherwise 360 - angle (angle 0 steps to row + 1, 90 to column - 1, 180 to row - 1, 270 to column + 1).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_step_vector")]
        public static float ToYaw(int angle, bool clockwise)
        {
            int a = Wrap(angle);
            return clockwise ? a : Wrap(360 - a);
        }

        /// <summary>The game's angle for <paramref name="yaw"/>, rounded to whole degrees, 0-359 (the reverse of <see cref="ToYaw"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_motion_update")]
        public static int FromYaw(float yaw, bool clockwise)
        {
            int y = Wrap((int)Math.Floor(yaw + 0.5f));
            return clockwise ? y : Wrap(360 - y);
        }

        /// <summary>The angle step mode snaps to when it is switched on: the nearest of 0, 90, 180, 270, halfway
        /// points going up (45 to 90, 225 to 270).</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_toggle_step_mode")]
        public static int SnapToQuarter(int angle) => (Wrap(angle) / 45 + 1) % 8 / 2 * 90;

        /// <summary>The yaw after the game adds <paramref name="turns"/> x 45 degrees to its angle (an exit's turn), 0-360.</summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "party_teleport")]
        public static float TurnYaw(float yaw, int turns, bool clockwise)
        {
            float y = yaw + (clockwise ? 45f : -45f) * turns;
            y %= 360f;
            return y < 0 ? y + 360f : y;
        }

        /// <summary>The angle <paramref name="a"/> brought into 0 to 359.</summary>
        internal static int Wrap(int a) => (a % 360 + 360) % 360;
    }
}
