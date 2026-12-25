// SPDX-License-Identifier: GPL-3.0-only
// A placard standing in for a film whose file is missing (no CD folder): two centred lines in font 1 in the original's
// stone frame, until the player clicks. Not in the original, which ended the program there.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class Placard
    {
        /// <summary>The frame: row, column, rows, columns; the two lines' rows; the font.</summary>
        public const int Row = 0x60, Col = 0x50, Rows = 0x40, Cols = 0xa0, FirstLine = 0x70, SecondLine = 0x84, Font = 1;
        /// <summary>The second line of every placard.</summary>
        public const string NoFilm = "(no film file)";

        /// <summary>
        /// A placard with <paramref name="title"/> over "(no film file)" in a stone frame; the page is shown until the
        /// buttons are released, pressed and released, then the queued clicks are dropped.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "stands in for a film whose file is missing (no CD folder), where the original ended the program (DF-E147; Thomas, 21.12.2026: \"Tafel wie heute\"); " +
                                               "its frame's tiles come from a generator of its own (ScreenLayers.PlacardTiles), so the game's random numbers stay the original's")]
        public static IEnumerable<Request> Show(GameState g, string title)
        {
            var art = g.Art;
            var font = art?.Font(Font);
            var page = g.Screen.OpenPage();
            StoneFrame.Draw(page, art, g.Screen.PlacardTiles, Row, Col, Rows, Cols);
            if (font != null)
            {
                string noFilm = g.Phrase(NoFilm);
                page.Text(font, title, (TextWrap.ScreenWidth - TextWrap.Measure(font, title)) >> 1, FirstLine);
                page.Text(font, noFilm, (TextWrap.ScreenWidth - TextWrap.Measure(font, noFilm)) >> 1, SecondLine);
            }
            g.Screen.Version++;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g)) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            g.Screen.ClosePage();
            WorldClicks.Flush(g);
        }
    }
}
