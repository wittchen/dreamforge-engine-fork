// SPDX-License-Identifier: GPL-3.0-only
// The magnifying glass over a letter (revenloft-re src/game/items/use.c ui_magnifier_run): a lens follows the pointer
// over the page on show and shows in it the page drawn behind (the tinted one), framed by its HUD picture, until a click.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class Magnifier
    {
        /// <summary>
        /// The lens follows the pointer until a button is pressed: at the pointer's row and its column rounded down to the
        /// layout's multiple, it shows <paramref name="back"/> there (the page drawn but not on show) over the page on
        /// show, with the lens frame around it. Each time the pointer moves the page is drawn anew.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/items/use.c", "ui_magnifier_run")]
        [NotOriginal(NotOriginalKind.Addition, "the page on show is kept as one picture and the page drawn anew from it, the lens and its frame each time the pointer moves, " +
                                               "where the original saved the rectangle around the lens on each of its two display pages and put it back; the screen is the same")]
        [OriginalBugKept("B210", "kept as the original (Thomas, 16.12.2026: as in the original; it changes no saved byte and no balance): the menu request (the pointer reached the top row) is dropped when the lens starts and when it ends",
                         "src/game/items/use.c:351, 382")]
        public static IEnumerable<Request> Run(GameState g, IndexedCanvas back)
        {
            var l = g.InventoryLayout;
            var page = g.Screen.Page;
            var shown = ScreenLayers.BlockPicture((short[])page.Px.Clone(), page.Width, page.Height);
            g.MenuRequest = 0;
            int row = g.Input.PointerRow, col = g.Input.PointerCol;
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g))
            {
                int lensRow = row, lensCol = LensCol(l, col);
                page.Fill(IndexedCanvas.Clear);
                page.Draw(shown, 0, 0);
                DrawLens(g, page, back, lensRow, lensCol);
                g.Screen.Version++;
                do
                {
                    yield return Request.Frame(1);
                    row = g.Input.PointerRow;
                    col = g.Input.PointerCol;
                    if (Mouse.PollButtons(g) != 0 || g.Input.EscapeInWait) break;
                } while (row == lensRow && LensCol(l, col) == lensCol);
            }
            g.MenuRequest = 0;
        }

        /// <summary>The lens's left column for the pointer at column <paramref name="col"/>: rounded down to the layout's multiple.</summary>
        public static int LensCol(InventoryLayout l, int col) => col & ~(l.LensColAlign - 1);

        /// <summary>
        /// The lens at (<paramref name="lensRow"/>, <paramref name="lensCol"/>): the layout's rows and columns of
        /// <paramref name="back"/> there, cut at the screen's edges, then the frame (HUD entry) from its place off the corner.
        /// </summary>
        public static void DrawLens(GameState g, IndexedCanvas page, IndexedCanvas back, int lensRow, int lensCol)
        {
            var l = g.InventoryLayout;
            int row0 = System.Math.Max(0, lensRow), col0 = System.Math.Max(0, lensCol);
            int row1 = System.Math.Min(page.Height, lensRow + l.LensRows), col1 = System.Math.Min(page.Width, lensCol + l.LensCols);
            if (row1 > row0 && col1 > col0)
            {
                int rows = row1 - row0, cols = col1 - col0;
                var block = new short[rows * cols];
                for (int r = 0; r < rows; r++) System.Array.Copy(back.Px, (row0 + r) * back.Width + col0, block, r * cols, cols);
                page.Draw(ScreenLayers.BlockPicture(block, cols, rows), col0, row0);
            }
            var art = g.Art;
            if (art == null || l.LensFrameEntry < 0) return;
            int entry = art.HudBase + l.LensFrameEntry;
            var frame = art.Sheet(0, entry);
            if (frame != null) page.Draw(Picture.Of(frame, 0, "RES0", entry), lensCol + l.LensFrameCol, lensRow + l.LensFrameRow);
        }
    }
}
