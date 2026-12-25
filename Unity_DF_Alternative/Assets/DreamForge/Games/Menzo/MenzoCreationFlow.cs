// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's character creation on the screen: films that answer the mouse. A film plays to a page, its last pictures
// repeat until something is chosen, and the next film turns to the next page (docs/formats/cutscenes.md for the files).
// Below the picture stands the panel with what the figure has so far. The rules are CreationRules' and MenzoCreation's.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;
using static DreamForge.Games.MenzoCreation;

namespace DreamForge.Games
{
    public sealed class MenzoCreationFlow
    {
        /// <summary>The creation's films in the game's list (<see cref="WorldRules.FilmNames"/>) come after the story's: film n has the number FilmBase + n.</summary>
        public const int FilmBase = 0x20;

        /// <summary>The films there are, by their numbers in the creation.</summary>
        public const int FilmCount = 54;

        /// <summary>The path of creation film <paramref name="n"/> below a folder of the game; null for a number without one.</summary>
        [PortedFrom("menzo-code1", "0x00010ab4")]
        internal static string FilmFile(int n) => n <= 41 || n >= 50 && n < FilmCount ? "CGEN/CGEN" + n.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ".DFA" : null;

        const int Rate = 6;
        /// <summary>The panel's first row, and the rows of the whole screen.</summary>
        const int PanelRow = 0x140, Rows = ScreenLayers.Height, Cols = ScreenLayers.Width;
        /// <summary>The creation's pictures: the dice, and the empty panel.</summary>
        const int PictureGroup = 7, Dice = 0, PanelPicture = 1;
        /// <summary>The first film, the only one that brings colours (<see cref="Take"/>): all pages and pictures show in them.</summary>
        const int FirstFilm = 50;
        internal static readonly ScreenPictures Pictures = new ScreenPictures { Group = PictureGroup, Count = int.MaxValue, Film = FilmFile(FirstFilm) };
        const int SmallFont = 0, LargeFont = 10;
        const int ClickSound = 0x16b, VoiceBase = 0xe2, Music = 0x24;
        const int PortraitRows = 0x50, PortraitCols = 0x30;

        // The game's words, in its table of strings.
        const int RaceNames = 0xf, ClassNames = 0x18, SexNames = 0x1e, AlignmentNames = 0x20, Reroll = 0x28;

        /// <summary>The words that stand in the original's program only.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the labels only the program holds are in the engine's own words")]
        static readonly string[] LawNames = { "CHAOTIC", "NEUTRAL", "LAWFUL" }, GoodNames = { "GOOD", "NEUTRAL" },
                                 AbilityNames = { "STRENGTH", "DEXTERITY", "CONSTITUTION", "INTELLIGENCE", "WISDOM", "CHARISMA" };
        const string More = "MORE", Select = "SELECT", HitPoints = "HIT POINTS", Keep = "KEEP", Delete = "DELETE";

        /// <summary>The colours of the panel's letters, and those of a word the pointer is not on.</summary>
        static readonly byte[] PanelLetters = Map(0x17, 1), Dim = Map(1, 0x59);

        static byte[] Map(int from, byte to)
        {
            var map = new byte[256];
            for (int k = 0; k < map.Length; k++) map[k] = (byte)k;
            map[from] = to;
            return map;
        }

        readonly GameState g;
        readonly CreationState s;
        readonly IReadOnlyCollection<string> takenNames;
        readonly IndexedCanvas page;

        // the picture on the screen: the film's, how many of its rows are shown, and what is drawn over it
        readonly Picture picture = ScreenLayers.BlockPicture(new short[Cols * Rows], Cols, Rows);
        int rows = Rows;
        Action overlay;
        int drawnRow = -1, drawnCol = -1;

        bool back, clicked;                     // Esc; a choice was made, so the film ends at its last picture
        int buttonsBefore;

        /// <summary>A voice that waits for its picture; <see cref="At"/> -1 none.</summary>
        struct Line { public int Number, At; }
        readonly Line[] lines = new Line[3];
        bool captions;                          // the place of the captions is kept free below the picture
        string caption = "";

        bool select;                            // the panel shows the word that ends the choice
        Picture portrait;

