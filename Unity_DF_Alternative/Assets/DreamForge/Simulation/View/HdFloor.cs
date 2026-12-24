// SPDX-License-Identifier: GPL-3.0-only
// HD pictures of the floor's and the ceiling's tile in the 3D window: where a point of the window lies on the tile
// (docs/formats/sintab.md, "Floor and ceiling rows"; docs/hd-textures.md).
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The original's floor or ceiling as a plane without steps. The row tables follow K / (h - i) for row i from the
    /// window's edge, the depth of a pinhole camera whose horizon lies h rows from the edge, rounded to whole numbers
    /// (<see cref="ViewBackdrop.TableRow"/>); this takes h and the two K out of the tables, so that a point between the
    /// original's rows and columns has its place too. At the middle of an original pixel it gives the texel the original
    /// reads there to within the original's own rounding. The shader HdFloor computes <see cref="At"/> for every screen
    /// pixel from <see cref="Lines"/>.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "HD pictures of floor and ceiling; the original draws its 64 x 64 tiles")]
    public readonly struct HdFloorPlane
    {
        /// <summary>The horizon's distance from the window's edge, in rows.</summary>
        public readonly double Horizon;
        /// <summary>Cells times rows from the horizon: to the row's left start (floor_hm) and across per column (floor_dl).</summary>
        public readonly double Start, Step;

        /// <summary>The columns the original starts to the left of the window's first (ViewBackdrop.DrawPlane: x + 4).</summary>
        public const int ColumnsBefore = 4;
        /// <summary>
        /// What the original's cutting to whole numbers takes off a place on the average, in cells: half of 1/256 each for
        /// the row's start and for the party's fraction.
        /// </summary>
        public const double Cut = 1.0 / 256;
        /// <summary>Degrees from the facing to the row's left start (ViewBackdrop.BuildPlaneTable).</summary>
        const double StartDegrees = 32;

        HdFloorPlane(double horizon, double start, double step)
        {
            Horizon = horizon;
            Start = start;
            Step = step;
        }

        /// <summary>
        /// The plane of the tables <paramref name="hm"/> and <paramref name="dl"/> (floor_hm, floor_dl): 1 / dl falls evenly
        /// towards the horizon, by the line with the least error over all rows, and hm is the same many times dl
        /// everywhere (one horizon for both, or straight lines on the tile would bend). False when the tables don't grow
        /// towards the horizon.
        /// </summary>
        public static bool TryFit(short[] hm, short[] dl, out HdFloorPlane plane)
        {
            plane = default;
            // 1 / dl = a - b i; M rounds its distances to the horizon, 1 / dl, to whole numbers, so every row counts alike
            double si = 0, sii = 0, y = 0, yi = 0, ratio = 0;
            const int n = ViewTables.PlaneRows;
            for (int i = 0; i < n; i++)
            {
                if (dl[i] <= 0 || hm[i] <= 0) return false;
                double t = 1.0 / dl[i];
                si += i; sii += (double)i * i;
                y += t; yi += t * i;
                ratio += (double)hm[i] / dl[i];
            }
            double b = (si * y - n * yi) / (n * sii - si * si), a = (y + b * si) / n;
            if (!(b > 0) || a / b <= n) return false;
            double k = 1 / b;
            plane = new HdFloorPlane(a / b, k * (ratio / n) / 128, k / 32768);
            return true;
        }

        /// <summary>Rows from the window's edge, as <see cref="At"/> counts them, to the horizon.</summary>
        public double HorizonRow => Horizon + 0.5;

        /// <summary>
        /// For <paramref name="facing"/> (the game's degrees, also between two whole ones): the place of the window's left
        /// edge and the step per column on the tile, each times the rows from the horizon (<see cref="HorizonRow"/>); u down
        /// the tile's rows, v along its columns, in cells from the party.
        /// </summary>
        public (double LeftU, double LeftV, double StepU, double StepV) Lines(double facing)
        {
            double a = (360 - facing) * Math.PI / 180, b = a - StartDegrees * Math.PI / 180;
            double du = -Math.Sin(a) * Step, dv = Math.Cos(a) * Step;
            const double left = ColumnsBefore - 0.5;     // a pixel's place is its middle's
            return (Math.Cos(b) * Start + left * du, Math.Sin(b) * Start + left * dv, du, dv);
        }

        /// <summary>
        /// The place on the tile, in cells, of the window's point <paramref name="column"/> from the left and
        /// <paramref name="row"/> from the plane's edge of the window (the bottom for the floor, the top for the ceiling;
        /// below 0 beyond it), both continuous: the original's pixel x of row i has its middle at x + 0.5 and i + 0.5. The
        /// party is at <paramref name="x"/>, <paramref name="y"/> in cells.
        /// </summary>
        public (double U, double V) At(double column, double row, double facing, double x, double y)
        {
            var (lu, lv, du, dv) = Lines(facing);
            double depth = 1 / (HorizonRow - row);
            return (y - Cut + depth * (lu + column * du), x - Cut + depth * (lv + column * dv));
        }
    }

    /// <summary>Which of the two planes an HD picture may cover.</summary>
    [NotOriginal(NotOriginalKind.Addition, "HD pictures of floor and ceiling; the original draws its 64 x 64 tiles")]
    public static class HdFloor
    {
        /// <summary>Whether <see cref="ViewBackdrop.Draw(ViewBackdrop.Scene)"/> draws the floor's tile, not a colour.</summary>
        public static bool DrawsFloor(ViewBackdrop.Scene s) => s.FloorsOn && s.Floor != null;

        /// <summary>Whether <see cref="ViewBackdrop.Draw(ViewBackdrop.Scene)"/> draws the ceiling's tile: no sky, no colour in its place.</summary>
        public static bool DrawsCeiling(ViewBackdrop.Scene s) =>
            s.CeilingFill < 0 && s.Header.Sky == ViewLayout.NoSky && s.CeilingOn && s.Ceiling != null;
    }
}
