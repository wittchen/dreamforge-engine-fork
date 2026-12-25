// SPDX-License-Identifier: GPL-3.0-only
// Every text of a game, with what a translator has to know about it: who says it, what comes before and after, and the
// places it has to fit. The names (words of the screens, spells, maps, items, figures) go into one list, each once; all else
// goes scene by scene. The places are read from the engine's own layouts, so they follow when one changes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;

namespace DreamForge.GameTextTool
{
    /// <summary>A text, or several entries with the same one (<see cref="Numbers"/>).</summary>
    sealed class GameText
    {
        public string Source, English, SaidBy;
        public readonly List<int> Numbers = new List<int>();
        public readonly List<Place> Places = new List<Place>();
        public IEnumerable<int> Before = Array.Empty<int>(), After = Array.Empty<int>();
        /// <summary>The game resolves [several|one] in it (PartySay.ExpandAlternatives).</summary>
        public bool Alternatives;

        public int Number => Numbers[0];
        public string Id => $"{Source} {Number}";
        /// <summary>A label that is the same in both languages: nothing in it to translate.</summary>
        public bool NoWords => !English.Any(char.IsLetter);
    }

    /// <summary>Texts that belong together; <see cref="Whole"/>: the game gets all of them or none (a conversation).</summary>
    sealed class Scene
    {
        public string Title, Figure;
        public bool Whole;
        public int Level = int.MaxValue;
        public readonly List<GameText> Texts = new List<GameText>();
        public int Length => Texts.Sum(t => t.English.Length);
    }

    sealed class Catalog
    {
        public readonly GameProfile Profile;
        public readonly GameState G;
        /// <summary>The names by section, in the list's order.</summary>
        public readonly List<(string Section, List<GameText> Texts)> Names = new List<(string, List<GameText>)>();
        /// <summary>The spells' short form, for the places that cut a name off: the spells' texts again, with only those places.</summary>
        public readonly List<GameText> ShortSpells = new List<GameText>();
        public readonly List<Scene> Conversations = new List<Scene>(), Others = new List<Scene>();
        /// <summary>The answers that stand in the answer field together: the texts of each, by number.</summary>
        public readonly List<int[][]> Menus = new List<int[][]>();
        /// <summary>The strings that stay English on purpose: the credits, and what the game never shows.</summary>
        public readonly List<int> Stay = new List<int>();
        public readonly SortedDictionary<int, GameText> Strings = new SortedDictionary<int, GameText>();
        public const string Words = "Anzeigewörter", Spells = "Zauber", Titles = "Kartentitel", Items = "Gegenstände", Figures = "Figuren";

        readonly TextFile t;
        readonly InventoryLayout inv;
        readonly bool menzo;
        readonly GameState one = new GameState(), several = new GameState();

        public Catalog(string key)
        {
            Profile = GameProfile.All.First(p => p.Key == key);
            menzo = key == Menzoberranzan.Profile.Key;
            var levels = LevelsFile.Open(PathOf("LEVELS.DAT"));
            G = GameWorld.Create(Profile, levels, name => File.ReadAllBytes(PathOf(name)), german: true);      // measured against the engine's German sentences
            t = TextFile.Parse(File.ReadAllBytes(PathOf("T")));
            inv = G.InventoryLayout;
            one.Party[0] = new Character();
            for (int k = 0; k < 2; k++) several.Party[k] = new Character();
            AddConversations(levels);
            AddOthers();
            AddNames();
        }

        public string PathOf(string name) => DataPaths.Resolve(Profile.Key, name, null, out string error) ?? throw new FileNotFoundException(error);

        public string StringOf(int n) => t[n];
        public string OriginalOf(GameTranslation.Entry e) =>
            e.Source == GameTranslation.Items ? G.ItemTypes[e.Number].Name : e.Source == GameTranslation.Figures ? G.MonsterTypes[e.Number].Name : t[e.Number];
        bool Has(int n) => !string.IsNullOrWhiteSpace(t[n]);

        // One string of T, the first time it is asked for in this place; null when there is none or it has one already.
        GameText Take(int n, string saidBy = null)
        {
            if (!Has(n) || Strings.ContainsKey(n)) return null;
            var text = new GameText { Source = GameTranslation.Strings, English = t[n], SaidBy = saidBy };
            text.Numbers.Add(n);
            return Strings[n] = text;
        }

        // ---- conversations

