// SPDX-License-Identifier: GPL-3.0-only
// The original's distance shading of walls: the shade pair of a wall column by its drawn size (docs/formats/sintab.md,
// "Shading").
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// How dark the original draws a wall column: its drawn size picks a dithered pair of shade steps from the wall
    /// shade table (<see cref="RowShade.Walls"/>); the steps alternate from row to row, and odd columns swap them. A step
    /// is subtracted from the palette index.
    /// </summary>
    public static class WallShade
    {
        /// <summary>The nearest depth a wall column is sized for (16.16 cells): nearer hits count as this.</summary>
        public const int NearestDepth = 0x1680;

        /// <summary>The largest shade step (both bytes of a pair are capped together at 0x808).</summary>
        public const int MostSteps = 9;

        /// <summary>
        /// The drawn size in rows of a wall column at <paramref name="depth"/> along the view (16.16 cells): the
        /// projected height view_param_a / (depth >> 8), rounded down to whole 8ths, halved.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "view_hit_column_height")]
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "draw_run")]
        public static int Size(ViewTables t, int depth)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (depth < NearestDepth) depth = NearestDepth;
            int height = (t.WallScale / (depth >> 8)) & 0xFFFF;
            return (height & 0xFFF8) >> 1;
        }

        /// <summary>
        /// The shade pair of a wall column of <paramref name="size"/> rows: the low byte for its first row, the high byte
        /// for the next. Sizes beyond the table take the last entry; the cell's <paramref name="shadeClass"/> (map word
        /// bits 14-15) lightens by as many steps, with the 16-bit subtraction of the original (a borrow from the low byte
        /// darkens the high byte by one, and a byte below 0 becomes 0). Odd columns swap the bytes; the textures
        /// <see cref="ViewLayout.UnshadedWallFirst"/> to <see cref="ViewLayout.UnshadedWallLast"/> take entry 0 unswapped.
        /// The pair is capped at 0x808 as one 16-bit number.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "draw_run")]
        public static int Pair(RowShade s, int size, int shadeClass, bool oddColumn, bool unshadedTexture)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            int sh = s.Walls[0];
            if (!unshadedTexture)
            {
                sh = s.Far;
                if (size < s.Walls.Length)
                {
                    int v = shadeClass & 0xFF;
                    sh = (s.Walls[size] - (v << 8 | v)) & 0xFFFF;
                    if ((sh & 0x8000) != 0) sh &= 0x00FF;
                    if ((sh & 0x0080) != 0) sh &= 0xFF00;
                }
                if (oddColumn) sh = (sh & 0xFF) << 8 | sh >> 8;
            }
            if (sh > 0x808) sh = 0x808;
            return sh;
        }

        /// <summary>True when <paramref name="texture"/> (RES4 entry) is drawn with entry 0 of the table whatever its size.</summary>
        public static bool Unshaded(ViewLayout v, int texture) =>
            v != null && texture >= v.UnshadedWallFirst && texture <= v.UnshadedWallLast;

        /// <summary>
        /// The first window row of a wall column of <paramref name="size"/> rows, 0 when it is cut at the top: the row
        /// that takes the pair's low byte; the bytes alternate from there.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "scale_direct")]
        [NotOriginal(NotOriginalKind.Inferred, "the original sizes up to the shade table's end are drawn by scalers compiled into SINTAB; they are taken to alternate from the column's top row as scale_direct does")]
        public static int Top(int size) => Math.Max(0, ((0x100 - size) >> 1) + (size >> 3));

        /// <summary>
        /// The pairs as a table for the presentation: for every size 0 to the table's end, then one entry for larger
        /// sizes and one for the unshaded textures, the even column's pair and then the odd column's, low byte first
        /// (4 bytes per entry).
        /// </summary>
        public static byte[] Table(RowShade s, int shadeClass)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            int entries = s.Walls.Length + 2;
            var o = new byte[entries * 4];
            for (int i = 0; i < entries; i++)
            {
                bool unshaded = i == entries - 1;
                int size = unshaded ? 0 : i;
                int even = Pair(s, size, shadeClass, oddColumn: false, unshaded);
                int odd = Pair(s, size, shadeClass, oddColumn: true, unshaded);
                o[4 * i] = (byte)even; o[4 * i + 1] = (byte)(even >> 8);
                o[4 * i + 2] = (byte)odd; o[4 * i + 3] = (byte)(odd >> 8);
            }
            return o;
        }
    }
}
