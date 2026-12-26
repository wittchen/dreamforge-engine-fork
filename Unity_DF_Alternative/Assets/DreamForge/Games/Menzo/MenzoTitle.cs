// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's title: its picture and the menu with five entries, and a new game with the two figures the character
// creation made. The creation is MenzoCreationFlow's, the films before the title MenzoStory's.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoTitle
    {
        /// <summary>The menu's entries, in their order.</summary>
        public const int Intro = 0, Load = 1, Create = 2, Credits = 3, Quit = 4;

        /// <summary>The title's pictures, counted from the screens' ones: the whole picture, the menu's panel, the lit entries, the two marks beside one.</summary>
        internal const int Panel = 1, Lit = 2;
        const int Marks = 3;
        internal static readonly ScreenPictures Pictures = new ScreenPictures { First = Panel, Count = Marks - Panel + 1, Palette = MenzoCredits.Palette, PastHudBase = true };
        const int PanelRow = 0x10b, PanelCol = 4;

        /// <summary>The title's palette and that of the load screen, the entries' places, the version, and the start of a new game: 21:00.</summary>
        [PortedFrom("menzo-code2", "0x0002db50, 0x0002dbc4, 0x00070648, 0x00033aec")]
        public static readonly TitleLayout Layout = new TitleLayout
        {
            Background = MenzoCredits.Background, TitlePalette = MenzoCredits.Palette, FilmPalette = 9,
            Items = new[]
            {
                new TitleMenuItem(40, 294, 309), new TitleMenuItem(40, 310, 325), new TitleMenuItem(40, 326, 341),
                new TitleMenuItem(40, 342, 357), new TitleMenuItem(40, 358, 400),
            },
            Version = "Ver 1.10", VersionFont = 0,
            StartSaveFile = "SAVE.DAT", StartSaveFolder = "SAVE01",
            StartTimeOfDay = 0x150000,
        };

        /// <summary>How wide each entry's word is: the marks stand on both sides of it.</summary>
        [PortedFrom("menzo-code2", "0x00070648")]
        static readonly int[] Widths = { 96, 87, 96, 72, 62 };
        /// <summary>The same for the German words (MenzoGerman.Text.Painted).</summary>
        static readonly int[] GermanWidths = { 93, 87, 64, 85, 75 };

        /// <summary>
        /// The title until a game stands: one was loaded, or a new one began with the figures made. The intro comes before
        /// it once in a start of the program, or in its place the films the start option names. Quit ends the program.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002dbc4, 0x0002df34, 0x00033934")]
        [OriginalBug("DF-E83", "as in Strahd's Possession: the game's program starts anew for each way back to the title", "the intro comes before the first title of a start only (Thomas, 19.12.2026)", "0x0002df34")]
        [OriginalBug("DF-E82", "as in Strahd's Possession: after a load from the title the time of day was set to that of a new game, so the saved one was lost",
                     "a game loaded from the title keeps its time of day (Thomas, 19.12.2026)", "0x00033934")]
        [NotOriginal(NotOriginalKind.Addition, "the starter's loop in one program: the creation runs in the same game, and left without a party it leads back here")]
        [NotOriginal(NotOriginalKind.Addition, "films and credits chosen with a start option (Thomas, 22 December 2026)")]
        public static IEnumerable<Request> Run(GameState g, SaveGame startSave, ProgramConfig config, Func<GameState, Out<int>, IEnumerable<Request>> load = null)
        {
            if (!config.IntroDone)
            {
                if (config.Films == null) yield return Request.Call(MenzoStory.Intro(g));
                else
                    foreach (int number in config.Films)
                    {
                        yield return Request.Call(number == ProgramConfig.Credits ? MenzoCredits.Run(g) : MenzoStory.Film(g, number));
                        yield return Request.Call(MenzoStory.EscapeReleased(g));
                    }
                config.IntroDone = true;
                yield return Request.Call(MenzoStory.MusicBack(g, MusicState.None, 0));
            }
            for (;;)
            {
                g.FilmPalette = null;
                g.FilmPaletteVersion++;
                TitleScreen.ShowPalette(g, Layout.TitlePalette);
                var choice = new Out<int>();
                yield return Request.Call(Menu(g, load, choice));
                if (choice.Value == Load) yield break;
                if (choice.Value == Quit) yield return Request.Call(GameExit.Run(g, 0));
                var party = new Out<Character[]>();
                yield return Request.Call(MenzoCreationFlow.Run(g, Names(startSave), item => g.ItemTypes?[item]?.Kind ?? 0, party));
                MusicAnew(g);
                if (party.Value == null) continue;
                yield return Request.Call(NewGame(g, startSave, party.Value));
                yield break;
            }
        }

        /// <summary>The music as at the start of one of the original's two programs: nothing plays, the option and the volume count.</summary>
        [PortedFrom("menzo-code1", "0x00011044, 0x00010f48")]
        [PortedFrom("menzo-code2", "0x00033934")]
        internal static void MusicAnew(GameState g)
        {
            MusicPlayer.ProgramStart(g);
            MusicPlayer.SetEnabled(g, g.Options.Music != 0);
            MusicPlayer.SetVolume(g, MenzoMusic.StartVolume);
        }

        /// <summary>The names of the game's own people, which the creation gives to nobody else.</summary>
        [PortedFrom("menzo-code1", "0x00013780, 0x00031d40")]
        [NotOriginal(NotOriginalKind.Addition, "the names come from the start save, which holds the people as the program does")]
        static List<string> Names(SaveGame startSave)
        {
            var names = new List<string>();
            foreach (var c in startSave?.BuiltIn ?? Array.Empty<Character>())
                if (!string.IsNullOrEmpty(c?.Name)) names.Add(c.Name);
            return names;
        }

        [PortedFrom("menzo-code2", "0x0002db50")]
        static void Draw(GameState g)
        {
            var page = g.Screen.FullOpen ? g.Screen.Full : g.Screen.OpenFull();
            g.Screen.FullOverPlay = false;
            page.Fill(IndexedCanvas.Clear);
            Picture(g, Layout.Background, 0, 0, 0);
            Picture(g, Panel, 0, PanelRow, PanelCol);
            var font = g.Art?.Font(Layout.VersionFont);
            if (font != null) page.Text(font, Layout.Version, 0, 0);
            g.Screen.Version++;
        }

        static void Picture(GameState g, int entry, int index, int row, int col)
        {
            if (g.Art != null && g.Art.HudBase >= 0) g.Screen.Full.Draw(g.Art.Sprite(0, g.Art.HudBase + entry, index), col, row);
        }

        /// <summary>
        /// The menu: the entry in whose rows the pointer stands is lit, and a press starts it. <paramref name="choice"/> gets
        /// <see cref="Load"/> when a game was loaded, <see cref="Create"/> or <see cref="Quit"/> with the screen dark; the
        /// others, and a load given up, come back to the menu.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002dbc4")]
        [OriginalBugKept("DF-E84", "as in Strahd's Possession: the entry is picked by the screen row alone, so the pointer anywhere above the menu lights the intro (Thomas, 19.12.2026: as the original, marked)", "0x0002dbc4")]
        [NotOriginal(NotOriginalKind.Addition, "a press counts once: held over from the credits it does not start an entry; each pass waits a tick")]
        [NotOriginal(NotOriginalKind.Addition, "the entry under the pointer is lit at once when the title comes back; the original waited for the mouse to move")]
        static IEnumerable<Request> Menu(GameState g, Func<GameState, Out<int>, IEnumerable<Request>> load, Out<int> choice)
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
                            yield return Request.Call(MenzoStory.Intro(g));
                            yield return Request.Call(MenzoStory.MusicBack(g, MusicState.None, 0));
                            g.PaletteFadesOut++;
                            yield return Request.Call(Again(g));
                            break;
                        case Load:
                        {
                            var loaded = new Out<int>();
                            yield return Request.Call(GameLoad.FromTitle(g, load, ToSaves(g), loaded));
                            if (loaded.Value == GameLoad.WentBack) break;
                            if (loaded.Value != 0)
                            {
                                g.Screen.CloseFull();
                                g.ScreenPalette = SpellBookScreen.NoPalette;
                                choice.Value = Load;
                                yield break;
                            }
                            yield return Request.Call(MenzoStory.FadeOut(g));
                            yield return Request.Call(Again(g));
                            break;
                        }
                        case Credits:
                            yield return Request.Call(MenzoCredits.Run(g));
                            Draw(g);
                            break;
                        case Create:
                        case Quit:
                            yield return Request.Call(MenzoStory.FadeOut(g));
                            if (entry == Quit) MusicPlayer.Stop(g);
                            choice.Value = entry;
                            yield break;
                    }
                    before = Mouse.PollButtons(g);
                }
                int hover = TitleScreen.ItemAt(Layout, g.Input.PointerRow);
                if (hover != selected)
                {
                    Picture(g, Panel, 0, PanelRow, PanelCol);
                    if (hover >= 0)
                    {
                        var item = Layout.Items[hover];
                        int width = (g.Art?.PlaysGerman == true ? GermanWidths : Widths)[hover];
                        Picture(g, Lit, hover, item.Row, item.Col);
                        Picture(g, Marks, 0, item.Row, 0x49 - width / 2);
                        Picture(g, Marks, 1, item.Row, 0x5a + width / 2);
                    }
                    g.Screen.Version++;
                    selected = hover;
                }
                yield return Request.Frame(1);
            }
        }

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

        // ==== a new game ====

        /// <summary>
        /// What the two figures start with: they stand in the middle places, know and have memorised their first spells, and a
        /// class or a people with spells of its own gets those too.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002b2f0, 0x0002b334, 0x0002b534")]
        internal static readonly NewPartyRules NewPartyRules = new NewPartyRules
        {
            FirstPlace = 1, StartSpellCell = 0x11, FitMageSlots = true, Also = MenzoSpells.GiveInborn,
            MageStartSpells = new[] { new[] { 0, 5, 4, -1 }, new[] { 0, 8, -1, -1 }, new[] { 1, -1, -1, -1 } },
            PriestStartSpells = new[] { new[] { 1, 4, 8, -1 }, new[] { 0, 2, 5, -1 }, new[] { 4, -1, -1, -1 } },
        };

        /// <summary>
        /// A new game with <paramref name="members"/>: the game copy's own save <paramref name="startSave"/>, which holds the program's start
        /// values, with nothing done yet, the containers as the program fills them and none open, the two in the party's middle places, 21:00, and its level entered.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00033934, 0x00033aec, 0x0002b534")]
        [NotOriginal(NotOriginalKind.Addition, "a new game starts from the game copy's own save with the party replaced, as in Strahd's Possession (Thomas, 19.12.2026): its people and charges are the program's; " +
                                               "the place, the quest flags, the containers and the clock, which had run a moment, are set back")]
        public static IEnumerable<Request> NewGame(GameState g, SaveGame startSave, IReadOnlyList<Character> members)
        {
            if (members == null || members.Count != NewParty.Members) throw new ArgumentException($"a new party has {NewParty.Members} members", nameof(members));
            MenzoSaves.Begin(g, startSave);
            var enter = g.ReadSave(startSave);
            Array.Clear(g.QuestFlags, 0, g.QuestFlags.Length);
            g.FillContainers();
            Array.Fill(g.OpenContainers, OpenContainer.Closed);
            WorldClicks.Flush(g);
            g.MenuRequest = 0;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                int member = k - NewPartyRules.FirstPlace;
                g.Party[k] = (member >= 0 && member < members.Count ? members[member] : startSave.Party[k]).Copy();
            }
            NewParty.Init(g, NewPartyRules);
            HandUse.SelectNextHand(g);
            GameClock.Set(g, 0);
            g.Screen.CloseFull();
            TitleScreen.ShowPalette(g, SpellBookScreen.NoPalette);
            g.Clock.TimeOfDay = Layout.StartTimeOfDay;
            yield return Request.Call(enter);
        }
    }
}
