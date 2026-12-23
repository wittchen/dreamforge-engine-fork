// SPDX-License-Identifier: GPL-3.0-only
// The automap as a text file (revenloft-re src/game/ui/automap.c: automap_print, automap_print_note_list,
// automap_save_file; docs/formats/levels.md, "The automap's text file (S)"): the map turned so that each map column is
// one text line of one character per map row, its fixtures and the labels of its notes merged into it, then the list of
// the notes. The original printed it or wrote it as a file; here both buttons write the file. The text is built as the
// original's bytes and written as UTF-8; the one place that touches the disk is Write.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class AutomapPrint
    {
        /// <summary>A line of the note list: 79 characters (the original's line buffer of 0x4f bytes).</summary>
        public const int LineLength = 0x4F;
        /// <summary>The column a note's text starts in, after its label and ':' (and the column of a further line).</summary>
        const int TextColumn = 4;
        /// <summary>The tiles that have a printer character of their own (amt->print_glyphs); every other wall tile prints as the solid one.</summary>
        const int GlyphFirst = 0x20, GlyphLast = 0x33;

        static readonly byte[] CrLf = { (byte)'\r', (byte)'\n' };

        /// <summary>
        /// The text of the map shown and its notes in the original's file form, as the original's bytes (characters of the
        /// DOS code page 437): per map column one line of a character per map row, each line ended by CR LF; a cell shows
        /// its wall tile's or its class's printer character (a space when not shown), over it a fixture's mark ('*' for the
        /// game's printed trees, a solid square for any other) and over that a note's two-letter label; then the note list
        /// (<see cref="NoteList"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_print")]
        [NotOriginal(NotOriginalKind.Addition, "the file form only, which the print button writes too (the owner's choice W1 B, 19.12.2026): the original's printer arm (the ready check with its beep, condensed print for a map of more than 80 rows, the three lines printed over each other with carriage returns and the closing form feed) is left out")]
        [OriginalBugKept("DF-E115", "kept, the fork's find: after a label the line's cursor moves two places on besides its step, so a further label in the same map column stands two rows lower for each label before it", "src/game/ui/automap.c:910-915")]
        [OriginalBug("DF-E116", "a label in a column's last map rows, or one moved there by DF-E115, wrote its bytes past the end of the line into the memory behind it (the fork's find)", "the label's bytes past the line's end are left out", "src/game/ui/automap.c:910-915")]
        public static byte[] Print(GameState g)
        {
            var a = g.Automap;
            var layout = a.Layout;
            var shown = AutomapCells.Shown(g);
            int cols = a.Width, rows = a.Height;
            var output = new List<byte>();
            // lines[1] the cells' characters, lines[2] the fixtures' marks, lines[0] the notes' labels
            byte[] glyphs = new byte[rows], marks = new byte[rows], labels = new byte[rows];
            for (int col = 0; col < cols; col++)
            {
                Array.Fill(glyphs, (byte)' ');
                Array.Fill(marks, (byte)' ');
                Array.Fill(labels, (byte)' ');
                for (int row = 0; row < rows; row++)
                {
                    int index = cols * row + col;
                    int cls = a.Cells[index];
                    if (cls < AutomapCells.Remembered)
                    {
                        if (cls < AutomapCells.WallLimit)
                        {
                            cls = AutomapCells.PickWallTile(a, index, col, row);
                            glyphs[row] = cls >= GlyphFirst && cls <= GlyphLast ? layout.PrintGlyphs[cls - GlyphFirst] : layout.PrintGlyphSolid;
                            continue;
                        }
                        if (cls >= GlyphFirst && cls <= GlyphLast)
                        {
                            glyphs[row] = layout.PrintGlyphs[cls - GlyphFirst];
                            continue;
                        }
                    }
                    glyphs[row] = (byte)' ';
                }
                for (int row = 0; row < rows; row++)
                    if (a.Cells[col + cols * row] < AutomapCells.Remembered)
                    {
                        if (layout.Own != null && layout.Own.HasMark(g, col, row)) marks[row] = 0xFE;
                        for (int f = AutomapCells.FindFixture(shown.Fixtures, col, row, 0); f != -1; f = AutomapCells.FindFixture(shown.Fixtures, col, row, f + 1))
                            marks[row] = shown.Fixtures[f].Type >= layout.TreeFirst && shown.Fixtures[f].Type <= layout.StarLast ? (byte)'*' : (byte)0xFE;
                    }
                // DF-E115: the cursor runs ahead of the row by two after each label; DF-E116: nothing past the line's end
                for (int row = 0, cursor = 0; row < rows; cursor++, row++)
                    if (AutomapNotes.LabelAt(shown.Notes, col, row, out char first, out char second))
                    {
                        if (cursor < rows) labels[cursor] = (byte)first;
                        if (cursor + 1 < rows) labels[cursor + 1] = (byte)second;
                        cursor += 2;
                    }
                for (int row = 0; row < rows; row++)
                {
                    if (marks[row] != ' ') glyphs[row] = marks[row];
                    if (labels[row] != ' ') glyphs[row] = labels[row];
                }
                output.AddRange(glyphs);
                output.AddRange(CrLf);
            }
            NoteList(shown.Notes, output, layout.NoteEndsInCrLf);
            return output.ToArray();
        }

        /// <summary>
        /// Adds the list of the notes in <paramref name="notes"/> to <paramref name="output"/> in the original's file form:
        /// per note a line of <see cref="LineLength"/> characters, its label (as <see cref="AutomapNotes.LabelAt"/> counts),
        /// ':' and its text from column 4, a carriage return in the text starting a new line at column 4; each line ends in
        /// CR LF, each note in a bare LF, the list in CR LF. With <paramref name="endsInCrLf"/> a note has no bare LF, but one
        /// whose text ends in a carriage return has an empty line there (M).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_print_note_list")]
        [NotOriginal(NotOriginalKind.Addition, "the file form only (the owner's choice W1 B, 19.12.2026): the printer's empty line (CR LF) after each note is left out, a note ends in the file's bare LF")]
        [OriginalBug("DF-E112", "the list walks the chain past the buffer as automap_notes_tail does (the fork's find)", "a record whose head would lie past the buffer, or whose length is negative, ends the chain, and a text ends at the buffer's end", "src/game/ui/automap.c:808-848")]
        [NotOriginal(NotOriginalKind.Addition, "a text line longer than the line's 79 characters ran past the original's line buffer (the note input keeps lines far shorter); here the characters past it are left out")]
        public static void NoteList(byte[] notes, List<byte> output, bool endsInCrLf = false)
        {
            var line = new byte[LineLength];
            char first = 'A', second = ' ';
            int note = 0;
            while (note + AutomapNotes.HeadSize <= notes.Length)
            {
                int length = AutomapNotes.Length(notes, note);
                bool hasText = false;
                if (length <= 0) break;
                Array.Fill(line, (byte)' ');
                line[0] = (byte)first;
                line[1] = (byte)second;
                line[2] = (byte)':';
                if (first == 'Z')
                {
                    first = 'A';
                    second = second == ' ' ? 'A' : (char)(second + 1);
                }
                else first++;
                int col = TextColumn;
                for (int i = 0, s = note + AutomapNotes.HeadSize; i < length && s < notes.Length; i++, s++)
                {
                    if (notes[s] == '\r')
                    {
                        output.AddRange(line);
                        output.AddRange(CrLf);
                        hasText = false;
                        Array.Fill(line, (byte)' ');
                        col = TextColumn;
                    }
                    else
                    {
                        if (col < LineLength) line[col] = notes[s];
                        col++;
                        hasText = true;
                    }
                }
                if (hasText)
                {
                    output.AddRange(line);
                    output.AddRange(CrLf);
                }
                if (!endsInCrLf) output.Add((byte)'\n');
                else if (!hasText) output.AddRange(CrLf);
                note += AutomapNotes.HeadSize + length;
            }
            output.AddRange(CrLf);
        }

        /// <summary>
        /// The file name the map of <paramref name="level"/> is saved under: the name part of the layout's
        /// <see cref="AutomapLayout.FileName"/> with its three '?' replaced by the level's hundreds, tens and units.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_save_file")]
        [OriginalBug("B033", "the name's digits are written hundreds, units, tens, so level 12 gets the digits 0, 2, 1", "hundreds, tens, units: level 12 gets the digits 0, 1, 2", "src/game/ui/automap.c:949-955")]
        public static string FileName(AutomapLayout layout, int level)
        {
            var name = layout.FileName.ToCharArray();
            int digits = layout.FileName.IndexOf("???", StringComparison.Ordinal);
            name[digits] = (char)(level / 100 + '0');
            name[digits + 1] = (char)((level - level / 100 * 100) / 10 + '0');
            name[digits + 2] = (char)(level % 10 + '0');
            string file = new string(name);
            return file.Substring(file.LastIndexOf('\\') + 1);
        }

        /// <summary>
        /// The path the map of <paramref name="level"/> is saved to: <see cref="AutomapState.FileFolder"/>, the folder part
        /// of the layout's <see cref="AutomapLayout.FileName"/> and <see cref="FileName"/>; null without a folder.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the file lies in the game's own folder that the presentation gives (AutomapState.FileFolder: a folder named by the game's key beside settings.json), in the folder the game's file name gives; the original wrote it below the game's folder")]
        public static string FilePath(AutomapState a, int level)
        {
            if (string.IsNullOrEmpty(a.FileFolder) || a.Layout == null) return null;
            string folder = a.Layout.FileName.Substring(0, Math.Max(0, a.Layout.FileName.LastIndexOf('\\')));
            return Path.Combine(a.FileFolder, folder, FileName(a.Layout, level));
        }

        /// <summary>
        /// Saves the map shown as the text file of <paramref name="level"/> (<see cref="FilePath"/>; an existing file is
        /// replaced, a missing folder made): the text of <see cref="Print"/> as UTF-8 (<see cref="ToText"/>). Without a folder,
        /// or when the file cannot be written, nothing is written and the game beeps (<see cref="GameEventKind.Beep"/>); false then.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_save_file")]
        public static bool SaveFile(GameState g, int level)
        {
            string path = FilePath(g.Automap, level);
            if (path == null || !Write(path, ToText(Print(g))))
            {
                g.Events.Post(GameEventKind.Beep);
                return false;
            }
            return true;
        }

        /// <summary>Writes <paramref name="text"/> to <paramref name="path"/> as UTF-8 without a byte order mark, making its folder; false when that fails.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the folder is made when missing; the original's game did not make it and beeped")]
        static bool Write(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text, new UTF8Encoding(false));
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
        }

        /// <summary>
        /// The original's bytes as text: a byte below 0x80 is its ASCII character (CR and LF included), one from 0x80 on the
        /// character the DOS code page 437 shows for it (0xB2 '▓', 0xDB '█', 0xDF '▀', 0xFA '·', 0xFE '■').
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the file is UTF-8 text, so that it opens as text on today's systems; the original wrote the bytes of the DOS code page 437")]
        public static string ToText(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length);
            foreach (byte b in bytes) text.Append(b < 0x80 ? (char)b : Cp437High[b - 0x80]);
            return text.ToString();
        }

        /// <summary>The characters of the DOS code page 437 from 0x80 to 0xFF.</summary>
        const string Cp437High =
            "ÇüéâäàåçêëèïîìÄÅ" +
            "ÉæÆôöòûùÿÖÜ¢£¥₧ƒ" +
            "áíóúñÑªº¿⌐¬½¼¡«»" +
            "░▒▓│┤╡╢╖╕╣║╗╝╜╛┐" +
            "└┴┬├─┼╞╟╚╔╩╦╠═╬╧" +
            "╨╤╥╙╘╒╓╫╪┘┌█▄▌▐▀" +
            "αßΓπΣσµτΦΘΩδ∞φε∩" +
            "≡±≥≤⌠⌡÷≈°∙·√ⁿ²■\u00A0";
    }
}
