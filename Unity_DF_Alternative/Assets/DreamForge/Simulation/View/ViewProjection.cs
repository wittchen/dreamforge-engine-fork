// SPDX-License-Identifier: GPL-3.0-only
// The original's 3D projection as camera values (docs/formats/sintab.md, "Projection").
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>Where the eye of the 3D view sits relative to the party (a switch, docs/architecture.md "Switches").</summary>
    public enum EyePlacement
    {
        /// <summary>As the original: <see cref="ViewProjection.EyeBehind"/> cells behind the party.</summary>
        Original,
        /// <summary>On the party's own position: near things look larger, and the wall behind the party never shows.</summary>
        [NotOriginal(NotOriginalKind.Addition, "a modern choice: the eye in the party instead of behind it")]
        InParty,
    }

    /// <summary>
    /// The original's projection over its square 3D window, in the terms of a camera: focal lengths as the projection
    /// matrix's m00 and m11 (half the window divided by the tangent of half the view angle), the eye's height as a
    /// fraction of one wall and its distance behind the party in cells. The world's cell size and wall height are the
    /// engine's (they may differ from the original's proportions); the vertical focal length is scaled so that a wall
    /// covers as many rows as in the original.
    /// </summary>
    public readonly struct ViewProjection
    {
        /// <summary>m00: horizontal focal length over half the window's width.</summary>
        public readonly double FocalX;
        /// <summary>m11: vertical focal length over half the window's height.</summary>
        public readonly double FocalY;
        /// <summary>Eye height as a fraction of one wall.</summary>
        public readonly double EyeHeight;
        /// <summary>How far the eye sits behind the party, in cells.</summary>
        public readonly double EyeBehind;

        public ViewProjection(double focalX, double focalY, double eyeHeight, double eyeBehind)
        {
            FocalX = focalX;
            FocalY = focalY;
            EyeHeight = eyeHeight;
            EyeBehind = eyeBehind;
        }

        /// <summary>Full horizontal view angle in degrees.</summary>
        public double HorizontalDegrees => 2 * Math.Atan(1 / FocalX) * 180 / Math.PI;
        /// <summary>Full vertical view angle in degrees.</summary>
        public double VerticalDegrees => 2 * Math.Atan(1 / FocalY) * 180 / Math.PI;

        /// <summary>
        /// The projection of the view tables for a world whose cells are <paramref name="cellSize"/> wide and whose walls
        /// are <paramref name="wallHeight"/> high. A wall texture at depth D cells covers WallRows / D rows, and a point
        /// across at L cells sits FocalColumns * L / D columns from the middle (revenloft-re src/engine/view/vmath.c
        /// view_hit_column_height, view_project_point). The eye stands at 5/8 of the wall: a wall of s rows runs from
        /// 3/8 s above the horizon to 5/8 s below (src/engine/view/raycast.c scale_direct). It sits EyeBehind / 65536
        /// cells behind the party (raycast.c view_cast); <see cref="EyePlacement.InParty"/> puts it on the party.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "view_cast, scale_direct")]
        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "view_hit_column_height, view_project_point")]
        public static ViewProjection FromTables(ViewTables t, double cellSize, double wallHeight, EyePlacement eye = EyePlacement.Original)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (cellSize <= 0 || wallHeight <= 0) throw new ArgumentOutOfRangeException(nameof(cellSize), "cell and wall must be larger than 0");
            double half = t.Columns / 2.0;
            return new ViewProjection(
                focalX: t.FocalColumns / half,
                focalY: t.WallRows * (cellSize / wallHeight) / half,
                eyeHeight: EyeHeightOf(t),
                eyeBehind: eye == EyePlacement.InParty ? 0 : t.EyeBehind / (double)ViewTables.OneCell);
        }

        /// <summary>
        /// The eye's height as a fraction of one wall texture above the floor: 5/8 in S; in M from the eye the tables are
        /// for, whose zero lies half a wall texture below the floor (116/192 standing, 1 1/2 at the highest).
        /// </summary>
        [PortedFrom("menzo-code2", "0x0005172c")]
        public static double EyeHeightOf(ViewTables t) =>
            t.Eye == 0 ? EyeFraction : (t.Eye - ViewTables.WallTextureRows / 2) / (double)ViewTables.WallTextureRows;

        /// <summary>The eye's height as a fraction of one wall: 5/8 (revenloft-re src/engine/view/raycast.c scale_direct).</summary>
        public const double EyeFraction = 5.0 / 8.0;
    }
}
