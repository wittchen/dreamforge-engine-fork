// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet in German, as MenzoGerman: the sentences of its own beside those it shares with Menzoberranzan, and its
// screens' words by their numbers.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetGerman
    {
        const int Sheet = ProphetInventoryLayout.SheetText, Play = ProphetInventoryLayout.PlayText;

        internal static readonly Dictionary<string, string> Sentences = new Dictionary<string, string>
        {
            // the character creation
            [ProphetCreation.Layout.ClickAccept] = "\"ATTRIBUTE ANKLICKEN ZUM ANNEHMEN\"",
            ["LEFT BUTTON TAKES THEM ALONG, RIGHT BUTTON GOES BACK"] = "LINKE TASTE NIMMT SIE MIT, RECHTE TASTE GEHT ZURÜCK",

            // the play screen
            ["{0} is no more."] = "{0} ist nicht mehr.",
            ["The {0} is dead."] = "{0} ist tot.",
            ["Hand under hand, down the rope."] = "Hand um Hand am Seil hinab.",
            ["Back up the rope, into the sun."] = "Am Seil wieder hinauf in die Sonne.",
            ["Your party has fallen."] = "Eure Gruppe ist gefallen.",
            ["Go on from the quick save?"] = "Vom Schnellspeicherstand weiterspielen?",
            ["Go back to the quick save?"] = "Zurück zum Schnellspeicherstand?",

            // things
            ["The pack is full"] = "Das Gepäck ist voll",
            ["No quiver at hand"] = "Kein Köcher zur Hand",
            ["The quiver has nothing for this bow"] = "Im Köcher ist nichts für diesen Bogen",
            ["The pouch is out of stones"] = "Der Beutel hat keine Steine mehr",
            ["A sling needs a stone, or a pouch of them, in the other hand"] = "Eine Schleuder braucht Steine in der anderen Hand",
            ["{0} needs no healing"] = "{0} braucht keine Heilung",
            ["The draught does {0} good"] = "Der Trank tut {0} gut",
            ["The ointment would do nothing for {0}"] = "Die Salbe würde {0} nichts nützen",
            ["{0} has nothing to learn from this"] = "{0} kann hieraus nichts lernen",
            ["Nobody could rise into the air here"] = "Hier könnte niemand in die Luft steigen",
            ["Misread, the words turn on the readers."] = "Falsch gelesen treffen die Worte die Leser.",

            // spells
            ["{0} tries "] = "{0} versucht ",
            [", but there is no room"] = ", doch hier ist kein Platz",
            ["{0} will wake without help."] = "{0} wacht auch ohne Hilfe auf.",
            ["There is no room to rise here."] = "Zum Aufsteigen ist hier kein Platz.",

            // the rest
            ["No priest has prayed for water. Rest all the same?"] = "Kein Kleriker hat um Wasser gebetet. Trotzdem rasten?",
            ["There is nothing left to drink. Rest on?"] = "Es gibt nichts mehr zu trinken. Weiter rasten?",
            ["Nobody can rest in the air."] = "In der Luft kann niemand rasten.",
            ["There is no time to rest now."] = "Zum Rasten ist jetzt keine Zeit.",
        };

        /// <summary>The game's German.</summary>
        public static readonly GermanText Text = new GermanText(MenzoGerman.Sentences.Concat(Sentences),
            (Sheet, new[]
            {
                "FIGUR ANLEGEN", "DIE ZUKUNFT SEHEN", "ENDE", "FERTIG", "MEHR", "ÄNDERN", "BEHALTEN", "LÖSCHEN", "FIGUR NEU ANLEGEN", "GESCHL. NEU WÄHLEN",
                "VOLK NEU WÄHLEN", "KLASSE VON VORN", "KLASSE NEU WÄHLEN", "GESINN. NEU WÄHLEN", "GESICHT NEU WÄHLEN",
            }),
            (Sheet + 0xf, MenzoGerman.Peoples),
            (Sheet + 0x15, new[] { "DÖRFLER", "WEMIC", "WERSCHAKAL", "SANDTROLL", "UNTOT" }),
            (Sheet + 0x1a, MenzoGerman.Classes),
            (Sheet + 0x22, MenzoGerman.Alignments),
            (Sheet + 0x2a, new[]
            {
                "NEU WÜRFELN", "\"WÄHLT DAS GESCHLECHT\"", "\"WÄHLT DAS VOLK\"", "\"WÄHLT DIE KLASSE\"", "\"WÄHLT DIE GESINNUNG\"", "\"WÄHLT DAS GESICHT\"",
                "\"WÄHLT DIE ATTRIBUTE\"", "\"ÄNDERT DIE ATTRIBUTE\"", "\"FIGUR BEHALTEN ODER LÖSCHEN\"", "\"GEBT DEN NAMEN EIN\"",
            }),
            (Sheet + 0x34, MenzoGerman.SheetWords),
            (ProphetAutomap.Layout.LegendText, new[]
            {
                "WAND", "NISCHE", "TÜR", "BODEN", "GRUBE", "TELEPORTER", "GEGENSTAND", "ILLUSIONSWAND", "DIE GRUPPE", "BESONDERER ORT", "KREATUR", "NSC", "MÖBEL",
            }),
            (Play, MenzoGerman.Effects),
            (Play + 0x1a, new[]
            {
                "Springen", "Federfall", "Schutz v. Bösem", "Unsichtb. sehen", "Schweben", "Fliegen", "Tiersprache", "Luftspore", "Böses spüren", "Regeneration",
                "Heiliges Gewand", "Freies Handeln", "Schutz Böses 3m", "Schutz v. Bösem", "Schutz Böses 3m", "Wahrer Blick", "Wahrer Blick", "Licht", "Tiersprache",
                "Dunkelheit", "Giftschutz", "Böses 18m", "Dunkelkugel", "Schweben", "Tiersprache", "Fallen finden", "Meucheln", "Verstecken", "Horchen", "Giftschutz",
                "Zwergisch lesen", "Sprachen lesen",
            }),
            (Play + 0x3a, MenzoGerman.Loads),
            (Play + 0x79, new[] { "ÜBELKEIT", "GEHALTEN", "ERKRANKT", "VERGIFTET", "GELÄHMT", "VERFLUCHT", "BLIND" }))
        {
            Painted = Pictures().ToArray(),
        };

        // ---- the words in the pictures ----

        static IEnumerable<PaintedWord> Pictures()
        {
            const int plain = 0x40, answers = 0x63, legend = 0x68, save = 0x41, load = 0x64, cards = 7;       // a button without a word stands before OFF and ON
            var raised = new PaintedLetters { Font = 1, Wide = 2, Layers = PaintedLetters.Cut(0x24, 0x25, 0x2b) };
            var pressed = new PaintedLetters { Font = 1, Wide = 2, Layers = PaintedLetters.Cut(0x22, 0x24, 0x27) };
            PaintedWord Button(int entry, int frame, string word, bool up) => new PaintedWord
            {
                Entry = entry, Frame = frame, Word = word, Box = new ScreenBox(4, up ? 5 : 4, 40, 13), CleanEntry = plain, CleanFrame = up ? 0 : 1, CleanX = 4, CleanY = up ? 5 : 4, CleanCols = 40,
                Letters = up ? raised : pressed,
            };
            var gold = new PaintedLetters { Font = 1, Layers = new (int, int, byte)[] { (1, 1, 0x85), (0, 0, 0xcc) } };
            var dim = new PaintedLetters { Font = 1, Layers = new (int, int, byte)[] { (1, 1, 0x82), (0, 0, 0xc9) } };
            yield return Button(plain, 2, "AUS", true);
            yield return Button(plain, 3, "AN", false);
            yield return Button(answers, 0, "NEIN", true);
            yield return Button(answers, 1, "NEIN", false);
            yield return Button(answers, 2, "JA", true);
            yield return Button(answers, 3, "JA", false);

            foreach (var (entry, word) in new[] { (save, "SPEICHERN "), (load, "LADEN ") })
                for (int k = 0; k < 20; k++)
                    yield return new PaintedWord
                    {
                        Entry = entry, Frame = k, Word = word + (k / 2 + 1), Box = new ScreenBox(11, 6, 49, 13), CleanEntry = save, CleanFrame = k % 2, CleanX = 51, CleanY = 6, CleanCols = 3,
                        Letters = k % 2 == 0 ? gold : dim,
                    };

            yield return new PaintedWord
            {
                Entry = legend, Word = "LEGENDE", Box = new ScreenBox(8, 4, 63, 15), CleanX = 8, CleanY = 4, CleanCols = 10,
                Letters = new PaintedLetters { Font = 2, Shadow = 0xb, Layers = PaintedLetters.Cut(0x21, 0x23, 0x28) },
            };

            for (int set = 0; set < 5; set++)       // the compass bands of the picture sets
                foreach (var o in PaintedWord.East(ProphetScreen.Set + 4 + set * ProphetScreen.SetSize, 0x80, 0x88)) yield return o;

            // The title's menu: the panel's words, and the lit ones that are laid over them; the row of the shortest word has the longest piece of clean ground.
            string[] menu = { "Einleitung zeigen", "Spiel fortsetzen", "Neues Spiel", "Figuren einlesen", "Abspann zeigen", "Spiel beenden" };
            var red = new PaintedLetters { Font = 2, Shadow = 0xb, Layers = new (int, int, byte)[] { (1, 1, 0x1b), (1, 0, 0x1b), (0, 0, 0x6f) } };
            var lit = new PaintedLetters { Font = 2, Shadow = 0xb, Layers = new (int, int, byte)[] { (0, 0, 0x7f) } };
            for (int k = 0; k < menu.Length; k++)
            {
                yield return new PaintedWord { Entry = ProphetTitle.Panel, Word = menu[k], Box = new ScreenBox(5, 10 + 18 * k, 142, 15), CleanX = 8, CleanY = 100, CleanCols = 30, Letters = red };
                yield return new PaintedWord { Entry = ProphetTitle.Lit, Frame = k, Word = menu[k], Box = new ScreenBox(0, 0, 152, 16), Letters = lit };
            }

            // The cards: a caption in the band above or below the picture, or in the middle of a card without one.
            var print = new PaintedLetters { Font = 1 };
            PaintedWord Card(int card, int row, string word) => new PaintedWord
            {
                Group = cards, Entry = card, Word = word, Box = new ScreenBox(6, row, 36, 11), CleanX = 6, CleanY = row, CleanCols = 1, Letters = print,
            };
            const int above = 7, below = 105, middle = 56;
            string[] tops = MenzoGerman.Peoples.Concat(MenzoGerman.Classes).ToArray();
            for (int k = 0; k < tops.Length; k++) yield return Card(k, above, tops[k]);
            for (int k = 0; k < MenzoGerman.Alignments.Length; k++)
            {
                string[] words = MenzoGerman.Alignments[k].Split(' ');
                yield return Card(tops.Length + k, above, words[0]);
                yield return Card(tops.Length + k, below, words[1]);
            }
            yield return Card(0x16, above, "WÜRFELN");
            yield return Card(0x2b, middle - 14, "DIE");
            yield return Card(0x2b, middle, "ZUKUNFT");
            yield return Card(0x2b, middle + 14, "SEHEN");
            yield return Card(0x2e, middle, "ÄNDERN");
            yield return Card(0x2f, middle, "BEHALTEN");
            yield return Card(0x30, middle, "LÖSCHEN");
        }
    }
}