        MenzoCreationFlow(GameState g, IReadOnlyCollection<string> takenNames)
        {
            this.g = g;
            this.takenNames = takenNames;
            s = new CreationState(Tables, g.SaveLayout);
            page = g.Screen.FullOpen ? g.Screen.Full : g.Screen.OpenFull();
            g.Screen.FullOverPlay = false;
            ClearLines();
        }

        /// <summary>
        /// The creation of two figures. <paramref name="party"/> gets both, with what they start with, or stays null when it was left:
        /// Esc goes one page back, and from the first page to the title. <paramref name="takenNames"/> are the names of the
        /// game's own people, which no figure can have.
        /// </summary>
        [PortedFrom("menzo-code1", "0x00010c24, 0x00011044, 0x00011198")]
        [NotOriginal(NotOriginalKind.Addition, "the creation runs in the game's program; the two figures go to the caller instead of the file CHARS")]
        [NotOriginal(NotOriginalKind.Addition, "Esc on the first page leads to the title (Thomas, 23 December 2026), also for the second figure; the original did nothing there")]
        public static IEnumerable<Request> Run(GameState g, IReadOnlyCollection<string> takenNames, Func<int, int> itemKind, Out<Character[]> party)
        {
            party.Value = null;
            MenzoTitle.MusicAnew(g);
            var flow = new MenzoCreationFlow(g, takenNames);
            CreationRules.Init(flow.s);
            g.Input.EscapePressed = false;
            flow.buttonsBefore = Mouse.PollButtons(g);
            var made = new Out<bool>();
            yield return Request.Call(flow.Main(made));
            SoundQueue.Stop(g);
            MusicPlayer.FadeOut(g, g.Music.FadeTime);
            yield return Request.Call(MusicPlayer.WaitFade(g));
            WorldClicks.Flush(g);
            g.MenuRequest = 0;
            if (made.Value)
            {
                var records = CreationRules.Finish(flow.s, itemKind);
                party.Value = new[] { records[0], records[1] };
            }
            g.PaletteFadesOut++;
            yield return Request.Frame(TitleScreen.FadeTicks);
            g.Screen.Full.Fill(IndexedCanvas.Clear);
            g.Screen.Version++;
            g.FilmPalette = null;
            g.FilmPaletteVersion++;
        }

        // ==== the order of the pages ====

        [PortedFrom("menzo-code1", "0x00010c24")]
        IEnumerable<Request> Main(Out<bool> made)
        {
            MusicPlayer.PlayFade(g, Music, 0, g.Music.FadeTime);
            yield return Request.Call(Introduction());
            for (int member = 0; member < 2; member++)
            {
                CreationRules.StartMember(s, member);
                var steps = new Func<IEnumerable<Request>>[] { Sex, Race, Class, Alignment, Portrait, Review, Name, KeepOrDelete };
                for (int step = 0; step < steps.Length;)
                {
                    back = false;
                    yield return Request.Call(steps[step]());
                    if (!back) step++;
                    else if (step == 0) yield break;
                    else if (step == steps.Length - 1) step = 0;        // deleted
                    else step--;
                }
                CreationRules.Keep(s);
            }
            Say(0, 0x13, 0x12);
            Say(1, 0x2f, 0x45);
            yield return Request.Call(Film(41));
            made.Value = true;
        }

        [PortedFrom("menzo-code1", "0x00010c24")]
        [NotOriginal(NotOriginalKind.Addition, "one Esc skips all nine films (Thomas, 23 December 2026); the original's skipped the film that played")]
        IEnumerable<Request> Introduction()
        {
            Say(0, 0, 0);
            Say(1, 1, 0x46);
            int[] films = { FirstFilm, 51, 53, 53, 51, 53, 53, 53, 52 };
            for (int k = 0; k < films.Length; k++)
            {
                if (k == 5) SayNext(2, 0x14);
                yield return Request.Call(Film(films[k]));
                if (!back) continue;
                Hush();
                captions = false;
                yield break;
            }
        }

        int MemberLine(int number) => s.Slot * 8 + number;

        // ==== the pages ====

