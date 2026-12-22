// SPDX-License-Identifier: GPL-3.0-only
// Clicks on the walls of a game whose cell records hold the area to click (Menzoberranzan): the wall point under a click
// and the rectangle of a switch or lock. Strahd's Possession's areas are tables of its program (ClickTables).
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class RecordClicks
    {
        /// <summary>
        /// Whether (<paramref name="row"/>, <paramref name="column"/>) of wall texture <paramref name="texture"/> hits the
        /// switch or lock <paramref name="record"/> of the current level: the texture is the one the wall type of the
        /// record's cell has on the record's side and half, and the point lies in the record's rectangle, edges included.
        /// The same texture on another side of the cell counts too, as in the original.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00035b5c, 0x00035d34, 0x000391ec")]
        public static bool Hit(GameState g, CellRecord record, int texture, int row, int column)
        {
            var lv = g.Here.Data;
            if (record.X >= lv.Width || record.Y >= lv.Height || record.Face > 3) return false;
            int type = lv.WordAt(record.X + lv.Width * record.Y) & 0x3f;
            var types = lv.HeaderAt(record.X, record.Y).WallTypes;
            if (type >= types.Length) return false;
            var f = types[type].Faces[record.Face];
            int own = record.Row == 0 ? f.UpperLeft : record.Row == 1 ? f.UpperRight : record.Row == 2 ? f.LowerLeft : f.LowerRight;
            return texture == own
                && row >= record.ClickRow && row <= record.ClickRow + record.ClickRows
                && column >= record.ClickColumn && column <= record.ClickColumn + record.ClickColumns;
        }

        /// <summary>
        /// The wall point under screen row <paramref name="row"/>, view column <paramref name="column"/> (counted from the
        /// view's first) in the columns of the last cast (<see cref="SightCast.WallAt"/>): its texture number (wall set),
        /// the texture row (0 to 191) and the column in the half face (0 to 63). False when there is none, when it is drawn
        /// smaller than <see cref="ClickTables.NearWall"/>, or when the row is above or below the wall.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0003713c")]
        public static bool PointAt(GameState g, int row, int column, out WallPoint p)
        {
            p = default;
            if (g.Rays.Level != g.Level || column < 0 || column >= g.Rays.Columns.Length) return false;
            var wall = SightCast.WallAt(g, column);
            int size = wall.Height / 8;
            if (size < g.Clicks.NearWall) return false;
            bool twoRows = g.Here.Data.HeaderOf(wall.Cell).TwoRowsFlag == 0;
            int k = TextureRow(g, size, row, twoRows);
            if (k < 0) return false;
            bool upper = twoRows && k <= ViewTables.WallTextureRows;
            p = new WallPoint
            {
                Texture = upper ? wall.Overlay : wall.Wall,
                Row = twoRows && !upper ? k - ViewTables.WallTextureRows : k,
                Position = wall.Position >> 6,
                CellX = wall.Cell % g.Here.Data.Width,
                CellY = wall.Cell / g.Here.Data.Width,
            };
            return p.Row < ViewTables.WallTextureRows;
        }

        // The texture row of screen row `row` on a wall of tile size `size`, counted from the top of its upper row; -1 off the wall.
        static int TextureRow(GameState g, int size, int row, bool twoRows)
        {
            const int Rows = ViewTables.WallTextureRows;
            var view = View(g);
            int height = Math.Max(2 * size, 2);
            int top = (view.H - 3 * height) / 2 + view.Y + ((g.PartyHeight != 0 ? g.PartyHeight : ViewTables.EyeStanding) * height + Rows / 2) / Rows;
            if (twoRows) top -= height;
            if (row < top) return -1;
            int last = twoRows ? 2 * Rows : Rows;
            for (int k = 0; k <= last; k++)
                if (row < (height * k + Rows / 2) / Rows + top) return k;
            return -1;
        }

        /// <summary>The box of the 3D view in the game's controls.</summary>
        static ScreenBox View(GameState g)
        {
            if (g.Controls != null)
                foreach (var a in g.Controls.Areas)
                    if (a.Action == ScreenAction.View) return a.Box;
            return new ScreenBox(WorldClicks.ViewColumn0, MovePanel.ViewRow0, 256, 256);
        }
    }
}
