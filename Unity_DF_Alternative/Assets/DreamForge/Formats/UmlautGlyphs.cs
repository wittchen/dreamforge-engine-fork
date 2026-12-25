// SPDX-License-Identifier: GPL-3.0-only
// The German letters in the fonts of a game that never came out in German (Menzoberranzan, Stone Prophet): their places
// (GameFont.Glyph) are empty there. Made when a font is read, from its own letters: two of its i's dots over the vowel;
// only the ß has patterns of its own. Nothing of a font stands in this repository.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;

namespace DreamForge.Formats
{
    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: Menzoberranzan and Stone Prophet in German; the originals' fonts have no German letters")]
    public sealed class UmlautGlyphs
    {
        // The ß by the size of the font: capitals only, letters of one pixel's stroke, letters of two.
        static readonly string[] Small = { ".#.", "#.#", "#.#", "##.", "#.#", "#.#", "##.", "#.." };
        static readonly string[] Tall = { ".##..", "#..#.", "#..#.", "#..#.", "#.#..", "#..#.", "#...#", "#...#", "#...#", "#...#", "#.##." };
        static readonly string[] Bold =
        {
            "..####..", ".##..##.", ".##..##.", ".##..##.", ".##.##..", ".##..##.", ".##...##", ".##...##", ".##...##", ".##...##", ".##.###.",
        };

        readonly GameFont font;
        readonly SpriteSheet sheet;
        /// <summary>The colour of the letters' shadow (-1: the font has none) and the one most of their other pixels have.</summary>
        readonly int shadow, main;
        /// <summary>The i's dot with its shadow, from the dot's left edge and top row; its rows and columns without the shadow; its row in the font, -1: the i has none.</summary>
        readonly List<(int X, int Y, byte Colour)> dot = new List<(int, int, byte)>();
        readonly int dotRows = 1, dotCols = 1, dotRow = -1;

        /// <summary>Draws the seven letters into <paramref name="font"/>'s empty places and gives them their widths.</summary>
        public static void AddTo(GameFont font)
        {
            var letters = new UmlautGlyphs(font);
            for (int k = 0; k < 6; k++) letters.Vowel("AOUaou"[k], GameFont.FirstUmlaut + k);
            letters.SharpS(GameFont.FirstUmlaut + 6);
        }

        UmlautGlyphs(GameFont font)
        {
            this.font = font;
            sheet = font.Sheet;
            var letters = Enumerable.Range('A', 26).Concat(Enumerable.Range('a', 26)).Select(c => Pixels(c).Where(p => p != sheet.Transparent).ToArray()).Where(p => p.Length > 0).ToArray();
            // A shadow lies right of and below what throws it, so hardly a letter begins with it; it is the darkest, the first of the font's colours, and much of every letter.
            var all = letters.SelectMany(p => p).DefaultIfEmpty((byte)0).ToArray();
            shadow = all.Min();
            if (letters.Count(p => p[0] == shadow) > letters.Length / 10 || all.Count(p => p == shadow) < all.Length / 8) shadow = -1;
            main = all.Where(p => p != shadow).GroupBy(p => p).OrderByDescending(g => g.Count()).Select(g => (int)g.Key).FirstOrDefault();

            int top = Rows('i').FirstOrDefault(), end = top;
            while (InkRow('i', end)) end++;
            int stem = Rows('i').FirstOrDefault(y => y > end);
            if (stem > 0 && end - top <= 3)
            {
                (int left, int right) = Columns('i', top, end);
                (dotRow, dotRows, dotCols) = (top, end - top, right - left + 1);
                for (int y = top; y < stem; y++)
                    for (int x = left; x < sheet.Width; x++)
                        if (At('i', x, y) != sheet.Transparent) dot.Add((x - left, y - top, At('i', x, y)));
            }
            else
            {
                if (shadow >= 0) dot.Add((1, 1, (byte)shadow));
                dot.Add((0, 0, (byte)main));
            }
        }

