// SPDX-License-Identifier: GPL-3.0-only
// The two-button question (revenloft-re src/game/ui/menu.c, ui_confirm_dialogue): a frame of stone tiles over the view
// (each tile one of its pictures drawn from the game's random numbers), the question centred in it and two buttons; the
// left one answers 0 (no), the right one 1 (yes). The rest asks with it; the game menu's quit will too.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class ConfirmDialog
    {
        /// <summary>The pictures past the HUD base: the stone tiles (four fill pictures, then the edges and corners) and the two buttons (up and pressed).</summary>
        public const int Tiles = 0x35, Buttons = 0x63;
        /// <summary>The frame's first and last rows (exclusive) and columns (exclusive) of the fill; the edges' last row and column.</summary>
        public const int Top = 0xa0, Bottom = 0xf0, Left = 0x20, Right = 0x120, EdgeRow = 0xe0, EdgeCol = 0x118;
        /// <summary>The question: its row, the span it is centred in (first column, width), its font.</summary>
        public const int TextRow = 0xaa, TextCol = 0x20, TextWidth = 0x100, Font = 1;
        /// <summary>The buttons: their row, the no button's and the yes button's column, the rows and columns of a button's click area.</summary>
        public const int ButtonRow = 0xc8, NoCol = 0x60, YesCol = 0xb0, ClickRows = 0x18, ClickCols = 0x30;
        /// <summary>The ticks a pressed button stands before the question closes.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original showed the pressed button and returned at once, leaving the question on the screen until something drew over it; here it stands one frame of the game's main loop, then the page closes")]
        public const int PressedTicks = 2;

        /// <summary>
        /// Shows <paramref name="question"/> in the stone frame with the two buttons and waits for a click on one of them:
        /// <paramref name="answer"/> gets 0 for the left (no), 1 for the right (yes); clicks elsewhere are ignored. The tiles
        /// draw the game's random numbers in the original's order (5 x 32 fill tiles, 31 x 2 top and bottom edge tiles, 3 x 2
        /// side edge tiles: 228 numbers), so the numbers after the question are the original's.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "ui_confirm_dialogue")]
        [NotOriginal(NotOriginalKind.Addition, "the question is a page over the play screen (ScreenLayers.OpenPage), closed after the answer; the original drew it on the back page and flipped")]
        public static IEnumerable<Request> Ask(GameState g, string question, Out<int> answer)
        {
            var art = g.Art;
            var page = g.Screen.OpenPage();
            var random = g.Random;
            for (int row = Top; row < Bottom; row += 0x10)
                for (int col = Left; col < Right; col += 8) Tile(page, art, (int)((uint)random.Next() * 4 >> 15), row, col);
            for (int col = Left; col < EdgeCol; col += 8)
            {
                Tile(page, art, (int)((uint)random.Next() * 2 >> 15) + 9, Top, col);
                Tile(page, art, (int)((uint)random.Next() * 2 >> 15) + 5, EdgeRow, col);
            }
            for (int row = Top + 0x10; row < EdgeRow; row += 0x10)
            {
                Tile(page, art, (int)((uint)random.Next() * 2 >> 15) + 0xc, row, Left);
                Tile(page, art, (int)((uint)random.Next() * 2 >> 15) + 0xe, row, EdgeCol);
            }
            Tile(page, art, 8, Top, Left);
            Tile(page, art, 0xb, Top, EdgeCol);
            Tile(page, art, 4, EdgeRow, Left);
            Tile(page, art, 7, EdgeRow, EdgeCol);
            var font = art?.Font(Font);
            if (font != null) page.Text(font, question, TextCol + ((TextWidth - TextWrap.Measure(font, question)) >> 1), TextRow);
            Button(page, art, 0, NoCol);
            Button(page, art, 2, YesCol);
            g.Screen.Version++;
            for (;;)
            {
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
                int r = g.Input.PointerRow, c = g.Input.PointerCol;
                if (r < ButtonRow || r > ButtonRow + ClickRows) continue;
                int picked = c >= NoCol && c < NoCol + ClickCols ? 0 : c >= YesCol && c < YesCol + ClickCols ? 1 : -1;
                if (picked < 0) continue;
                Button(page, art, picked == 0 ? 1 : 3, picked == 0 ? NoCol : YesCol);
                g.Screen.Version++;
                answer.Value = picked;
                yield return Request.Frame(PressedTicks);
                g.Screen.ClosePage();
                yield break;
            }
        }

        // gfx_draw_res(sprite, row, col, HUD base + Tiles, 0)
        static void Tile(IndexedCanvas page, ScreenArt art, int sprite, int row, int col)
        {
            if (art == null || art.HudBase < 0) return;
            page.Draw(art.Sprite(0, art.HudBase + Tiles, sprite), col, row);
        }

        // gfx_draw_res(sprite, ButtonRow, col, HUD base + Buttons, 0)
        static void Button(IndexedCanvas page, ScreenArt art, int sprite, int col)
        {
            if (art == null || art.HudBase < 0) return;
            page.Draw(art.Sprite(0, art.HudBase + Buttons, sprite), col, ButtonRow);
        }
    }
}
