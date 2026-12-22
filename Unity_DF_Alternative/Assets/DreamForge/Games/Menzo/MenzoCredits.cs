// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the credits, 94 lines that scroll up over the title's picture until a click or a key
// (docs/formats/cutscenes.md). In the original only the title's menu shows them.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoCredits
    {
        /// <summary>The COLORS entry of the title and its picture, counted from the screens' pictures.</summary>
        public const int Palette = 0x18, Background = 0;
        /// <summary>The lines, those kept at once, a line's rows, the font.</summary>
        public const int LineCount = 0x5e, Buffers = 17, LineHeight = 16, Font = 0;
        /// <summary>The first row of the first line, the rows of the window and the first of them.</summary>
        public const int Top = 0x52, WindowTop = 0x76, WindowRows = 200;
        /// <summary>Where a line's first half ends and its second begins.</summary>
        public const int LeftEnd = 0x9b, RightStart = 0xa0;
        /// <summary>The position the lines start at and the one they begin again at.</summary>
        public const int Start = 0x4d0, Wrap = LineCount * LineHeight;

        const int Music = 0x28;

        /// <summary>The lines that are headings: centred, the others in two halves.</summary>
        [PortedFrom("menzo-code2", "0x00020edc")]
        static readonly int[] Headings = { 0, 2, 0x16, 0x29, 0x2b };

        /// <summary>The colours of the letters: two of the font's are others here.</summary>
        [PortedFrom("menzo-code2", "0x00020edc")]
        static byte[] Letters()
        {
            var map = new byte[256];
            for (int k = 0; k < map.Length; k++) map[k] = (byte)k;
            map[0x17] = 1;
            map[8] = 0;
            return map;
        }

        /// <summary>
        /// The credits over the title's picture with their music: each tick the lines are two rows higher, seen in the
        /// window's rows only; the last is followed by the first. A mouse button or a key ends them, once those of before are
        /// let go; then the music fades.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00020cc0, 0x00020edc")]
        [NotOriginal(NotOriginalKind.Placeholder, "the title's menu, which shows them, comes with the title: a start option does till then")]
        public static IEnumerable<Request> Run(GameState g)
        {
            var pages = g.Screen.Pages;
            pages.Open();
            g.Screen.FullOverPlay = false;
            g.FilmHidesPointer = true;
            TitleScreen.ShowPalette(g, Palette);
            DrawBackground(g, pages.Draw);
            pages.Show(pages.DrawPage);
            pages.ShowBack();
            pages.DrawPage ^= 1;
            MusicPlayer.PlayFade(g, Music, 0, g.Music.FadeTime);
            var lines = new string[Buffers];
            var letters = Letters();
            int at = Start;
            while (Mouse.PollButtons(g) != 0 || Keyboard.NextEvent(g, false) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0 && Keyboard.NextEvent(g, false) == 0)
            {
                Ticks.FrameMark(g);
                pages.Draw.Fill(IndexedCanvas.Clear);
                DrawBackground(g, pages.Draw);
                Lines(g, lines, at, pages.Draw, letters);
                pages.CopyRegion(pages.DrawPage, WindowTop, 0, WindowRows, TextWrap.ScreenWidth);
                at = (at + 1) % Wrap;
                Lines(g, lines, at, null, letters);
                at = (at + 1) % Wrap;
                yield return Request.Frame(1);
            }
            MusicPlayer.FadeOut(g, g.Music.FadeTime);
            yield return Request.Call(MusicPlayer.WaitFade(g));
            MusicPlayer.Stop(g);
            g.FilmHidesPointer = false;
            Keyboard.Drain(g);
            WorldClicks.Flush(g);
        }

        /// <summary>
        /// The 17 lines at position <paramref name="at"/>: at a line's border they move up by one and the next comes in; with
        /// a <paramref name="page"/> they are drawn there.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00020d28, 0x00020d90, 0x00020e20")]
        public static void Lines(GameState g, string[] lines, int at, IndexedCanvas page, byte[] letters)
        {
            int line = at / LineHeight, off = at % LineHeight;
            if (off == 0)
            {
                Array.Copy(lines, 1, lines, 0, Buffers - 1);
                lines[Buffers - 1] = g.Art?.Text(g.Art.CreditsTextBase + (line + LineHeight) % LineCount) ?? "";
            }
            var font = g.Art?.Font(Font);
            if (page == null || font == null) return;
            for (int k = 0; k < Buffers; k++)
            {
                string text = lines[k] ?? "";
                int row = Top - off + k * LineHeight, tab = text.IndexOf('\t');
                if (Array.IndexOf(Headings, (line + k) % LineCount) >= 0)
                {
                    page.Text(font, text, (TextWrap.ScreenWidth - TextWrap.Measure(font, text)) / 2, row, letters);
                    continue;
                }
                string left = tab < 0 ? text : text.Substring(0, tab), right = tab < 0 ? "" : text.Substring(tab + 1).Replace("\t", "");
                page.Text(font, left, LeftEnd - TextWrap.Measure(font, left), row, letters);
                page.Text(font, right, RightStart, row, letters);
            }
        }

        static void DrawBackground(GameState g, IndexedCanvas page)
        {
            if (g.Art != null && g.Art.HudBase >= 0) page.Draw(g.Art.Sprite(0, g.Art.HudBase + Background, 0), 0, 0);
        }
    }
}
