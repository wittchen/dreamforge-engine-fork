// SPDX-License-Identifier: GPL-3.0-only
// Mouse look's tilt as a shift of the original's picture (docs/architecture.md, "Presentation").
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// Mouse look tilts the view by shifting the picture up or down; the camera stays level as in the original, so walls
    /// stay upright and the floor and ceiling picture behind the view (<see cref="ViewBackdrop"/>) moves with the walls.
    /// The shift is counted in rows of the original's 256-row window, positive for looking down (the picture moves
    /// up): a point at row y of the shifted view shows the original's row y + shift, so its centre shows row
    /// 128 + shift. It stops where the centre would leave the original's window, so the view never looks further up or
    /// down than the original shows.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "mouse look tilts by shifting the picture; the original's view never tilts")]
    public static class ViewShift
    {
        /// <summary>Half the original's window: the rows from its centre to its edge.</summary>
        public const int HalfWindow = ViewBackdrop.Size / 2;
        /// <summary>The largest shift: the centre stays on a row of the original's window (row 1 or 255).</summary>
        public const int MaxRows = HalfWindow - 1;

        /// <summary>
        /// The shift for looking <paramref name="pitchDegrees"/> down (negative: up) through a projection whose vertical
        /// focal length (projection matrix m11) is <paramref name="focalY"/>: the direction at that angle comes to the
        /// centre. Limited to ±<see cref="MaxRows"/>.
        /// </summary>
        public static double Rows(double pitchDegrees, double focalY) =>
            Math.Clamp(HalfWindow * Math.Tan(pitchDegrees * Math.PI / 180) * focalY, -MaxRows, MaxRows);

        /// <summary>How far mouse look can look up or down, in degrees, before the centre leaves the original's window.</summary>
        public static double MaxPitchDegrees(double focalY) => Math.Atan(MaxRows / (double)HalfWindow / focalY) * 180 / Math.PI;

        /// <summary><paramref name="pitchDegrees"/> held within ±<see cref="MaxPitchDegrees"/>.</summary>
        public static double ClampPitch(double pitchDegrees, double focalY)
        {
            double max = MaxPitchDegrees(focalY);
            return Math.Clamp(pitchDegrees, -max, max);
        }

        /// <summary>
        /// What the shift takes off the projection matrix's m12: the picture moves by <paramref name="rows"/> of the
        /// window's 256, and the window spans 2 in the matrix's screen coordinates.
        /// </summary>
        public static double MatrixOffset(double rows) => rows / HalfWindow;
    }
}
