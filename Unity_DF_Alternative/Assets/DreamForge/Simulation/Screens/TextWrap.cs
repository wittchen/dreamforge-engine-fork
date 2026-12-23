// SPDX-License-Identifier: GPL-3.0-only
// Word-wrapped text (revenloft-re src/engine/gfx/textwrap.c, gfx_draw_text_wrapped): the speech bubble, the text page
// and the picture captions print their text with it, one line under the other, left-aligned or centred on the screen.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class TextWrap
    {
        /// <summary>The beginning of <paramref name="text"/> whose glyphs fit in <paramref name="room"/> columns (text_draw_clipped's cut).</summary>
        public static string Clip(GameFont font, string text, int room)
        {
            int i = 0;
            while (i < text.Length && (room -= font.Advance(text[i])) > 0) i++;
            return text.Substring(0, i);
        }

        /// <summary>The screen width the centred lines are centred in (text_draw_centred's span).</summary>
        public const int ScreenWidth = 0x140;

        /// <summary>
        /// Prints <paramref name="text"/> word-wrapped to <paramref name="maxWidth"/> pixels in <paramref name="font"/>,
        /// the first line at (<paramref name="row"/>, <paramref name="col"/>), each next one <paramref name="lineStep"/>
        /// rows lower; <paramref name="centred"/> centres each line on the 320 columns of the screen instead. A line ends
        /// before the word that would pass the width, the spaces after it are skipped; a byte 1 ends a line like the end
        /// of the text (B067). Returns the number of lines. Without a canvas or font it only counts (a font of width 0
        /// per character never wraps). The glyphs go through <paramref name="colour"/> when it is given, the text colour
        /// the original's text_draw_at and text_draw_centred draw with (text_set_colour).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/textwrap.c", "gfx_draw_text_wrapped")]
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_draw_centred")]
        [NotOriginal(NotOriginalKind.Addition, "a word wider than the line is printed with the rest of the text and ends the wrapping; " +
                                               "the original prints it again on every next line without end (no text of the game has such a word)")]
        public static int Draw(IndexedCanvas canvas, GameFont font, bool centred, int row, int col, int lineStep, int maxWidth, string text,
                               byte[] colour = null)
        {
            int lines = 0;
            if (string.IsNullOrEmpty(text)) return 0;
            var buf = (text + '\0').ToCharArray();
            int start = 0, lineEnd = 0, spaceWidth = 0;
            bool lineDone = false;
            for (;;)
            {
                if (lineDone)
                {
                    if (lineEnd < start)
                    {
                        Print(canvas, font, centred, row, col, Rest(buf, start), colour);
                        lines++;
                        break;
                    }
                    char saved = buf[lineEnd];
                    Print(canvas, font, centred, row, col, new string(buf, start, lineEnd - start), colour);
                    lines++;
                    if (saved == '\0') break;
                    row += lineStep;
                    lineDone = false;
                    spaceWidth = 0;
                    start = lineEnd + 1;
                    while (buf[start] == ' ') start++;
                }
                int lineWidth = 0, wordWidth = 0, scan = start;
                for (;;)
                {
                    lineWidth += wordWidth;
                    lineEnd = scan;
                    wordWidth = spaceWidth;
                    while (buf[scan] != ' ' && buf[scan] != '\0' && buf[scan] != '\x01') wordWidth += Width(font, buf[scan++]);
                    if (lineWidth + wordWidth > maxWidth)
                    {
                        lineEnd--;
                        break;
                    }
                    if (buf[scan] == '\0' || buf[scan] == '\x01')
                    {
                        lineEnd = scan;
                        break;
                    }
                    spaceWidth = Width(font, ' ');
                    scan++;
                }
                lineDone = true;
            }
            return lines;
        }

        /// <summary>The width of <paramref name="text"/> in <paramref name="font"/> (text_width); 0 without a font.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_width")]
        public static int Measure(GameFont font, string text) => font?.Measure(text) ?? 0;

        static int Width(GameFont font, char c) => font?.Advance(c) ?? 0;

        static string Rest(char[] buf, int start)
        {
            int end = start;
            while (buf[end] != '\0') end++;
            return new string(buf, start, end - start);
        }

        // text_draw_centred (row, 0, 0x140) or text_draw_at (row, col).
        static void Print(IndexedCanvas canvas, GameFont font, bool centred, int row, int col, string line, byte[] colour)
        {
            if (canvas == null || font == null) return;
            if (centred) col = (ScreenWidth - Measure(font, line)) >> 1;
            canvas.Text(font, line, col, row, colour);
        }
    }
}
