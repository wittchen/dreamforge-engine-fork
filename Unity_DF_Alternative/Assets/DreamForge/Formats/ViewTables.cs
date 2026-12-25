// SPDX-License-Identifier: GPL-3.0-only
// SINTAB: the view's tables (docs/formats/sintab.md). Of the wall tiles only each size's rows-per-texel table is read
// (the click picks a texture row with it); the engine draws walls in 3D and doesn't need their pixels.
using System;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>
    /// The view tables of S's SINTAB, read from the user's own file at run time: the sine table, the floor and ceiling
    /// row tables, the view metrics (focal length, wall height, eye distance) and the shade table. M's SINTAB holds only
    /// the angles; its program works the rest out (<see cref="ParseAngles"/>). A game says in its profile which it has.
    /// </summary>
    public sealed class ViewTables
    {
        /// <summary>Byte offsets of the fixed part (revenloft-re src/res/sintab.c, sintab_load).</summary>
        public const int SineAt = 0, SineBytes = 0x708, BlockBBytes = 0xE10, FloorDlAt = 0x1518, FloorHmAt = 0x1618,
                         MetricsAt = 0x1718, Table400At = 0x1738, ShadeCountsAt = 0x1B38, ShadeTableAt = 0x1B44;
        /// <summary>Entries of the sine table: one per degree, 360 + 90 so that cos(a) = sin(a + 90) needs no wrap.</summary>
        public const int SineEntries = SineBytes / 4;
        /// <summary>Rows in each of the floor tables: one per screen row from the window's edge to the horizon.</summary>
        public const int PlaneRows = 128;
        /// <summary>One cell in the original's 16.16 coordinates.</summary>
        public const int OneCell = 0x10000;

        /// <summary>
        /// The sine table in the game's format: sign in bit 31, magnitude in the low 16 bits (0xFFFF is about 1), index in
        /// degrees. Cosine of a is entry a + 90.
        /// </summary>
        public int[] Sine { get; private set; }
        /// <summary>Floor row tables, s16 x 128 (floor_dl: step across per pixel; floor_hm: distance of the row's start).</summary>
        public short[] FloorDl { get; private set; }
        public short[] FloorHm { get; private set; }
        /// <summary>The same two tables for the ceiling: S draws it with the floor's, M has its own (<see cref="ParseAngles"/>).</summary>
        public short[] CeilingDl { get; private set; }
        public short[] CeilingHm { get; private set; }
        /// <summary>Columns of the 3D window (param1, 256 in S).</summary>
        public int Columns { get; private set; }
        public int Param2 { get; private set; }
        /// <summary>Middle column for sprites and decals (param3).</summary>
        public int MiddleColumn { get; private set; }
        public int Param4 { get; private set; }
        public int Param5 { get; private set; }
        /// <summary>How far the eye sits behind the party, in 1/65536 of a cell (view_scale).</summary>
        public int EyeBehind { get; private set; }
        /// <summary>Horizontal focal length in columns: column = middle + focal * across / depth (param7).</summary>
        public int FocalColumns { get; private set; }
        /// <summary>Wall height: rows = this / (depth >> 8) / 2, depth in 16.16 cells (view_param_a).</summary>
        public int WallScale { get; private set; }
        /// <summary>
        /// Rows of one wall texture's height at a depth of one cell: <see cref="WallScale"/> / 512 in S, whose wall is one
        /// texture; half of it in M, whose wall is two textures one above the other.
        /// </summary>
        public double WallRows { get; private set; }
        /// <summary>
        /// The eye's height the row tables are for, in texture rows above a point half a wall texture below the floor (M:
        /// 0xD4, a party on its feet); 0 in S, whose tables are fixed.
        /// </summary>
        public int Eye { get; private set; }
        /// <summary>256 s32: the ray angle of each column in tenths of a degree.</summary>
        public int[] ColumnAngles { get; private set; }
        public int TileCount { get; private set; }
        public int ShadeMax { get; private set; }
        public int Param12 { get; private set; }
        /// <summary>(ShadeMax + 1) u16, the wall shade by drawn size (gd->shade_table).</summary>
        public ushort[] ShadeTable { get; private set; }
        /// <summary>
        /// Block B: 900 s32, the tangent of 0 to 89.9 degrees in tenths of a degree as 16.16 (the ray caster's steps
        /// across one cell).
        /// </summary>
        public int[] Tangent { get; private set; }
        /// <summary>The size of the tile pool the original allocates (the s32 after the shade table); 0 when the file ends before it.</summary>
        public int PoolSize { get; private set; }
        /// <summary>
        /// Per tile size 0 to <see cref="TileCount"/>, 128 u16: the screen rows each texture row of a wall of that size
        /// covers (bytes 0x102 to 0x201 of the tile; size 0 repeats size 1). Empty when the file ends before the tiles.
        /// </summary>
        public ushort[][] RowsPerTexel { get; private set; } = Array.Empty<ushort[]>();

        /// <summary>Offset of the rows-per-texel table in a tile's data: the tile pointer is advanced by 0x204, the table read at pointer - 0x102.</summary>
        public const int RowsPerTexelAt = 0x204 - 0x102, RowsPerTexelCount = 0x80;

        /// <summary>The scale table of the original (gv->scale_table): 4 per tile size, 0 for size 0.</summary>
        public static int ScaleOf(int size) => size * 4;

        public static ViewTables Open(string path) => Parse(File.ReadAllBytes(path));

        [PortedFrom("revenloft-re", "src/res/sintab.c", "sintab_load")]
        public static ViewTables Parse(byte[] d)
        {
            if (d.Length < ShadeTableAt)
                throw new InvalidDataException($"SINTAB is {d.Length} bytes; its fixed part needs {ShadeTableAt}");
            var t = new ViewTables
            {
                Sine = new int[SineEntries],
                FloorDl = new short[PlaneRows],
                FloorHm = new short[PlaneRows],
                Columns = S32(d, MetricsAt), Param2 = S32(d, MetricsAt + 4), MiddleColumn = S32(d, MetricsAt + 8),
                Param4 = S32(d, MetricsAt + 12), Param5 = S32(d, MetricsAt + 16), EyeBehind = S32(d, MetricsAt + 20),
                FocalColumns = S32(d, MetricsAt + 24), WallScale = S32(d, MetricsAt + 28),
                ColumnAngles = new int[256],
                TileCount = S32(d, ShadeCountsAt), ShadeMax = S32(d, ShadeCountsAt + 4), Param12 = S32(d, ShadeCountsAt + 8),
            };
            for (int i = 0; i < SineEntries; i++) t.Sine[i] = S32(d, SineAt + 4 * i);
            for (int i = 0; i < PlaneRows; i++)
            {
                t.FloorDl[i] = (short)(d[FloorDlAt + 2 * i] | d[FloorDlAt + 2 * i + 1] << 8);
                t.FloorHm[i] = (short)(d[FloorHmAt + 2 * i] | d[FloorHmAt + 2 * i + 1] << 8);
            }
            t.CeilingDl = t.FloorDl;
            t.CeilingHm = t.FloorHm;
            t.WallRows = t.WallScale / 512.0;
            for (int i = 0; i < 256; i++) t.ColumnAngles[i] = S32(d, Table400At + 4 * i);
            t.Tangent = new int[BlockBBytes / 4];
            for (int i = 0; i < t.Tangent.Length; i++) t.Tangent[i] = S32(d, SineBytes + 4 * i);
            if (t.ShadeMax < 0 || ShadeTableAt + ((long)t.ShadeMax + 1) * 2 > d.Length)
                throw new InvalidDataException($"SINTAB: a shade table of {(long)t.ShadeMax + 1} entries doesn't fit in {d.Length} bytes");
            t.ShadeTable = new ushort[t.ShadeMax + 1];
            for (int i = 0; i <= t.ShadeMax; i++)
                t.ShadeTable[i] = (ushort)(d[ShadeTableAt + 2 * i] | d[ShadeTableAt + 2 * i + 1] << 8);
            if (t.Columns <= 0 || t.FocalColumns <= 0 || t.WallScale <= 0)
                throw new InvalidDataException($"SINTAB: view metrics {t.Columns} columns, focal {t.FocalColumns}, wall {t.WallScale} are not a view");
            ReadTiles(t, d, ShadeTableAt + (t.ShadeMax + 1) * 2);
            return t;
        }

        /// <summary>A game's SINTAB: the whole tables (S), or with <paramref name="anglesOnly"/> the angles alone (M).</summary>
        public static ViewTables Read(byte[] sintab, bool anglesOnly) => anglesOnly ? ParseAngles(sintab) : Parse(sintab);

        /// <summary>The size of M's SINTAB: the sine and tangent tables and the column angles for three window sizes.</summary>
        public const int AnglesBytes = SineBytes + BlockBBytes + 3 * 0x400;
        /// <summary>The window of M's largest size, the only one the engine draws: columns, and rows as many.</summary>
        const int AnglesColumns = 256;
        /// <summary>Entries of M's shade table, one per 8 of a column's projected height (a size, half that height, covers 4).</summary>
        public const int AnglesShadeSteps = 4 * (AnglesColumns / 2 - 1) + 1;
        /// <summary>Texture rows of one wall texture; the height of the eye of a party on its feet (M).</summary>
        public const int WallTextureRows = 0xC0, EyeStanding = 0xD4;

        /// <summary>
        /// M's SINTAB: the sines (one per degree) and tangents (one per tenth) as in S, then the ray angles of the columns
        /// for windows of 256, 224 and 192 columns. The metrics are the program's own constants: the focal length is
        /// 0xAF00 / 0x8000 of half the window (175 columns of 256), the wall height 1,024 times that, the eye 0x5700 behind
        /// the party. The row tables are made for a party on its feet.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000485c0, 0x00048788")]
        [NotOriginal(NotOriginalKind.Placeholder, "only the largest of the original's three window sizes, its default")]
        public static ViewTables ParseAngles(byte[] d)
        {
            if (d.Length != AnglesBytes)
                throw new InvalidDataException($"SINTAB is {d.Length} bytes; the angle tables are {AnglesBytes}");
            const int half = AnglesColumns / 2;
            var t = new ViewTables
            {
                Sine = new int[SineEntries], Tangent = new int[BlockBBytes / 4], ColumnAngles = new int[AnglesColumns],
                Columns = AnglesColumns, MiddleColumn = half - 1, EyeBehind = 0x5700,
                FocalColumns = half * 0xAF00 >> 15, ShadeTable = Array.Empty<ushort>(),
                ShadeMax = AnglesShadeSteps * 4 - 1,
            };
            t.WallScale = t.FocalColumns << 10;
            t.WallRows = t.WallScale / 1024.0;
            for (int i = 0; i < SineEntries; i++) t.Sine[i] = S32(d, 4 * i);
            for (int i = 0; i < t.Tangent.Length; i++) t.Tangent[i] = S32(d, SineBytes + 4 * i);
            for (int i = 0; i < AnglesColumns; i++) t.ColumnAngles[i] = S32(d, SineBytes + BlockBBytes + 4 * i);
            t.MakeRows(EyeStanding);
            return t;
        }

        /// <summary>The row tables for a party at height <paramref name="eye"/>; false when they are for it already, as in a game whose tables are fixed (S).</summary>
        public bool SetEye(int eye)
        {
            if (Eye == 0 || eye == 0 || eye == Eye) return false;
            MakeRows(eye);
            return true;
        }

        /// <summary>
        /// The row tables for an eye height. Each row's step across is 0x8000 over a distance to the horizon that shrinks
        /// evenly from the window's edge to 4; the distance at the edge follows from the eye, 82 for each wall texture's
        /// height. A row's start is 91 hundredths of its step.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000488b0")]
        void MakeRows(int eye)
        {
            Eye = eye;
            int up = (eye * 82 + 0x60) / WallTextureRows, down = -(((eye - WallTextureRows) * 82 + 0x60) / WallTextureRows + 0x2C);
            (CeilingDl, CeilingHm) = Rows(up + 0x2C, up + 0x28);
            (FloorDl, FloorHm) = Rows(down + 0xAE, down + 0xAA);
        }

        static (short[] dl, short[] hm) Rows(int first, int span)
        {
            short[] dl = new short[PlaneRows], hm = new short[PlaneRows];
            int n = first;
            for (int i = 0; i < PlaneRows; i++)
            {
                int step = 0x400000 / n / 128;
                dl[i] = (short)step;
                hm[i] = (short)((step * 91 + 50) / 100);
                n = (span * (PlaneRows - i - 1) + PlaneRows / 2) / PlaneRows + 4;
            }
            return (dl, hm);
        }

        // The pool size, then per tile 1..TileCount a u16 size and its bytes; of each only the rows-per-texel table is kept.
        [PortedFrom("revenloft-re", "src/res/sintab.c", "sintab_load")]
        static void ReadTiles(ViewTables t, byte[] d, int at)
        {
            if (t.TileCount <= 0 || d.Length < at + 4) return;
            t.PoolSize = S32(d, at);
            at += 4;
            if (t.TileCount > (d.Length - at) / 2) return;   // each tile needs its u16 size: a damaged count, as a file cut short
            var rows = new ushort[t.TileCount + 1][];
            for (int k = 1; k <= t.TileCount; k++)
            {
                // a file cut short in the tiles keeps the view tables before them, as one that ends before the tiles
                if (at + 2 > d.Length) return;
                int size = d[at] | d[at + 1] << 8;
                at += 2;
                if (at + size > d.Length) return;
                rows[k] = new ushort[RowsPerTexelCount];
                for (int i = 0; i < RowsPerTexelCount; i++)
                {
                    int o = RowsPerTexelAt + 2 * i;
                    if (o + 1 < size) rows[k][i] = (ushort)(d[at + o] | d[at + o + 1] << 8);
                }
                at += size;
            }
            rows[0] = rows[1];
            t.RowsPerTexel = rows;
        }

        /// <summary>Entry <paramref name="degrees"/> of the sine table as a fraction (-1..1).</summary>
        public double SineOf(int degrees)
        {
            int v = Sine[degrees];
            double m = (v & 0xFFFF) / 65536.0;
            return (v & unchecked((int)0x80000000)) != 0 ? -m : m;
        }

        static int S32(byte[] d, int o) => d[o] | d[o + 1] << 8 | d[o + 2] << 16 | d[o + 3] << 24;
    }
}
