// SPDX-License-Identifier: GPL-3.0-only
// The automap screen's drawing (revenloft-re src/game/ui/automap.c): the static frame, the window with its backdrop,
// cells, objects, notes, title and arches, the page redrawn after a note mode, and the text helpers of the note input.
// It draws on the draw page of the original's two video pages (ScreenLayers.Pages) and shows a page as the original
// does; the screen's loop, its clicks and the note modes call it (automap_screen, automap_click). The original names a
// screen row x and a column y; here every place is a column and a row of the 320 x 400 screen.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class AutomapScreen
    {
        /// <summary>The window the cells are drawn in: columns 4 to 239, rows 6 to 393 (gfx_set_clip(6, 4, 0x189, 0xef)).</summary>
        public static readonly ScreenBox Window = new ScreenBox(4, 6, 236, 388);
        /// <summary>A map cell's size on the screen: 8 rows down (a map column), 5 columns across (a map row).</summary>
        public const int CellRows = 8, CellCols = 5;

        /// <summary>The symbols among the cell pictures (AUTOMAP_ICON_*): a tree, the exit (teleporter), any other fixture, a floor item, the trap door (secret door), an ally, a hostile figure, the party.</summary>
        public const int TreeIcon = 0x35, TeleporterIcon = 0x31, FixtureIcon = 0x38, FloorItemIcon = 0x32, TrapDoorIcon = 0x30,
                         AllyIcon = 0x37, MonsterIcon = 0x36, PartyIcon = 0x34;
        /// <summary>The facing line's colour and its length in steps of the facing's unit vector.</summary>
        public const byte LineColour = 0xFF;
        public const int LineSteps = 8;

        // gfx_draw_res(sprite, row, col, HUD base + picture, 0): one picture past the HUD base; nothing without the art.
        static void Res(GameState g, int picture, int sprite, int row, int col, ScreenBox clip = default)
        {
            var art = g.Art;
            if (art == null || art.HudBase < 0) return;
            g.Screen.Pages.Draw.Draw(art.Sprite(0, art.HudBase + picture, sprite), col, row, clip: clip);
        }

        static int Two(GameState g) => (int)((uint)g.Random.Next() * 2 >> 15);

        /// <summary>Seeds the game's random generator from the low word of <paramref name="ticks"/>, from the BIOS counter's when that is 0.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "rng_seed_from_ticks")]
        public static void SeedFromTicks(GameState g, int ticks)
        {
            uint seed = (ushort)ticks;
            if (seed == 0) seed = (ushort)g.Clock.BootTicks;
            g.Random.Seed(seed);
        }

        /// <summary>
        /// Draws the static part of the screen on the draw page: the backdrop, the floor strip on the right of random floor
        /// stones (seeded from the clock, <see cref="AutomapState.FloorSeed"/>), the legend's symbols with their labels, the
        /// stone border with random pieces (seeded again, <see cref="AutomapState.BorderSeed"/>), its corners and the fixed
        /// pictures: rails, buttons, "KEY", the book, the quill and the eraser. The random pieces are the game's random numbers.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_draw_screen_frame")]
        [OriginalBug("DF-E102", "the legend's tree is shown only on a level without a sky and hidden on a level with a sky, where the trees stand (the fork's find)",
                     "the tree is shown on a level with a sky (the owner's decision, 19.12.2026)", "src/game/ui/automap.c:492")]
        public static void DrawScreenFrame(GameState g)
        {
            var a = g.Automap;
            var l = a.Layout;
            if (l == null) return;
            for (int col = 0; col != 0x120; col += 0x60)
            {
                Res(g, l.Backdrop, 0, 0, col);
                Res(g, l.Backdrop, 0, 0xC8, col);
            }
            a.FloorSeed = unchecked((int)g.Clock.Ticks);
            SeedFromTicks(g, a.FloorSeed);
            for (int col = 0xF0; col < 0x140; col += 8)
                for (int row = 0; row < 0x190; row += 0x10) Res(g, l.Stones, (int)((uint)g.Random.Next() * 4 >> 15), row, col);
            var font = g.Art?.Font(l.Font);
            bool sky = g.Here.Data.Header.Sky != AutomapCells.NoSky;
            for (int k = 0, row = 0x1A; k < l.LegendTiles.Length; k++)
            {
                if (k == l.LegendTree && !sky) continue;
                Res(g, l.CellPictures, l.LegendTiles[k], row, 0xF6);
                if (font != null) g.Screen.Pages.Draw.Text(font, g.Art.Text(l.LegendText + k), 0xFF, row);
                row += 10;
            }
            a.BorderSeed = unchecked((int)g.Clock.Ticks);
            SeedFromTicks(g, a.BorderSeed);
            for (int col = 8; col < 0x138; col += 8)
            {
                Res(g, l.Stones, Two(g) + 9, 0, col);
                Res(g, l.Stones, Two(g) + 5, 0x180, col);
            }
            for (int row = 0x10; row < 0x180; row += 0x10)
            {
                Res(g, l.Stones, Two(g) + 0xC, row, 0);
                Res(g, l.Stones, Two(g) + 0x12, row, 0xF0);
                Res(g, l.Stones, Two(g) + 0xE, row, 0x138);
            }
            Res(g, l.Stones, 8, 0, 0);
            Res(g, l.Stones, 0xB, 0, 0x138);
            Res(g, l.Stones, 4, 0x180, 0);
            Res(g, l.Stones, 7, 0x180, 0x138);
            Res(g, l.Stones, 0x10, 0, 0xF0);
            Res(g, l.Stones, 0x11, 0x180, 0xF0);
            Res(g, l.Rails, 0, 0x11D, 0xF0);
            Res(g, l.Rails, 1, 0x11D, 0x130);
            Res(g, l.Buttons, a.ShowNotes ? 1 : 0, 0x11A, 0x100);
            for (int k = 2, row = 0x136; k != 8; k += 2, row += 0x1C) Res(g, l.Buttons, k, row, 0x100);
            Res(g, l.Key, 0, 3, 0xF3);
            Res(g, l.Book, 0, 0xAE, 0x120);
            Res(g, l.Quill, 0, 0xA8, 0xF8);
            Res(g, l.Eraser, 0, 0xF3, 0xF5);
        }

        /// <summary>Clears the window of the draw page with the backdrop, tiled and kept to the window.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_draw_backdrop")]
        public static void DrawBackdrop(GameState g)
        {
            var l = g.Automap.Layout;
            for (int k = 0; k < 3; k++)
            {
                Res(g, l.Backdrop, 0, 0, k * 0x60, Window);
                Res(g, l.Backdrop, 0, 0xC8, k * 0x60, Window);
            }
        }

        /// <summary>Draws map cell (x, y) with its top left at (<paramref name="col"/>, <paramref name="row"/>): the tile of its class byte (a wall-like class's tile chosen by its neighbours); nothing for a cell not shown.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_draw_cell")]
        [OriginalBug("DF-E109", "the cell's two colours of its wall type (level header +0x20A) were put in the sprite colours and set back to 0xB1 and 0xB5 after the tile, but no drawer reads them (the fork's find)",
                     "not ported: it has no effect", "src/game/ui/automap.c:224-229")]
        public static void DrawCell(GameState g, int x, int y, int row, int col)
        {
            var a = g.Automap;
            int index = x + a.Width * y;
            int tile = a.Cells[index];
            if (tile == AutomapCells.None) return;
            if (tile < AutomapCells.WallLimit) tile = AutomapCells.PickWallTile(a, index, x, y);
            Res(g, a.Layout.CellPictures, tile, row, col);
        }

        /// <summary>
        /// The end of the facing line from (<paramref name="row"/>, <paramref name="col"/>): <see cref="LineSteps"/> steps of
        /// the unit vector (<paramref name="rowStep"/>, <paramref name="colStep"/>, 16.16) added to the position's high half;
        /// false when the end lies above or left of the screen or below its last row (the line is not drawn then).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_draw_facing_marker")]
        public static bool FacingLineEnd(int row, int col, int rowStep, int colStep, out int endRow, out int endCol)
        {
            int r = row << 16, c = col << 16;
            for (int k = 0; k < LineSteps; k++) { r = unchecked(r + rowStep); c = unchecked(c + colStep); }
            endRow = (short)(r >> 16);
            endCol = (short)(c >> 16);
            return endRow >= 0 && endCol >= 0 && endRow <= ScreenLayers.Height - 1;
        }

        /// <summary>Draws the party's marker at (<paramref name="col"/>, <paramref name="row"/>): its picture two rows higher and, when its end lies on the screen, a line of the facing (<see cref="FacingLineEnd"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_draw_facing_marker")]
        public static void DrawFacingMarker(GameState g, int row, int col)
        {
            Res(g, g.Automap.Layout.CellPictures, PartyIcon, row - 2, col);
            PartyMotion.StepVector(g, 0x10000, g.Facing, out int xStep, out int yStep);     // map x down the window, y across
            if (FacingLineEnd(row, col, xStep, yStep, out int endRow, out int endCol)) g.Screen.Pages.Draw.Line(col, row, endCol, endRow, LineColour);
        }

        // A symbol at its place inside the cell: the column fraction / 0x2000 gives 0 to 7 rows down, the row fraction / 0x3333 0 to 4 columns across.
        static void Symbol(GameState g, int icon, PlacedObject o, int row, int col) =>
            Res(g, g.Automap.Layout.CellPictures, icon, row - 1 + (o.Col & 0xFFFF) / 0x2000, (o.Row & 0xFFFF) / 0x3333 + col);

        /// <summary>
        /// Draws what stands on map cell (x, y), whose top left is at (<paramref name="col"/>, <paramref name="row"/>): on a
        /// cell shown its fixtures (trees, the exit, others) and, on the live level, its floor items, secret doors and
        /// allies; on the live level also on a cell not shown the hostile figures the map may show, and the party's marker.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_draw_cell_objects")]
        [OriginalBug("B031", "for a level shown from its file the exit's symbol tested the type in the live level's fixture table at the shown fixture's index; a floor item's symbol took its place in the cell from the figure table at the item's index",
                     "each symbol reads its own record: the shown level's fixture, the floor item", "src/game/ui/automap.c:261-263, 274, 280")]
        [OriginalBug("DF-E103", "the allies were looked up in the live level's figures also while another level was shown, so they stood at their places on the live level over the cells of the other (the fork's find)",
                     "allies show on the live level only, as floor items, secret doors and hostile figures do", "src/game/ui/automap.c:288-291")]
        public static void DrawCellObjects(GameState g, int x, int y, int row, int col)
        {
            var a = g.Automap;
            var l = a.Layout;
            if (a.Cells[x + a.Width * y] != AutomapCells.None)
            {
                var fixtures = AutomapCells.Shown(g).Fixtures;
                for (int k = AutomapCells.FindFixture(fixtures, x, y, 0); k != -1; k = AutomapCells.FindFixture(fixtures, x, y, k + 1))
                {
                    var f = fixtures[k];
                    int icon = f.Type >= l.TreeFirst && f.Type <= l.TreeLast ? TreeIcon : f.Type == l.Teleporter ? TeleporterIcon : FixtureIcon;
                    Symbol(g, icon, f, row, col);
                }
                if (a.Live)
                {
                    for (int k = AutomapCells.FindFloorItem(g, x, y, 0); k != -1; k = AutomapCells.FindFloorItem(g, x, y, k + 1))
                        Symbol(g, FloorItemIcon, g.Here.FloorItems[k], row, col);
                    for (int k = AutomapCells.FindSecretDoor(g, x, y, 0); k != -1; k = AutomapCells.FindSecretDoor(g, x, y, k + 1))
                        Symbol(g, TrapDoorIcon, g.Here.Fixtures[k], row, col);
                    for (int k = AutomapCells.FindAlly(g, x, y, 0); k != -1; k = AutomapCells.FindAlly(g, x, y, k + 1))
                        Symbol(g, AllyIcon, g.Here.Monsters[k], row, col);
                }
            }
            if (!a.Live) return;
            for (int k = AutomapCells.FindMonster(g, x, y, 0); k != -1; k = AutomapCells.FindMonster(g, x, y, k + 1))
                Symbol(g, MonsterIcon, g.Here.Monsters[k], row, col);
            if (g.PartyX >> 16 == x && g.PartyY >> 16 == y)
                DrawFacingMarker(g, row + (g.PartyX & 0xFFFF) / 0x2000, (g.PartyY & 0xFFFF) / 0x3333 + col);
        }

        /// <summary>Draws the eight pieces over the window: the arches at its top, bottom and sides and the four scroll arrows.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_draw_overlay_frame")]
        public static void DrawOverlayFrame(GameState g)
        {
            var l = g.Automap.Layout;
            Res(g, l.Arches, 0, 0, 0x67);
            Res(g, l.Arches, 1, 0x170, 0x67);
            Res(g, l.SideArches, 0, 0xA4, 0);
            Res(g, l.SideArches, 1, 0xA4, 0xE4);
            Res(g, l.Arrows, 0, 8, 0x75);
            Res(g, l.Arrows, 1, 0x17A, 0x75);
            Res(g, l.Arrows, 2, 0xC0, 4);
            Res(g, l.Arrows, 3, 0xC0, 0xE9);
        }

        /// <summary>The width of the first <paramref name="count"/> characters of <paramref name="text"/> from <paramref name="start"/> on, up to a zero byte (text_width_n).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_width_n")]
        public static int TextWidth(GameFont font, byte[] text, int start, int count)
        {
            int width = 0;
            for (int i = start; i < text.Length && text[i] != 0 && count > 0; i++, count--) width += font.Advance((char)text[i]);
            return width;
        }

        /// <summary>
        /// Draws the shown level's notes that fall into the window whose top left is map cell (<paramref name="firstX"/>,
        /// <paramref name="firstY"/>), kept to the window: a note's text runs to the right from its place, each carriage
        /// return starting a new line at the note's first column, 12 rows below the line before.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_draw_notes")]
        [OriginalBug("DF-E112", "the drawing walks the chain past the buffer as automap_notes_tail does (the fork's find)", "a record whose head would lie past the buffer, or whose length is negative, ends the chain; a text running past it is cut there", "src/game/ui/automap.c:343-369")]
        public static void DrawNotes(GameState g, int firstX, int firstY)
        {
            var font = g.Art?.Font(g.Automap.Layout.Font);
            if (font == null) return;
            var notes = AutomapCells.Shown(g).Notes;
            var page = g.Screen.Pages.Draw;
            int top = firstX * 8, left = firstY * 5, bottom = top + 0x184, right = left + 0xEC;
            for (int note = 0; note + AutomapNotes.HeadSize <= notes.Length;)
            {
                int len = AutomapNotes.Length(notes, note);
                if (len <= 0) break;
                int text = note + AutomapNotes.HeadSize;
                int row = AutomapNotes.X(notes, note), col = AutomapNotes.Y(notes, note);
                int lineRow = row, lineCol = col;
                int width = TextWidth(font, notes, text, len);
                if (row >= top && row <= bottom && (left <= col && right >= col || col + width >= left && col + width <= right))
                {
                    row -= top;
                    col -= left;
                    lineRow -= top;
                    lineCol -= left;
                    for (int k = 0; k < len && text + k < notes.Length; k++)
                    {
                        byte c = notes[text + k];
                        if (c == '\r')
                        {
                            lineRow += 12;
                            col = lineCol;
                            row = lineRow;
                        }
                        else
                        {
                            if (c < GameFont.Characters) page.Draw(Picture.Of(font.Sheet, c, font.Res, font.Entry), col, row, clip: Window);
                            col += font.Advance((char)c);
                        }
                    }
                }
                note = text + len;
            }
        }

        /// <summary>
        /// Draws the window for the map columns <paramref name="x0"/> to <paramref name="x0"/> + <paramref name="cols"/> - 1
        /// (down) and rows <paramref name="y0"/> to <paramref name="y0"/> + <paramref name="rows"/> - 1 (across), cells off
        /// the map left out: the backdrop, every cell's tile, then what stands on the cells, the notes when shown, and with
        /// <paramref name="withTitle"/> the level's title and the pieces over the window.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_redraw_window")]
        public static void RedrawWindow(GameState g, int x0, int y0, int cols, int rows, bool withTitle)
        {
            var a = g.Automap;
            if (a.Layout == null) return;
            DrawBackdrop(g);
            for (int x = x0; x < x0 + cols; x++)
            {
                if (x < 0 || x >= a.Width) continue;
                for (int y = y0; y < y0 + rows; y++)
                {
                    if (y < 0 || y >= a.Height) continue;
                    DrawCell(g, x, y, (x - x0) * CellRows + 6, (y - y0) * CellCols + 4);
                }
            }
            for (int x = x0; x < x0 + cols; x++)
            {
                if (x < 0 || x >= a.Width) continue;
                for (int y = y0; y < y0 + rows; y++)
                {
                    if (y < 0 || y >= a.Height) continue;
                    DrawCellObjects(g, x, y, (x - x0) * CellRows + 6, (y - y0) * CellCols + 4);
                }
            }
            if (a.ShowNotes) DrawNotes(g, x0, y0);
            if (withTitle)
            {
                if (a.Title.Length == 0 && g.Art != null) a.Title = g.Art.Text(a.Layout.TitleText + a.Level);
                var font = g.Art?.Font(a.Layout.Font);
                if (font != null) g.Screen.Pages.Draw.Text(font, a.Title, Window.X + ((Window.W - font.Measure(a.Title)) >> 1), 0x26);
                DrawOverlayFrame(g);
            }
        }

        /// <summary>Shows the draw page and makes the other one the draw page (gfx_page_show(g_draw_page); g_draw_page ^= 1).</summary>
        static void ShowAndFlip(GameState g)
        {
            var pages = g.Screen.Pages;
            pages.Show(pages.DrawPage);
            pages.DrawPage ^= 1;
        }

        /// <summary>
        /// Draws the whole page again after a note mode: the stone border's random pieces from the border's seed, then the
        /// window at the scroll origin (48 x 47 cells), then shows the page and flips the draw page.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_redraw_page")]
        [OriginalBugKept("DF-E104", "kept, the fork's find: the border is seeded as when it was first drawn, but 44 pieces are drawn before the left edge and the divider instead of 76, so about half of those stones change their picture after a note mode, against the comment's 'looks the same each time'", "src/game/ui/automap.c:660-668")]
        public static void RedrawPage(GameState g, bool withTitle)
        {
            var a = g.Automap;
            var l = a.Layout;
            if (l == null) return;
            SeedFromTicks(g, a.BorderSeed);
            for (int col = 8; col < 0xB8; col += 8)
            {
                Res(g, l.Stones, Two(g) + 9, 0, col);
                Res(g, l.Stones, Two(g) + 5, 0x180, col);
            }
            for (int row = 0x10; row < 0x180; row += 0x10)
            {
                Res(g, l.Stones, Two(g) + 12, row, 0);
                Res(g, l.Stones, Two(g) + 18, row, 0xF0);
            }
            RedrawWindow(g, a.OriginX, a.OriginY, AutomapCells.WindowCols, AutomapCells.WindowRows, withTitle);
            ShowAndFlip(g);
        }

        /// <summary>Moves the scroll origin by the pending command (<see cref="AutomapCells.ScrollOrigin"/>), draws the window with its title, shows the page and flips the draw page.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_scroll")]
        public static void Scroll(GameState g)
        {
            var a = g.Automap;
            AutomapCells.ScrollOrigin(a);
            RedrawWindow(g, a.OriginX, a.OriginY, AutomapCells.WindowCols, AutomapCells.WindowRows, true);
            ShowAndFlip(g);
        }

        /// <summary>Draws the window at the scroll origin with its title, shows the page and flips the draw page: what the buttons do after changing the level or the notes.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_click")]
        public static void ShowWindow(GameState g)
        {
            var a = g.Automap;
            RedrawWindow(g, a.OriginX, a.OriginY, AutomapCells.WindowCols, AutomapCells.WindowRows, true);
            ShowAndFlip(g);
        }

        /// <summary>
        /// Draws at most <paramref name="count"/> characters of <paramref name="text"/> from <paramref name="start"/> on, up to
        /// a zero byte, in <paramref name="font"/> at the text place (<paramref name="col"/>, <paramref name="row"/>), which
        /// moves on: a carriage return moves the place 12 rows down to the column it started at, instead of drawing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "gfx_print_counted")]
        public static void PrintCounted(GameState g, byte[] text, int start, int count, int font, ref int row, ref int col)
        {
            if (text == null) return;
            var f = g.Art?.Font(font);
            int startCol = col;
            for (int i = start; i < text.Length && text[i] != 0 && count != 0; i++, count--)
            {
                if (text[i] == 0x0D) { row += 0xC; col = startCol; continue; }
                if (f == null) continue;
                if (text[i] < GameFont.Characters) g.Screen.Pages.Draw.Draw(Picture.Of(f.Sheet, text[i], f.Res, f.Entry), col, row);
                col += f.Advance((char)text[i]);
            }
        }

        /// <summary>The width of <paramref name="text"/> from <paramref name="start"/> up to a zero byte in <paramref name="font"/>, counted again from 0 after each carriage return (so only the last line's).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "gfx_string_width")]
        public static int StringWidth(GameFont font, byte[] text, int start)
        {
            int width = 0;
            if (text == null) return 0;
            for (int i = start; i < text.Length && text[i] != 0; i++)
                width = text[i] == 0x0D ? 0 : width + font.Advance((char)text[i]);
            return width;
        }
    }
}