        [PortedFrom("menzo-code1", "0x000112b0, 0x000112f0, 0x00011330")]
        IEnumerable<Request> Sex()
        {
            yield return Request.Call(Film(0));
            Say(0, MemberLine(3), 0);
            yield return Request.Call(Film(1, Rows, true, () =>
            {
                if (clicked) return;
                bool man = g.Input.PointerCol < Cols / 2;
                Centred(200, man ? 0x1e : 0x5a, 200, Word(SexNames + (man ? 0 : 1)), true);
            }, (row, col, buttons) =>
            {
                Click();
                s.Current.Sex = Math.Min(1, col / (Cols / 2));
                return true;
            }));
        }

        [PortedFrom("menzo-code1", "0x000113e4, 0x0001143c, 0x0001149c")]
        IEnumerable<Request> Race()
        {
            Say(0, MemberLine(4), 0x3c);
            yield return Request.Call(Film(2));
            Hush();
            yield return Request.Call(Film(3, PanelRow, true, () =>
            {
                Panel(1);
                int race = AreaAt(Races, g.Input.PointerRow, g.Input.PointerCol);
                if (race >= 0 && !clicked) Label(Races[race], Word(RaceNames + race));
            }, (row, col, buttons) =>
            {
                int race = AreaAt(Races, row, col);
                if (race < 0) return false;
                Click();
                s.Current.Race = race;
                return true;
            }, true));
        }

        [PortedFrom("menzo-code1", "0x00011aac, 0x00011af8, 0x00011b84, 0x00011bf8")]
        IEnumerable<Request> Class()
        {
            CreationRules.ClearClasses(s);
            Say(0, MemberLine(5), 0x56);
            yield return Request.Call(Film(4));
            back = false;
            Hush();
            captions = false;
            select = true;
            var allowed = new bool[6];
            bool done = false;
            for (int slot = 0; slot < 3 && !done && !back && CreationRules.AllowedClasses(s, allowed, slot); slot++)
            {
                int place = slot;
                int At(int row, int col) { int c = AreaAt(Classes, row, col); return c >= 0 && allowed[c] ? c : -1; }
                yield return Request.Call(Film(5, Rows, true, () =>
                {
                    Panel(place == 0 ? 2 : 3);
                    int c = At(g.Input.PointerRow, g.Input.PointerCol);
                    if (c >= 0 && !clicked) Label(Classes[c], Word(ClassNames + c));
                }, (row, col, buttons) =>
                {
                    int c = At(row, col);
                    bool enough = place > 0 && ((buttons & Mouse.ButtonRight) != 0 || row > PanelRow);
                    if (c < 0 && !enough) return false;
                    Click();
                    if (c >= 0) s.Current.SetClass(place, c);
                    done |= enough;
                    return true;
                }, true));
            }
            select = false;
            if (!back) CreationRules.OrderClasses(s);
        }

        Rings rings;                            // the alignment's two rings
        bool skippedRings;                      // the film before them was skipped once: they start one turn on

        [PortedFrom("menzo-code1", "0x00011e00, 0x00011fa0, 0x00012260")]
        [NotOriginal(NotOriginalKind.Addition, "Esc leaves the standing page at once; the original noticed it only in the next turn of a ring")]
        IEnumerable<Request> Alignment()
        {
            var allowed = new bool[6];
            CreationRules.AllowedAlignments(s, allowed);
            Say(0, MemberLine(6), 0x15);
            yield return Request.Call(Film(6));
            if (back) skippedRings = true;                              // Esc only skips this film
            back = false;
            Hush();
            captions = false;
            select = true;
            rings = new Rings(0, 0);
            if (skippedRings) yield return Request.Call(Turn(new Rings(1, 0), true));
            while (!allowed[rings.Alignment] && !back) yield return Request.Call(Turn(rings.Turned(true), true));
            for (bool chosen = false; !chosen && !back;)
            {
                int ring = 0;
                yield return Request.Call(Page(RingLabels, (row, col, buttons) =>
                {
                    Click();
                    ring = row < RingRow ? 1 : row < WordRow ? 2 : 0;
                    return true;
                }));
                if (back) break;
                chosen = ring == 0;
                if (!chosen)
                    foreach (var at in Turns(rings, ring == 1, allowed))
                    {
                        yield return Request.Call(Turn(at, ring == 1, (row, col, buttons) =>
                        {
                            if (row < WordRow || !allowed[rings.Alignment]) return false;
                            Click();
                            return chosen = true;
                        }));
                        if (back) break;
                    }
            }
            if (!back) s.Current.Alignment = rings.Alignment;
            select = false;
        }

