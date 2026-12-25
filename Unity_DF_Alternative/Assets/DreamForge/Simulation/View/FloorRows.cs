// SPDX-License-Identifier: GPL-3.0-only
// Floor and ceiling row by row from the original's own tables, for PlayStyle.Original (docs/formats/sintab.md, "Floor and
// ceiling rows"). The fork's own way, by the walls' camera, is FloorPlane.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class FloorRows
    {
        /// <summary>One row of the plane table: where its left pixel lies (u row, v column of the texture) and the step per pixel.</summary>
        public struct PlaneRow
        {
            /// <summary>The start's fraction of a cell in 1/256 (bytes 5 and 4 of the original's six-byte entry).</summary>
            public byte U, V;
            /// <summary>The step per pixel in 1/65536 of a cell (words at 2 and 0).</summary>
            public ushort DU, DV;
        }

        /// <summary>
        /// The plane table for <paramref name="facing"/>: per row from the window's edge to the horizon, the start of the
        /// row's left pixel (floor_hm along the facing turned 32 degrees to the left) and its step to the right
        /// (floor_dl across the facing), from the quarter-wave sine of SINTAB.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "view_build_plane_table")]
        [PortedFrom("menzo-code2", "0x0004bcb4, 0x0004bd9c")]
        public static PlaneRow[] Table(ViewTables t, int facing, bool ceiling = false)
        {
            short[] hm = ceiling ? t.CeilingHm : t.FloorHm, dl = ceiling ? t.CeilingDl : t.FloorDl;
            int a = 0x168 - facing;
            int b = a - 0x20;
            if (b < 0) b += 0x168;
            int c1 = PlaneSin(b - 0x10E, t), c2 = PlaneSin(b, t);
            a += 0x5A;
            if (a >= 0x168) a -= 0x168;
            int c3 = PlaneSin(a - 0x10E, t), c4 = PlaneSin(a, t);
            var rows = new PlaneRow[ViewTables.PlaneRows];
            for (int i = 0; i < rows.Length; i++)
                rows[i] = new PlaneRow { U = (byte)Mul13(c1, hm[i]), V = (byte)Mul13(c2, hm[i]), DU = Mul13(c3, dl[i]), DV = Mul13(c4, dl[i]) };
            return rows;
        }

        /// <summary>
        /// Sine of <paramref name="a"/> degrees from the low word of SINTAB's quarter wave, (entry + 1) >> 2 (so 0x4000
        /// is about 1), negated in the second half turn.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "plane_sin")]
        static int PlaneSin(int a, ViewTables t)
        {
            while (a < 0) a += 0x168;
            if (a >= 0x168) a -= 0x168;
            int i = a, q = 0;
            if (a >= 0x10E) { q = 3; i = 0x168 - a; }
            else if (a >= 0xB4) { q = 2; i = a - 0xB4; }
            else if (a >= 0x5A) { q = 1; i = 0xB4 - a; }
            uint r = ((uint)(t.Sine[i] & 0xFFFF) + 1) >> 2;
            if ((q & 2) != 0) r = 0u - r;
            return (int)r;
        }

        /// <summary>The low 16 bits of (c * t) >> 13, c and t signed 16-bit.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "plane_mul13")]
        static ushort Mul13(int c, short t) => (ushort)((uint)((short)c * t) >> 13);

        /// <summary>
        /// Draws the floor (from the window's bottom row up) or the ceiling (from the top row down). Pixel x of row i reads
        /// texel t[u >> 10][v >> 10] at u = start + (x + 4)
        /// steps (16 bits), the start being the row's byte plus the party's fraction (top 8 bits) times 256; after the
        /// first 0x50 rows two pixels share a texel (x rounded down to even). The texel minus the row's shade, as a byte,
        /// is the palette index (the planar runs of view_draw_textured_plane, one plane of four pixel columns per run).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "view_draw_textured_plane, plane_row, plane_run")]
        public static void Draw(IndexedCanvas c, PlaneRow[] table, IndexedImage texture, RowShade shades, bool ceiling, int partyX, int partyY)
        {
            int subRow = (partyY & 0xFFFF) >> 8, subCol = (partyX & 0xFFFF) >> 8;
            var t = texture.Pixels;
            for (int i = 0; i < ViewTables.PlaneRows; i++)
            {
                var e = table[i];
                uint u = (uint)(byte)(e.U + subRow) << 8, v = (uint)(byte)(e.V + subCol) << 8;
                int row = (ceiling ? i : ViewBackdrop.Size - 1 - i) * c.Width, shade = ceiling ? shades.CeilingRow(i) : shades.FloorRow(i);
                for (int x = 0; x < ViewBackdrop.Size; x++)
                {
                    int k = (i < ViewBackdrop.FullDetailRows ? x : x & ~1) + 4;
                    uint uu = (uint)(u + k * e.DU) & 0xFFFF, vv = (uint)(v + k * e.DV) & 0xFFFF;
                    c.Px[row + x] = shades.Colour(t[(uu >> 10) << 6 | (vv >> 10)], shade);
                }
            }
        }
    }
}
