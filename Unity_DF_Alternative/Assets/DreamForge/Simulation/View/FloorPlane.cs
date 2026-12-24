// SPDX-License-Identifier: GPL-3.0-only
// Where a point of the 3D window lies on the floor or the ceiling (docs/formats/sintab.md, "Floor and ceiling rows").
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The floor or the ceiling as the camera of the 3D view sees it, the one that draws the walls and the things
    /// (<see cref="ViewProjection"/>): the row r rows from the horizon shows what lies <see cref="ViewTables.WallRows"/>
    /// times the eye's distance from the plane, over r, cells in front of the eye, and a column c columns from the middle
    /// c / <see cref="ViewTables.FocalColumns"/> of that to the side. The original's pixels (<see cref="ViewBackdrop"/>)
    /// and the HD pictures (shader HdFloor) both take their places from here.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: floor and ceiling follow the camera that draws the walls and the things, in all three games, with and without HD pictures; " +
                                           "the original's row tables have a scale and a centre of their own, so its floor slides under everything while the party walks and turns")]
    public readonly struct FloorPlane
    {
        /// <summary>Rows from the window's edge, the bottom for the floor and the top for the ceiling, to the horizon.</summary>
        public const int HorizonRow = ViewBackdrop.Size / 2;

        /// <summary>The eye's place, in cells: u along the level's rows and down the tile's, v along the columns of both.</summary>
        public readonly double EyeU, EyeV;
        /// <summary>From the eye to the window's left edge, and the step per column, in cells times rows from the horizon.</summary>
        public readonly double LeftU, LeftV, StepU, StepV;

        /// <summary>The floor of <paramref name="s"/>, or its <paramref name="ceiling"/> on top of the level's one or two rows of walls.</summary>
        public FloorPlane(ViewBackdrop.Scene s, bool ceiling)
        {
            var t = s.Tables;
            double eye = ViewProjection.EyeHeightOf(t), away = (ceiling ? LevelTextures.Rows(s.Header) - eye : eye) * t.WallRows;
            double a = s.Facing * Math.PI / 180, sin = Math.Sin(a), cos = Math.Cos(a);      // forwards is (cos, -sin) in (u, v), to the right (sin, cos)
            EyeU = s.PartyY / (double)ViewTables.OneCell - cos * s.EyeBehind;
            EyeV = s.PartyX / (double)ViewTables.OneCell + sin * s.EyeBehind;
            StepU = sin * away / t.FocalColumns;
            StepV = cos * away / t.FocalColumns;
            LeftU = cos * away - t.Columns / 2.0 * StepU;
            LeftV = -sin * away - t.Columns / 2.0 * StepV;
        }

        /// <summary>
        /// The place, in cells, that the window's point <paramref name="column"/> from the left and <paramref name="row"/>
        /// from the plane's edge of the window shows (below 0 beyond that edge). Both are continuous: the pixel x of row i
        /// has its middle at x + 0.5 and i + 0.5.
        /// </summary>
        public (double U, double V) At(double column, double row)
        {
            double near = 1 / (HorizonRow - row);
            return (EyeU + near * (LeftU + column * StepU), EyeV + near * (LeftV + column * StepV));
        }
    }
}
