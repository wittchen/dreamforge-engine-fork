// SPDX-License-Identifier: GPL-3.0-only
// The picture behind the 3D view: floor and ceiling per screen row, drawn before the walls as in the original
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
            /// <summary>The camera's facing in the game's degrees (0 = towards row + 1, counterclockwise), also between whole ones.</summary>
            public double Facing;
            /// <summary>How far the eye is behind the party, in cells (<see cref="ViewProjection.EyeBehind"/>).</summary>
            public double EyeBehind;
            /// <summary>Floor and ceiling lie as the original draws them (<see cref="FloorRows"/>), not where the walls' camera shows them.</summary>
            public bool OriginalRows;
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
        /// Draws the scene's floor, or its <paramref name="ceiling"/>, with <paramref name="texture"/> on the rows of
        /// <paramref name="c"/> it reaches, whose first is the window's row <paramref name="top"/>: 0 for the window itself,
        /// others for the rows beyond it. Every pixel shows the texel that lies at its middle (<see cref="FloorPlane"/>); after
        /// the first 0x50 rows from the window's edge two pixels share one, as in the original. The texel minus the row's
        /// shade, as a byte, is the palette index; rows beyond the edge have the edge row's (the nearest rows are the
        /// brightest the original draws). With <see cref="Scene.OriginalRows"/> the window's are the original's own rows (<see cref="FloorRows"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "view_draw_textured_plane, plane_row, plane_run")]
        static void DrawPlane(IndexedCanvas c, int top, Scene s, IndexedImage texture, bool ceiling)
        {
            if (s.OriginalRows && top == 0)
            {
                int facing = ((int)Math.Round(s.Facing) % 360 + 360) % 360;
                FloorRows.Draw(c, FloorRows.Table(s.Tables, facing, ceiling), texture, s.Shade, ceiling, s.PartyX, s.PartyY);
                return;
            }
            var plane = new FloorPlane(s, ceiling);
            var texels = texture.Pixels;
            for (int y = 0; y < c.Height; y++)
            {
                int i = ceiling ? top + y : Size - 1 - top - y;      // rows from the window's edge
                if (i >= FloorPlane.HorizonRow) continue;
                int shade = ceiling ? s.Shade.CeilingRow(Math.Max(i, 0)) : s.Shade.FloorRow(Math.Max(i, 0));
                int wide = i < FullDetailRows ? 1 : 2;
                var (u0, v0) = plane.At(wide / 2.0, i + 0.5);
                var (u1, v1) = plane.At(wide * 1.5, i + 0.5);
                uint u = Fraction(u0), v = Fraction(v0), du = Fraction(u1 - u0), dv = Fraction(v1 - v0);
                for (int at = y * c.Width, end = at + Size; at < end; u += du, v += dv)
                {
                    byte k = s.Shade.Colour(texels[u >> 26 << 6 | v >> 26], shade);
                    for (int n = 0; n < wide; n++) c.Px[at++] = k;
                }
            }
        }

        /// <summary>The fraction of a place in cells, in 1/2^32; steps added to it wrap at the cell's edge, as the tile repeats.</summary>
        static uint Fraction(double cells) => unchecked((uint)(long)(cells * 4294967296.0));

        /// <summary>
        /// Mouse look's rows beyond the window (<see cref="ViewShift"/>) for <paramref name="s"/>, into
        /// <paramref name="strip"/> (cleared first; 256 wide, at most 128 rows): the floor below the window's bottom edge
        /// (<paramref name="below"/>; strip row r is window row 256 + r), else the ceiling or the sky above its top edge
        /// (strip row r is window row r - strip height). Floor and ceiling go on as in the window
        /// (<see cref="DrawPlane"/>). The sky colour fills the strip; of a sky set, the clouds' top row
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
                else if (s.Floor != null) DrawPlane(strip, Size, s, s.Floor, ceiling: false);
            }
            else if (s.CeilingFill >= 0) strip.Fill((byte)s.CeilingFill);
            else if (s.Header.Sky == ViewLayout.NoSky)
            {
                if (!s.CeilingOn) strip.Fill(s.Shade.Colour(s.Header.CeilingColour, FillShade(s.Shade, 0)));
                else if (s.Ceiling != null) DrawPlane(strip, -strip.Height, s, s.Ceiling, ceiling: true);
            }
            else if (s.Layout != null && s.Header.CeilingColour == s.Layout.SkyColourCeiling)
                ViewSky.Fill(strip, s.Layout, s.Shade.Level);
            else if (!s.SkyOn)
                strip.Fill(s.Shade.Colour(s.Header.CeilingColour, FillShade(s.Shade, 0)));
            else if (s.Layout != null && s.Sky != null && s.SkyPicture != null)
            {
                ViewSky.Draw(strip, s.Sky, Array.Empty<SkyObject>(), s.SkyPicture, s.Shade.Level, s.Facing, s.Layout, s.Shade);
                strip.RepeatTopRow();
                ViewSky.DrawObjects(strip, s.Sky, s.SkyObjects ?? s.Sky.Objects, s.SkyPicture, s.Shade.Level, s.Facing, s.Layout, s.Shade,
                                    s.Flash, top: strip.Height, rows: strip.Height);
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
                else if (s.Ceiling != null) DrawPlane(c, 0, s, s.Ceiling, ceiling: true);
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
                DrawPlane(c, 0, s, s.Floor, ceiling: false);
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
