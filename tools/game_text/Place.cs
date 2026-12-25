// SPDX-License-Identifier: GPL-3.0-only
// A place on the screen where a text stands, and whether one fits: measured with the engine's own fonts and word wrap.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.GameTextTool
{
    /// <summary>
    /// <see cref="Lines"/> lines of <see cref="Width"/> points; 1: a single line that is never wrapped; 0: a card, whose words
    /// stand one under the other. What the player's font lacks is a mistake as well. <see cref="Cuts"/>: the place cuts a longer
    /// text off, as it does with the original's.
    /// </summary>
    sealed record Place(string What, GameFont Font, int Width, int Lines, bool Cuts = false)
    {
        /// <summary>What <paramref name="text"/> takes: lines where it is wrapped, else points.</summary>
        public int Taken(string text) =>
            Lines > 1 ? TextWrap.Draw(null, Font, false, 0, 0, 1, Width, Shown(Font, text)) : Lines == 1 ? Measure(Font, text) : Widest(text);

        /// <summary>The most this place holds; where the original itself takes more, as much as that.</summary>
        public int Most(string original) => Cuts ? Width : Math.Max(Lines > 1 ? Lines : Width, Taken(original));

        int Widest(string text) => text.Split(' ', '\x01').Max(word => Measure(Font, word));

        /// <summary>Why <paramref name="text"/> can't stand here in place of <paramref name="original"/>; null: it can.</summary>
        public string Problem(string text, string original)
        {
            string missing = new string(text.Where(c => c >= ' ' && Measure(Font, c.ToString()) == 0 && !original.Contains(c)).Distinct().ToArray());
            if (missing.Length > 0) return $"{What}: die Schrift hat {string.Join(" ", GameFont.Unicode(missing).ToCharArray())} nicht";
            int taken = Taken(text), most = Most(original);
            if (taken > most) return $"{What}: {taken} {Unit}, erlaubt {most}";
            if (Lines > 1 && Widest(text) is int widest && widest > Math.Max(Width, Widest(original))) return $"{What}: ein Wort mit {widest} Punkten, erlaubt {Width}";
            return null;
        }

        string Unit => Lines > 1 ? "Zeilen" : "Punkte";

        public string Describe(string original) =>
            Lines > 1 ? $"{What}, höchstens {Most(original)} Zeilen zu {Width} Punkten (englisch {Taken(original)}), grob {Most(original) * Width * 9 / 10 / Average(original)} Zeichen"
            : Lines == 1 ? $"{What}, eine Zeile, höchstens {Most(original)} Punkte (englisch {Taken(original)})"
            : $"{What}, je Wort höchstens {Most(original)} Punkte";

        int Average(string text) => Math.Max(1, (Measure(Font, text) + text.Length - 1) / Math.Max(1, text.Length));

        // The German letters the font doesn't have yet are as wide as the letters under them; once it has them, its own widths count.
        const string German = "ÄÖÜäöüß", Under = "AOUaouB";

        static string Shown(GameFont font, string text) =>
            string.Concat(text.Select(c => font.Advance(c) == 0 && German.IndexOf(GameFont.Unicode(c.ToString())[0]) is int k && k >= 0 ? Under[k] : c));

        public static int Measure(GameFont font, string text) => font.Measure(Shown(font, text));
    }
}
