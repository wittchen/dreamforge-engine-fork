// SPDX-License-Identifier: GPL-3.0-only
// A word that is part of one of the game's pictures (a button's, a card's, the title menu's) in German: ScreenArt cleans
// its place with the picture's own ground as it reads the picture and writes the German word there in one of the game's
// fonts. Nothing of a picture stands in this repository, only places, colours and words (GermanText.Painted).
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// How the letters look: the font whose shapes they have, and the layers they are painted in, one over the other: a
    /// colour and where it lies from the letter. None: the font's own colours.
    /// </summary>
    public sealed class PaintedLetters
    {
        public int Font;
        /// <summary>The colour of the shadow in the font's own letters, which the layers do without; -1: they have none.</summary>
        public int Shadow = -1;
        /// <summary>Screen columns to one of the font's; at 2 the thin capitals have the strokes of the painted ones.</summary>
        public int Wide = 1;
        public (int X, int Y, byte Colour)[] Layers = Array.Empty<(int, int, byte)>();
        /// <summary>A single letter in a size no font of the game has, row by row: '#' has the first layer's colour, '+' (an edge half as dark) the second's. Null: the font's letters.</summary>
        public string[] Shape;

        /// <summary>Cut into the picture: a dark edge above and left of the letter, a light one below and right.</summary>
        public static (int, int, byte)[] Cut(byte dark, byte letter, byte light) => new[] { (1, 1, light), (1, 0, light), (0, 1, light), (-1, -1, dark), (-1, 0, dark), (0, -1, dark), (0, 0, letter) };

        /// <summary>Standing on it: an outline all around, two rows deep below, then the letter with its upper edge lit and its lower one in the shade.</summary>
        public static (int, int, byte)[] Raised(byte outline, byte light, byte letter, byte shade) =>
            new[] { (-1, -2, outline), (0, -2, outline), (1, -2, outline), (-1, 0, outline), (1, 0, outline), (-1, 2, outline), (1, 2, outline), (0, 3, outline), (0, 1, shade), (0, -1, light), (0, 0, letter) };
    }

    /// <summary>A word in a picture, and the clean ground it is painted on.</summary>
    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: Menzoberranzan and Stone Prophet in German; the originals' pictures have English words")]
    public sealed class PaintedWord
    {
        /// <summary>The picture: its RES file, its entry (in RES0 counted from the screens' pictures) and which of the entry's pictures.</summary>
        public int Group, Entry, Frame;
        public string Word;
        /// <summary>The place that is cleaned, in whose middle the word stands.</summary>
        public ScreenBox Box;
        /// <summary>A clean piece of ground as high as the place: its left end, its first row and its columns, laid side by side, every other one mirrored. No columns: the place is made see-through.</summary>
        public int CleanX, CleanY, CleanCols;
        /// <summary>The entry and picture the clean ground is in; -1: this one.</summary>
        public int CleanEntry = -1, CleanFrame;
        public PaintedLetters Letters;

        // The O of the compass, as tall as its N and as the lower letter of NE.
        static readonly string[] TallO = { "..+###+..", ".##+.+##.", "##+...+##", "##.....##", "##.....##", "##.....##", "##.....##", "##.....##", "##.....##", "##+...+##", ".##+.+##.", "..+###+.." };
        static readonly string[] LowO = { ".+###+.", "##...##", "##...##", "##...##", ".+###+." };

        /// <summary>East on a compass band (RES2 entry <paramref name="entry"/>, the same in both games): O for the E alone, in NE and in SE.</summary>
        public static PaintedWord[] East(int entry, byte dark, byte edge)
        {
            PaintedWord O(string[] shape, int col, int row) => new PaintedWord
            {
                Group = 2, Entry = entry, Word = "O", Box = new ScreenBox(col, row, 11, shape.Length), CleanX = col - 1, CleanY = row, CleanCols = 1,
                Letters = new PaintedLetters { Shape = shape, Layers = new (int, int, byte)[] { (0, 0, dark), (0, 0, edge) } },
            };
            return new[] { O(LowO, 110, 8), O(TallO, 134, 1), O(LowO, 158, 8) };
        }

        /// <summary>Paints the word into <paramref name="sheet"/>, which is changed; <paramref name="ground"/> holds the clean piece.</summary>
        public void Paint(SpriteSheet sheet, SpriteSheet ground, GameFont font)
        {
            int rows = sheet.Height == 1 ? sheet.Count : sheet.Height, first = Frame * sheet.Width * rows;
            int from = ground.Height == 1 ? 0 : (CleanEntry < 0 ? Frame : CleanFrame) * ground.Width * ground.Height;
            for (int x = 0; x < Box.W; x++)
                for (int y = 0; y < Box.H; y++)
                {
                    int k = CleanCols > 0 ? x % (2 * CleanCols) : 0;
                    if (k >= CleanCols) k = 2 * CleanCols - 1 - k;
                    sheet.Pixels[first + (Box.Y + y) * sheet.Width + Box.X + x] =
                        CleanCols > 0 ? ground.Pixels[from + (CleanY + y) * ground.Width + CleanX + k] : (byte)sheet.Transparent;
                }

            if (Letters.Shape is { } shape)
            {
                int x0 = Box.X + (Box.W - shape[0].Length) / 2, y0 = Box.Y + (Box.H - shape.Length) / 2;
                for (int y = 0; y < shape.Length; y++)
                    for (int x = 0; x < shape[y].Length; x++)
                        if (shape[y][x] != '.') sheet.Pixels[first + (y0 + y) * sheet.Width + x0 + x] = Letters.Layers[shape[y][x] == '#' ? 0 : 1].Colour;
                return;
            }

            string text = GameFont.Coded(Word);
            int left = Box.X + (Box.W - font.Measure(text) * Letters.Wide + 1) / 2, top = Box.Y + (Box.H - font.Height + 1) / 2;
            void Layer(int right, int down, byte? colour)
            {
                int pen = left + right;
                foreach (char c in text)
                {
                    for (int y = 0; y < font.Height; y++)
                        for (int x = 0; x < font.Sheet.Width * Letters.Wide; x++)
                        {
                            byte ink = font.Sheet.Pixels[(GameFont.Glyph(c) * font.Height + y) * font.Sheet.Width + x / Letters.Wide];
                            int col = pen + x, row = top + down + y;
                            if (ink != font.Sheet.Transparent && (colour == null || ink != Letters.Shadow) && Box.Contains(col, row)) sheet.Pixels[first + row * sheet.Width + col] = colour ?? ink;
                        }
                    pen += font.Advance(c) * Letters.Wide;
                }
            }
            if (Letters.Layers.Length == 0) Layer(0, 0, null);
            foreach (var (right, down, colour) in Letters.Layers) Layer(right, down, colour);
        }
    }
}
