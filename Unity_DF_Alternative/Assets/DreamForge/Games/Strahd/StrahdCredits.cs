// SPDX-License-Identifier: GPL-3.0-only
// Strahd's credits after the endings (films 10 and 11): two pictures behind 192 lines that scroll up until a click or a
// key, then the program ends (revenloft-re src/game/ui/credits.c, credits_run; docs/formats/cutscenes.md).
// The screen draws on the original's two video pages (ScreenPages): each pass draws the pictures and the lines on the
// draw page and copies only rows 82 to 317 onto the page shown, so the lines appear and go at those rows' edges.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdCredits
    {
        /// <summary>The two pictures (RES0 entries past the HUD base) and the rows they stand at: the upper and the lower half of the screen.</summary>
        public const int UpperPicture = 0x65, LowerPicture = 0x66, LowerRow = 0xc8;
        /// <summary>The black box of the first pass (gfx_rect_fill(0xec, 0x53, 0xa0, 0x78, 0)): row, column, rows, columns.</summary>
        public const int BoxRow = 0xec, BoxCol = 0x53, BoxRows = 0xa0, BoxCols = 0x78;
        /// <summary>The COLORS entry of the credits and their sound (past the interface sound base).</summary>
        public const int Palette = 0xd, Sound = 0x11;
        internal static readonly ScreenPictures Pictures = new ScreenPictures { First = UpperPicture, Count = 2, Palette = Palette, PastHudBase = true };
        /// <summary>The line buffers (17 lines stand in the window at once), the lines (192) and the first line's string.</summary>
        public const int Buffers = 17, LineCount = 0xc0, FirstString = 0x371;
        /// <summary>The font, the middle column the lines are centred on, the window's first row and its rows, the line height.</summary>
        public const int Font = 5, Middle = 0xa0, Top = 0x52, WindowRows = 0xec, LineHeight = 16;
        /// <summary>The underline: rows below the line's top and its colour.</summary>
        public const int UnderlineDrop = 12, UnderlineColour = 0x1b;
        /// <summary>The scroll position the credits start at and the one it wraps at (192 lines of 16 rows).</summary>
        public const int Start = 0xaf0, Wrap = 0xc00;

        /// <summary>Per credits line: 1 when it is underlined (a heading); g_credits_underline, of which the original writes the first 168 values.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/credits_data.c", "g_credits_underline")]
        public static readonly byte[] Underlined =
        {
            1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0,
            0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0, 1,
            0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0, 1,
            0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0,
            0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0,
            0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            1, 0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0,
            1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 1, 0,
            0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        };

        /// <summary>
        /// The credits: the two pictures on both pages, the credits' palette with their sound, faded in; then each pass (one
        /// tick) draws the pictures and the 17 lines on the draw page, copies the window's rows onto the page shown and moves
        /// the lines up by 2 rows, until a mouse button or a pending key (looked at, not taken); then the music and the
        /// palette fade out, the music stops, both pages are cleared, and the program ends with exit code 0 (Thomas,
        /// 21.12.2026: "Programm endet"). No music of their own: what the ending's film started last plays on.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/credits.c", "credits_run")]
        [PortedFrom("revenloft-re", "src/game/ui/credits.c", "credits_alloc_lines")]
        [OriginalBugKept("DF-E155", "found in the fork's reading, not in revenloft-re's list: the key that ends the credits is only looked at (ENG_EVENT_PEEK), and the film before looks at Escape without taking it, " +
                                    "so Escape still held from skipping the ending's film ends the credits at once (the film's side: DF-E148; Thomas, 21.12.2026: \"Wie im Original\")", "src/game/ui/credits.c:89")]
        [NotOriginal(NotOriginalKind.Addition, "the pages start empty and the screen is one of its own (no play screen shows through where a picture leaves a pixel see-through); the original's pages held the ending film's last picture")]
        [NotOriginal(NotOriginalKind.Addition, "the whole screen fades in from black over the fades' ticks (TitleScreen.FadeTicks): the original set the credits' palette with entries 0x90 to 0xfe black and faded in only 0x90 to 0xff, " +
                                               "but the presentation fades the whole window; the film's palette (GameState.FilmPalette) is put aside, as the original's palette replaced it")]
        [NotOriginal(NotOriginalKind.Addition, "the palette's fade out stands the fades' ticks; the original's took the machine's time")]
        [NotOriginal(NotOriginalKind.Addition, "each pass clears the draw page before it draws the pictures, so the calls of the lines that cross the pictures' border (row 200) do not pile up pass after pass; " +
                                               "the two pictures have no see-through pixel in the game's data, so the pixels stay the original's")]
        public static IEnumerable<Request> Run(GameState g)
        {
            var pages = g.Screen.Pages;
            pages.Open();
            g.Screen.FullOverPlay = false;
            // the first pass: the pictures and the box, onto the other page too
            DrawPictures(g, pages.Draw);
            pages.Draw.Rect(BoxCol, BoxRow, BoxCols, BoxRows, 0);
            DuplicateAndFlip(pages);
            g.FilmPalette = null;                                       // pal_load(COLORS, 0xd), gfx_set_palette
            g.FilmPaletteVersion++;
            g.ScreenPalette = Palette;
            // the second pass: the pictures again (over the box), onto the other page too
            DrawPictures(g, pages.Draw);
            DuplicateAndFlip(pages);
            if (g.UiSoundBase >= 0) SoundQueue.Play(g, g.UiSoundBase + Sound);
            g.PaletteFadesOut++;                                        // pal_fade_in from black
            g.PaletteFadesIn++;
            yield return Request.Frame(TitleScreen.FadeTicks);
            bool german = German(g);
            int scroll = german ? StrahdGerman.CreditsStart : Start, wrap = german ? StrahdGerman.CreditsWrap : Wrap;
            var lines = NewLines();
            while (Mouse.PollButtons(g) == 0 && Keyboard.NextEvent(g, false) == 0)
            {
                Ticks.FrameMark(g);
                pages.Draw.Fill(IndexedCanvas.Clear);                   // not the original's: see the attribute
                DrawPictures(g, pages.Draw);
                DrawLines(g, lines, scroll, pages.Draw);
                scroll++;
                pages.CopyRegion(pages.DrawPage, Top, 0, WindowRows, TextWrap.ScreenWidth);
                scroll %= wrap;
                DrawLines(g, lines, scroll, null);                      // credits_draw_lines(scroll, 0): odd, so it never loads a line
                scroll++;
                scroll %= wrap;
                yield return Request.Frame(1);                          // clock_wait_ticks(1, 0)
            }
            MusicPlayer.FadeOut(g, g.Music.FadeTime);                   // snd_music_fade_out(0x9c4)
            g.PaletteFadesOut++;                                        // pal_fade_out
            yield return Request.Frame(TitleScreen.FadeTicks);
            yield return Request.Call(MusicPlayer.WaitFade(g));
            MusicPlayer.Stop(g);
            pages.Page[0].Fill(IndexedCanvas.Clear);                    // gfx_clear_both_pages
            pages.Page[1].Fill(IndexedCanvas.Clear);
            pages.Show(pages.ShowPage);
            yield return Request.Call(GameExit.Run(g, 0));
        }

        // The German edition's credits have more lines, with the names of its makers (StrahdGerman).
        static bool German(GameState g) => g.Art?.Phrases != null;
        static int Lines(GameState g) => German(g) ? StrahdGerman.CreditsLines : LineCount;

        /// <summary>The 17 line buffers, empty (credits_alloc_lines clears them).</summary>
        public static string[] NewLines()
        {
            var lines = new string[Buffers];
            for (int k = 0; k < Buffers; k++) lines[k] = "";
            return lines;
        }

        /// <summary>The buffers move up by one and the last gets credits line <paramref name="line"/> mod 192 (string 0x371 + line).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/credits.c", "credits_scroll_in_line")]
        public static void ScrollIn(GameState g, string[] lines, int line)
        {
            line %= Lines(g);
            for (int k = 0; k < Buffers - 1; k++) lines[k] = lines[k + 1];
            lines[Buffers - 1] = g.Art?.Text(FirstString + line) ?? "";
        }

        /// <summary>
        /// At scroll position <paramref name="scroll"/>: on a line's border (a multiple of 16) the next line comes in
        /// (<see cref="ScrollIn"/>, line scroll / 16 + 16); with a <paramref name="page"/> the 17 lines are drawn in font 5,
        /// each centred on column 160 at row 82 - scroll mod 16 + 16 k, and line scroll / 16 + k (mod 192) is underlined
        /// when the table says so, 12 rows below its top in colour 0x1b, as wide as the text and one more.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/credits.c", "credits_draw_lines")]
        [NotOriginal(NotOriginalKind.Addition, "the underline (gfx_vline, a line along the row) is drawn as a rectangle one row high: the same pixels in one call")]
        public static void DrawLines(GameState g, string[] lines, int scroll, IndexedCanvas page)
        {
            if (scroll % LineHeight == 0) ScrollIn(g, lines, scroll / LineHeight + LineHeight);
            if (page == null) return;
            var font = g.Art?.Font(Font);
            int line = scroll / LineHeight;
            for (int k = 0; k < Buffers; k++, line++)
            {
                int half = TextWrap.Measure(font, lines[k]) / 2;
                int x = Middle - half, y = Top - scroll % LineHeight + k * LineHeight;
                if (font != null) page.Text(font, lines[k], x, y);
                int shown = line % Lines(g);
                if (German(g) ? System.Array.IndexOf(StrahdGerman.CreditsUnderlined, shown) >= 0 : Underlined[shown] != 0) page.Rect(x, y + UnderlineDrop, half * 2 + 1, 1, UnderlineColour);
            }
        }

        // gfx_draw_res(0, 0, 0, HUD base + 0x65, 0) and gfx_draw_res(0, 0xc8, 0, HUD base + 0x66, 0)
        static void DrawPictures(GameState g, IndexedCanvas page)
        {
            var art = g.Art;
            if (art == null || art.HudBase < 0) return;
            page.Draw(art.Sprite(0, art.HudBase + UpperPicture, 0), 0, 0);
            page.Draw(art.Sprite(0, art.HudBase + LowerPicture, 0), 0, LowerRow);
        }

        // gfx_page_duplicate(g_draw_page ^ 1); g_draw_page ^= 1: the draw page copied onto the other page, which becomes the
        // draw page. One of the two is the page shown; the original draws on it in video memory, so it shows at once.
        static void DuplicateAndFlip(ScreenPages pages)
        {
            int from = pages.DrawPage;
            pages.Page[from ^ 1].CopyFrom(pages.Page[from]);
            pages.Show(pages.ShowPage);
            pages.DrawPage = from ^ 1;
        }
    }
}