        /// <summary>Where the second ring's rows begin, and those of the words at the bottom.</summary>
        const int RingRow = 0xbe, WordRow = 0x13c, SelectRow = 0x17c;

        [PortedFrom("menzo-code1", "0x00011e74")]
        IEnumerable<Request> Turn(Rings to, bool law, ClickRule click = null)
        {
            int film = TurnFilm(rings, law);
            rings = to;
            yield return Request.Call(Film(film, Rows, false, () => Panel(3), click));
        }

        [PortedFrom("menzo-code1", "0x00012144")]
        void RingLabels()
        {
            int row = g.Input.PointerRow;
            Panel(3);
            Centred(0x5f, 0, Cols, g.Phrase(LawNames[rings.Law]), row < RingRow);
            Centred(0xe1, 0, Cols, g.Phrase(GoodNames[rings.Good]), row >= RingRow && row < WordRow);
        }

        [PortedFrom("menzo-code1", "0x00012350, 0x00012408, 0x00012468, 0x00012524, 0x000125c4, 0x00012680, 0x000126d0, 0x000127a8")]
        [NotOriginal(NotOriginalKind.Addition, "a face is taken with the click; the original took it with the film's next picture, a sixth of a second later")]
        IEnumerable<Request> Portrait()
        {
            Say(0, MemberLine(7), 0);
            yield return Request.Call(Film(19));
            Hush();
            int sex = s.Current.Sex, first = 20 + 7 * sex;
            var areas = Faces[sex];
            yield return Request.Call(Film(first));
            bool chosen = false;
            for (int shown = 0; ;)
            {
                int now = shown;
                bool next = false;
                yield return Request.Call(Film(first + 1 + 2 * now, PanelRow, true, () =>
                {
                    Panel(4);
                    if (clicked) return;
                    Centred(5, 0, Cols, g.Phrase(More), true);
                    int at = AreaAt(areas, g.Input.PointerRow, g.Input.PointerCol);
                    if (at >= 0) Frame(areas[at].Row, areas[at].Col, PortraitRows, PortraitCols, 1);
                }, (row, col, buttons) =>
                {
                    if (row < 0x1c) return next = true;
                    int at = AreaAt(areas, row, col);
                    if (at < 0) return false;
                    Click();
                    s.Current.Face = FaceNumbers[sex][now][at];
                    portrait = Cut(areas[at].Row, areas[at].Col);
                    return chosen = true;
                }));
                if (chosen || back) yield break;
                if (!next) continue;
                shown = (now + 1) % 3;
                yield return Request.Call(Film(first + 2 + 2 * now));
                if (shown == 0) yield return Request.Call(Film(first));
            }
        }

        [PortedFrom("menzo-code1", "0x0001346c, 0x000135f4")]
        [OriginalBug("DF-E460", "found in the fork's reading: the voice of this page was cut in the moment it began, so it was never heard",
                     "session, 23 December 2026: it speaks to its end", "0x000135f4")]
        [OriginalBug("DF-E463", "found in the fork's second reading: Esc in the film before this page or the name's was still counted when the page was done, and led back over it",
                     "session, 23 December 2026: Esc only ends the film", "0x00010c24, 0x00013948")]
        [NotOriginal(NotOriginalKind.Addition, "the first click on the page counts; the original only woke up from it")]
        IEnumerable<Request> Review()
        {
            yield return Request.Call(Film(34));
            yield return Request.Call(Film(35));
            Say(0, MemberLine(8), 0);
            captions = false;
            yield return Request.Call(Film(36));
            CreationRules.BeginReview(s, g.Clock.Ticks);
            select = true;
            yield return Request.Call(Page(Scores, (row, col, buttons) =>
            {
                int line = AreaAt(Abilities, row, col);
                if (line < 0 && row >= Abilities[0].Row)
                {
                    if (row < WordRow) return false;
                    Click();
                    return true;
                }
                Click();
                bool shift = Keyboard.ShiftState(g, 3) != 0;
                if (line >= 0) AdjustStat(s, line, buttons, shift);
                else if (col < Cols / 2) AdjustStat(s, CreationRules.StatLineHitPoints, buttons, shift);
                else CreationRules.RollCharacter(s);
                return false;
            }));
            select = false;
            caption = "";
            captions = true;
        }

