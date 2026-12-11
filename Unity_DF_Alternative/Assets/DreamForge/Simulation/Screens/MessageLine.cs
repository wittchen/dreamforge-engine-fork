// SPDX-License-Identifier: GPL-3.0-only
// The message line under the 3D view (revenloft-re src/game/ui/hud.c, hud_msg_draw, hud_msg_expire): a posted message
// (GameState.PostMessage) is drawn in font 1 at row 263, column 34 over the strip saved from the play screen, and the
// strip comes back when the message's deadline has passed.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class MessageLine
    {
        /// <summary>The strip the original restores: 11 rows of 256 columns from row 262, column 32 (msgline_saved_rect, view_redraw_screen).</summary>
        public const int Row = 0x106, Col = 0x20, SavedRows = 0xb, Cols = 0x100;
        /// <summary>The region the original copies to the shown page: 12 rows (gfx_page_copy_region).</summary>
        public const int CopiedRows = 0xc;
        /// <summary>Where the text starts, and its font.</summary>
        public const int TextRow = 0x107, TextCol = 0x22, Font = 1;

        /// <summary>
        /// A pending message is drawn over the restored strip and is no longer pending. Only the 12 x 256 region the
        /// original copies to the shown page is drawn: a longer text is cut at column 287.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_msg_draw")]
        [NotOriginal(NotOriginalKind.Inferred, "text past column 287 is cut: the original draws it on the drawing page only, outside the region it copies, " +
                                               "so it shows on every other frame until the screen is redrawn")]
        public static void Draw(GameState g)
        {
            if (g.MessagePending == 0) return;
            Restore(g);
            var font = g.Art?.Font(Font);
            if (font != null)
            {
                var clip = new ScreenBox(Col, Row, Cols, CopiedRows);
                int col = TextCol;
                foreach (char c in g.MessageText)
                {
                    if (c < GameFont.Characters) g.Screen.Message.DrawShaded(Picture.Of(font.Sheet, c, font.Res, font.Entry), col, TextRow, 0, clip);
                    col += font.Advance(c);
                }
            }
            g.MessagePending = 0;
            g.Screen.Version++;
        }

        /// <summary>When the deadline has passed, the strip is restored and the deadline is "never" (-1).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_msg_expire")]
        public static void Expire(GameState g)
        {
            if (!(g.Clock.Ticks > g.MessageExpires)) return;
            Restore(g);
            g.MessageExpires = unchecked((uint)-1);
            g.Screen.Version++;
        }

        // The saved strip drawn back: the play screen shows again in its 11 rows. The 12th row (273) keeps what was drawn
        // there, as in the original; while it holds nothing the layer starts afresh, so its list of drawing calls stays short.
        static void Restore(GameState g)
        {
            var c = g.Screen.Message;
            int last = (Row + SavedRows) * c.Width;
            bool lastRowEmpty = true;
            for (int col = Col; col < Col + Cols && lastRowEmpty; col++) lastRowEmpty = c.Px[last + col] == IndexedCanvas.Clear;
            if (lastRowEmpty) c.Fill(IndexedCanvas.Clear);
            else c.Erase(Col, Row, Cols, SavedRows);
        }
    }
}
