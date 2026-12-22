// SPDX-License-Identifier: GPL-3.0-only
// Wall faces that draw nothing (texture number 0x93): the ray still ends at the cell and the cell still blocks, but the
// column shows no wall, so floor and ceiling (or the sky) run on to the horizon there.
// Ported from revenloft-re (commit 10017b3) src/engine/view/raycast.c; see docs/formats/levels.md, "Drawing a wall type (S)".
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// One face that draws nothing: the open or door cell (X, Y) it is seen from, and the step (Dx, Dy) to the wall
    /// cell it belongs to.
    /// </summary>
    public struct EmptyFace
    {
        public int X, Y, Dx, Dy;
    }

    public static class EmptyFaces
    {
        static readonly (int dx, int dy)[] Sides = { (0, -1), (0, 1), (-1, 0), (1, 0) };

        /// <summary>
        /// The faces of a level that draw nothing, under <paramref name="rule"/> (the level layout's EmptyFaces; none for
        /// LeftOut). Every side of an open cell or door cell that borders a wall cell inside the map which is not a door
        /// cell, as the level geometry places wall faces, whose texture (with door frame and switch offset,
        /// DoorLeaves.Face) is LevelTextures.Nothing.
        /// </summary>
        /// <param name="doorCells">Wall cells that are doors (or leaf cells): they count as open, as in the level geometry.</param>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "column_fill, draw_run")]
        public static List<EmptyFace> Find(CellObjects objects, LevelTextures textures, ICollection<(int x, int y)> doorCells,
                                           EmptyFaceFill rule)
        {
            var result = new List<EmptyFace>();
            if (rule == EmptyFaceFill.LeftOut || textures == null) return result;
            var lv = objects.Level;
            for (int y = 0; y < lv.Height; y++)
            for (int x = 0; x < lv.Width; x++)
            {
                if (!lv.At(x, y).IsOpen && !doorCells.Contains((x, y))) continue;
                foreach (var (dx, dy) in Sides)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= lv.Width || ny >= lv.Height) continue;
                    if (lv.At(nx, ny).IsOpen || doorCells.Contains((nx, ny))) continue;
                    int face = LevelTextures.FaceTowards(-dx, -dy);
                    var src = DoorLeaves.Face(objects, nx, ny, face);
                    // Row 0, the only texture across: the number that draws nothing only comes with the texture-table
                    // header, whose walls are one row high with one texture across a face (Formats/LevelTextures).
                    if (textures.At(nx, ny).WallEntry(src.WallType, face, 0, 0, src.Offset) != LevelTextures.Nothing) continue;
                    result.Add(new EmptyFace { X = x, Y = y, Dx = dx, Dy = dy });
                }
            }
            return result;
        }
    }
}
