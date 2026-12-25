// SPDX-License-Identifier: GPL-3.0-only
// The work sheets, blatt-NN.txt: a block for each text with what the translator needs, and an empty line "de:" for the German
// and "hinweis:" for a remark to whoever reads it after. Only these two lines are read back.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DreamForge.Formats;

namespace DreamForge.GameTextTool
{
    static class Sheets
    {
        /// <summary>The most English characters on a sheet; one scene that is longer has a sheet of its own.</summary>
        const int Most = 15000;

        /// <summary>A text as the sheets and the list show it: in Unicode, a line's end and a tab written out.</summary>
        public static string Shown(string text) => GameTranslation.Escape(GameFont.Unicode(text));

        /// <summary>The scenes sheet by sheet: a figure's conversations together, then those of the same level, then the rest.</summary>
        public static List<List<Scene>> Split(Catalog c)
        {
            var sheets = new List<List<Scene>>();
            void Fill(IEnumerable<List<Scene>> bundles)
            {
                sheets.Add(new List<Scene>());
                foreach (var bundle in bundles)
                {
                    if (sheets[^1].Count > 0 && sheets[^1].Concat(bundle).Sum(s => s.Length) > Most) sheets.Add(new List<Scene>());
                    foreach (var scene in bundle)
                    {
                        if (sheets[^1].Count > 0 && sheets[^1].Sum(s => s.Length) + scene.Length > Most) sheets.Add(new List<Scene>());
                        sheets[^1].Add(scene);
                    }
                }
            }
            Fill(c.Conversations.GroupBy(s => s.Figure).OrderBy(g => g.Min(s => s.Level)).ThenBy(g => g.Min(s => s.Texts[0].Number))
                  .Select(g => g.SelectMany(s => c.Beside.TryGetValue(s, out var rest) ? new[] { s, rest } : new[] { s }).ToList()));
            Fill(c.Others.SelectMany(Parts).Select(s => new List<Scene> { s }));
            return sheets;
        }

        // A long row of texts that have nothing to do with each other may be cut.
        static IEnumerable<Scene> Parts(Scene s)
        {
            for (int from = 0, part = 1; from < s.Texts.Count; part++)
            {
                var p = new Scene { Title = part == 1 ? s.Title : $"{s.Title}, Teil {part}" };
                for (; from < s.Texts.Count && (p.Texts.Count == 0 || p.Length + s.Texts[from].English.Length <= Most / 2); from++) p.Texts.Add(s.Texts[from]);
                yield return p;
            }
        }

        public static string Write(Catalog c, Glossary glossary, List<Scene> scenes, int number)
        {
            var o = new StringBuilder();
            o.Append($"# {c.Profile.Title}, Blatt {number:00}: {scenes.Sum(s => s.Texts.Count(x => !x.NoWords))} Texte, {scenes.Sum(s => s.Length)} Zeichen\n")
             .Append("# Hinter \"de:\" kommt der deutsche Text, in einer Zeile; hinter \"hinweis:\" (muss nicht) eine Bemerkung für den, der gegenliest. Alles andere bleibt stehen.\n")
             .Append("# \\n ist ein Zeilenende im Spiel. [mehrere|einer]: Das Spiel nimmt die erste Form, wenn mehrere aus der Gruppe leben, sonst die zweite.\n")
             .Append("# Nur gerade Anführungszeichen, kurzer Strich, keine Auslassungspunkte als ein Zeichen. Zu lang: kürzer fassen, nie abschneiden.\n");
            foreach (var scene in scenes)
            {
                o.Append($"\n## {Shown(scene.Title)}\n");
                if (scene.Figure != null && glossary.ToneOf(scene.Figure) is string tone) o.Append($"# anrede: {tone}\n");
                foreach (var x in scene.Texts.Where(x => !x.NoWords))
                {
                    o.Append($"\n[{x.Id}]\nspricht: {Shown(x.SaidBy)}\n");
                    if (x.Before.Any()) o.Append($"nach: {string.Join(", ", x.Before)}\n");
                    if (x.After.Any()) o.Append($"dann: {string.Join(", ", x.After)}\n");
                    o.Append($"grenze: {string.Join("; ", x.Places.Select(p => p.Describe(Longest(c, x, p))).Distinct())}{Together(c, x)}\n");
                    var terms = glossary.In(x.English, c).Select(t => $"{t.English} = {t.German ?? "?"}").ToList();
                    if (terms.Count > 0) o.Append($"begriffe: {string.Join("; ", terms)}\n");
                    o.Append($"en: {Shown(x.English)}\nde:\nhinweis:\n");
                }
            }
            return o.ToString();
        }

        static string Longest(Catalog c, GameText x, Place p) => c.Forms(x, x.English).OrderByDescending(p.Taken).First();

        // For an answer: its lines in the answer field, and the fullest field it stands in.
        static string Together(Catalog c, GameText x)
        {
            var menus = c.Menus.Where(m => m.Any(a => a.Contains(x.Number))).ToList();
            if (menus.Count == 0) return "";
            string English(int n) => c.Strings[n].English;
            var full = menus.OrderByDescending(m => c.RowsOf(m, English)).First();
            var others = full.Where(a => !a.Contains(x.Number)).Select(a => string.Join("/", a)).ToList();
            return $"; Antwortfeld {c.LinesOf(new[] { x.Number }, English)} Zeilen{(others.Count == 0 ? "" : $", zugleich mit {string.Join(", ", others)}: zusammen {c.RowsOf(full, English)} von {Math.Max(c.AnswerRows, c.RowsOf(full, English))} Punktzeilen, eine Zeile hat {c.G.DialogueLayout.AnswerLineStep}")}";
        }

        /// <summary>The sheet without the lines that go by the list of terms: a sheet that is otherwise as the tool writes it holds no work yet and may be written anew.</summary>
        public static string WithoutTerms(string sheet) => Regex.Replace(sheet, "^(?:begriffe|# anrede):.*\n", "", RegexOptions.Multiline);

        /// <summary>The German and the remarks on a sheet by the text's name ("T 512"); a text that is on it twice throws.</summary>
        public static void Read(string path, Dictionary<string, string> german, Dictionary<string, string> remarks)
        {
            string id = null;
            foreach (string line in File.ReadAllLines(path))
            {
                if (Regex.Match(line, @"^\[(\w+ \d+)\]\s*$") is { Success: true } m) id = m.Groups[1].Value;
                else if (id != null && line.StartsWith("de:")) Add(german, line.Substring(3));
                else if (id != null && line.StartsWith("hinweis:")) Add(remarks, line.Substring(8));
            }
            void Add(Dictionary<string, string> to, string s)
            {
                if (s.Trim().Length > 0 && !to.TryAdd(id, s.Trim())) throw new InvalidDataException($"{Path.GetFileName(path)}: [{id}] hat zweimal einen Text");
            }
        }
    }
}
