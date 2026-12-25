// SPDX-License-Identifier: GPL-3.0-only
// The message panel (revenloft-re src/game/ui/menu.c, ui_msg_panel): a small stone frame with a wrapped text over the
// screen on show, for the failures of saving and loading.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class MessagePanel
    {
        /// <summary>The frame's row, column, rows and columns; the text's row, column, line step and width; the font.</summary>
        public const int Row = 0xf, Col = 0x40, Rows = 0x32, Cols = 0xc0, TextRow = 0x14, TextCol = 0x46, LineStep = 0x12, TextWidth = 0xb4, Font = 1;

        /// <summary>
        /// Shows <paramref name="text"/> wrapped in the stone frame (its tiles from the game's random numbers) over the
        /// screen on show: on the whole screen when one is open (the save or load screen), else on a page over the play
        /// screen; it stands until the buttons are released, pressed and released, then the queued clicks are dropped.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "ui_msg_panel")]
        [OriginalBug("DF-E61", "the panel was shown and left at once, the menu or the main loop drawing over it, so a failure to save or load was hardly seen (the fork's find)",
                     "the panel stands until a click, as the pages do", "src/game/ui/menu.c:375-382")]
        [NotOriginal(NotOriginalKind.Addition, "the buttons are polled once a tick; drawn on the whole-screen layer when it is open, else on a page over the play screen that closes after the click; the original copied the page on show to the back page and drew there")]
        public static IEnumerable<Request> Show(GameState g, string text)
        {
            var art = g.Art;
            bool onPage = !g.Screen.FullOpen;
            var canvas = onPage ? g.Screen.OpenPage() : g.Screen.Full;
            var l = g.SaveScreen?.Panel ?? MessagePanelLayout.Default;
            l.Frame(canvas, art, g.Random, l.Row, Col, Rows, Cols);
            var font = art?.Font(l.Font);
            if (font != null) TextWrap.Draw(canvas, font, false, l.TextRow, TextCol, LineStep, TextWidth, text);
            g.Screen.Version++;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g)) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            if (onPage) g.Screen.ClosePage();
            WorldClicks.Flush(g);
        }
    }
}
