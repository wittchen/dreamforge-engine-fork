// SPDX-License-Identifier: GPL-3.0-only
// Checks the German texts: all there, each fits its places, has the original's line ends and [several|one] groups in order,
// only letters the font has, and the words of the list. What is wrong or missing never reaches the game's file.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DreamForge.Formats;

namespace DreamForge.GameTextTool
{
    sealed class Checker
    {
        /// <summary>The texts that are right, with their German as the game's texts have the letters.</summary>
        public readonly Dictionary<GameText, string> Good = new Dictionary<GameText, string>();
        public readonly List<string> Problems = new List<string>();
        /// <summary>Things to look at, right or not: an inflected term, a text left as it was, a translator's remark.</summary>
        public readonly List<string> Notes = new List<string>();
        public readonly List<GameText> Missing = new List<GameText>();
        /// <summary>The conversations that stay English as a whole because of a text of theirs.</summary>
        public readonly List<Scene> Held = new List<Scene>();

        readonly Catalog c;
        readonly Glossary glossary;

        public Checker(Catalog catalog, Glossary list) => (c, glossary) = (catalog, list);

        public void Names()
        {
            Problems.AddRange(glossary.Problems(c));
            Notes.AddRange(glossary.InBoth(c));
            foreach (var (section, texts) in c.Names)
                foreach (var x in texts.Where(x => !x.NoWords))
                {
                    string de = glossary.Of(section, x);
                    if (de == null) { Missing.Add(x); continue; }
                    One(x, de);
                }
            foreach (var x in c.ShortSpells.Where(x => !x.NoWords))
            {
                string brief = glossary.ShortOf(x), full = glossary.Of(Catalog.Spells, x);
                if (brief != null) One(x, brief);
                else if (full != null && x.Places[0].Problem(GameFont.Coded(full), x.English) != null) Problem(x, "der Name ist zu breit für die Leiste, es fehlt eine Kurzform");
            }
        }

        public void Texts(List<Scene> scenes, Dictionary<string, string> german, Dictionary<string, string> remarks)
        {
            foreach (var x in scenes.SelectMany(s => s.Texts).Where(x => !x.NoWords))
            {
                if (remarks.TryGetValue(x.Id, out string remark)) Notes.Add($"[{x.Id}] Hinweis: {remark}");
                if (!german.TryGetValue(x.Id, out string de)) { Missing.Add(x); continue; }
                One(x, de);
                if (GameFont.Coded(de) == Sheets.Shown(x.English)) Notes.Add($"[{x.Id}] ist gleich wie im Original");
                foreach (var (term, word) in glossary.In(x.English, c))
                    if (word != null && !Uses(de, word)) Notes.Add($"[{x.Id}] Begriff {term} = {word} steht nicht im Text");
            }
            Menus();
            foreach (var scene in scenes.Where(s => s.Whole && s.Texts.Any(x => !x.NoWords && !Good.ContainsKey(x))))
            {
                Held.Add(scene);
                foreach (var x in scene.Texts) Good.Remove(x);
            }
        }

        // One text by itself.
        void One(GameText x, string shown)
        {
            string de = GameTranslation.Unescape(GameFont.Coded(shown));
            int before = Problems.Count;
            if (de.Count(ch => ch == '\x01') != x.English.Count(ch => ch == '\x01')) Problem(x, "nicht so viele Zeilenenden (\\n) wie im Original");
            string outside = Regex.Replace(de, @"\[[^\[\]|]*\|[^\[\]|]*\]", "");
            if (outside.IndexOfAny(new[] { '[', ']', '|' }) >= 0) Problem(x, "eine Klammer ist nicht [mehrere|einer]");
            else if (de.Contains('[') && !x.Alternatives) Problem(x, "[mehrere|einer] löst das Spiel hier nicht auf");
            else if (de.Contains('[') != x.English.Contains('[')) Notes.Add($"[{x.Id}] [mehrere|einer] steht nur in einer der beiden Sprachen");
            foreach (var place in x.Places)
            {
                string longest = c.Forms(x, x.English).OrderByDescending(place.Taken).First();
                foreach (string why in c.Forms(x, de).Select(form => place.Problem(form, longest)).Where(why => why != null).Distinct()) Problem(x, why);
            }
            if (Problems.Count == before) Good[x] = de;
        }

        // The answers that stand together have to fit the answer field together; a fuller one than the original's is wrong.
        void Menus()
        {
            string German(int n) => Good.TryGetValue(c.Strings[n], out string de) ? de : c.Strings[n].English;
            string English(int n) => c.Strings[n].English;
            var wrong = new HashSet<GameText>();
            foreach (var menu in c.Menus.Where(m => m.All(a => a.All(n => c.Strings.TryGetValue(n, out var x) && Good.ContainsKey(x)))))
            {
                int rows = c.RowsOf(menu, German), most = Math.Max(c.AnswerRows, c.RowsOf(menu, English));
                if (rows <= most) continue;
                foreach (var x in menu.SelectMany(a => a).Select(n => c.Strings[n]).Where(x => c.LinesOf(new[] { x.Number }, German) > c.LinesOf(new[] { x.Number }, English)))
                    if (wrong.Add(x)) Problem(x, $"Antworten {string.Join(", ", menu.Select(a => string.Join("/", a)))} brauchen zusammen {rows} Punktzeilen, erlaubt {most}");
            }
            foreach (var x in wrong) Good.Remove(x);
        }

        void Problem(GameText x, string why) => Problems.Add($"[{x.Id}] {why}");

        // Each word of the term, but for its ending: German inflects.
        static bool Uses(string text, string term) =>
            term.Split(' ', '-').Where(w => w.Length > 2).All(w => text.Contains(w.Length > 5 ? w.Substring(0, w.Length - 2) : w, StringComparison.OrdinalIgnoreCase));

        /// <summary>The lines of the game's file: what is right, and what stays as it is on purpose.</summary>
        public List<GameTranslation.Entry> Entries()
        {
            var entries = new List<GameTranslation.Entry>();
            void Add(GameText x, string german)
            {
                foreach (int n in x.Numbers) entries.Add(new GameTranslation.Entry(x.Source, n, GameTranslation.Check(x.English), german == x.English ? "" : german));
            }
            foreach (var (x, german) in Good) Add(x, german);
            foreach (var x in c.Strings.Values.Concat(c.Names.SelectMany(s => s.Texts)).Distinct().Where(x => x.NoWords)) Add(x, "");
            foreach (int n in c.Stay) entries.Add(new GameTranslation.Entry(GameTranslation.Strings, n, GameTranslation.Check(c.StringOf(n)), ""));
            return entries;
        }
    }
}