        IEnumerable<byte> Pixels(int c) => sheet.Pixels.Skip(c * sheet.Width * sheet.Height).Take(sheet.Width * sheet.Height);
        int Index(int c, int x, int y) => (c * sheet.Height + y) * sheet.Width + x;
        byte At(int c, int x, int y) => sheet.Pixels[Index(c, x, y)];
        /// <summary>A pixel of the letter itself, not of its shadow.</summary>
        bool Ink(int c, int x, int y) => At(c, x, y) != sheet.Transparent && At(c, x, y) != shadow;
        bool InkRow(int c, int y) => y < sheet.Height && Enumerable.Range(0, sheet.Width).Any(x => Ink(c, x, y));
        IEnumerable<int> Rows(int c) => Enumerable.Range(0, sheet.Height).Where(y => InkRow(c, y));
        /// <summary>The first and last column with ink in rows <paramref name="from"/> to before <paramref name="to"/>.</summary>
        (int, int) Columns(int c, int from, int to)
        {
            var cols = Enumerable.Range(0, sheet.Width).Where(x => Enumerable.Range(from, to - from).Any(y => Ink(c, x, y))).ToArray();
            return (cols[0], cols[cols.Length - 1]);
        }

        // A shadow only goes where nothing is, ink over everything.
        void Put(int c, int x, int y, byte colour)
        {
            if (x >= 0 && y >= 0 && x < sheet.Width && y < sheet.Height && (colour != shadow || At(c, x, y) == sheet.Transparent)) sheet.Pixels[Index(c, x, y)] = colour;
        }

        void Vowel(int letter, int place)
        {
            if (!Rows(letter).Any()) return;
            font.Widths[place] = font.Widths[letter];
            Array.Copy(sheet.Pixels, Index(letter, 0, 0), sheet.Pixels, Index(place, 0, 0), sheet.Width * sheet.Height);
            int top = Rows(letter).First(), bottom = Rows(letter).Last(), room = dotRows + 1;   // one row free between dots and letter
            for (; top < room; top++) Squeeze(place, top, bottom);
            int row = dotRow >= 0 && dotRow + room <= top ? dotRow : top - room;

            // Centred over the letter's upper half: an A may reach far to the left at its foot.
            (int left, int right) = Columns(place, top, (top + bottom) / 2 + 1);
            int apart = Math.Max(dotCols + 1, Math.Min(right - left + 1 - dotCols, dotCols + 3));
            int first = Math.Max(0, (left + right + 1 - apart - dotCols + 1) / 2);
            foreach (var (x, y, colour) in dot)
            {
                Put(place, first + x, row + y, colour);
                Put(place, first + apart + x, row + y, colour);
            }
        }

        /// <summary>Makes a letter one row lower: takes out the row that is most like the one below it, so that no bar or bow is lost.</summary>
        void Squeeze(int c, int top, int bottom)
        {
            int out_ = Enumerable.Range(top + 1, Math.Max(1, bottom - top - 1)).OrderBy(y => Enumerable.Range(0, sheet.Width).Count(x => At(c, x, y) != At(c, x, y + 1))).First();
            Array.Copy(sheet.Pixels, Index(c, 0, 0), sheet.Pixels, Index(c, 0, 1), out_ * sheet.Width);
            for (int x = 0; x < sheet.Width; x++) sheet.Pixels[Index(c, x, 0)] = (byte)sheet.Transparent;
        }

        void SharpS(int place)
        {
            if (!Rows('U').Any() || !Rows('o').Any()) return;
            var pattern = Rows('U').Count() < Tall.Length - 1 ? Small : sheet.Width > 8 ? Bold : Tall;
            int row = Rows('o').Last() + 1 - pattern.Length;
            font.Widths[place] = (byte)(pattern[0].Length + 1);
            foreach (byte colour in shadow >= 0 ? new[] { (byte)shadow, (byte)main } : new[] { (byte)main })
                for (int y = 0; y < pattern.Length; y++)
                    for (int x = 0; x < pattern[y].Length; x++)
                        if (pattern[y][x] == '#') Put(place, colour == shadow ? x + 1 : x, colour == shadow ? row + y + 1 : row + y, colour);
        }
    }
}