        void AddConversations(LevelsFile levels)
        {
            var rules = G.Dialogue.Rules.Script;
            var walks = new SortedDictionary<int, ScriptWalk>();
            for (int id = 0; id <= 0x7f; id++)
            {
                var script = G.DialogueSource(G.Dialogue.ResBase + id + G.Dialogue.ScriptBase);
                if (script == null) continue;
                try { walks[id] = new ScriptWalk(script, rules, text => AlsoSaid(id, text)); }
                catch (InvalidDataException) { }        // a picture among the scripts
            }
            var levelOf = new Dictionary<int, int>();
            for (int n = levels.Count - 1; n >= 0; n--)
                foreach (var spawn in levels.ReadLevel(n, Profile.Levels)?.NpcSpawns ?? Array.Empty<Spawn>()) levelOf[spawn.Type] = n;

            var open = new SortedSet<int>(walks.Keys.Where(id => walks[id].Lines.Count > 0));
            while (open.Count > 0)
            {
                // the conversations that share a text are one scene
                var ids = new SortedSet<int> { open.Min };
                while (open.Where(id => !ids.Contains(id) && ids.Any(i => walks[i].Lines.Keys.Intersect(walks[id].Lines.Keys).Any())).ToList() is var more && more.Count > 0) ids.UnionWith(more);
                open.ExceptWith(ids);
                var figures = ids.Select(id => FigureOf(id)).Distinct().ToList();
                var scene = new Scene { Figure = string.Join(" / ", figures), Whole = true };
                foreach (int id in ids) if (levelOf.TryGetValue(TypeOf(id), out int level)) scene.Level = Math.Min(scene.Level, level);
                scene.Title = $"Gespräch {string.Join(", ", ids)}: {scene.Figure}{LevelName(scene.Level)}";
                foreach (int id in ids)
                {
                    var layout = !menzo && id == ProphetDialogueLayout.Narrow ? ProphetDialogueLayout.NarrowLayout : G.DialogueLayout;
                    foreach (var line in walks[id].Lines.Values.Where(l => Has(l.Text)))
                    {
                        bool first = !Strings.TryGetValue(line.Text, out var text);
                        if (first)
                        {
                            text = Take(line.Text, line.Says switch
                            {
                                Says.Figure => FigureOf(id), Says.Answer => "die Gruppe (Antwort zur Auswahl)", Says.Remark => "jemand aus der Gruppe",
                                _ => line.Speaker < PartySay.FirstStranger ? "jemand aus der Gruppe" : $"{FigureOf(id)} oder eine andere Figur (Bild {line.Speaker})",
                            });
                            scene.Texts.Add(text);
                        }
                        text.Before = text.Before.Union(line.Before).OrderBy(n => n).ToArray();
                        text.After = text.After.Union(line.After).OrderBy(n => n).ToArray();
                        if (!first) continue;
                        if (line.Says == Says.Figure) text.Places.Add(Speech(layout));
                        else if (line.Says != Says.Answer) Bubble(text, line.Speaker);
                        else
                        {
                            text.Alternatives = true;
                            text.Places.Add(new Place("gesprochene Antwort", G.Art.Font(layout.Font), layout.SpokenWidth, (layout.AnswerRow + layout.AnswerShowRows - layout.SpokenRow) / layout.SpokenLineStep));
                        }
                    }
                    Menus.AddRange(walks[id].Menus.Values);
                }
                Conversations.Add(scene);
            }
            // what no script names lies beside the conversation it belongs to; the engine says some of it by number (farewells)
            for (int n = Conversations.Min(c => c.Texts[0].Number); n < inv.EffectNames; n++)
            {
                if (menzo && (n == FilmLines || n == FilmLines + 1)) continue;
                var text = Take(n, "unbekannt, kein Skript nennt diesen Text (oft der Abschied dieser Figur)");
                if (text == null) continue;
                Bubble(text, -1);
                var beside = Conversations.OrderBy(c => c.Texts.Where(x => x.Number < n).Select(x => x.Number).DefaultIfEmpty(-1).Max()).Last();
                var rest = Beside.TryGetValue(beside, out var r) ? r : Beside[beside] = new Scene { Title = $"Neben {beside.Title.Split(':')[0]}, von keinem Skript genannt", Figure = beside.Figure, Level = beside.Level };
                rest.Texts.Add(text);
            }
        }

        /// <summary>Two lines of a film that lie among those of the conversations (MenzoFilms.Caption).</summary>
        const int FilmLines = 0x1c4;
        /// <summary>The texts beside a conversation that no script names.</summary>
        public readonly Dictionary<Scene, Scene> Beside = new Dictionary<Scene, Scene>();

