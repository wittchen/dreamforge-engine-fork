// SPDX-License-Identifier: GPL-3.0-only
// A picture on a wall or a fixture, looked at (revenloft-re src/game/world/interact.c, ui_show_picture): the picture
// from RES9 in the middle of the screen until the player clicks or presses a key.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class PicturePage
    {
        /// <summary>The screen on show while a picture is (UI_SCREEN_PICTURE).</summary>
        public const int ScreenPicture = 2;
        /// <summary>The RES file of the pictures.</summary>
        public const int Group = 9;
        /// <summary>The point the picture is centred on: row, column.</summary>
        public const int CentreRow = 0x84, CentreCol = 0xa0;
        /// <summary>The caption's row, column, rows per line, width and font.</summary>
        public const int CaptionRow = 0x20, CaptionCol = 0x40, CaptionStep = 0x12, CaptionWidth = 0xc0, CaptionFont = 2;

        /// <summary>
        /// Picture <paramref name="picture"/> centred on (0x84, 0xa0), never above or left of the screen's corner; the
        /// game's captioned picture gets its caption, a 256 x 256 picture the pieces of the view's frame. The screen is
        /// the picture screen until the buttons are released, then a button or key, then all released and no key held;
        /// then the play screen shows again, the queued clicks are dropped and the old screen comes back.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "ui_show_picture")]
        public static IEnumerable<Request> Show(GameState g, int picture)
        {
            int oldScreen = g.UiScreen;
            g.UiScreen = ScreenPicture;
            var art = g.Art;
            var page = g.Screen.OpenPage();
            var sheet = art?.Sheet(Group, picture);
            int rows = sheet == null ? 0 : sheet.Count * sheet.Height, cols = sheet?.Width ?? 0;
            int row = CentreRow - rows / 2, col = CentreCol - cols / 2;
            if (row < 0) row = 0;
            if (col < 0) col = 0;
            if (sheet != null)
            {
                if (sheet.Height == 1 && sheet.Count > 1) page.Draw(Picture.Of(sheet, 0, "RES" + Group, picture), col, row);
                else
                    for (int k = 0; k < sheet.Count; k++) page.Draw(Picture.Of(sheet, k, "RES" + Group, picture), col, row + k * sheet.Height);
            }
            if (picture == g.Clicks.CaptionedPicture)
                TextWrap.Draw(page, art?.Font(CaptionFont), false, CaptionRow, CaptionCol, CaptionStep, CaptionWidth, art?.Text(g.Clicks.PictureCaption) ?? "");
            if (cols == 0x100 && rows == 0x100 && art != null) PlayScreen.DrawViewPieces(page, art.Layout, System.Math.Max(0, g.PaletteSet), art.Sheet);
            g.Screen.Version++;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && Keyboard.NextEvent(g, false) == 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) != 0 || Keyboard.NextEvent(g, false) != 0) yield return Request.Frame(1);
            g.Screen.ClosePage();
            WorldClicks.Flush(g);
            g.UiScreen = oldScreen;
        }
    }
}
