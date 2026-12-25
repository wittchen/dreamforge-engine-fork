// SPDX-License-Identifier: GPL-3.0-only
// Fonts, RES type 2 (docs/formats/images.md, "Fonts (type 2)"): a type-2 sprite sheet of 128 glyphs, one per
// character code 0-127, whose table holds each character's width (how far the pen moves after it). The German fonts of
// Strahd's Possession keep the seven German letters in places the English ones leave empty (Glyph); UmlautGlyphs fills
// them in the fonts of the other two games.
// Cross-check: tools/res_fonts.py.
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
    public sealed class GameFont
    {
        public const int Characters = 128;

        public SpriteSheet Sheet { get; }
        /// <summary>Pen advance of each character code 0-127.</summary>
        public byte[] Widths { get; }
        public int Height => Sheet.Height;
        /// <summary>Where the font came from (for HD overrides of its glyphs; null if not set).</summary>
        public string Res { get; set; }
        public int Entry { get; set; } = -1;

        GameFont(SpriteSheet s) { Sheet = s; Widths = s.Table; }

        public static GameFont Decode(byte[] entry)
        {
            var s = SpriteSheet.Decode(entry);
            if (s.Table.Length < Characters || s.Count < Characters)
                throw new InvalidDataException($"not a font: table of {s.Table.Length} bytes, {s.Count} glyphs");
            return new GameFont(s);
        }

        // The German letters' codes in the game's texts (code page 437), in the order of their glyphs from FirstUmlaut on.
        const string Umlauts = "\u008e\u0099\u009a\u0084\u0094\u0081\u00e1";
        const string UnicodeUmlauts = "ÄÖÜäöüß";
        internal const int FirstUmlaut = 25;

        /// <summary>
        /// The glyph character <paramref name="c"/> is drawn with; -1: none. A code below 128 has the glyph of its number,
        /// the German letters (code page 437, as the German texts hold them) glyphs 25 to 31.
        /// </summary>
        [PortedFrom("strahd-de-code2", "0x0003f3a0")]
        [PortedFrom("strahd-de-code1", "0x00019a15")]
        public static int Glyph(char c)
        {
            if (c < Characters) return c;
            int k = Umlauts.IndexOf(c);
            return k < 0 ? -1 : FirstUmlaut + k;
        }

        /// <summary>A text of the game for what is not drawn in the game's fonts (the party strip, the log): the German letters as Unicode has them.</summary>
        public static string Unicode(string s)
        {
            for (int k = 0; s != null && k < Umlauts.Length; k++) s = s.Replace(Umlauts[k], UnicodeUmlauts[k]);
            return s;
        }

        /// <summary>The other way: a text of the engine's own for the game's fonts.</summary>
        public static string Coded(string s)
        {
            for (int k = 0; s != null && k < Umlauts.Length; k++) s = s.Replace(UnicodeUmlauts[k], Umlauts[k]);
            return s;
        }

        /// <summary>A text to sort by: Ä stands with A, as in a German dictionary, not behind Z.</summary>
        public static string SortKey(string s)
        {
            for (int k = 0; s != null && k < Umlauts.Length; k++) s = s.Replace(Umlauts[k], "AOUaous"[k]);
            return s;
        }

        public int Advance(char c) => Glyph(c) is var k && k >= 0 ? Widths[k] : 0;

        /// <summary>Width of <paramref name="text"/>: the sum of its characters' advances.</summary>
        public int Measure(string text)
        {
            int w = 0;
            foreach (char c in text) w += Advance(c);
            return w;
        }
    }
}