        // The text the game's rules say in place of the script's while a member is held (MenzoConversations.LineSaid).
        IEnumerable<int> AlsoSaid(int id, int text) => menzo && id == MenzoConversations.Healed && text == 0x16 ? new[] { text + 1 } : Array.Empty<int>();

        // The figure type a conversation belongs to: MenzoConversations.With, ProphetConversations.With.
        int TypeOf(int id) => menzo && id == 1 ? 0x20 : menzo && id == 8 ? 0x21 : id + 0x31;

        string FigureOf(int id)
        {
            if (menzo && id == MenzoConversations.OfPicture) return "ein Bild an der Wand";
            if (menzo && (id == MenzoConversations.OfItem || id == MenzoConversations.OfUsedItem)) return "ein Gegenstand";
            return NameOf(TypeOf(id));
        }

        string NameOf(int type) => type < G.MonsterTypes.Length && !string.IsNullOrWhiteSpace(G.MonsterTypes[type].Name) ? G.MonsterTypes[type].Name : $"Figur {type}";

        string LevelName(int level) => level == int.MaxValue ? "" : $" (Ebene {level}{(Has(G.Automap.Layout.TitleText + level) ? ", " + t[G.Automap.Layout.TitleText + level] : "")})";

        Place Speech(DialogueLayout l) => new Place("Sprechfeld", G.Art.Font(l.Font), l.SpeechTextWidth, (l.SpeechShowRows - (l.SpeechTextRow - l.SpeechShowRow)) / l.SpeechLineStep);

        // The stone bubble (PartySay.Say): it grows with its lines, the screen is its end.
        void Bubble(GameText text, int speaker)
        {
            var own = speaker < PartySay.FirstStranger ? null : G.Story.SpeakerPicture(speaker);
            var sheet = own == null ? null : G.Art.Sheet(own.Value.File, own.Value.Entry);
            int picture = sheet == null ? PartySay.PortraitRows : sheet.Count * sheet.Height;
            text.Alternatives = true;
            text.Places.Add(new Place("Sprechblase", G.Art.Font(G.DialogueLayout.Font), PartySay.TextWidth,
                                      (inv.ScreenRows - PartySay.FrameRow - picture - 0xe) / PartySay.LineStep - 1));
        }

        // ---- remarks, documents, films

