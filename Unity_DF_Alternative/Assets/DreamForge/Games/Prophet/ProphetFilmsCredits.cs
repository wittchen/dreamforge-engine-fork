// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the credits after an ending, 140 lines that scroll up on the black screen while a voice speaks
// (docs/formats/cutscenes.md). The title's menu has a shorter list with music, which comes with the title.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetFilmsCredits
    {
        /// <summary>The lines, those kept at once, a line's rows, the font.</summary>
        public const int LineCount = 0x8c, Buffers = 17, LineHeight = 16, Font = 0;
        /// <summary>The row the lines vanish at, and the rows of the window below it.</summary>
        public const int Top = 0x34, WindowRows = 0x100;
        /// <summary>The place the lines start at, and the frames of two rows and two ticks each.</summary>
        public const int Start = 0x7b0, Frames = 0x3f2;
        const int LeftEnd = 0x9b, RightStart = 0xa0, Voice = 0x84, StepTicks = 2;
        /// <summary>The letters' colour in the font; at the window's edges it becomes a darker one, of 0 to 0xf.</summary>
        const byte Letter = 0xf;

        /// <summary>The lines that are headings: centred, the others in two halves.</summary>
        [PortedFrom("prophet-code2", "0x000249e4")]
        static readonly int[] Headings = { 0, 2, 4, 0x1d, 0x2f, 0x31, 0x78 };

        /// <summary>The credits; the right mouse button or Esc ends them with the voice, else they stand until it has ended.</summary>
        [PortedFrom("prophet-code2", "0x000249e4")]
        public static IEnumerable<Request> Run(GameState g)
        {
            var page = g.Screen.OpenFull();
            g.FilmHidesPointer = true;
            TitleScreen.ShowPalette(g, ProphetFilmsEnd.Palette);
            SoundQueue.PlayVoice(g, Voice);
            while (Mouse.PollButtons(g) != 0 || Keyboard.NextEvent(g, false) != 0) yield return Request.Frame(1);
            var lines = new string[Buffers];
            int at = Start;
            for (int n = 0; n < Frames; n++)
            {
                if ((Mouse.PollButtons(g) & Mouse.ButtonRight) != 0 || Keyboard.NextEvent(g, false) == FilmPlayer.KeyEscape)
                {
                    SoundQueue.Stop(g);
                    break;
                }
                Ticks.FrameMark(g);
                page.Fill(IndexedCanvas.Clear);
                Lines(g, lines, at, page);
                g.Screen.Version++;
                at = (at + 1) % (LineCount * LineHeight);
                Lines(g, lines, at, null);
                at = (at + 1) % (LineCount * LineHeight);
                yield return Request.Frame(StepTicks);
            }
            while (SoundQueue.IsPlaying(g)) yield return Request.Frame(1);
            yield return Request.Call(MenzoStory.FadeOut(g));
            g.FilmHidesPointer = false;
            Keyboard.Drain(g);
            WorldClicks.Flush(g);
        }

        /// <summary>The letters' colour for a line whose first row is <paramref name="row"/>: from the window's edges a step brighter with every two rows.</summary>
        [PortedFrom("prophet-code2", "0x000243f0")]
        public static byte Shade(int row) => (byte)Math.Clamp(Math.Min(row - Top + 1, Top + WindowRows - row + 1) / 2, 0, Letter);

        /// <summary>The 17 lines at position <paramref name="at"/>: at a line's border they move up by one and the next comes in; with a <paramref name="page"/> they are drawn there.</summary>
        [PortedFrom("prophet-code2", "0x00024598, 0x000242f8, 0x0002435c")]
        public static void Lines(GameState g, string[] lines, int at, IndexedCanvas page)
        {
            int line = at / LineHeight, off = at % LineHeight;
            if (off == 0)
            {
                Array.Copy(lines, 1, lines, 0, Buffers - 1);
                lines[Buffers - 1] = g.Art?.Text(g.Art.CreditsTextBase + (line + LineHeight) % LineCount) ?? "";
            }
            var font = g.Art?.Font(Font);
            if (page == null || font == null) return;
            var letters = new byte[256];
            for (int k = 0; k < letters.Length; k++) letters[k] = (byte)k;
            for (int k = 0; k < Buffers; k++)
            {
                string text = lines[k] ?? "";
                int row = Top - off + k * LineHeight, tab = text.IndexOf('\t');
                letters[Letter] = Shade(row);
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
    }
}