        [PortedFrom("menzo-code1", "0x00012f44, 0x000130e8, 0x00013328")]
        void Scores()
        {
            var m = s.Current;
            Panel(5);
            for (int k = 0; k < Abilities.Length; k++)
            {
                var a = Abilities[k];
                int score = m.Ability(k, CreationRules.Rolled), percent = m.Ability(CreationRules.AbilityStrengthPercent, CreationRules.Rolled);
                Large(a.Row + 0xd, a.LastCol + 4, score + (k == 0 && percent != 0 ? "/" + (percent % 100).ToString("00") : ""));
                Large(a.Row + 0xd, 10, g.Phrase(AbilityNames[k]));
                int[] dice = DiceFor(score);
                for (int d = 0; d < dice.Length; d++) Sprite(Dice, dice[d], a.Row + 3, a.Col + 2 + 0x20 * d);
            }
            Large(5, 10, g.Phrase(HitPoints));
            Large(5, 0x78, m.MaxHitPoints.ToString());
            Centred(5, Cols / 2, Cols / 2, Word(Reroll), g.Input.PointerRow < 0x14 && g.Input.PointerCol > Cols / 2);
        }

        /// <summary>The three dice shown for a score; from 3 to 18 their eyes add up to it.</summary>
        [PortedFrom("menzo-code1", "0x00012f44")]
        public static int[] DiceFor(int score)
        {
            int rest = score - 2, last = 0;
            if (rest > 0) { rest--; last = 1; }
            var dice = new int[3];
            for (int d = 0; d < 2; d++)
            {
                dice[d] = Math.Min(Math.Max(rest, 0) + 1, 6);
                rest = rest < 6 ? 0 : rest - 5;
            }
            dice[2] = last + rest;
            return dice;
        }

        const int NameLength = 12;

        [PortedFrom("menzo-code1", "0x000136d0, 0x00013780, 0x000137b0, 0x00013948")]
        IEnumerable<Request> Name()
        {
            yield return Request.Call(Film(37));
            Say(0, MemberLine(9), 0);
            yield return Request.Call(Film(38));
            back = false;
            captions = false;
            s.Current.Name = "";
            var line = new TextLine();
            overlay = () =>
            {
                Panel(6);
                Centred(200, 0x20, 0x130, line.Text + "_", true);
            };
            Keyboard.Drain(g);
            TextEntry.Begin(g);
            for (bool done = false; !done;)
            {
                Draw();
                var code = new Out<int>();
                yield return Request.Call(TextEntry.WaitKey(code));
                switch (TextEntry.Step(line, code.Value, c => TextEntry.IsAlnum(c) || TextEntry.IsPunct(c) || c == ' ' || TextEntry.IsUmlaut(c), NameLength))
                {
                    case TextEntryResult.Escape:
                        done = back = true;
                        break;
                    case TextEntryResult.Enter:
                        done = line.Length > 0 && !Taken(line.Text);
                        break;
                }
            }
            TextEntry.End(g);
            g.Input.EscapePressed = false;
            s.Current.Name = back ? "" : line.Text;
        }

        bool Taken(string name)
        {
            foreach (string taken in takenNames)
                if (taken == name) return true;
            return false;
        }

