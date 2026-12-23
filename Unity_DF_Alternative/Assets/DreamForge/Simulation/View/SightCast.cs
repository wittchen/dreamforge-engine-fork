// SPDX-License-Identifier: GPL-3.0-only
// The sight of a game whose rays go on behind see-through walls and whose wall faces hold two textures side by side
// (Menzoberranzan): per column of the 3D window the walls its ray meets, and the map's "in view" and "seen" marks.
// Strahd's Possession's rays are in RayCast.cs; the column records, the state they are left in and the camera are shared.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class SightCast
    {
        /// <summary>The texture number of a column that shows no wall.</summary>
        public const int NoTexture = -1;
        /// <summary>The depth limit when no wall was met.</summary>
        public const int NoDepth = 0x2000;

        /// <summary>The nearest depth a wall is projected at.</summary>
        const int NearestDepth = 0x1680;
        const int InView = 0x40, Leaf = 0x80, SeeThrough = 0x200, Seen = 0x400, Illusion = 0x800;

        /// <summary>
        /// Casts one ray per column of the 3D window from the party's eye and fills <see cref="GameState.Rays"/>: the camera,
        /// the first wall that ends the ray (<see cref="RayCastState.Columns"/>) and the nearest see-through wall before it
        /// (<see cref="RayCastState.Near"/>). Marks the cells the rays cross as in view and seen, and the party's cell and
        /// the eight around it as in view. A wall type that shows nothing (<see cref="LevelLayout.NothingWallType"/>) ends its
        /// ray without a wall; the doors of the picture-door wall set count as closed until they are fully open.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00049e58, 0x000495dc, 0x00048f30, 0x000490f4, 0x000492b4, 0x0004944c, 0x0004d000")]
        [OriginalBug("DF-E220", "a ray leaving through the map's left or right edge went on in the row before or after, and the marks around a party at the edge fell there too (only the cell index was tested)",
                     "the ray ends at either edge, and only cells of the map are marked", "0x000495dc, 0x00049e58")]
        [NotOriginal(NotOriginalKind.Addition, "the second see-through wall of a column is not kept (only the drawing reads it, and the presentation draws the walls themselves); " +
                                               "the light by a face's direction is not in the column's shade but in GameState.FaceLight")]
        public static void Cast(GameState g)
        {
            var lv = g.Here.Data;
            var t = g.View;
            var s = g.Rays;
            if (s.Columns.Length != t.Columns) s.Columns = new ViewColumn[t.Columns];
            if (s.Near.Length != t.Columns) s.Near = new ViewColumn[t.Columns];
            for (int i = 0; i < lv.Cells.Length; i++) lv.SetWordAt(i, lv.WordAt(i) & ~InView);
            for (int y = (g.PartyY >> 16) - 1; y <= (g.PartyY >> 16) + 1; y++)
                for (int x = (g.PartyX >> 16) - 1; x <= (g.PartyX >> 16) + 1; x++)
                    if (Inside(lv, x, y)) Mark(lv, y * lv.Width + x, InView);

            int sin = t.Sine[g.Facing], cos = t.Sine[g.Facing + 90];
            int originY = InsideCell(g.PartyY - FixedMath.MulTrig(t.EyeBehind, cos));
            int originX = InsideCell(g.PartyX + FixedMath.MulTrig(t.EyeBehind, sin));
            s.Camera = new ViewCamera(originX, originY, sin, cos, t.MiddleColumn, t.FocalColumns, t.WallScale);
            s.Level = g.Level;
            s.Frames++;
            s.MaxDepth = NoDepth;
            bool sees = PartyInventory.SeesHidden(g), invisible = PartyInventory.SeesInvisible(g);
            if (invisible != s.SeesInvisible)
            {
                s.SeesInvisible = invisible;
                g.FiguresChanged++;
            }
            if (sees != s.SeesHidden)
            {
                s.SeesHidden = sees;
                g.FiguresChanged++;
                if (g.ViewLayout != null && g.ViewLayout.IllusionsHalfSeen) g.WallsChanged++;
            }
            for (int column = 0; column < t.Columns; column++) CastColumn(g, column);
        }

        /// <summary>An eye exactly on a cell's edge stands a hair inside the cell.</summary>
        static int InsideCell(int v) => (v & 0xFFFF) == 0 ? v + 1 : v;

        static bool Inside(Level lv, int x, int y) => x >= 0 && y >= 0 && x < lv.Width && y < lv.Height;

        static void Mark(Level lv, int cell, int bits) => lv.SetWordAt(cell, lv.WordAt(cell) | bits);

        // One ray. Two crossings run along it: with the next row's edge (its column x) and with the next column's edge (its
        // row y); a compare of whole cells picks the nearer one.
        static void CastColumn(GameState g, int column)
        {
            var lv = g.Here.Data;
            var s = g.Rays;
            var none = new ViewColumn { Overlay = NoTexture, Wall = NoTexture };
            s.Columns[column] = s.Near[column] = none;

            int[] tan = g.View.Tangent;
            int a = (g.View.ColumnAngles[column] + g.Facing * 10) % 3600;
            if (a < 0) a += 3600;
            int quadrant = a / 900, part = a % 900;
            int rowStep = quadrant == 0 || quadrant == 3 ? 1 : -1, colStep = quadrant < 2 ? -1 : 1;
            bool even = (quadrant & 1) == 0;
            int perCol = rowStep * tan[even ? 899 - part : part], perRow = colStep * tan[even ? part : 899 - part];

            int originX = s.Camera.OriginX, originY = s.Camera.OriginY;
            int toCol = originX & 0xFFFF, toRow = originY & 0xFFFF;         // the fraction up to the first edge
            int y = originY + FixedMath.MulFrac(perCol, colStep < 0 ? toCol : -toCol);
            int x = originX + FixedMath.MulFrac(perRow, rowStep < 0 ? toRow : -toRow);
            int row = (originY >> 16) + rowStep, col = (originX >> 16) + colStep;

            bool atRow = !(colStep < 0 ? x >> 16 <= col : x >> 16 >= col);
            int most = g.ViewLayout?.RayCells ?? 0;
            for (int cells = 1; most == 0 || cells <= most; cells++)
            {
                int cx = atRow ? x >> 16 : col, cy = atRow ? row : y >> 16;
                if (!Inside(lv, cx, cy)) return;
                int cell = cy * lv.Width + cx;
                Mark(lv, cell, InView | Seen);
                int word = lv.WordAt(cell);
                if ((word & 0x3F) != 0 && (!g.Rays.SeesHidden || (word & Illusion) == 0))
                {
                    var hit = (word & Leaf) != 0 ? HitLeaf(g, atRow, x, y, row, col, perRow, perCol, cell)
                                                 : HitWall(g, atRow, x, y, row, col, rowStep, colStep, cell);
                    if (hit is ViewColumn met)
                    {
                        if (met.Height < s.MaxDepth) s.MaxDepth = met.Height;
                        if ((word & SeeThrough) == 0)
                        {
                            s.Columns[column] = met;
                            return;
                        }
                        if (s.Near[column].Height == 0) s.Near[column] = met;
                    }
                }
                if (atRow)
                {
                    row += rowStep;
                    x += perRow;
                    atRow = !(colStep < 0 ? x >> 16 <= col : x >> 16 >= col);
                }
                else
                {
                    col += colStep;
                    y += perCol;
                    atRow = rowStep < 0 ? y >> 16 <= row : y >> 16 >= row;
                }
            }
        }

        // The face of a wall cell: the textures of its half, left and right as the viewer sees them.
        static ViewColumn? HitWall(GameState g, bool atRow, int x, int y, int row, int col, int rowStep, int colStep, int cell)
        {
            int face, along;
            if (atRow)
            {
                face = rowStep < 0 ? LevelTextures.FaceTowards(0, 1) : LevelTextures.FaceTowards(0, -1);
                along = rowStep < 0 ? 0xFFFF - (x & 0xFFFF) : x & 0xFFFF;
                y = (rowStep < 0 ? row + 1 : row) << 16;
            }
            else
            {
                face = colStep < 0 ? LevelTextures.FaceTowards(1, 0) : LevelTextures.FaceTowards(-1, 0);
                along = colStep < 0 ? y & 0xFFFF : 0xFFFF - (y & 0xFFFF);
                x = (colStep < 0 ? col + 1 : col) << 16;
            }
            int type = g.Here.Data.WordAt(cell) & 0x3F;
            if (type == g.Here.Data.Header.NothingWallType) return new ViewColumn { Overlay = NoTexture, Wall = NoTexture, Cell = cell };
            return Column(g, x, y, along, cell, g.Here.Data.HeaderOf(cell).WallTypes[type].Faces[face]);
        }

        // The door leaf in the middle of its cell, null when the ray misses it; its halves slide apart, so the place on the leaf moves with the door.
        static ViewColumn? HitLeaf(GameState g, bool atRow, int x, int y, int row, int col, int perRow, int perCol, int cell)
        {
            int before = atRow ? x : y, v = before + (atRow ? perRow : perCol) / 2;
            if (v >> 16 != before >> 16) return null;                // it leaves the cell before the middle
            var lv = g.Here.Data;
            int state = g.Here.Objects.DoorState(cell % lv.Width, cell / lv.Width) & 0xFFFF, reach = state;
            var layout = g.LevelLayout;
            bool pictures = layout != null && lv.Header.WallSet == layout.PictureDoorsWallSet;
            if (pictures && state != 0) reach = 0x8000;
            int at = v & 0xFFFF;
            if (reach == 0 || at > reach && at < 0x10000 - reach) return null;

            if (atRow) { x = v; y = row << 16 | 0x8000; }
            else { y = v; x = col << 16 | 0x8000; }
            int along = at < 0x8000 ? at + 0x8000 - reach : at - 0x8000 + reach;
            int face = atRow ? LevelTextures.FaceTowards(0, 1) : LevelTextures.FaceTowards(1, 0);
            var hit = Column(g, x, y, along, cell, lv.HeaderOf(cell).WallTypes[lv.WordAt(cell) & 0x3F].Faces[face]);
            if (pictures && state != 0x8000)
                hit.Wall = hit.Overlay = (along <= 0x8000 ? layout.PictureDoorLow : layout.PictureDoorHigh) + 4 - (state >> 13);
            return hit;
        }

        static ViewColumn Column(GameState g, int x, int y, int along, int cell, WallFace face)
        {
            var c = g.Rays.Camera;
            int depth = FixedMath.MulTrig(y - c.OriginY, c.Cos) - FixedMath.MulTrig(x - c.OriginX, c.Sin);
            int half = along <= 0x8000 ? 0 : 1;
            return new ViewColumn
            {
                Height = c.WallScale / (Math.Max(depth, NearestDepth) >> 8) & 0xFFFF,
                Wall = LevelTextures.Number(face, 0, half),
                Overlay = LevelTextures.Number(face, 1, half),
                Position = (along & 0x7FFF) >> 9 << 6,
                SeeThrough = (g.Here.Data.WordAt(cell) & SeeThrough) >> 9,
                Cell = cell,
            };
        }

        /// <summary>
        /// The wall a click in window column <paramref name="column"/> meets: the nearer see-through one where it is drawn at
        /// least as large as the wall behind it, else that wall.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00037328")]
        public static ViewColumn WallAt(GameState g, int column)
        {
            var far = g.Rays.Columns[column];
            var near = g.Rays.Near[column];
            return near.Height != 0 && near.Height >= far.Height ? near : far;
        }
    }
}
