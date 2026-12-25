// SPDX-License-Identifier: GPL-3.0-only
// The list of terms, begriffe.txt: every name of the game once, line by line "<points>/<most> | ENGLISH = GERMAN", and the
// names and words the conversations use. The game's names are built from it, and the sheets and the check go by it.
// Where a word stands the same in Strahd's Possession, the player's German edition of that one gives the German.
// nummern.txt beside it, if there is one, names the German by the entry's number, without the English:
// "<source> | <number> | GERMAN", for a spell also "| SHORT FORM" (source as in the game's file). It goes before begriffe.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.GameTextTool
{
    sealed class Glossary
    {
        public const string FileName = "begriffe.txt", NumbersName = "nummern.txt";
        const string Short = "Zauber, Kurzform", Talk = "Namen und Wörter aus den Texten", Tone = "Anrede und Tonfall";

        readonly Dictionary<(string Section, string English), string> german = new Dictionary<(string, string), string>();
        readonly List<(string Source, int Number, string German)> numbered = new List<(string, int, string)>();
        readonly List<string> broken = new List<string>();

        public Glossary(string path)
        {
            string section = "";
            foreach (string raw in File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>())
            {
                if (raw.StartsWith("## ")) { section = raw.Substring(3).Trim(); continue; }
                if (raw.StartsWith("#")) continue;
                var m = Regex.Match(raw, @"^(?:\s*\d+/\d+ \| )?(.*?) =(.*?)(?: # .*)?$");
                if (m.Success && m.Groups[2].Value.Trim() is string s && s.Length > 0) german[(section, m.Groups[1].Value)] = s;
            }
            string numbers = Path.Combine(Path.GetDirectoryName(path), NumbersName);
            string[] lines = File.Exists(numbers) ? File.ReadAllLines(numbers) : Array.Empty<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0 || lines[i].StartsWith("#")) continue;
                string[] part = lines[i].Split('|').Select(p => p.Trim()).ToArray();
                bool brief = part.Length == 4 && part[0] == GameTranslation.Strings;
                if (part.Length != 3 && !brief || part.Any(p => p.Length == 0) || !int.TryParse(part[1], out int n)) { broken.Add($"{NumbersName}, Zeile {i + 1}: nicht \"Bereich | Nummer | Deutsch\""); continue; }
                numbered.Add((part[0], n, part[2]));
                if (brief) numbered.Add((GameTranslation.Short, n, part[3]));
            }
        }

        /// <summary>The German for a name, in Unicode; null: not there yet.</summary>
        public string Of(string section, GameText text)
        {
            // a spell's short form is an entry of its own; its full name is the string's
            string source = section == Short ? GameTranslation.Short : text.Source == GameTranslation.Short ? GameTranslation.Strings : text.Source;
            var own = numbered.Where(e => e.Source == source && text.Numbers.Contains(e.Number)).ToList();
            return own.Count == 0 ? Listed(section, text) : own.Count == 1 ? own[0].German : null;
        }
        string Listed(string section, GameText text) => german.TryGetValue((section, Sheets.Shown(text.English)), out string s) ? s : null;

        /// <summary>What is wrong with the numbers' list: a line that isn't one, a number without a name, a name given twice (neither counts then).</summary>
        public IEnumerable<string> Problems(Catalog c)
        {
            var names = Named(c).Select(n => n.Text).ToList();
            return broken
                .Concat(numbered.Where(e => !names.Any(x => x.Source == e.Source && x.Numbers.Contains(e.Number))).Select(e => $"[{e.Source} {e.Number}] {NumbersName}: kein Name hat diese Nummer"))
                .Concat(names.Where(x => numbered.Count(e => e.Source == x.Source && x.Numbers.Contains(e.Number)) > 1).Select(x => $"[{x.Id}] {NumbersName}: doppelt eingetragen"));
        }

        /// <summary>The names both lists have; the numbers' one counts.</summary>
        public IEnumerable<string> InBoth(Catalog c) =>
            Named(c).Where(n => Listed(n.Section, n.Text) != null && numbered.Any(e => e.Source == n.Text.Source && n.Text.Numbers.Contains(e.Number)))
                .Select(n => $"[{n.Text.Id}] steht in {FileName} und in {NumbersName}; es gilt {NumbersName}");

        static IEnumerable<(string Section, GameText Text)> Named(Catalog c) =>
            c.Names.SelectMany(s => s.Texts.Select(x => (s.Section, Text: x))).Concat(c.ShortSpells.Select(x => (Section: Short, Text: x))).Where(n => !n.Text.NoWords);

        public string ShortOf(GameText text) => Of(Short, text);
        public string ToneOf(string figure) => german.TryGetValue((Tone, figure), out string s) ? s : null;

        // The terms the conversations may use: all but the screens' words, longest first. A name with its German, null: not there yet.
        List<(string English, string German, Regex Find)> terms;

        /// <summary>The terms in <paramref name="english"/>, each word of it in one term only.</summary>
        public IEnumerable<(string English, string German)> In(string english, Catalog c)
        {
            terms ??= c.Names.Where(s => s.Section != Catalog.Words).SelectMany(s => s.Texts.Select(x => (Name: Sheets.Shown(x.English), De: Of(s.Section, x), Spell: s.Section == Catalog.Spells)))
                .Concat(german.Where(g => g.Key.Section == Talk).Select(g => (Name: g.Key.English, De: g.Value, Spell: false)))
                .Where(x => x.Name.Length > 2).GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderBy(x => x.Spell).ThenBy(x => x.De == null).First())
                .OrderByDescending(x => x.Name.Length).ThenBy(x => x.Name, StringComparer.Ordinal)
                // many a spell is an everyday word (light, aid): meant is the spell where it has capitals
                .Select(x => (x.Name, x.De, new Regex($@"(?<!\w){Regex.Escape(x.Spell ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(x.Name.ToLowerInvariant()) : x.Name)}(?:s|es)?(?!\w)",
                                                    x.Spell ? RegexOptions.None : RegexOptions.IgnoreCase))).ToList();
            foreach (var (term, de, find) in terms)
            {
                if (!find.IsMatch(english)) continue;
                english = find.Replace(english, "_");
                yield return (term, de);
            }
        }

        /// <summary>The list as it starts, filled with what the German edition of Strahd's Possession has.</summary>
        public static string Write(Catalog c, Func<string, string, string> fromStrahd, out int names, out int filled)
        {
            var o = new StringBuilder();
            int all = 0, known = 0;
            o.Append($"# {c.Profile.Title}: Begriffe. Hinter das Gleichheitszeichen kommt das Deutsche; die englische Seite bleibt, wie sie ist.\n")
             .Append("# Vorn steht, wie viele Punkte das Englische braucht und wie viele das Deutsche höchstens haben darf.\n")
             .Append("# Eigennamen bleiben: Personen, Völker und Orte wie im Original. \"# S\" heißt: aus der deutschen Ausgabe von Strahd's Possession, bitte ansehen.\n");
            void Section(string title, IEnumerable<GameText> texts)
            {
                o.Append($"\n## {title}\n");
                foreach (var x in texts)
                {
                    if (x.NoWords) continue;
                    var place = x.Places.OrderBy(p => p.Most(x.English) - p.Taken(x.English)).First();
                    string de = title == Short ? null : fromStrahd(x.Source, x.English);
                    all++;
                    if (de != null) known++;
                    o.Append($"{place.Taken(x.English),3}/{place.Most(x.English)} | {Sheets.Shown(x.English)} ={(de == null ? "" : $" {Sheets.Shown(de)} # S")}\n");
                }
            }
            foreach (var (section, texts) in c.Names)
            {
                Section(section, texts);
                if (section != Catalog.Spells) continue;
                o.Append("\n# Die Kurzform braucht nur ein Zauber, dessen deutscher Name breiter ist, als hier erlaubt; sonst bleibt sie leer.");
                Section(Short, c.ShortSpells);
            }
            o.Append($"\n## {Talk}\n# Großgeschriebene Wörter, die in den Texten öfter vorkommen; weitere dürfen dazu.\n");
            foreach (string name in c.Companions()) o.Append($"{name} = {name}\n");
            foreach (string word in Capitals(c).Except(c.Companions())) o.Append($"{word} =\n");
            o.Append($"\n## {Tone}\n# Je Figur: wie sie spricht. Anrede \"Ihr\" und \"Euch\", \"du\" nur bei Verachtung oder Vertrautheit.\n");
            foreach (string figure in c.Conversations.Select(s => s.Figure).Distinct()) o.Append($"{figure} =\n");
            (names, filled) = (all, known);
            return o.ToString();
        }

        // Words with a capital that don't begin a sentence, in five texts or more, and no name of the game.
        static IEnumerable<string> Capitals(Catalog c)
        {
            var names = new HashSet<string>(c.Names.SelectMany(s => s.Texts).Select(x => x.English), StringComparer.OrdinalIgnoreCase);
            return c.Conversations.Concat(c.Others).SelectMany(s => s.Texts)
                .SelectMany(x => Regex.Matches(x.English, @"(?<=[a-z,;] )[A-Z][a-z']+(?: [A-Z][a-z']+)*").Select(m => Regex.Replace(m.Value, "'s$", "")).Distinct())
                .GroupBy(w => w).Where(g => g.Count() >= 5 && g.Key.Length > 2 && !names.Contains(g.Key)).Select(g => g.Key).OrderBy(w => w, StringComparer.Ordinal);
        }

        /// <summary>
        /// The German of a word that stands the same in the English edition of Strahd's Possession, from the same entry of the
        /// player's German one; null: no such word, or no German edition there. Names only, never a sentence.
        /// </summary>
        public static Func<string, string, string> FromStrahd()
        {
            var map = DataPaths.Load(out _);
            const string key = "strahd", german = "de";
            if (map == null || !DataPaths.IsNamed(map, key) || !DataPaths.IsNamed(map, key + "-" + german)) return (source, english) => null;
            DataPaths.Languages = new Dictionary<string, string> { [key] = german };
            byte[] En(string name) => File.ReadAllBytes(DataPaths.FindFile(DataPaths.OwnFolders(map, key), name));
            byte[] De(string name) => File.ReadAllBytes(DataPaths.FindFile(DataPaths.GameFolders(map, key), name));
            var found = new Dictionary<(string, string), string>();
            void Add(string source, int count, Func<int, string> en, Func<int, string> de)
            {
                for (int i = 0; i < count; i++)
                    if (!string.IsNullOrWhiteSpace(en(i)) && !string.IsNullOrWhiteSpace(de(i)) && en(i).Length <= 40 && !Regex.IsMatch(en(i), "[.!?,]")) found.TryAdd((source, en(i)), de(i));
            }
            TextFile t = TextFile.Parse(En("T")), tDe = TextFile.Parse(De("T"));
            const int credits = 0x371;          // from here on the two editions' numbers differ (docs/formats/text.md)
            Add(GameTranslation.Strings, credits, i => t[i], i => tDe[i]);
            ItemTypes items = ItemTypes.Parse(En("OBJECTS.DAT")), itemsDe = ItemTypes.Parse(De("OBJECTS.DAT"));
            Add(GameTranslation.Items, items.Count, i => items[i].Name, i => itemsDe[i]?.Name);
            var layout = DreamForge.Games.StrahdsPossession.Profile.NpcTypes;
            NpcTypes figures = NpcTypes.Parse(En("NPCS.DAT"), layout), figuresDe = NpcTypes.Parse(De("NPCS.DAT"), layout);
            Add(GameTranslation.Figures, figures.Count, i => figures[i].Name, i => figuresDe[i]?.Name);
            string[] sources = { GameTranslation.Strings, GameTranslation.Items, GameTranslation.Figures };
            return (source, english) => sources.OrderBy(s => s != source).Select(s => found.TryGetValue((s, english), out string de) ? de : null).FirstOrDefault(de => de != null);
        }
    }
}