        [PortedFrom("menzo-code1", "0x00013a0c, 0x00013a5c, 0x00013b48")]
        [OriginalBug("DF-E461", "found in the fork's reading: a click below the two words counted as the answer given the time before, so a slip could delete the figure",
                     "Thomas, 23 December 2026: it does nothing", "0x00013a0c")]
        [OriginalBug("DF-E462", "found in the fork's reading: Esc took the page's answers away and went on showing it, so nothing could leave it any more",
                     "session, 23 December 2026: Esc does nothing here", "0x00013b48")]
        IEnumerable<Request> KeepOrDelete()
        {
            yield return Request.Call(Film(39));
            back = false;
            Say(0, MemberLine(10), 0);
            captions = false;
            bool keep = true;
            do
            {
                back = false;
                yield return Request.Call(Film(40, PanelRow, true, () =>
                {
                    int row = g.Input.PointerRow;
                    Panel(7);
                    if (clicked) return;
                    Centred(0x47, 0, Cols, g.Phrase(Keep), row < KeepRows);
                    Centred(0xe5, 0, Cols, g.Phrase(Delete), row >= KeepRows && row < WordRow);
                }, (row, col, buttons) =>
                {
                    if (row >= WordRow) return false;
                    Click();
                    keep = row < KeepRows;
                    return true;
                }));
            } while (back);
            if (keep) yield break;
            CreationRules.Discard(s);
            back = true;
        }

        const int KeepRows = 0x9e;

        // ==== films, voices and the mouse ====

        delegate bool ClickRule(int row, int col, int buttons);

        /// <summary>
        /// Plays creation film <paramref name="number"/>, <paramref name="shown"/> rows of it, <paramref name="over"/> drawn on
        /// each picture. A film that repeats goes on until <paramref name="click"/> takes a click, and then to its last picture.
        /// With <paramref name="again"/> another click until then changes the choice. Esc ends it at once (<see cref="back"/>). A film without its file is one black picture.
        /// </summary>
        [PortedFrom("menzo-code1", "0x000107b4, 0x00010ab4, 0x00010bf0, 0x00010c08, 0x00014cbc")]
        [NotOriginal(NotOriginalKind.Addition, "the mouse and Esc are asked and the pointer's place is shown at every tick, not only with a new picture; the last picture stands as long as the others, where the original began to read the next film")]
        IEnumerable<Request> Film(int number, int shown = Rows, bool repeats = false, Action over = null, ClickRule click = null, bool again = false)
        {
            clicked = back = false;
            overlay = over;
            rows = shown;
            byte[] file = Read(number);
            using (var film = new Reel(file, number))
            {
                uint start = g.Clock.Ticks;
                for (int n = 0; ; n++)
                {
                    int at = film.Next();
                    if (film.File != null) Take(film.File);
                    else Lift();
                    Speak(at);
                    Draw();
                    do
                    {
                        Ticks.FrameMark(g);
                        yield return Request.Frame(1);
                        Poll(clicked && !again ? null : click);
                        if (back) yield break;
                    } while ((int)unchecked(g.Clock.Ticks - start) < MenzoFilms.Due(n + 1, Rate));
                    if (at == film.Frames - 1 && (clicked || !repeats)) yield break;
                }
            }
        }

        /// <summary>The picture stands with <paramref name="over"/> on it until <paramref name="click"/> ends it, or Esc.</summary>
        IEnumerable<Request> Page(Action over, ClickRule click)
        {
            clicked = back = false;
            overlay = over;
            Draw();
            while (!clicked && !back)
            {
                Ticks.FrameMark(g);
                yield return Request.Frame(1);
                Poll(click);
            }
        }

        /// <summary>One look at the mouse and at Esc; what lies under the pointer is drawn anew when it moved.</summary>
        void Poll(ClickRule click)
        {
            int buttons = Mouse.PollButtons(g), pressed = buttons & ~buttonsBefore;
            buttonsBefore = buttons;
            if (g.Input.EscapePressed)
            {
                g.Input.EscapePressed = false;
                if (Keyboard.Peek(g) == TextEntry.Escape) Keyboard.Take(g);
                back = true;
                return;
            }
            if (pressed != 0 && click != null && click(g.Input.PointerRow, g.Input.PointerCol, pressed)) clicked = true;
            if (pressed != 0 || g.Input.PointerRow != drawnRow || g.Input.PointerCol != drawnCol) Draw();
        }

        /// <summary>The pictures of one film, from the first again after the last.</summary>
        sealed class Reel : IDisposable
        {
            readonly byte[] bytes;
            readonly string name;
            int next;
            public DfaFile File { get; private set; }
            public int Frames { get; private set; } = 1;

            public Reel(byte[] bytes, int number)
            {
                this.bytes = bytes;
                name = FilmFile(number);
                Rewind();
            }

