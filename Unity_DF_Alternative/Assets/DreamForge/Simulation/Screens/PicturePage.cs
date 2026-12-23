// SPDX-License-Identifier: GPL-3.0-only
// A picture on a wall or a fixture, looked at (revenloft-re src/game/world/interact.c, ui_show_picture): the picture
// from RES9 in the middle of the screen until the player clicks or presses a key.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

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
        /// <summary>The caption's row, column, rows per line and width.</summary>
        public const int CaptionRow = 0x20, CaptionCol = 0x40, CaptionStep = 0x12, CaptionWidth = 0xc0;

        /// <summary>
        /// Picture <paramref name="picture"/> centred on (0x84, 0xa0), never above or left of the screen's corner; the
        /// game's captioned picture gets its caption, a 256 x 256 picture the pieces of the view's frame. The screen is
        /// the picture screen until the buttons are released, then a button or key, then all released and no key held;
        /// then the play screen shows again, the queued clicks are dropped and the old screen comes back. With a palette of its
        /// own (<paramref name="palette"/>, a COLORS entry; -1: that of the play screen) the picture stands alone on the screen,
        /// between fades. A caption the party can read (<see cref="ClickTables.CaptionIsRead"/>, M) is written over it after the first click.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "ui_show_picture")]
        [PortedFrom("menzo-code2", "0x00036a8c")]
        [PortedFrom("prophet-code2", "0x0003fa44")]
        public static IEnumerable<Request> Show(GameState g, int picture, int palette = -1)
        {
            int oldScreen = g.UiScreen;
            g.UiScreen = ScreenPicture;
            if (palette != -1)
            {
                yield return Request.Call(FadeTo(g, palette, own => DrawCentred(g, own, picture)));
                yield return Request.Call(Clicked(g));
                yield return Request.Call(FadeBack(g));
                g.UiScreen = oldScreen;
                yield break;
            }
            var art = g.Art;
            var page = g.Screen.OpenPage();
            DrawCentred(g, page, picture);
            var sheet = art?.Sheet(Group, picture);
            int rows = sheet == null ? 0 : sheet.Count * sheet.Height, cols = sheet?.Width ?? 0;
            var clicks = g.Clicks;
            bool captioned = picture == clicks.CaptionedPicture;
            if (captioned) DrawCaption(g, page, clicks.CaptionFont);
            if (cols == 0x100 && rows == 0x100 && art != null) PlayScreen.DrawViewPieces(page, art.Layout, g.PictureSet, art.Sheet);
            g.Screen.Version++;
            yield return Request.Call(Clicked(g));
            if (captioned && clicks.CaptionIsRead != null && clicks.CaptionIsRead(g))
            {
                var read = new IndexedCanvas(page.Width, page.Height);
                read.CopyFrom(page);
                DrawCentred(g, read, picture);
                DrawCaption(g, read, clicks.CaptionReadFont);
                yield return Request.Call(DocumentPage.RunOver(g, page, read));
                yield return Request.Call(Clicked(g));
            }
            g.Screen.ClosePage();
            WorldClicks.Flush(g);
            g.UiScreen = oldScreen;
        }

        static void DrawCaption(GameState g, IndexedCanvas page, int font) =>
            TextWrap.Draw(page, g.Art?.Font(font), false, CaptionRow, CaptionCol, CaptionStep, CaptionWidth, g.Art?.Text(g.Clicks.PictureCaption) ?? "");

        // The picture centred on the point, never above or left of the screen's corner; returns its corner.
        internal static (int Row, int Col) DrawCentred(GameState g, IndexedCanvas page, int picture)
        {
            var sheet = g.Art?.Sheet(Group, picture);
            int rows = sheet == null ? 0 : sheet.Count * sheet.Height, cols = sheet?.Width ?? 0;
            int row = CentreRow - rows / 2, col = CentreCol - cols / 2;
            if (row < 0) row = 0;
            if (col < 0) col = 0;
            DrawWhole(page, sheet, picture, row, col);
            return (row, col);
        }

        /// <summary>All strips of picture <paramref name="picture"/>, one under the other, through <paramref name="remap"/> when it is given.</summary>
        public static void DrawWhole(IndexedCanvas page, SpriteSheet sheet, int picture, int row, int col, byte[] remap = null)
        {
            if (sheet == null) return;
            if (sheet.Height == 1 && sheet.Count > 1) page.Draw(Picture.Of(sheet, 0, "RES" + Group, picture), col, row, remap: remap);
            else
                for (int k = 0; k < sheet.Count; k++) page.Draw(Picture.Of(sheet, k, "RES" + Group, picture), col, row + k * sheet.Height, remap: remap);
        }

        // The buttons released, then a button or key, then all released and no key held.
        internal static IEnumerable<Request> Clicked(GameState g)
        {
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && Keyboard.NextEvent(g, false) == 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) != 0 || Keyboard.NextEvent(g, false) != 0) yield return Request.Frame(1);
        }

        /// <summary>The play screen fades out, and what <paramref name="draw"/> puts on the empty whole screen fades in, in the colours of COLORS entry <paramref name="palette"/>.</summary>
        [PortedFrom("prophet-code2", "0x0003fa44, 0x00045dc4")]
        [NotOriginal(NotOriginalKind.Addition, "the fades are the presentation's (GameState.PaletteFadesOut, PaletteFadesIn), each waiting SpellBookScreen.FadeTicks")]
        internal static IEnumerable<Request> FadeTo(GameState g, int palette, System.Action<IndexedCanvas> draw)
        {
            g.PaletteFadesOut++;
            yield return Request.Frame(SpellBookScreen.FadeTicks);
            g.ScreenPalette = palette;
            g.ScreenPaletteDimmed = false;
            draw(g.Screen.OpenFull());
            g.Screen.Version++;
            g.PaletteFadesIn++;
            yield return Request.Frame(SpellBookScreen.FadeTicks);
        }

        /// <summary>The way back from <see cref="FadeTo"/>: the play screen in its own colours, the clicks made meanwhile dropped.</summary>
        [PortedFrom("prophet-code2", "0x0003fa44, 0x00045dc4")]
        internal static IEnumerable<Request> FadeBack(GameState g)
        {
            g.PaletteFadesOut++;
            yield return Request.Frame(SpellBookScreen.FadeTicks);
            g.Screen.CloseFull();
            g.ScreenPalette = SpellBookScreen.NoPalette;
            WorldClicks.Flush(g);
            g.PaletteFadesIn++;
        }
    }
}
