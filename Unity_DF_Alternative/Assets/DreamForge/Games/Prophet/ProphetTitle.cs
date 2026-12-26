// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's title: its picture and the menu with six entries, and a new game, with the two figures the character
// creation made or with a party from Strahd's Possession (ProphetStrahdParty).
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetTitle
    {
        /// <summary>The menu's entries, in their order.</summary>
        public const int Intro = 0, Load = 1, Create = 2, FromStrahd = 3, Credits = 4, Quit = 5;

        /// <summary>The menu's panel and its lit entries, counted from the screens' pictures; the version's place.</summary>
        internal const int Panel = 1, Lit = 2;
        const int PanelRow = 0x109, Col = 0x54, VersionRow = 0xa4, VersionCol = 0xd2;
        /// <summary>The colour of the version's letters in the font, and on the title.</summary>
        const int Letter = 0xf, VersionColour = 0xeb;
        /// <summary>The title's song, and the fade between two songs in milliseconds.</summary>
        const int Song = 1, MusicFade = 0x9c4;
        public const int MusicGroup = 1;
        /// <summary>The title's palette, and that of the films before a new game.</summary>
        internal const int Palette = 3;
        const int NewGamePalette = 2;

        internal static readonly ScreenPictures Pictures = new ScreenPictures { First = Panel, Count = Lit - Panel + 1, Palette = Palette, PastHudBase = true };

        /// <summary>The title's palette and that of the load screen, the entries' places, the version, and the start of a new game: 7:00.</summary>
        [PortedFrom("prophet-code2", "0x00034a80, 0x00034b30, 0x0008f6d0, 0x0003d45c")]
        public static readonly TitleLayout Layout = new TitleLayout
        {
            Background = 0, TitlePalette = Palette, FilmPalette = 4,
            Items = new[]
            {
                new TitleMenuItem(Col, 275, 285), new TitleMenuItem(Col, 293, 303), new TitleMenuItem(Col, 311, 321),
                new TitleMenuItem(Col, 329, 339), new TitleMenuItem(Col, 347, 357), new TitleMenuItem(Col, 365, 375),
            },
            Version = "Ver 1.10", VersionFont = 0,
            StartSaveFile = "SAVE.DAT", StartSaveFolder = "SAVE01",
            StartTimeOfDay = 0x70000,
        };

        /// <summary>
        /// The title until a game stands: one was loaded, or a new one began. The film with the makers' names comes before
        /// it once in a start of the program (the original's starter remembers that it was shown), or in its place the films the start option names. Quit ends the program.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00034f14, 0x00034b30, 0x0003d45c")]
        [OriginalBug("DF-E465", "as in the other two games: after a load from the title the time of day was set to that of a new game, so the saved one was lost",
                     "a game loaded from the title keeps its time of day (Thomas, 19.12.2026)", "0x0003d45c")]
        [NotOriginal(NotOriginalKind.Addition, "the starter's loop in one program: the creation runs in the same game, and left without a party it leads back here")]
        [NotOriginal(NotOriginalKind.Addition, "films and credits chosen with a start option (Thomas, 22 December 2026)")]
        public static IEnumerable<Request> Run(GameState g, SaveGame startSave, ProgramConfig config, Func<GameState, Out<int>, IEnumerable<Request>> load = null)
        {
            if (!config.IntroDone)
            {
                if (config.Films == null) yield return Request.Call(Film(g, ProphetFilms.Logos));
                else
                    foreach (int file in config.Films)
                    {
                        yield return Request.Call(file == ProgramConfig.Credits ? ProphetFilmsCredits.Run(g) : ProphetFilmsRun.File(g, file, null, ProphetFilmsRun.LineOf(file)));
                        yield return Request.Call(MenzoStory.EscapeReleased(g));
                    }
                config.IntroDone = true;
            }
            for (;;)
            {
                MusicAnew(g);
                g.FilmPalette = null;
                g.FilmPaletteVersion++;
                TitleScreen.ShowPalette(g, Layout.TitlePalette);
                MusicPlayer.PlayFade(g, MusicGroup, Song, MusicFade);
                var choice = new Out<int>();
                var party = new Out<Character[]>();
                var strahd = new Out<SaveGame>();
                yield return Request.Call(Menu(g, load, config.PartySaves, choice, strahd));
                if (choice.Value == Load) yield break;
                if (choice.Value == Quit) yield return Request.Call(GameExit.Run(g, 0));
                if (choice.Value == FromStrahd)
                {
                    MusicPlayer.FadeOut(g, MusicFade);
                    yield return Request.Call(MusicPlayer.WaitFade(g));
                    yield return Request.Call(NewGame(g, startSave, () => ProphetStrahdParty.Begin(g, ProphetStrahdParty.Party(strahd.Value), strahd.Value.ItemCharges), ProphetFilms.Opening));
                    yield break;
                }
                yield return Request.Call(ProphetCreation.Run(g, party));
                if (party.Value == null) continue;
                MusicAnew(g);       // the creation had the music on, whatever the option says
                yield return Request.Call(ToWhite(g));
                yield return Request.Call(NewGame(g, startSave, () => Begin(g, party.Value), ProphetFilms.Card, ProphetFilms.Opening));
                yield break;
            }
        }

        /// <summary>The music as at the start of one of the original's two programs: nothing plays, the option and the volume count.</summary>
        [PortedFrom("prophet-code2", "0x0003d45c")]
        static void MusicAnew(GameState g)
        {
            MusicPlayer.ProgramStart(g);
            MusicPlayer.SetEnabled(g, g.Options.Music != 0);
            MusicPlayer.SetVolume(g, ProphetMusic.StartVolume);
        }

        /// <summary>The dark screen after the creation turns white before the first film.</summary>
        [PortedFrom("prophet-code2", "0x0003d45c, 0x00056270")]
        [NotOriginal(NotOriginalKind.Addition, "it begins from the dark, as the creation's screen is closed by then, and stands the fades' ticks; the original's took the machine's time")]
        public static IEnumerable<Request> ToWhite(GameState g)
        {
            const int white = 0x3f;
            var palette = new byte[AnmFile.PaletteBytes];
            g.Screen.OpenFull().Fill(0);        // a colour of the palette: what is see-through stays black
            g.Screen.Version++;
            g.FilmPalette = palette;
            for (int k = 1; k <= TitleScreen.FadeTicks; k++)
            {
                Array.Fill(palette, (byte)(white * k / TitleScreen.FadeTicks));
                g.FilmPaletteVersion++;
                yield return Request.Frame(1);
            }
        }

        static IEnumerable<Request> Film(GameState g, int number, Out<FilmResult> result = null)
        {
            g.Events.Post(GameEventKind.Scene, number);
            yield return Request.Call(ProphetFilmsRun.File(g, ProphetFilms.FileOf(number), result));
            yield return Request.Call(MenzoStory.EscapeReleased(g));
        }

        [PortedFrom("prophet-code2", "0x00034a80")]
        static void Draw(GameState g)
        {
            var page = g.Screen.FullOpen ? g.Screen.Full : g.Screen.OpenFull();
            g.Screen.FullOverPlay = false;
            page.Fill(IndexedCanvas.Clear);
            Picture(g, Layout.Background, 0, 0, 0);
            Picture(g, Panel, 0, PanelRow, Col);
            var font = g.Art?.Font(Layout.VersionFont);
            if (font != null)
            {
                var letters = Enumerable.Range(0, 256).Select(k => (byte)k).ToArray();
                letters[Letter] = VersionColour;
                page.Text(font, Layout.Version, VersionCol, VersionRow, letters);
            }
            g.Screen.Version++;
        }

        static void Picture(GameState g, int entry, int index, int row, int col)
        {
            if (g.Art != null && g.Art.HudBase >= 0) g.Screen.Full.Draw(g.Art.Sprite(0, g.Art.HudBase + entry, index), col, row);
        }

        /// <summary>
        /// The menu: the entry in whose rows the pointer stands is lit, and a press starts it. <paramref name="choice"/> gets
        /// <see cref="Load"/> when a game was loaded, <see cref="FromStrahd"/> with the save of its <paramref name="party"/>,
        /// <see cref="Create"/> or <see cref="Quit"/>, all with the screen dark; the others come back to the menu.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00034b30")]
        [OriginalBugKept("DF-E84", "as in Strahd's Possession: the entry is picked by the screen row alone, so the pointer anywhere above the menu lights the intro (Thomas, 19.12.2026: as the original, marked)", "0x00034b30")]
        [NotOriginal(NotOriginalKind.Addition, "a press counts once: held over from the credits it does not start an entry; each pass waits a tick")]
        [NotOriginal(NotOriginalKind.Addition, "the entry under the pointer is lit at once when the title comes back; the original waited for the mouse to move")]
        [NotOriginal(NotOriginalKind.Addition, "a loaded game that shows the opening film first has its level's music back after it; the original stayed silent until the next level")]
        static IEnumerable<Request> Menu(GameState g, Func<GameState, Out<int>, IEnumerable<Request>> load, ISaveStore strahd, Out<int> choice, Out<SaveGame> party)
        {
            Draw(g);
            int selected = -1, before = Mouse.PollButtons(g);
            for (;;)
            {
                int buttons = Mouse.PollButtons(g), pressed = buttons & ~before;
                before = buttons;
                if (pressed != 0)
                {
                    int entry = selected;
                    selected = -1;
                    switch (entry)
                    {
                        case Intro:
                            yield return Request.Call(ProphetFilmsRun.Play(g, ProphetFilms.Opening));
                            yield return Request.Call(MenzoStory.EscapeReleased(g));
                            TitleScreen.ShowPalette(g, Layout.TitlePalette);
                            Draw(g);
                            break;
                        case Load:
                        {
                            var loaded = new Out<int>();
                            yield return Request.Call(GameLoad.FromTitle(g, load, ToSaves(g), loaded));
                            if (loaded.Value == GameLoad.WentBack) break;
                            if (loaded.Value != 0)
                            {
                                g.PendingStoryEvent = 0x4d;
                                if (g.TestQuestFlag(OpeningSeen) == 0)
                                {
                                    yield return Request.Call(ProphetFilmsRun.Play(g, ProphetFilms.Opening));
                                    yield return Request.Call(MenzoStory.EscapeReleased(g));
                                }
                                ToGame(g);
                                choice.Value = Load;
                                yield break;
                            }
                            yield return Request.Call(MenzoStory.FadeOut(g));
                            yield return Request.Call(Again(g));
                            break;
                        }
                        case FromStrahd:
                            yield return Request.Call(ToSaves(g));
                            yield return Request.Call(ProphetStrahdParty.Choose(g, strahd, party));
                            yield return Request.Call(MenzoStory.FadeOut(g));
                            if (party.Value != null)
                            {
                                choice.Value = FromStrahd;
                                yield break;
                            }
                            yield return Request.Call(Again(g));
                            break;
                        case Credits:
                            yield return Request.Call(ProphetFilmsCredits.RunShort(g));
                            TitleScreen.ShowPalette(g, Layout.TitlePalette);
                            Draw(g);
                            MusicPlayer.PlayFade(g, MusicGroup, Song, MusicFade);
                            break;
                        case Create:
                        case Quit:
                            MusicPlayer.FadeOut(g, MusicFade);
                            yield return Request.Call(MenzoStory.FadeOut(g));
                            yield return Request.Call(MusicPlayer.WaitFade(g));
                            choice.Value = entry;
                            yield break;
                    }
                    before = Mouse.PollButtons(g);
                }
                int hover = TitleScreen.ItemAt(Layout, g.Input.PointerRow);
                if (hover != selected)
                {
                    Picture(g, Panel, 0, PanelRow, Col);
                    if (hover >= 0) Picture(g, Lit, hover, Layout.Items[hover].Row, Col);
                    g.Screen.Version++;
                    selected = hover;
                }
                yield return Request.Frame(1);
            }
        }

        /// <summary>The quest flag of a game that is past its opening: loaded from the title, one without it shows the opening film first.</summary>
        const int OpeningSeen = 0xb5;

        // The title goes dark, and the saves' screen has its palette.
        static IEnumerable<Request> ToSaves(GameState g)
        {
            yield return Request.Call(MenzoStory.FadeOut(g));
            g.Screen.Full.Fill(IndexedCanvas.Clear);
            g.Screen.Version++;
            TitleScreen.ShowPalette(g, Layout.FilmPalette);
        }

        // The title fades in again.
        static IEnumerable<Request> Again(GameState g)
        {
            g.ScreenPalette = Layout.TitlePalette;
            Draw(g);
            g.PaletteFadesIn++;
            yield return Request.Frame(TitleScreen.FadeTicks);
        }

        // The full screen goes. The music stays: a loaded level has started its own already.
        static void ToGame(GameState g)
        {
            g.FilmPalette = null;
            g.FilmPaletteVersion++;
            g.Screen.CloseFull();
            TitleScreen.ShowPalette(g, SpellBookScreen.NoPalette);
        }

        // ==== a new game ====

        /// <summary>
        /// What a party starts with: water for two days, and what class and people cast without a book. The two figures the
        /// creation made stand in the middle places, know all their things, and know and have memorised their first spells,
        /// as many as their level allows; those <paramref name="fromStrahd"/> bring their own.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00031528, 0x00030130, 0x00031310, 0x00031288, 0x000312cc, 0x0008f610")]
        internal static NewPartyRules RulesOf(GameState g, bool fromStrahd = false)
        {
            const int water = 0x30;
            var rules = new NewPartyRules
            {
                FirstPlace = FirstPlace, StartSpellCell = 0x11, FitMageSlots = true, FitPriestSlots = true,
                Also = c =>
                {
                    c.Water = water;
                    if (!fromStrahd) c.Identified = -1;
                    ProphetSpells.GiveInborn(g, c);
                },
            };
            rules.PackKept = fromStrahd;
            if (fromStrahd) return rules;
            rules.MageStartSpells = new[] { new[] { 0, 2, 6, 7 }, new[] { 0, 9, -1, -1 }, new[] { 1, -1, -1, -1 } };
            rules.PriestStartSpells = new[] { new[] { 2, 3, 8, 10 }, new[] { 0, 1, 4, -1 }, new[] { 4, -1, -1, -1 } };
            return rules;
        }

        const int FirstPlace = 1;

        // The two figures the creation made, in the party's middle places.
        public static void Begin(GameState g, IReadOnlyList<Character> members)
        {
            if (members == null || members.Count != NewParty.Members) throw new ArgumentException($"a new party has {NewParty.Members} members", nameof(members));
            for (int k = 0; k < members.Count; k++) g.Party[FirstPlace + k] = members[k].Copy();
            NewParty.Init(g, RulesOf(g));
        }

        /// <summary>
        /// A new game: the game copy's own save <paramref name="startSave"/>, which holds the program's start values, with
        /// nothing done yet, the containers as the program fills them, the party <paramref name="begin"/> puts in, the films
        /// <paramref name="films"/>, 7:00, and its level entered.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003d45c, 0x0003dd04, 0x000316a0")]
        [NotOriginal(NotOriginalKind.Addition, "a new game starts from the game copy's own save with the party replaced, as in Strahd's Possession (Thomas, 19.12.2026): its people and charges are the program's; " +
                                               "the quest flags, the containers, which of them are open, and the clock, which had run a moment, are set back")]
        [NotOriginal(NotOriginalKind.Addition, "one Esc ends all the films before a new game, as in Menzoberranzan's creation (Thomas, 23 December 2026); the original's ended the film that played")]
        [NotOriginal(NotOriginalKind.Addition, "the game's music begins at full volume; after the creation the original kept the films' until the first film in the game (as decided for the films, 22 December 2026)")]
        public static IEnumerable<Request> NewGame(GameState g, SaveGame startSave, Action begin, params int[] films)
        {
            ProphetSaves.Begin(g, startSave);
            var enter = g.ReadSave(startSave);
            Array.Fill(g.OpenContainers, OpenContainer.Closed);
            Array.Clear(g.QuestFlags, 0, g.QuestFlags.Length);
            g.FillContainers();
            WorldClicks.Flush(g);
            g.MenuRequest = 0;
            begin();
            HandUse.SelectNextHand(g);
            GameClock.Set(g, 0);
            var film = new Out<FilmResult>();
            foreach (int number in films)
            {
                TitleScreen.ShowPalette(g, NewGamePalette);
                yield return Request.Call(Film(g, number, film));
                if (film.Value == FilmResult.Aborted) break;
            }
            MusicPlayer.Stop(g);
            g.Music.Group = MusicState.None;
            MusicPlayer.SetTempo(g, ProphetFilmsRun.FullTempo);
            MusicPlayer.SetVolume(g, ProphetFilmsRun.FullVolume);
            ToGame(g);
            g.Clock.TimeOfDay = Layout.StartTimeOfDay;
            yield return Request.Call(enter);
            g.PendingStoryEvent = 0x4d;
        }
    }
}