            void Rewind()
            {
                next = 0;
                File?.Dispose();
                File = null;
                if (bytes == null) return;
                try { File = DfaFile.Open(new MemoryStream(bytes, false), name); }
                catch (IOException) { return; }
                catch (InvalidDataException) { return; }
                Frames = Math.Max(1, File.Frames);
            }

            /// <summary>Reads the next picture and gives its number; one that is damaged leaves the picture before it.</summary>
            public int Next()
            {
                if (next == Frames && Frames > 1) Rewind();
                int at = next % Frames;
                if (next < Frames)
                {
                    next++;
                    try { File?.Next(); }
                    catch (IOException) { }
                    catch (InvalidDataException) { }
                }
                return at;
            }

            public void Dispose() => File?.Dispose();
        }

        byte[] Read(int number)
        {
            try
            {
                using (var stream = g.FilmSource?.Invoke(FilmBase + number))
                {
                    if (stream == null) return null;
                    var bytes = new MemoryStream();
                    stream.CopyTo(bytes);
                    return bytes.ToArray();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        int paletteVersion;

        // The film's picture as the screen's, and its colours when it brings some: only the first film does, all others show in them.
        void Take(DfaFile film)
        {
            for (int row = 0; row < Rows; row++)
                for (int col = 0; col < Cols; col++)
                    picture.Pixels[picture.Start + row * Cols + col] = row < film.Height && col < film.Width ? film.Pixels[row * film.Width + col] : (byte)0;
            if (film.PaletteVersion == paletteVersion) return;
            paletteVersion = film.PaletteVersion;
            if (paletteVersion == 0) return;
            g.FilmPalette = (byte[])film.Palette.Clone();
            g.FilmPaletteVersion++;
            Lift();
        }

        // The screen, dark since the title, shows again.
        void Lift()
        {
            if (g.PaletteFadesOut >= g.PaletteFadesIn) g.PaletteFadesIn = g.PaletteFadesOut + 1;
        }

        void ClearLines()
        {
            for (int k = 0; k < lines.Length; k++) lines[k].At = -1;
        }

        /// <summary>Whatever speaks stops, and the captions' place is empty.</summary>
        [PortedFrom("menzo-code1", "0x00010984")]
        void Hush()
        {
            SoundQueue.Stop(g);
            ClearLines();
            caption = "";
            captions = true;
        }

        /// <summary>Line <paramref name="number"/> waits for picture <paramref name="at"/> of the films that follow; the first of a page silences the one before.</summary>
        [PortedFrom("menzo-code1", "0x000109fc")]
        void Say(int place, int number, int at)
        {
            if (place == 0) Hush();
            lines[place] = new Line { Number = number, At = at };
        }

        void SayNext(int number, int at) => lines[2] = new Line { Number = number, At = at };

        /// <summary>A line without words: a sound.</summary>
        const int NoWords = 0x2f;

        // In German a voice that is heard has its caption too, and the place for it stays (MenzoFilms.Play).
        bool AllCaptions => g.Art?.PlaysGerman == true;

        [PortedFrom("menzo-code1", "0x000106f0")]
        void Speak(int at)
        {
            for (int k = 0; k < lines.Length; k++)
            {
                if (lines[k].At != at) continue;
                lines[k].At = -1;
                bool heard = MenzoFilms.Heard(g, VoiceBase + lines[k].Number);
                if (heard) SoundQueue.PlayVoice(g, VoiceBase + lines[k].Number);
                if (!heard || AllCaptions) caption = lines[k].Number == NoWords ? "" : g.Art?.Text(g.Art.CreationTextBase + lines[k].Number) ?? "";
            }
        }

        [PortedFrom("menzo-code1", "0x0001095c")]
        void Click() => SoundQueue.Play(g, ClickSound);

        // ==== drawing ====

        string Word(int text) => g.Art?.Text(text) ?? "";

        /// <summary>The page anew: the picture, the caption below it when the voices are off, the game's data lack this one or it is played in German, and what lies over it.</summary>
        void Draw()
        {
            bool below = captions && (!g.Sound.Enabled || AllCaptions || caption != "");
            drawnRow = g.Input.PointerRow;
            drawnCol = g.Input.PointerCol;
            page.Fill(IndexedCanvas.Clear);
            page.Draw(picture, 0, 0, rows: below ? Math.Min(rows, PanelRow) : rows);
            if (below)
            {
                Sprite(PanelPicture, 0, PanelRow, 0);
                TextWrap.Draw(page, g.Art?.Font(SmallFont), true, 0x145, 0, 0xc, Cols, caption, PanelLetters);
            }
            overlay?.Invoke();
            g.Screen.Version++;
        }

        void Sprite(int entry, int index, int row, int col)
        {
            if (g.Art != null) page.Draw(g.Art.Sprite(PictureGroup, entry, index), col, row);
        }

        void Small(int row, int col, string text)
        {
            var font = g.Art?.Font(SmallFont);
            if (font != null) page.Text(font, text, col, row, PanelLetters);
        }

        void Large(int row, int col, string text, bool lit = true)
        {
            var font = g.Art?.Font(LargeFont);
            if (font != null) page.Text(font, text, col, row, lit ? null : Dim);
        }

        void Centred(int row, int col, int span, string text, bool lit) => Large(row, col + (span - TextWrap.Measure(g.Art?.Font(LargeFont), text)) / 2, text, lit);

        void Label(Area a, string text) => Centred(a.Row + (a.LastRow - a.Row) / 2, a.Col, a.LastCol - a.Col, text, true);

        [PortedFrom("menzo-code1", "0x00015a54")]
        void Frame(int row, int col, int high, int wide, byte colour)
        {
            page.Rect(col, row, wide, 1, colour);
            page.Rect(col, row + high - 1, wide, 1, colour);
            page.Rect(col, row, 1, high, colour);
            page.Rect(col + wide - 1, row, 1, high, colour);
        }

        // The face as it stands on the page, for the panel.
        [PortedFrom("menzo-code1", "0x00012350")]
        Picture Cut(int row, int col)
        {
            var block = new short[PortraitRows * PortraitCols];
            for (int y = 0; y < PortraitRows; y++)
                for (int x = 0; x < PortraitCols; x++)
                    block[y * PortraitCols + x] = page.Px[(row + y) * page.Width + col + x];
            return ScreenLayers.BlockPicture(block, PortraitCols, PortraitRows);
        }

        /// <summary>What the figure has after <paramref name="step"/> choices: sex, race, classes, alignment, portrait, scores, name.</summary>
        [PortedFrom("menzo-code1", "0x00010048")]
        void Panel(int step)
        {
            var m = s.Current;
            Sprite(PanelPicture, 0, PanelRow, 0);
            if (step >= 7) Small(0x145, 0x32, m.Name);
            if (step >= 6)
            {
                for (int k = 0; k < AbilityNames.Length; k++)
                {
                    int percent = m.Ability(CreationRules.AbilityStrengthPercent, CreationRules.Rolled);
                    Small(0x145 + 0xc * k, 0xe6, g.Phrase(AbilityNames[k]).Substring(0, 3) + ": " + m.Ability(k, CreationRules.Rolled) +
                                                 (k == 0 && percent != 0 ? "/" + (percent % 100).ToString("00") : ""));
                }
                Small(0x145, 0x118, g.Phrase("A.C. :") + CreationRules.ArmourClassShown(s));
                Small(0x151, 0x118, g.Phrase("H.P. :") + m.MaxHitPoints);
                Small(0x15d, 0x118, g.Phrase("Age :") + m.Age);
            }
            if (step >= 5 && !portrait.IsEmpty) page.Draw(portrait, 0, PanelRow);
            if (step >= 4) Small(0x169, 0x32, Word(AlignmentNames + m.Alignment));
            if (step >= 3)
                for (int k = 0; k < 3 && m.Class(k) != CreationRules.ClassNone; k++) Small(0x145 + 0xc * k, 0x8c, Word(ClassNames + m.Class(k)));
            if (step >= 2) Small(0x15d, 0x32, Word(RaceNames + m.Race));
            Small(0x151, 0x32, Word(SexNames + m.Sex));
            if (select) Centred(SelectRow, 0, Cols, g.Phrase(Select), g.Input.PointerRow >= PanelRow);
        }
    }
}
