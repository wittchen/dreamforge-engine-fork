// SPDX-License-Identifier: GPL-3.0-only
// A page of text a level script shows (revenloft-re src/game/script/trigger.c, script_run_trigger, TRIG_SHOW_TEXT):
// the stone frame over the view with the text in it, until the player clicks.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class TextPage
    {
        /// <summary>The frame and the text in it: row, column, rows, columns; the text's rows per line and font.</summary>
        public const int Row = 0x10, Col = 0x30, Rows = 0xc8, Cols = 0xc8, LineStep = 10, Font = 1;

        /// <summary>
        /// String <paramref name="line"/> of the game's strings in a stone frame; the page is shown until the buttons are
        /// released, pressed and released, then the play screen shows again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/trigger.c", "script_run_trigger")]
        public static IEnumerable<Request> Show(GameState g, int line)
        {
            var art = g.Art;
            var page = g.Screen.OpenPage();
            StoneFrame.Draw(page, art, g.Random, Row, Col, Rows, Cols);
            TextWrap.Draw(page, art?.Font(Font), false, Row, Col, LineStep, Cols, art?.Text(line) ?? "");
            g.Screen.Version++;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g)) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            g.Screen.ClosePage();
        }
    }
}
