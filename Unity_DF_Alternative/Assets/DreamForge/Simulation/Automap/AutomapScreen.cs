// SPDX-License-Identifier: GPL-3.0-only
// The automap screen (revenloft-re src/game/ui/automap.c). Its drawing: the static frame, the window with its backdrop,
// cells, objects, notes, title and arches, the page redrawn after a note mode, and the text helpers of the note input.
// It draws on the draw page of the original's two video pages (ScreenLayers.Pages) and shows a page as the original
// does. Its run: the screen's loop (automap_screen), its clicks (automap_click) and the note modes, which add, type and
// delete notes. The original names a screen row x and a column y; drawing takes a column and a row of the 320 x 400
// screen, the clicks keep the original's row and column.
using System;
using System.Collections.Generic;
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

        // The RES0 entry the pictures count from; -1 without the art.
        static int PictureBase(GameState g) => g.Art == null ? -1 : g.Automap.Layout.PictureBase >= 0 ? g.Automap.Layout.PictureBase : g.Art.HudBase;

        /// <summary>Draws one picture of the automap at (<paramref name="col"/>, <paramref name="row"/>) on the draw page (gfx_draw_res(sprite, row, col, base + picture, 0)); nothing without the art.</summary>
        public static void Res(GameState g, int picture, int sprite, int row, int col, ScreenBox clip = default, byte[] remap = null)
        {
            int at = PictureBase(g);
            if (at >= 0) g.Screen.Pages.Draw.Draw(g.Art.Sprite(0, at + picture, sprite), col, row, clip: clip, remap: remap);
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
            if (l.Own != null) { l.Own.DrawFrame(g); return; }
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
        [OriginalBug("DF-E109", "the cell's two colours of its wall type (level header +0x20A) were put in the sprite colours and set back to 0xB1 and 0xB5 after the tile, but no drawer reads them: the map draws its tiles without a remap table, and revenloft-re's globals.csv has no other reference to the two bytes (its unknowns.md calls them substituted colours by guess) (the fork's find)",
                     "not ported: it has no effect", "src/game/ui/automap.c:224-229")]
        public static void DrawCell(GameState g, int x, int y, int row, int col)
        {
            var a = g.Automap;
            int index = x + a.Width * y;
            int tile = a.Cells[index];
            if (tile == AutomapCells.None) return;
            bool remembered = (tile & AutomapCells.Remembered) != 0;
            tile &= ~AutomapCells.Remembered;
            bool wall = tile < AutomapCells.WallLimit;
            if (wall) tile = AutomapCells.PickWallTile(a, index, x, y);
            Res(g, a.Layout.CellPictures, tile, row, col, remap: remembered && !wall ? a.Layout.RememberedColours : null);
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
        public static void Symbol(GameState g, int icon, PlacedObject o, int row, int col) =>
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
            if (l.Own != null) { l.Own.DrawCellObjects(g, x, y, row, col); return; }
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
            if (l.Own != null) { l.Own.DrawOverlay(g); return; }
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
                            page.Draw(Picture.Of(font.Sheet, GameFont.Glyph((char)c), font.Res, font.Entry), col, row, clip: Window);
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
        /// <paramref name="withTitle"/> the level's title (the notice instead while it shows, <see cref="NoticeShows"/>) and
        /// the pieces over the window.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_redraw_window")]
        [NotOriginal(NotOriginalKind.Addition, "the owner's decision, 20.12.2026: while the notice after writing the map's file shows, it is drawn in the title's place in the title's font")]
        public static void RedrawWindow(GameState g, int x0, int y0, int cols, int rows, bool withTitle)
        {
            var a = g.Automap;
            if (a.Layout == null || a.Layout.Own != null && a.Layout.Own.HidesWindow(g)) return;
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
            if (withTitle || a.Layout.TitleStays)
            {
                if (a.Title.Length == 0 && g.Art != null) a.Title = g.Art.Text(a.Layout.TitleText + a.Level);
                string title = NoticeShows(g) ? a.Notice : a.Title;
                var font = g.Art?.Font(a.Layout.Font);
                if (font != null) g.Screen.Pages.Draw.Text(font, title, Window.X + ((Window.W - font.Measure(title)) >> 1), 0x26);
            }
            if (withTitle) DrawOverlayFrame(g);
        }

        /// <summary>The ticks the notice after writing the map's file stands in the title's place: about a second.</summary>
        public const int NoticeTicks = 18;

        /// <summary>Whether the notice (<see cref="AutomapState.Notice"/>) is set and has stood fewer than <see cref="NoticeTicks"/> ticks.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner's decision, 20.12.2026: the notice after writing the map's file; the original showed nothing")]
        public static bool NoticeShows(GameState g)
        {
            var a = g.Automap;
            return a.Notice.Length != 0 && unchecked(g.Clock.Ticks - a.NoticeSince) < NoticeTicks;
        }

        /// <summary>Shows the draw page and makes the other one the draw page (gfx_page_show(g_draw_page); g_draw_page ^= 1).</summary>
        public static void ShowAndFlip(GameState g)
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
            if (l.Own != null) l.Own.DrawBorder(g);
            else
            {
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
                g.Screen.Pages.Draw.Draw(Picture.Of(f.Sheet, GameFont.Glyph((char)text[i]), f.Res, f.Entry), col, row);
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

        // ---- Stage automap, area 2: the screen's loop, its clicks and the note modes

        /// <summary>The buttons of the layout's table (AUTOMAP_BTN_*): the four arrows 0 to 3, add and delete a note, the next and the previous level, notes on and off, print, save to a file, leave; a right click on arrow k is button 12 + k.</summary>
        public const int ButtonAddNote = 4, ButtonDeleteNote = 5, ButtonNextLevel = 6, ButtonPreviousLevel = 7, ButtonToggleNotes = 8,
                         ButtonPrint = 9, ButtonSaveFile = 10, ButtonExit = 11, ButtonPageFirst = 12;
        /// <summary>A click opens a note in rows 8 to 392 and columns 4 to 206 (automap_note_mode).</summary>
        public const int NoteRowFirst = 8, NoteRowLast = 0x188, NoteColFirst = 4, NoteColLast = 0xCE;
        /// <summary>A note's lines are 12 rows apart, at most 4; its text must end left of column 227.</summary>
        public const int NoteLineRows = 12, NoteMaxLines = 4, NoteTextColLimit = 0xE3;
        /// <summary>A click deletes a note up to this column, the window's last: a note's text may reach past column 227.</summary>
        public const int DeleteColLast = 0xEF;
        /// <summary>A click hits a note within this many rows below its place: its first line.</summary>
        public const int NoteHitRows = 11;
        // gfx_draw_res_remap(sprite, row, col, HUD base + picture, 0, tint): one picture past the HUD base in tint `tint`.
        static void ResTinted(GameState g, int picture, int sprite, int row, int col, int tint)
        {
            Res(g, picture, sprite, row, col, remap: g.Art?.Layout?.Strip?.HandTint(tint));
        }

        /// <summary>Copies a part of the draw page onto the page shown (gfx_page_copy_region(g_draw_page, row, col, rows, cols)).</summary>
        public static void CopyToShown(GameState g, int row, int col, int rows, int cols)
        {
            var pages = g.Screen.Pages;
            pages.CopyRegion(pages.DrawPage, row, col, rows, cols);
        }

        /// <summary>
        /// The automap screen: the clock stands, the map of the party's level is built around the party and the screen
        /// drawn and shown; then, while the screen stays the automap, each pass runs a pending scroll, clears the scroll
        /// command when no button is held (a held arrow goes on scrolling, a click scrolls once) and hands the queued clicks
        /// to <see cref="Click"/>; a notice that has stood its time (<see cref="NoticeShows"/>) goes, the window drawn again
        /// with the title. Leaving (<see cref="ButtonExit"/>) draws the view again, which ends the loop; the clock runs again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_screen")]
        [NotOriginal(NotOriginalKind.Addition, "the screen opens the whole-screen layer (ScreenPages.Open) over the play screen, after closing the page over it (the menu's strip), and leaving closes it before the view is drawn again")]
        [NotOriginal(NotOriginalKind.Addition, "the original runs its loop without pause, so a held arrow scrolls as fast as the machine draws; each pass waits a tick, and a pass that scrolled one frame of the main loop (GameState.FrameTicks; the session's choice W7, the pace is asked in the acceptance)")]
        [NotOriginal(NotOriginalKind.Addition, "the identity table the original writes to g_text_buf is left out: nothing on the automap reads it (B261, which writes past that buffer, so does not arise); each level keeps its notes and fixtures in memory, so nothing is restored or freed after the loop")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's automap layout (WorldRules.Automap) there is no screen")]
        [NotOriginal(NotOriginalKind.Addition, "the owner's decision, 20.12.2026: the notice after writing the map's file goes after its time, the title drawn again")]
        public static IEnumerable<Request> Screen(GameState g)
        {
            var a = g.Automap;
            if (a.Layout == null) yield break;
            Ticks.Push(g, 0);
            a.Title = "";
            a.Notice = "";
            if (g.Screen.PageOpen) g.Screen.ClosePage();
            var pages = g.Screen.Pages;
            pages.Open();
            pages.ShowBack();
            a.Layout.Own?.Opening(g);
            AutomapCells.CentreOnParty(g);
            a.Level = g.Level;
            a.Live = true;
            AutomapCells.Load(g, g.Level);
            DrawScreenFrame(g);
            RedrawWindow(g, a.OriginX, a.OriginY, AutomapCells.WindowCols, AutomapCells.WindowRows, true);
            pages.ShowWithItem(pages.DrawPage);
            pages.DrawPage ^= 1;
            WorldClicks.Flush(g);
            g.UiScreen = WorldClicks.ScreenAutomap;
            while (g.UiScreen == WorldClicks.ScreenAutomap)
            {
                if (a.Notice.Length != 0 && !NoticeShows(g))
                {
                    a.Notice = "";
                    ShowWindow(g);
                }
                bool scrolled = false;
                if (a.ScrollCommand != 0)
                {
                    Scroll(g);
                    scrolled = true;
                }
                if (g.Input.Buttons == 0) a.ScrollCommand = 0;
                a.Layout.Own?.Pass(g);
                yield return Request.Call(WorldClicks.Dispatch(g));
                if (g.UiScreen != WorldClicks.ScreenAutomap) break;
                yield return Request.Frame(scrolled ? Math.Max(1, g.FrameTicks) : 1);
                if (Keyboard.Back(g)) yield return Request.Call(Click(g, -1, -1, Mouse.ButtonRight));       // the right button beside every button leaves
            }
            Ticks.Pop(g);
        }

        /// <summary>
        /// A click at screen row <paramref name="x"/>, column <paramref name="y"/> with button bits <paramref name="buttons"/>
        /// (2 the right button) on the automap screen, the buttons found in the layout's table with their edges included. A
        /// left click on an arrow scrolls by 4 cells, a right click on one by a page; a right click anywhere else leaves, a
        /// left click outside every button does nothing. Add and delete a note run their mode (<see cref="NoteMode"/>,
        /// <see cref="DeleteNoteMode"/>) only on the party's level with the notes shown; the next and the previous level go on
        /// round levels 0 to the last until one can be shown; notes on and off; print and save write the map's text file
        /// (<see cref="AutomapPrint.SaveFile"/>) on the party's level only and, written, show the game's notice in the title's
        /// place for <see cref="NoticeTicks"/> ticks (a failure only beeps); leave draws the view again. A button is drawn
        /// pressed while its action runs.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_click")]
        [NotOriginal(NotOriginalKind.Addition, "print writes the same text file as save (the owner's choice W1 B, 19.12.2026); the original sent the map to the printer and beeped when it was not ready")]
        [NotOriginal(NotOriginalKind.Addition, "the owner's decision, 20.12.2026: print and save, the file written, show the layout's notice (S: MAP SAVED) in the title's place for about a second; the original showed nothing, and a failure still only beeps")]
        [NotOriginal(NotOriginalKind.Addition, "the exit button's pressed picture is not seen: the whole-screen layer closes before the view is drawn again, where the original showed it during the world step")]
        public static IEnumerable<Request> Click(GameState g, int x, int y, int buttons)
        {
            var a = g.Automap;
            var l = a.Layout;
            if (l == null) yield break;
            if (l.Own != null)
            {
                yield return Request.Call(l.Own.Click(g, x, y, buttons));
                yield break;
            }
            var boxes = l.ButtonBoxes;
            int button;
            for (button = 0; button < boxes.Length; button++)
                if (x >= boxes[button].Row0 && x <= boxes[button].Row1 && y >= boxes[button].Col0 && y <= boxes[button].Col1) break;
            if (button == boxes.Length)
            {
                if ((buttons & 2) == 0) yield break;
                button = ButtonExit;
            }
            else if ((buttons & 2) != 0)
            {
                if (button < 0 || button > 3) button = ButtonExit;
                else button += ButtonPageFirst;
            }
            var box = button < boxes.Length ? boxes[button] : default;
            switch (button)
            {
                case 0: case 1: case 2: case 3:
                    a.ScrollCommand = 1 << button;
                    break;
                case 12: case 13: case 14: case 15:
                    a.ScrollCommand = 1 << (button - 8);
                    break;
                case ButtonAddNote:
                    if (a.ShowNotes && a.Live)
                    {
                        ResTinted(g, l.Quill, 0, box.Row0, box.Col0, l.PressedTint);
                        CopyToShown(g, box.Row0, box.Col0, 0x3F, 0x28);
                        yield return Request.Call(NoteMode(g));
                        Res(g, l.Quill, 0, box.Row0, box.Col0);
                        CopyToShown(g, box.Row0, box.Col0, 0x3F, 0x28);
                    }
                    break;
                case ButtonDeleteNote:
                    if (a.ShowNotes && a.Live)
                    {
                        ResTinted(g, l.Eraser, 0, box.Row0, box.Col0, l.PressedTint);
                        CopyToShown(g, box.Row0, box.Col0, 0x1A, 0x28);
                        yield return Request.Call(DeleteNoteMode(g));
                        Res(g, l.Eraser, 0, box.Row0, box.Col0);
                        CopyToShown(g, box.Row0, box.Col0, 0x1A, 0x28);
                    }
                    break;
                case ButtonNextLevel:
                case ButtonPreviousLevel:
                    ShowLevel(g, a.Level, button == ButtonNextLevel ? 1 : -1);
                    ShowWindow(g);
                    break;
                case ButtonToggleNotes:
                    a.ShowNotes = !a.ShowNotes;
                    Res(g, l.Buttons, a.ShowNotes ? 1 : 0, box.Row0, box.Col0);
                    CopyToShown(g, box.Row0, box.Col0, 0x20, 0x30);
                    ShowWindow(g);
                    break;
                case ButtonPrint:
                case ButtonSaveFile:
                    if (a.Live)
                    {
                        int up = button == ButtonPrint ? 2 : 4;
                        Res(g, l.Buttons, up + 1, box.Row0, box.Col0);
                        CopyToShown(g, box.Row0, box.Col0, 0x20, 0x30);
                        bool written = AutomapPrint.SaveFile(g, g.Level);
                        Res(g, l.Buttons, up, box.Row0, box.Col0);
                        CopyToShown(g, box.Row0, box.Col0, 0x20, 0x30);
                        if (written) ShowSaved(g);
                    }
                    break;
                case ButtonExit:
                    Res(g, l.Buttons, 7, box.Row0, box.Col0);
                    CopyToShown(g, box.Row0, box.Col0, 0x20, 0x30);
                    yield return Request.Call(Leave(g));
                    break;
            }
        }

        /// <summary>
        /// Goes from level <paramref name="from"/> on by <paramref name="step"/>, round levels 0 to the last, to the next one
        /// that can be shown, and loads it: the party's level around the party, any other from its corner.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_click")]
        public static void ShowLevel(GameState g, int from, int step)
        {
            var a = g.Automap;
            int levels = a.Layout.LastLevel + 1;
            a.Level = from;
            do
            {
                a.Level = (a.Level + step + levels) % levels;
                a.Live = a.Level == g.Level;
                if (a.Live) AutomapCells.CentreOnParty(g);
                else a.OriginX = a.OriginY = -4;
            } while (!AutomapCells.Load(g, a.Level));
        }

        /// <summary>The map's file is written: the game's notice in the title's place, for <see cref="NoticeTicks"/>.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner's decision, 20.12.2026: the original showed nothing")]
        public static void ShowSaved(GameState g)
        {
            var a = g.Automap;
            if (a.Layout.SavedNotice.Length == 0) return;
            a.Notice = g.Phrase(a.Layout.SavedNotice);
            a.NoticeSince = g.Clock.Ticks;
            ShowWindow(g);
        }

        /// <summary>Leaves the screen: the view is drawn again, which ends the screen's loop.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_click")]
        public static IEnumerable<Request> Leave(GameState g)
        {
            g.Automap.ScrollCommand = 0;
            g.Screen.Pages.Close();
            yield return Request.Call(ViewRedraw.Redraw(g));
            MovePanel.PollMoveInput(g);
        }

        // The click inside a button's box as the note modes test it: the right and bottom edges left out.
        static bool InButton(AutomapButton b, int x, int y) => x >= b.Row0 && x < b.Row1 && y >= b.Col0 && y < b.Col1;

        /// <summary>
        /// The "add note" mode: the page drawn again without its title, then clicks until the add button is clicked again
        /// or a note's input ends; a click in rows 8 to 392 and columns 4 to 206 opens the note input there
        /// (<see cref="EditNote"/>) with as many lines, at most 4, as fit above row 392, the screen under it kept, and the
        /// mode ends when that input ends (Escape, or Enter on its last line). A click that opens no input leaves the mode
        /// on. The page is drawn again when the mode ends and the clicks queued meanwhile are dropped.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_note_mode")]
        [NotOriginal(NotOriginalKind.Addition, "the original polls without pause; each poll that finds no button waits a tick, and so does each pass after a click")]
        [NotOriginal(NotOriginalKind.Addition, "hiding and showing the cursor around the input is the presentation's")]
        [NotOriginal(NotOriginalKind.Addition, "the owner's decision, 20.12.2026: the mode ends by itself when a note's input ends (Escape, or Enter on its last line), as when the add button " +
                                               "is clicked again; the original's mode went on until the add button was clicked again, so a click on another button did nothing meanwhile")]
        public static IEnumerable<Request> NoteMode(GameState g)
        {
            var a = g.Automap;
            var pages = g.Screen.Pages;
            var button = a.Layout.ButtonBoxes[a.Layout.AddNoteButton];
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            RedrawPage(g, false);
            for (;;)
            {
                bool back = false;
                while (Mouse.PollButtons(g) == 0 && !(back = Keyboard.Back(g))) yield return Request.Frame(1);
                if (back) break;
                int x = g.Input.PointerRow, y = g.Input.PointerCol;
                if (InButton(button, x, y)) break;
                if (x >= NoteRowFirst && x <= NoteRowLast && y >= NoteColFirst && y <= NoteColLast)
                {
                    int maxLines = (NoteRowLast - x) / NoteLineRows;
                    if (maxLines != 0)
                    {
                        if (maxLines > NoteMaxLines) maxLines = NoteMaxLines;
                        pages.ShowBack();                       // pagestack_push(show page), gfx_page_duplicate
                        int left = y & ~7;
                        var kept = new ScreenBox(left, x, ScreenLayers.Width - left, maxLines * NoteLineRows);
                        var saved = new IndexedCanvas(ScreenLayers.Width, ScreenLayers.Height);
                        saved.CopyRegion(pages.Draw, kept);     // gfx_grab_sprite
                        var typed = new Out<bool>();
                        yield return Request.Call(EditNote(g, x, y, maxLines, saved, kept, typed));
                        if (typed.Value) break;                 // the note is done: the mode ends (the owner's decision, 20.12.2026)
                    }
                }
                yield return Request.Frame(1);
            }
            RedrawPage(g, true);
            WorldClicks.Flush(g);
        }

        // The note input drawn: the kept screen back, the text from the note's place, with `cursor` the mark after it, then shown.
        static void DrawNoteInput(GameState g, byte[] notes, int note, int x, int y, int maxLines, IndexedCanvas saved, ScreenBox kept, bool cursor)
        {
            var draw = g.Screen.Pages.Draw;
            draw.CopyRegion(saved, kept);                       // gfx_image_blit
            int font = g.Automap.Layout.Font;
            int row = x, col = y;
            PrintCounted(g, notes, note + AutomapNotes.HeadSize, AutomapNotes.Length(notes, note), font, ref row, ref col);
            var f = g.Art?.Font(font);
            if (cursor && f != null) draw.Draw(Picture.Of(f.Sheet, '|', f.Res, f.Entry), col, row);    // text_draw_char('|', 1)
            CopyToShown(g, x, y, maxLines * NoteLineRows, ScreenLayers.Width - y);
        }

        static bool NoteKey(int code) => TextEntry.IsAlnum(code) || TextEntry.IsPunct(code) || code == ' ' || TextEntry.IsUmlaut(code);

        /// <summary>
        /// The note input at screen row <paramref name="x"/>, column <paramref name="y"/> with at most
        /// <paramref name="maxLines"/> lines: a new note at that map place ends the party's level's chain (nothing when it
        /// has no room). Letters, digits, punctuation and space are added while the chain has room and the text so far ends
        /// left of column 227; Backspace takes the last character away; Enter starts a new line while the chain has room,
        /// and on the last line ends the input; Escape ends it. A note left empty is taken out again. The screen kept under
        /// the input (<paramref name="saved"/>, <paramref name="kept"/>) is put back before each drawing.
        /// <paramref name="ended"/>, when given, is set when an input was open and has ended.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_edit_note")]
        [OriginalBugKept("DF-E106", "kept, the fork's find: Backspace over a line break takes the break away but does not count the line back, so fewer lines remain for the note", "src/game/ui/automap.c:624-636")]
        [NotOriginal(NotOriginalKind.Addition, "the keys come through the shared text entry (TextEntry): the game's keys stay off while the note is typed, and a typed P or space is only text")]
        public static IEnumerable<Request> EditNote(GameState g, int x, int y, int maxLines, IndexedCanvas saved, ScreenBox kept, Out<bool> ended = null)
        {
            var a = g.Automap;
            var notes = AutomapCells.Shown(g).Notes;
            int note = AutomapNotes.Start(notes, x + a.OriginX * CellRows, y + a.OriginY * CellCols);
            if (note < 0) yield break;
            int text = note + AutomapNotes.HeadSize;
            var font = g.Art?.Font(a.Layout.Font);
            var line = new TextLine();
            var key = new Out<int>();
            bool redraw = true;
            int lines = 0, code;
            TextEntry.Begin(g);
            do
            {
                if (redraw)
                {
                    DrawNoteInput(g, notes, note, x, y, maxLines, saved, kept, true);
                    redraw = false;
                }
                yield return Request.Call(TextEntry.WaitKey(key));
                code = key.Value;
                if (code == TextEntry.Enter)
                {
                    if (AutomapNotes.HaveRoom(notes))
                    {
                        if (lines < maxLines - 1)
                        {
                            AutomapNotes.Add(notes, note, (byte)TextEntry.Enter);
                            line.Append(TextEntry.Enter);
                            redraw = true;
                            lines++;
                        }
                        else code = TextEntry.Escape;
                    }
                }
                else if (TextEntry.Step(line, code, NoteKey, int.MaxValue,
                             (t, c) => AutomapNotes.HaveRoom(notes) && (font == null ? 0 : StringWidth(font, notes, text)) + y < NoteTextColLimit) == TextEntryResult.Changed)
                {
                    if (code == TextEntry.Backspace) AutomapNotes.RemoveLast(notes, note);
                    else AutomapNotes.Add(notes, note, (byte)code);
                    redraw = true;
                }
            } while (code != TextEntry.Escape);
            TextEntry.End(g);
            AutomapNotes.End(notes, note);
            DrawNoteInput(g, notes, note, x, y, maxLines, saved, kept, false);
            if (ended != null) ended.Value = true;
        }

        /// <summary>
        /// The note of <paramref name="notes"/> a click on map pixel (<paramref name="mapX"/>, <paramref name="mapY"/>) hits:
        /// the last in the chain whose first line holds the point, inside its place's next <see cref="NoteHitRows"/> rows and
        /// the width of its whole text; -1 for none.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_delete_note_mode")]
        [OriginalBugKept("DF-E107", "kept, the fork's find: a click hits a note only over its first line, not over its further lines", "src/game/ui/automap.c:750")]
        [OriginalBug("DF-E112", "the walk read the chain past the buffer as automap_notes_tail does (the fork's find)", "a record whose head would lie past the buffer, or whose length is negative, ends the chain", "src/game/ui/automap.c:744-753")]
        public static int NoteAt(GameState g, byte[] notes, int mapX, int mapY)
        {
            var font = g.Art?.Font(g.Automap.Layout.Font);
            int found = -1;
            for (int note = 0; note + AutomapNotes.HeadSize <= notes.Length;)
            {
                int len = AutomapNotes.Length(notes, note);
                if (len <= 0) break;
                int noteX = AutomapNotes.X(notes, note), noteY = AutomapNotes.Y(notes, note);
                int textHeight = font == null ? 0 : TextWidth(font, notes, note + AutomapNotes.HeadSize, len);
                if (noteX < mapX && noteX + NoteHitRows > mapX && noteY < mapY && textHeight + noteY > mapY) found = note;
                note += AutomapNotes.HeadSize + len;
            }
            return found;
        }

        /// <summary>
        /// The "delete note" mode: clicks until the delete button is clicked again; a click in the window deletes the note
        /// it hits (<see cref="NoteAt"/>): the record is cut out of the chain and the window drawn again and shown.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_delete_note_mode")]
        [OriginalBug("B032", "a note was deleted only by a click in rows 32 to 367 and columns 16 to 227, smaller than where it can be placed (rows 8 to 392, columns from 4), so a note at the window's top or bottom edge could be deleted only after scrolling",
                     "a click deletes in the add area, rows 8 to 392 from column 4 (the owner's decision, 19.12.2026), and to the right up to the window's last column 239, so that a note's text stays clickable to its end (the session's choice)", "src/game/ui/automap.c:738")]
        [NotOriginal(NotOriginalKind.Addition, "the original polls without pause; each poll that finds no button waits a tick, and so does each pass after a click")]
        public static IEnumerable<Request> DeleteNoteMode(GameState g)
        {
            var a = g.Automap;
            var button = a.Layout.ButtonBoxes[a.Layout.DeleteNoteButton];
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            for (;;)
            {
                bool back = false;
                while (Mouse.PollButtons(g) == 0 && !(back = Keyboard.Back(g))) yield return Request.Frame(1);
                if (back) break;
                int x = g.Input.PointerRow, y = g.Input.PointerCol;
                if (InButton(button, x, y)) break;
                if (x >= NoteRowFirst && x <= NoteRowLast && y >= NoteColFirst && y <= DeleteColLast)
                {
                    var notes = AutomapCells.Shown(g).Notes;
                    int found = NoteAt(g, notes, x + a.OriginX * CellRows, y + a.OriginY * CellCols);
                    if (found >= 0)
                    {
                        AutomapNotes.Remove(notes, found);
                        ShowWindow(g);
                    }
                }
                yield return Request.Frame(1);
            }
            WorldClicks.Flush(g);
        }
    }
}