        void AddOthers()
        {
            Scene Add(string title) { var s = new Scene { Title = title }; Others.Add(s); return s; }
            void Say(Scene s, int n, string who, int speaker = -1) { if (Take(n, who) is GameText x) { Bubble(x, speaker); s.Texts.Add(x); } }
            void Film(Scene s, int n, string who, int row, int step, int font, int width = TextWrap.ScreenWidth)
            {
                if (!(Take(n, who) is GameText x)) return;
                x.Places.Add(new Place("Filmtext", G.Art.Font(font), width, (inv.ScreenRows - row) / step));
                s.Texts.Add(x);
            }
            void Written(Scene s, int n, string what, int font, int width, int rows, int row, int step)
            {
                if (n < t.Count && Strings.TryGetValue(n, out var x)) { if (!s.Texts.Contains(x)) return; }
                else if ((x = Take(n, what)) == null) return;
                else s.Texts.Add(x);
                x.Places.Add(new Place("Schriftstück", G.Art.Font(font), width, Math.Max(2, (rows - row - DocumentPage.WritingBorder) / step)));
            }
            int Rows(int group, int entry) => G.Art.Sheet(group, entry) is SpriteSheet p ? p.Count * p.Height : 0;

            int play = inv.EffectNames, remarks = play + 0x80;
            const string party = "jemand aus der Gruppe";
            if (menzo)
            {
                const int talks = 1056, guard = 0x12;       // MenzoEvents.TalkLines, the guard's picture in TalkOrFight
                var film = Add("Filme");
                for (int k = 0; k < 2; k++) Film(film, FilmLines + k, "Stimme im Film", 0x140, 0xc, 9);
                for (int n = G.Art.FilmTextBase; n < G.Art.CreationTextBase; n++) Film(film, n, "Stimme im Film", 0x140, 0xc, 9);
                var creation = Add("Charaktererschaffung");
                for (int n = G.Art.CreationTextBase; n < inv.CaptionStrings; n++) Film(creation, n, "Stimme bei der Erschaffung der Figuren", 0x145, 0xc, 0);
                var remark = Add("Bemerkungen der Gruppe");
                for (int n = remarks; n < G.Art.FilmTextBase; n++) Say(remark, n, party);
                var talk = Add("Begegnungen: reden oder kämpfen (je Figur Drohung, Anrede der Gruppe, Erwiderung)");
                for (int k = 0; k < MenzoEvents.Encounters.Length; k++)
                {
                    var e = MenzoEvents.Encounters[k];
                    string figure = NameOf(MenzoEvents.FirstEncounter + k);
                    Say(talk, talks + e.FightLine, $"{figure} (es kommt zum Kampf)", e.Speaker);
                    Say(talk, talks + e.PartyLine, $"{party}, zu: {figure}");
                    Say(talk, talks + e.Answer, $"{figure} (Erwiderung)", e.Speaker);
                }
                for (int n = talks; n < G.Art.CreditsTextBase; n++) Say(talk, n, $"{NameOf(MenzoEvents.Guard)} oder {party}", guard);
                var papers = Add("Schriftstücke");
                foreach (var d in MenzoItemUse.Documents.Values)
                    foreach (int font in d.OldWriting ? new[] { d.Font, MenzoItemUse.PlainFont } : new[] { d.Font })
                        Written(papers, inv.CaptionStrings + d.Caption - 1, "Schriftstück", font, MenzoItemUse.WritingWidth, Rows(inv.DocumentGroup, inv.DocumentEntry + d.Picture), d.Row, inv.CaptionStep);
                foreach (int font in new[] { G.Clicks.CaptionFont, G.Clicks.CaptionReadFont })
                    Written(papers, G.Clicks.PictureCaption, "Schrift an einer Wand", font, PicturePage.CaptionWidth, Rows(PicturePage.Group, G.Clicks.CaptionedPicture), PicturePage.CaptionRow, PicturePage.CaptionStep);
            }
            else
            {
                const int end = 0xd7, endLines = 6;     // ProphetFilmsEnd.TextBase
                var walls = Add("Gesichter in den Wänden (Rätsel und Sprüche)");
                const int faces = 0x3a, wallFace = 0x61;
                for (int k = 0; k < faces; k++) if (ProphetStory.WallLine(k) < remarks + 0x3f) Say(walls, ProphetStory.WallLine(k), "ein Gesicht in der Wand", wallFace);
                var remark = Add("Bemerkungen der Gruppe");
                var film = Add("Filme");
                for (int k = 0; k < endLines; k++) Film(film, play + end + k, "Schrift auf schwarzem Grund", 0xc3, 0xc, 0);
                for (int n = remarks; n <= ProphetItemUse.TextBase; n++) Say(remark, n, party);
                for (int n = G.Art.FilmTextBase; n < t.Count; n++) Film(film, n, "Stimme im Film", 0x140, 0xc, 0);
                for (int sheet = 0; sheet < 2; sheet++)
                {
                    var tablet = Add($"Tafel {sheet + 1} (kurze Zeilen an festen Plätzen, zusammen ein Text)");
                    for (int side = 0; side < 2; side++)
                        foreach (int n in ProphetItemUse.SheetTexts[sheet * 2 + side])
                        {
                            string where = $"Tafel {sheet + 1}, {(side == 0 ? "linke" : "rechte")} Spalte, Zeile {Array.IndexOf(ProphetItemUse.SheetTexts[sheet * 2 + side], n) + 1}";
                            if (Take(ProphetItemUse.TextBase + n, where) is GameText line) tablet.Texts.Add(line);
                            if (!Strings.TryGetValue(ProphetItemUse.TextBase + n, out var x)) continue;
                            int left = side == 0 ? ProphetItemUse.SheetLeft : ProphetItemUse.SheetRight, right = side == 0 ? ProphetItemUse.SheetRight : ScreenLayers.Width;
                            x.Places.Add(new Place("Tafelzeile", G.Art.Font(ProphetItemUse.SheetFont), right - left - 4, 1));
                        }
                }
                var papers = Add("Schriftstücke");
                foreach (var d in ProphetItemUse.Documents.Values.OrderBy(d => d.Text))
                    Written(papers, ProphetItemUse.TextBase + d.Text, "Schriftstück", d.Font, DocumentPage.WritingWidth, Rows(PicturePage.Group, d.Picture), d.Row, DocumentPage.ClosestStep);
            }
            for (int n = G.Art.CreditsTextBase; n < (menzo ? t.Count : G.Art.FilmTextBase); n++) if (Has(n)) Stay.Add(n);
            if (menzo) return;
            // the tablets' lines that stand in neither column
            for (int n = 1; n < ProphetItemUse.Documents.Values.Min(d => d.Text); n++)
                if (Has(ProphetItemUse.TextBase + n) && !Strings.ContainsKey(ProphetItemUse.TextBase + n)) Stay.Add(ProphetItemUse.TextBase + n);
        }

