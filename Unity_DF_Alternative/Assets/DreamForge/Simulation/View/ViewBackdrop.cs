// SPDX-License-Identifier: GPL-3.0-only
// The picture behind the 3D view: floor and ceiling per screen row as the original draws them before its walls
// (docs/formats/sintab.md, "Floor and ceiling rows").
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// Draws what the original draws into its 256 x 256 3D window before the walls: the textured ceiling on levels
    /// without a sky, or the sky (<see cref="ViewSky"/>), and the textured floor, each row darkened by the row's shade.
    /// The walls, doors, sprites and decals are drawn over it in 3D. Pixels left out stay <see cref="IndexedCanvas.Clear"/>.
    /// </summary>
    public static class ViewBackdrop
    {
        /// <summary>Side of the 3D window in pixels.</summary>
        public const int Size = 256;
        /// <summary>Rows drawn pixel by pixel from the window's edge; the rows after them, up to the horizon, in pairs of pixels.</summary>
        public const int FullDetailRows = 0x50;

        /// <summary>One row of the plane table: where its left pixel lies (u row, v column of the texture) and the step per pixel.</summary>
        public struct PlaneRow
        {
            /// <summary>The start's fraction of a cell in 1/256 (bytes 5 and 4 of the original's six-byte entry).</summary>
            public byte U, V;
            /// <summary>The step per pixel in 1/65536 of a cell (words at 2 and 0).</summary>
            public ushort DU, DV;
        }

        /// <summary>
        /// Everything one picture depends on. The party's position is in 16.16 cells (x the column, y the row); only
        /// its fraction matters, the textures repeat every cell.
        /// </summary>
        public sealed class Scene
        {
            public ViewTables Tables;
            public LevelHeader Header;
            /// <summary>The floor's and (levels without a sky) the ceiling's 64 x 64 texture, row-major; null = not drawn.</summary>
            public IndexedImage Floor, Ceiling;
            public RowShade Shade;
            public int PartyX, PartyY;
            /// <summary>The game's facing angle in degrees (0 = towards row + 1, counterclockwise).</summary>
            public int Facing;
            /// <summary>The game's view settings (sky colour, sun tables); null = no sky drawn.</summary>
            public ViewLayout Layout;
            /// <summary>The level's sky set (INIT) and its pictures (RES8 entries); null = no sky drawn.</summary>
            public SkySet Sky;
            public Func<int, Picture> SkyPicture;
            /// <summary>The sky set's objects as the hours left them (GameState.SkyObjects); null = the set's own.</summary>
            public SkyObject[] SkyObjects;
            // ==== Stage "title, menus and character creation", area 2: the options in the picture (begin) ====
            /// <summary>
            /// The original's options Floors, Ceiling and Sky (GameOptions.Floors, Ceiling; GameState.SkyOption): one that is
            /// off draws the level's floor or ceiling colour row by row (<see cref="FillRows"/>) instead of the texture or the
            /// sky (view_render_scene). All on unless set.
            /// </summary>
            public bool FloorsOn = true, CeilingOn = true, SkyOn = true;
            /// <summary>The colour the whole ceiling or sky has whatever the level says (P's desert edge); -1: none.</summary>
            public int CeilingFill = -1;
            /// <summary>The lightning in the sky (<see cref="SkyFlash"/>).</summary>
            public SkyFlash Flash;
            // ==== Stage "title, menus and character creation", area 2: the options in the picture (end) ====
        }

        /// <summary>
        /// The plane table for <paramref name="facing"/>: per row from the window's edge to the horizon, the start of the
        /// row's left pixel (floor_hm along the facing turned 32 degrees to the left) and its step to the right
        /// (floor_dl across the facing), from the quarter-wave sine of SINTAB.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "view_build_plane_table")]
        [PortedFrom("menzo-code2", "0x0004bcb4, 0x0004bd9c")]
        public static PlaneRow[] BuildPlaneTable(ViewTables t, int facing, bool ceiling = false)
        {
            short[] hm = ceiling ? t.CeilingHm : t.FloorHm, dl = ceiling ? t.CeilingDl : t.FloorDl;
            var (c1, c2, c3, c4) = PlaneSines(t, facing);
            var rows = new PlaneRow[ViewTables.PlaneRows];
            for (int i = 0; i < rows.Length; i++) rows[i] = RowOf(c1, c2, c3, c4, hm[i], dl[i]);
            return rows;
        }

        /// <summary>The sines of <see cref="BuildPlaneTable"/>: facing turned 32 degrees to the left (start) and across the facing (step).</summary>
        static (int c1, int c2, int c3, int c4) PlaneSines(ViewTables t, int facing)
        {
            int a = 0x168 - facing;
            int b = a - 0x20;
            if (b < 0) b += 0x168;
            int c1 = PlaneSin(b - 0x10E, t), c2 = PlaneSin(b, t);
            a += 0x5A;
            if (a >= 0x168) a -= 0x168;
            return (c1, c2, PlaneSin(a - 0x10E, t), PlaneSin(a, t));
        }

        /// <summary>One entry of <see cref="BuildPlaneTable"/> from the sines and the row's floor_hm and floor_dl.</summary>
        static PlaneRow RowOf(int c1, int c2, int c3, int c4, short hm, short dl) => new PlaneRow
        {
            U = (byte)Mul13(c1, hm), V = (byte)Mul13(c2, hm), DU = Mul13(c3, dl), DV = Mul13(c4, dl),
        };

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
        /// Draws the floor (from the window's bottom row up) or the ceiling (from the top row down) over
        /// <paramref name="rowCount"/> rows. Pixel x of row i reads texel t[u >> 10][v >> 10] at u = start + (x + 4)
        /// steps (16 bits), the start being the row's byte plus the party's fraction (top 8 bits) times 256; after the
        /// first 0x50 rows two pixels share a texel (x rounded down to even). The texel minus the row's shade, as a byte,
        /// is the palette index (the planar runs of view_draw_textured_plane, one plane of four pixel columns per run).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "view_draw_textured_plane, plane_row, plane_run")]
        public static void DrawPlane(IndexedCanvas c, PlaneRow[] table, IndexedImage texture, RowShade shade, bool ceiling,
                                     int partyX, int partyY, int rowCount = ViewTables.PlaneRows)
        {
            int subRow = (partyY & 0xFFFF) >> 8, subCol = (partyX & 0xFFFF) >> 8;
            for (int i = 0; i < rowCount && i < ViewTables.PlaneRows; i++)
                DrawRow(c, ceiling ? i : Size - 1 - i, table[i], texture.Pixels, subRow, subCol,
                        shade, ceiling ? shade.CeilingRow(i) : shade.FloorRow(i), full: i < FullDetailRows);
        }

        /// <summary>Row <paramref name="y"/> of <paramref name="c"/> from plane row <paramref name="e"/> (<see cref="DrawPlane"/>).</summary>
        static void DrawRow(IndexedCanvas c, int y, PlaneRow e, byte[] t, int subRow, int subCol, RowShade shades, int shade, bool full)
        {
            uint u = (uint)(byte)(e.U + subRow) << 8, v = (uint)(byte)(e.V + subCol) << 8;
            int row = y * c.Width;
            for (int x = 0; x < Size; x++)
            {
                int k = (full ? x : x & ~1) + 4;
                uint uu = (uint)(u + k * e.DU) & 0xFFFF, vv = (uint)(v + k * e.DV) & 0xFFFF;
                c.Px[row + x] = shades.Colour(t[(uu >> 10) << 6 | (vv >> 10)], shade);
            }
        }

        /// <summary>
        /// Row <paramref name="i"/> of floor table <paramref name="table"/> (floor_hm or floor_dl), also for the rows
        /// beyond the window's edge (i below 0) that mouse look shows. S's tables follow table[i] = K / (h - i) to within
        /// their rounding: the depth of a pinhole camera whose horizon is h rows from the edge (133, the walls' 128 plus
        /// 5). This finds h from the table's two ends and goes on with the edge row times h / (h - i), so the first row
        /// beyond the edge continues the last one drawn and the rows come nearer, row by row. A table that doesn't grow
        /// towards the horizon keeps its edge row.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the rows beyond the window that mouse look shows; the original's tables end at the window's edge")]
        public static short TableRow(short[] table, int i)
        {
            if (i >= 0) return table[i];
            int edge = table[0], last = table[ViewTables.PlaneRows - 1];
            if (last <= edge) return (short)edge;
            double horizon = (ViewTables.PlaneRows - 1) * (double)last / (last - edge);
            return (short)Math.Round(edge * horizon / (horizon - i));
        }

        /// <summary>
        /// Mouse look's rows beyond the window (<see cref="ViewShift"/>) for <paramref name="s"/>, into
        /// <paramref name="strip"/> (cleared first; 256 wide, at most 128 rows): the floor below the window's bottom edge
        /// (<paramref name="below"/>; strip row r is window row 256 + r), else the ceiling or the sky above its top edge
        /// (strip row r is window row r - strip height). Floor and ceiling go on with the plane rows of
        /// <see cref="TableRow"/>, each pixel its own texel and with the shade of the row at the edge (the nearest
        /// rows are the brightest the original draws). The sky colour fills the strip; of a sky set, the clouds' top row
        /// repeats up the strip, and the objects are drawn over it where they stand, so the sun or moon goes on above the
        /// window's edge.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the rows beyond the window that mouse look shows; the original never draws them")]
        public static void DrawBeyond(Scene s, IndexedCanvas strip, bool below)
        {
            strip.Fill(IndexedCanvas.Clear);
            if (below)
            {
                if (!s.FloorsOn) strip.Fill(s.Shade.Colour(s.Header.FloorColour, FillShade(s.Shade, 0)));
                else if (s.Floor != null) DrawPlaneBeyond(strip, s, s.Floor, ceiling: false);
            }
            else if (s.CeilingFill >= 0) strip.Fill((byte)s.CeilingFill);
            else if (s.Header.Sky == ViewLayout.NoSky)
            {
                if (!s.CeilingOn) strip.Fill(s.Shade.Colour(s.Header.CeilingColour, FillShade(s.Shade, 0)));
                else if (s.Ceiling != null) DrawPlaneBeyond(strip, s, s.Ceiling, ceiling: true);
            }
            else if (s.Layout != null && s.Header.CeilingColour == s.Layout.SkyColourCeiling)
                ViewSky.Fill(strip, s.Layout, s.Shade.Level);
            else if (!s.SkyOn)
                strip.Fill(s.Shade.Colour(s.Header.CeilingColour, FillShade(s.Shade, 0)));
            else if (s.Layout != null && s.Sky != null && s.SkyPicture != null)
            {
                ViewSky.Draw(strip, s.Sky, Array.Empty<SkyObject>(), s.SkyPicture, s.Shade.Level, s.Facing, s.Layout, s.Shade);
                for (int r = 1; r < strip.Height; r++) Array.Copy(strip.Px, 0, strip.Px, r * strip.Width, strip.Width);
                ViewSky.DrawObjects(strip, s.Sky, s.SkyObjects ?? s.Sky.Objects, s.SkyPicture, s.Shade.Level, s.Facing, s.Layout, s.Shade,
                                    s.Flash, top: strip.Height, rows: strip.Height);
            }
        }

        static void DrawPlaneBeyond(IndexedCanvas strip, Scene s, IndexedImage texture, bool ceiling)
        {
            var (c1, c2, c3, c4) = PlaneSines(s.Tables, s.Facing);
            short[] hm = ceiling ? s.Tables.CeilingHm : s.Tables.FloorHm, dl = ceiling ? s.Tables.CeilingDl : s.Tables.FloorDl;
            int subRow = (s.PartyY & 0xFFFF) >> 8, subCol = (s.PartyX & 0xFFFF) >> 8;
            int shade = ceiling ? s.Shade.CeilingRow(0) : s.Shade.FloorRow(0);
            for (int r = 0; r < strip.Height; r++)
            {
                int i = ceiling ? r - strip.Height : -1 - r;
                var e = RowOf(c1, c2, c3, c4, TableRow(hm, i), TableRow(dl, i));
                DrawRow(strip, r, e, texture.Pixels, subRow, subCol, s.Shade, shade, full: true);
            }
        }

        /// <summary>
        /// The picture behind the 3D view for <paramref name="s"/>: the ceiling on a level without a sky, else the sky colour
        /// or the sky set, then the floor; a ceiling or floor whose option is off (<see cref="Scene.CeilingOn"/>,
        /// <see cref="Scene.FloorsOn"/>) and the sky with the option Sky off (<see cref="Scene.SkyOn"/>; not the sky colour,
        /// which the original fills whatever the option) as the level's colour row by row (<see cref="FillRows"/>). The
        /// original skips the rows a far wall covers (g_plane_row_count); here every row is drawn, the 3D walls cover them.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/frame.c", "view_render_scene")]
        [NotOriginal(NotOriginalKind.Placeholder, "every row of floor and ceiling is drawn; the original stops at the frame's " +
                                                  "depth limit (g_plane_row_count), and the 3D walls cover those rows here")]
        public static IndexedCanvas Draw(Scene s) => Draw(s, new IndexedCanvas(Size, Size));

        /// <summary>As <see cref="Draw(Scene)"/>, into <paramref name="c"/> (cleared first) instead of a new canvas.</summary>
        public static IndexedCanvas Draw(Scene s, IndexedCanvas c)
        {
            c.Fill(IndexedCanvas.Clear);
            if (s.CeilingFill >= 0)
                Array.Fill(c.Px, (short)s.CeilingFill, 0, c.Width * (Size / 2));
            else if (s.Header.Sky == ViewLayout.NoSky)
            {
                if (!s.CeilingOn) FillRows(c, s.Header.CeilingColour, s.Shade, ceiling: true);
                else if (s.Ceiling != null) DrawPlane(c, BuildPlaneTable(s.Tables, s.Facing, ceiling: true), s.Ceiling, s.Shade, ceiling: true, s.PartyX, s.PartyY);
            }
            else if (s.Layout != null && s.Header.CeilingColour == s.Layout.SkyColourCeiling)
                ViewSky.Fill(c, s.Layout, s.Shade.Level);
            else if (!s.SkyOn)
                FillRows(c, s.Header.CeilingColour, s.Shade, ceiling: true);
            else if (s.Layout != null && s.Sky != null && s.SkyPicture != null)
                ViewSky.Draw(c, s.Sky, s.SkyObjects ?? s.Sky.Objects, s.SkyPicture, s.Shade.Level,
                             s.Facing, s.Layout, s.Shade, s.Flash);
            if (!s.FloorsOn)
                FillRows(c, s.Header.FloorColour, s.Shade, ceiling: false);
            else if (s.Floor != null)
                DrawPlane(c, BuildPlaneTable(s.Tables, s.Facing), s.Floor, s.Shade, ceiling: false, s.PartyX, s.PartyY);
            return c;
        }

        // ==== Stage "title, menus and character creation", area 2: the options in the picture (begin) ====

        /// <summary>
        /// A floor or ceiling whose option is off: the 128 rows of the window's half from its edge (<paramref name="ceiling"/>:
        /// the top edge down, else the bottom edge up) in <paramref name="colour"/> (the level's ceiling or floor colour)
        /// minus the row's <see cref="FillShade"/>, as a byte.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "view_fill_floor")]
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "view_fill_ceiling")]
        public static void FillRows(IndexedCanvas c, int colour, RowShade shade, bool ceiling)
        {
            for (int k = 0; k < Size / 2; k++)
            {
                byte v = shade.Colour(colour, FillShade(shade, k));
                int row = (ceiling ? k : Size - 1 - k) * c.Width;
                for (int x = 0; x < Size; x++) c.Px[row + x] = v;
            }
        }

        /// <summary>
        /// The shade of fill row <paramref name="k"/> from the edge (0 to 127): byte 0x80 - k of g_view_row_shade, the second
        /// half of <see cref="RowShade.Block"/>, for floor and ceiling alike; row 0 reads the byte behind the table (B028),
        /// the first texture corner of the decal quads, a constant 0.
        /// </summary>
        [OriginalBugKept("B028", "the fill reads one byte past the row shade table at the edge row, so that row is unshaded (the byte behind is a constant 0); the rows after take the table's bytes one row later than the textured planes do. Kept: the edge row as the original shows it",
                         "src/engine/view/floor.c:44-90, src/engine/view/x86/floor.asm:106-122")]
        public static int FillShade(RowShade shade, int k) => k <= 0 ? 0 : shade.Block[256 - k];

        // ==== Stage "title, menus and character creation", area 2: the options in the picture (end) ====
    }
}
