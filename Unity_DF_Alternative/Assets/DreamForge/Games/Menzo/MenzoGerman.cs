// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan in German: the engine's own sentences, the words of its screens by their numbers among the game's
// strings, and those that are part of its pictures. No sentence of the original stands here, neither in English nor translated. A new sentence in the game's
// tables needs its German here (GermanTextTests). The player's party is addressed as "Ihr".
using System.Collections.Generic;
using System.Linq;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoGerman
    {
        const int Sheet = MenzoInventoryLayout.SheetText, Play = MenzoInventoryLayout.PlayText;

        /// <summary>The sentences; Stone Prophet has many of them too.</summary>
        internal static readonly Dictionary<string, string> Sentences = new Dictionary<string, string>
        {
            // the play screen
            [GamePause.Sentence] = "Das Spiel ist angehalten. Weiter mit 'P'.",
            ["The hour is between {0}:00 and {1}:00."] = "Es ist zwischen {0}:00 und {1}:00 Uhr.",
            ["Picked up "] = "Aufgehoben: ",
            ["Step mode on"] = "Schrittmodus an",
            ["Step mode off"] = "Schrittmodus aus",
            ["MAP SAVED"] = "KARTE GESPEICHERT",
            [Placard.NoFilm] = "(keine Filmdatei)",

            // the menu, the options, the saves
            ["rest"] = "rasten",
            ["pray"] = "beten",
            ["memorize"] = "einprägen",
            ["automap"] = "karte",
            ["load"] = "laden",
            ["save"] = "speichern",
            ["quit"] = "beenden",
            ["options"] = "optionen",
            ["Double Click"] = "Doppelklick",
            ["Floors"] = "Böden",
            ["Ceilings"] = "Decken",
            ["Sky"] = "Himmel",
            ["Dithering"] = "Rasterung",
            ["Distance"] = "Sichtweite",
            ["Sound"] = "Geräusche",
            ["Music"] = "Musik",
            ["Brightness"] = "Helligkeit",
            ["Step Movement"] = "Schrittweise",
            ["Leave the game?"] = "Das Spiel verlassen?",
            ["The options could not be saved."] = "Die Optionen ließen sich nicht speichern.",
            ["EMPTY"] = "LEER",
            ["This place holds no game to load."] = "Hier liegt kein Spielstand.",
            ["The game could not be saved. Is there room on the disk?"] = "Speichern misslungen. Ist auf der Platte noch Platz?",
            ["The quick save failed"] = "Schnellspeichern misslungen",
            ["There is no quick save to load"] = "Es gibt keinen Schnellspeicherstand",

            // fighting
            ["{0} has lost a level."] = "{0} verliert eine Stufe.",
            ["{0} has reached a new level."] = "{0} erreicht eine neue Stufe.",
            ["{0} strikes at {1} and misses."] = "{0} verfehlt {1}.",
            ["{0} strikes and misses."] = "{0} schlägt daneben.",
            ["The poison burns in {0}."] = "Das Gift brennt in {0}.",
            ["The sickness weakens {0}."] = "Die Krankheit schwächt {0}.",
            ["{1} no longer works on {0}."] = "{1} wirkt nicht mehr auf {0}.",
            ["The depths burn {0}."] = "Die Tiefen verbrennen {0}.",
            ["Nobody of the party is left standing."] = "Von der Gruppe steht niemand mehr.",
            ["Talk to them or fight them?"] = "Mit ihnen reden oder kämpfen?",
            ["The party is full. Who shall stay behind?"] = "Die Gruppe ist voll. Wer soll zurückbleiben?",

            // things
            ["; Charges "] = "; Ladungen ",
            ["No room in the pack"] = "Kein Platz im Gepäck",
            ["There is no quiver to draw from"] = "Es ist kein Köcher da",
            ["Nothing in the quiver fits"] = "Im Köcher passt nichts",
            ["The pouch holds no stones"] = "Im Beutel sind keine Steine",
            ["The other hand must hold a stone or a pouch of stones"] = "Die andere Hand braucht Stein oder Steinbeutel",
            ["{0} is not hurt"] = "{0} ist nicht verletzt",
            ["{0} is better now"] = "{0} geht es besser",
            ["{0} has no use for the ointment"] = "{0} braucht die Salbe nicht",
            ["This scroll cannot be copied"] = "Diese Rolle lässt sich nicht abschreiben",

            // spells
            ["This spell is beyond the reader."] = "Dieser Zauber übersteigt Euer Können.",
            [" stands in the spell book now."] = " steht jetzt im Zauberbuch.",
            ["The spell book holds this spell already."] = "Dieser Zauber steht schon im Zauberbuch.",
            ["{0} speaks "] = "{0} wirkt ",
            ["The words die away without effect."] = "Die Worte verhallen ohne Wirkung.",
            ["The spell is kept."] = "Der Zauber bleibt erhalten.",
            ["Click where the spell is to go."] = "Klickt auf das Ziel des Zaubers.",
            ["There is no creature in sight."] = "Keine Kreatur ist in Sicht.",
            ["Click the creature. Escape keeps the spell."] = "Klickt auf die Kreatur. Escape behält den Zauber.",
            ["Click the member it is for."] = "Klickt auf das Mitglied, dem er gilt.",
            ["{0} breathes again."] = "{0} atmet wieder.",
            ["Nothing brings {0} back."] = "Nichts bringt {0} zurück.",
            ["No elf comes back from the dead."] = "Kein Elf kehrt von den Toten zurück.",
            ["{0} is alive."] = "{0} lebt.",
            ["{0} feels that something evil is close."] = "{0} spürt etwas Böses in der Nähe.",
            ["done"] = "fertig",
            ["Level {0}"] = "Grad {0}",
            ["{0} at most"] = "höchstens {0}",

            // the rest
            ["There are enemies too close to rest here."] = "Zum Rasten sind Feinde zu nah.",
            ["Shall those who can heal see to the wounds?"] = "Sollen die Heilkundigen die Wunden versorgen?",
            ["Poison is at work in the party. Rest on?"] = "In der Gruppe wirkt Gift. Weiter rasten?",
            ["Sickness is at work in the party. Rest on?"] = "In der Gruppe wütet eine Krankheit. Weiter rasten?",
            ["The depths burn the party. Rest on?"] = "Die Tiefen verbrennen die Gruppe. Weiter rasten?",
            ["{0} is ready for "] = "{0} ist bereit für ",
            ["{0} hours and {1} minutes of rest"] = "{0} Stunden und {1} Minuten gerastet",
            ["{0} minutes of rest"] = "{0} Minuten gerastet",

            // the world map
            ["TOWER SORCERE"] = "TURM SORCERE",
            ["MANTLE CAVERN"] = "MANTELHÖHLE",
            ["CARPATHIAN'S TAVERN"] = "CARPATHIANS TAVERNE",
            ["HOUSE DO'URDEN"] = "HAUS DO'URDEN",
            ["MERCHANT'S BAZAAR"] = "BASAR DER HÄNDLER",
            ["GOLLVELIUS' TAVERN"] = "GOLLVELIUS' TAVERNE",
            ["HOUSE BAENRE"] = "HAUS BAENRE",
            ["APPROACH TO CITY"] = "WEG ZUR STADT",
            ["HOUSE FEY BRANCHE"] = "HAUS FEY BRANCHE",

            // the character creation
            ["CHAOTIC"] = "CHAOTISCH",
            ["LAWFUL"] = "RECHTSCHAFFEN",
            ["GOOD"] = "GUT",
            ["STRENGTH"] = "STÄRKE",
            ["DEXTERITY"] = "GESCHICK",
            ["CONSTITUTION"] = "KONSTITUTION",
            ["INTELLIGENCE"] = "INTELLIGENZ",
            ["WISDOM"] = "WEISHEIT",
            ["CHARISMA"] = "CHARISMA",
            ["MORE"] = "MEHR",
            ["SELECT"] = "WÄHLEN",
            ["HIT POINTS"] = "TREFFER",
            ["KEEP"] = "BEHALTEN",
            ["DELETE"] = "VERWERFEN",
            ["A.C. :"] = "R.K. :",
            ["H.P. :"] = "T.P. :",
            ["Age :"] = "Alter :",
        };

        // Words that stand in both games' strings, in the same order.
        internal static readonly string[] Peoples = { "MENSCH", "HALB-ELF", "HALBLING", "GNOM", "ZWERG", "ELF" };
        internal static readonly string[] Classes = { "KÄMPFER", "PALADIN", "WALDL.", "KLERIKER", "MAGIER", "DIEB", "MÄNNLICH", "WEIBLICH" };
        internal static readonly string[] Alignments = { "RECHTSCH. GUT", "RECHTSCH. NEUTRAL", "NEUTRAL GUT", "WAHRHAFT NEUTRAL", "CHAOTISCH GUT", "CHAOTISCH NEUTRAL" };
        internal static readonly string[] SheetWords =
        {
            "STÄ", "GES", "KON", "INT", "WEI", "CHA", "ALTER", "R.K.", "STF", "STF", "T.P.", "EP GESAMT", "EP BIS AUFSTIEG", "STUFE",
            "GEWICHT:", "SCHADEN:", "S", "R.K.-BONUS:", "KAPAZITÄT:",
        };
        internal static readonly string[] Effects =
        {
            "Rüstung", "Licht", "Schild", "Verschwimmen", "Hast", "Unsichtbarkeit", "Steinhaut", "Drachenschuppen", "Segen", "Untotentarnung", "Licht", "Hilfe",
            "Heilige Stärke", "Heil. Geschick", "Neg. Ebene", "Stärkung", "Gift gebremst", "Wahrer Blick", "Untote spüren", "Feuerschutz", "Magie spüren", "Gebet",
            "Blitzschutz", "Riesenstärke", "Tempo", "Feinde spüren",
        };
        internal static readonly string[] Loads = { "Maximal:", "Momentan:", "Unbelastet", "Leicht", "Mittel", "Schwer", "Kritisch" };

        /// <summary>The game's German.</summary>
        public static readonly GermanText Text = new GermanText(Sentences,
            (Sheet + 0xf, Peoples), (Sheet + 0x15, new[] { "ZENTAUR", "KENKU", "DROW" }),
            (Sheet + 0x18, Classes),
            (Sheet + 0x20, Alignments),
            (Sheet + 0x28, new[] { "NEU WÜRFELN" }),
            (Sheet + 0x32, SheetWords),
            (MenzoAutomap.Layout.LegendText, new[]
            {
                "WAND", "NISCHE", "TÜR", "BODEN", "FALLTÜR", "TELEPORTER", "GEGENSTAND", "ILLUSIONSWAND", "DIE GRUPPE", "BAUM", "KREATUR", "NSC", "MÖBEL",
            }),
            (Play, Effects),
            (Play + 0x1a, new[]
            {
                "Haftschutz", "Federfall", "Schutz v. Bösem", "Giftschutz", "Schweben", "Fliegen", "Netzgänger", "Spinnenmantel", "Böses spüren", "Giftschutz",
                "Heiliges Gewand", "Freies Handeln", "Schutz Böses 3m", "Schutz v. Bösem", "Schutz Böses 3m", "Wahrer Blick", "Netzgänger", "Feenfeuer", "Feenfeuer",
                "Dunkelheit", "Giftschutz", "Böses 18m", "Dunkelkugel", "Schweben", "Drow bezaubern", "Fallen finden", "Meucheln", "Verstecken", "Horchen", "Giftschutz",
                "Zwergisch lesen", "Sprachen lesen",
            }),
            (Play + 0x3a, Loads),
            (Play + 0x79, new[] { "BESESSEN", "GEHALTEN", "ERKRANKT", "VERGIFTET", "GELÄHMT", "ABOLETH-SEUCHE", "VERGIFTET" }))
        {
            Painted = Pictures().ToArray(),
        };

        // ---- the words in the pictures ----

        static IEnumerable<PaintedWord> Pictures()
        {
            const int plain = 0x40, answers = 0x63, talk = 0x4c, legend = 0x68, save = 0x41, load = 0x64;     // a button without a word stands before OFF and ON
            var raised = new PaintedLetters { Font = 1, Wide = 2, Layers = PaintedLetters.Cut(0x6d, 0x6f, 0x75) };
            var pressed = new PaintedLetters { Font = 1, Wide = 2, Layers = PaintedLetters.Cut(0x6b, 0x6d, 0x73) };
            PaintedWord Button(int entry, int frame, string word, ScreenBox place) => new PaintedWord
            {
                Entry = entry, Frame = frame, Word = word, Box = place, CleanEntry = plain, CleanFrame = frame % 2, CleanX = place.X, CleanY = place.Y, CleanCols = place.W,
                Letters = frame % 2 == 0 ? raised : pressed,
            };
            // The even pictures are buttons that stand out, the odd ones pressed; OFF, ON and YES have a gem on each side, which stays.
            var faces = new[] { new ScreenBox(2, 5, 44, 13), new ScreenBox(1, 1, 43, 15) };
            var between = new[] { new ScreenBox(8, 5, 31, 13), new ScreenBox(6, 1, 31, 15) };
            foreach (var (entry, frame, word) in new[] { (plain, 2, "AUS"), (plain, 3, "AN"), (answers, 2, "JA"), (answers, 3, "JA") })
                yield return Button(entry, frame, word, between[frame % 2]);
            foreach (var (entry, first, word) in new[] { (answers, 0, "NEIN"), (talk, 0, "REDEN"), (talk, 2, "KAMPF") })
                for (int k = 0; k < 2; k++) yield return Button(entry, first + k, word, faces[k]);

            var ink = new PaintedLetters { Font = 5, Layers = new (int, int, byte)[] { (0, 0, 0) } };
            foreach (var (entry, word) in new[] { (save, "Speichern "), (load, "Laden ") })
                for (int k = 0; k < 20; k++)
                    yield return new PaintedWord
                    {
                        Entry = entry, Frame = k, Word = word + (k / 2 + 1), Box = new ScreenBox(4 - k % 2, 3 - k % 2 * 2, 64, 16), CleanEntry = plain, CleanFrame = k % 2, CleanX = 4, CleanY = 3 - k % 2 * 2, CleanCols = 38, Letters = ink,
                    };

            yield return new PaintedWord
            {
                Entry = legend, Word = "LEGENDE", Box = new ScreenBox(8, 4, 63, 14), CleanX = 8, CleanY = 4, CleanCols = 13,
                Letters = new PaintedLetters { Font = 1, Wide = 2, Layers = PaintedLetters.Cut(0x69, 0x6b, 0x6f) },
            };

            // The compass bands of the five picture sets, each in colours of its own.
            byte[] dark = { 0x6a, 0x51, 0xb1, 0x9a, 0xca }, edge = { 0x6f, 0x56, 0x85, 0x9f, 0xcf };
            for (int set = 0; set < dark.Length; set++)
                foreach (var o in PaintedWord.East(MenzoScreen.Set + set * MenzoScreen.SetSize, dark[set], edge[set])) yield return o;

            // The title's menu: the panel's words, and the lit ones that are laid over them.
            string[] menu = { "Einleitung zeigen", "Spiel fortsetzen", "Neues Spiel", "Abspann zeigen", "Spiel beenden" };
            var blue = new PaintedLetters { Font = 9, Shadow = 0, Layers = PaintedLetters.Raised(0xf2, 0xfb, 0xf9, 0xf3) };
            var lit = new PaintedLetters { Font = 9, Shadow = 0, Layers = PaintedLetters.Raised(0xf1, 0xfe, 0xfc, 0xf6) };
            for (int k = 0; k < menu.Length; k++)
            {
                int row = 27 + 16 * k;
                yield return new PaintedWord { Entry = MenzoTitle.Panel, Word = menu[k], Box = new ScreenBox(20, row, 128, 16), CleanX = 21, CleanY = row, CleanCols = 14, Letters = blue };
                yield return new PaintedWord { Entry = MenzoTitle.Lit, Frame = k, Word = menu[k], Box = new ScreenBox(0, 0, 96, 16), Letters = lit };
            }
        }
    }
}