        // ---- names

        void AddNames()
        {
            var sheet = G.Art.Font(inv.SheetFont);
            int column = inv.MemberWidth;
            int Digits(string s) => Place.Measure(sheet, s);
            int title = G.Automap.Layout.TitleText, legend = G.Automap.Layout.LegendText, spells = G.Spells.NameBase;
            // The screens' words by the first number of each row of them, the points they have, and whether they stand on a card.
            var rows = new SortedDictionary<int, (string What, int Width, bool Card)>
            {
                [0] = ("Karte der Charaktererschaffung", 0x30, true),
                [inv.RaceNames] = ("Volk auf dem Bogen", column - Digits(" " + t[inv.SexNames + 1]), false),
                [inv.ClassNames] = ("Klasse vor der Erfahrung", inv.XpNameCol, false),
                [inv.SexNames] = ("Geschlecht auf dem Bogen", column / 2, false),
                [inv.AlignmentNames] = ("Gesinnung auf dem Bogen", column, false),
                [inv.AlignmentNames + 6] = ("Zeile der Charaktererschaffung", TextWrap.ScreenWidth, false),
                [inv.AbilityLabels] = ("Wert vor den Zahlen", inv.CurrentCol - inv.AbilityCol - Digits("18"), false),
                [inv.AbilityLabels + 6] = ("Wert vor den Zahlen", 0x30 - Digits("00/0"), false),
                [inv.SheetTitle1] = ("Überschrift auf dem Bogen", column, false),
                [inv.LevelString] = ("vor den Stufen", column - Digits("  9/9/9"), false),
                [inv.WeightString] = ("Leiste des Gegenstands", BarWord, false),
                [spells] = default,
                [legend] = ("Kartenlegende", 0x138 - 0xff, false),
                [inv.EffectNames] = ("Wirkung", column - inv.LineTextCol, false),
                [inv.MaxString] = ("vor der Traglast", inv.LoadValueCol - inv.LineIconCol - Digits("999"), false),
                [inv.BandNames] = ("Traglast", inv.BandSpan, false),
                [title] = ("Kartentitel", AutomapScreen.Window.W - 8, false),
                [inv.AilmentNames] = ("Leiden", column - inv.LineTextCol, false),
            };
            List<GameText> words = Section(Words), spellNames = Section(Spells), titles = Section(Titles), items = Section(Items), figures = Section(Figures);
            foreach (int n in Enumerable.Range(0, t.Count).Where(n => Has(n) && !Strings.ContainsKey(n) && !Stay.Contains(n)))
            {
                var (first, row) = rows.Last(r => r.Key <= n);
                if (first == spells) continue;
                Name(first == title ? titles : words, GameTranslation.Strings, n, t[n], new Place(row.What, sheet, row.Width, row.Card ? 0 : 1));
            }

            var message = G.Art.Layout.Message;
            var line = G.Art.Font(message.Font);
            string aName = new string('M', 8);                      // as wide as a name can be typed
            var cast = new Place("Meldung", line, message.Box.W - Place.Measure(line, string.Format(G.Phrase(G.Spells.Casts), aName)), 1);
            var narrow = new[]
            {
                new Place("Zauberbuch", G.Art.Font(G.Spells.Book.Font), SpellBookScreen.NameWidth, 1, Cuts: true),
                G.Spells.Panel.NameWidth > 0 ? new Place("Zauberleiste", G.Art.Font(G.Spells.Panel.Font), G.Spells.Panel.NameWidth, 1, Cuts: true) : null,
            }.Where(p => p != null).OrderBy(p => p.Width).First();
            for (int n = spells; n < legend; n++)
            {
                if (!Has(n)) continue;
                Name(spellNames, GameTranslation.Strings, n, t[n], cast);
                Name(ShortSpells, GameTranslation.Short, n, t[n], narrow);
            }

            for (int i = 0; i < G.ItemTypes.Count; i++)
            {
                var it = G.ItemTypes[i];
                if (string.IsNullOrWhiteSpace(it.Name)) continue;
                var bar = G.Art.Font(inv.BarFont);
                Name(items, GameTranslation.Items, i, it.Name, new Place("Meldung", line, message.Box.W - Place.Measure(line, G.Phrase(G.Clicks.PickUpMessage)), 1),
                     new Place("Leiste des Gegenstands", bar, inv.BarEnd - 2 * inv.BarEndPieces * inv.BarStep - Place.Measure(bar, BehindName(it)), 1));
            }
            for (int i = 0; i < G.MonsterTypes.Length; i++)
                if (!string.IsNullOrWhiteSpace(G.MonsterTypes[i].Name))
                    Name(figures, GameTranslation.Figures, i, G.MonsterTypes[i].Name,
                         new Place("Meldung", line, message.Box.W - Place.Measure(line, string.Format(G.Phrase(G.Combat.Texts.FigureMisses), "")), 1));
        }

        const int BarWord = 0x40;

        List<GameText> Section(string name)
        {
            var list = new List<GameText>();
            Names.Add((name, list));
            return list;
        }

        // The same word is one text of its section, in all the places it stands in.
        GameText Name(List<GameText> section, string source, int number, string english, params Place[] places)
        {
            var text = section.Find(x => x.English == english);
            if (text == null) section.Add(text = new GameText { Source = source, English = english });
            text.Numbers.Add(number);
            foreach (var p in places) if (!text.Places.Contains(p)) text.Places.Add(p);
            if (source == GameTranslation.Strings) Strings[number] = text;
            return text;
        }

        // What the bar says behind an item's name (InventoryScreen.Describe).
        string BehindName(ItemType it)
        {
            string s = it.Enchantment != 0 ? $" +{it.Enchantment}; " : "; ";
            if (it.Kind == ItemClass.Blunt || it.Kind == ItemClass.Edged || it.Kind == ItemClass.Thrown)
                s += $"{t[inv.DamageString]} {it.DamageDice + it.DamageAdd}-{it.DamageAdd + it.DamageDice * it.DamageSides}/{it.LargeDice + it.LargeAdd}-{it.LargeAdd + it.LargeDice * it.LargeSides}; ";
            if (it.Kind == ItemClass.Shield || it.Kind == ItemClass.Helm || it.Kind == ItemClass.Armour) s += $"{t[inv.AcString]} {-it.AcBonus}; ";
            s += t[inv.WeightString] + it.Weight / 2 + ((it.Weight & 1) != 0 ? ".5" : "");
            return it.Kind == ItemClass.Container ? s + $"; {t[inv.MaxWeightString]} 999" : s;
        }

        /// <summary>The companions' names, those of the save's built-in characters. The engine knows them by these; no text of the game's file touches them.</summary>
        public IEnumerable<string> Companions()
        {
            string save = DataPaths.SaveFiles(PathOf("INIT"), DataPaths.Folders(Profile.Key, null)).FirstOrDefault();
            var builtIn = save == null ? Array.Empty<Character>() : SaveGame.Open(save, Profile.Saves).BuiltIn;
            return builtIn.Select(c => c?.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().Select(n => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(n.ToLowerInvariant()));
        }

        /// <summary>The forms a text shows in: with several in the party and with one, where the game tells them apart.</summary>
        public IEnumerable<string> Forms(GameText text, string s) =>
            text.Alternatives ? new[] { PartySay.ExpandAlternatives(several, s), PartySay.ExpandAlternatives(one, s) }.Distinct() : new[] { s };

        // ---- the answers that stand together

        /// <summary>The rows the answers of a menu take, each in its longest form behind a name as wide as one can be; <paramref name="of"/> gives a text by number.</summary>
        public int RowsOf(int[][] menu, Func<int, string> of)
        {
            var l = G.DialogueLayout;
            return menu.Sum(answer => LinesOf(answer, of)) * l.AnswerLineStep + (menu.Length - 1) * l.AnswerGap;
        }

        public int LinesOf(int[] answer, Func<int, string> of)
        {
            var l = Strings[answer[0]] is var first && Conversations.Find(c => c.Texts.Contains(first))?.Title.StartsWith($"Gespräch {ProphetDialogueLayout.Narrow}:") == true && !menzo
                ? ProphetDialogueLayout.NarrowLayout : G.DialogueLayout;
            var place = new Place("Antwort", G.Art.Font(l.Font), l.AnswerTextWidth, 2);
            string name = new string('M', 8) + l.NameSeparator;
            return answer.Where(Strings.ContainsKey).SelectMany(n => Forms(Strings[n], of(n))).Select(s => place.Taken(name + s)).DefaultIfEmpty(0).Max();
        }

        public int AnswerRows => G.DialogueLayout.AnswerShowRows;
    }
}
