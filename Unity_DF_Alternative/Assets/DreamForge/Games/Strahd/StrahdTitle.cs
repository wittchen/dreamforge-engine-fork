// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's intro, title and new game (revenloft-re src/game/ui/frontend.c, frontend_data.c, the starter
// src/app/sdl/main.c, src/game/party/newparty.c, src/res/gamedata.c): the title's layout, the loop between the title and
// the character creation, and a new game for the created party.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdTitle
    {
        /// <summary>
        /// The intro's and the title's pictures past the HUD base, places (column, row), palettes, times, films and music
        /// (frontend.c, frontend_data.c), the save a new game starts from and game_init's time of day, 14:00.
        /// </summary>
        public static readonly TitleLayout Layout = new TitleLayout
        {
            Card = 0x4f, Background = 0x52, Logo = 0x53, Highlight = 0x57,                     // RES_INTRO_CARD0, RES_TITLE_BACKGROUND, RES_TITLE_LOGO0, RES_TITLE_MENU_HILITE0
            CardAt = new[] { (0x28, 0x8f), (0x24, 0x8a), (0, 0) },
            CardPalette = new[] { 0xe, -1, 9 },                                                // B072: "COLORS." is COLORS
            CardTicks = new[] { 0x78, 0x6a, 0x79 },
            FilmPalette = 0, TitlePalette = 0xc,
            IntroFilm = StrahdStory.IntroScene, PrologueFilm = StrahdStory.PrologueScene,
            PrologueMusic = 0x19, CardMusic = 0x2c, CardWait = 0x78, BackgroundTicks = 0x37,
            // g_title_logo_start, g_title_logo_end (as row, column in frontend_data.c); g_title_logo_dir is the sign of each move
            LogoStart = new[] { (0x55, -0x46), (-0xf0, 0x4f), (0, 0x190), (0x140, 0x155) },
            LogoEnd = new[] { (0x55, 7), (0, 0x4f), (0, 0xc8), (0x8f, 0x155) },
            LogoSteps = 14, MenuPanel = 2,                                                      // RES_TITLE_MENU_PANEL = RES_TITLE_LOGO0 + 2
            Items = new[]
            {
                new TitleMenuItem(0x21, 0x10e, 0x11d), new TitleMenuItem(0x2f, 0x11f, 0x12c),
                new TitleMenuItem(0x27, 0x12e, 0x13d), new TitleMenuItem(0x40, 0x13f, 0x18f),
            },
            Version = "Ver 1.2a", VersionFont = 1,
            StartSaveFile = "SAVE.DAT", StartSaveFolder = "SAVE01",                       // the game copy's root save; the quick start's folder
            StartTimeOfDay = 0xe0000,
        };

        /// <summary>The makers' name in the colours of the first cards, before which it lies; the game doesn't show it.</summary>
        internal static readonly ScreenPictures MakersCard = new ScreenPictures { First = Layout.Card - 1, Palette = Layout.CardPalette[0], PastHudBase = true };

        /// <summary>The starting spells of a new mage: the spell indices of the first five spell levels, -1 none (g_newparty_mage_clear_spells).</summary>
        public static readonly int[][] MageStartSpells =
        {
            new[] { 0, 5, 6, 4 }, new[] { 0, 1, 2, -1 }, new[] { 2, 7, 4, -1 }, new[] { 0, 3, -1, -1 }, new[] { 1, -1, -1, -1 },
        };

        /// <summary>
        /// The companions' template whose hit points the quick start save does not hold as the program does, and the
        /// program's hit points and maximum (g_npc_member_templates[0], monster_data.c).
        /// </summary>
        public const int ProgramHitPointsTemplate = 0, ProgramHitPoints = 30;

        /// <summary>
        /// The title until a game was loaded or a new party made: the intro and the title menu (TitleScreen.IntroAndTitle);
        /// <paramref name="choice"/> gets TitleScreen.Load after a load, TitleScreen.Create with the new party in
        /// <paramref name="party"/>. Create runs the character creation (<see cref="CreateCharacters"/>), and leaving it
        /// without a party fades out and comes back to the title; quit ends the program (game_exit(0)).
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/sdl/main.c", "main")]
        [NotOriginal(NotOriginalKind.Addition, "the starter's loop in one program: the creation's screens run in the same game, a party made goes back to game_init, and the creation left without one " +
                                               "shows the title again; the original's starter ran the creation's program after exit code 10 and started this one again, with or without the file CHARS")]
        [NotOriginal(NotOriginalKind.Addition, "the creation left without a party fades out before the title, as its entry did; the original's title came after the intro's fades of a program started anew")]
        public static IEnumerable<Request> Run(GameState g, ProgramConfig config, Func<GameState, Out<int>, IEnumerable<Request>> load, Out<int> choice, Out<Character[]> party)
        {
            for (;;)
            {
                yield return Request.Call(TitleScreen.IntroAndTitle(g, Layout, config, load, choice));
                switch (choice.Value)
                {
                    case TitleScreen.Load:
                        yield break;
                    case TitleScreen.Quit:
                        yield return Request.Call(GameExit.Run(g, 0));
                        yield break;
                    case TitleScreen.Create:
                        party.Value = null;
                        yield return Request.Call(CreateCharacters(g, party));
                        if (party.Value != null) yield break;
                        StrahdMainLoop.NextRunMusic(g);                                 // the game's program runs again (stage "sound", area "music in the simulation")
                        g.PaletteFadesOut++;                                            // the creation's screen fades out (as TitleScreen's fade out);
                        yield return Request.Frame(TitleScreen.FadeTicks);              // the title's palette then fades in (TitleScreen.ShowPalette)
                        break;
                }
            }
        }

        // ==== Stage "title, menus and character creation", area 4: the creation's entry (begin) ====

        /// <summary>
        /// The character creation (CODE.1; Simulation's CharacterCreation.Run with the creation program's screens and
        /// tables): <paramref name="party"/> gets the two members made, or stays null when the player leaves it, and the
        /// title comes again. A member's starting equipment takes the item kinds of the game's OBJECTS.DAT.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code1/main.c", "main")]
        public static IEnumerable<Request> CreateCharacters(GameState g, Out<Character[]> party)
        {
            yield return Request.Call(CharacterCreation.Run(g, StrahdCreation.Layout, StrahdCreation.Tables, StrahdsPossession.Profile.Saves,
                                                            item => g.ItemTypes?[item]?.Kind ?? 0, party));
        }

        // ==== Stage "title, menus and character creation", area 4: the creation's entry (end) ====

        /// <summary>
        /// A new game with <paramref name="members"/>, the two members the creation made: the quick start save
        /// <paramref name="startSave"/> read (its game state is the program's start but for two values, set here: the game
        /// clock 0 and the first companion template's hit points), its party replaced by the members (the empty slots
        /// after them stay), the party set up as a new one (NewParty.Init), the title closed and the level's palette shown,
        /// game_init's time of day, and the save's level entered: the original's start level, cell and facing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/newparty.c", "party_load_chars")]
        [NotOriginal(NotOriginalKind.Addition, "a new game starts from the quick start save with the party replaced (Thomas, 19.12.2026): its quest flags, place, facing, time of day, held item, containers, charges, " +
                                               "lights and eight of the ten templates are the program's start values byte for byte; the game clock and the first template's hit points differ and are set to the program's; " +
                                               "the original builds a new game from the program's values and the creation's file CHARS; the title's queued clicks and menu request are dropped, " +
                                               "as the original's new game began in a program started anew")]
        public static IEnumerable<Request> NewGame(GameState g, SaveGame startSave, IReadOnlyList<Character> members)
        {
            if (members == null || members.Count != NewParty.Members) throw new ArgumentException($"a new party has {NewParty.Members} members", nameof(members));
            var enter = g.ReadSave(startSave);                                          // the data now, the level entered last
            for (int i = 0; i < 4; i++) g.QuestFlags[i] = 0;                            // main: the first four quest flag words
            WorldClicks.Flush(g);                                                       // the title's clicks and its menu row stay with it:
            g.MenuRequest = 0;                                                          // the original starts the program anew
            for (int k = 0; k < GameState.PartySize; k++)
                g.Party[k] = (k < members.Count ? members[k] : startSave.Party[k]).Copy();     // chars_fmt_load
            NewParty.Init(g, MageStartSpells);                                          // party_init_new
            GameClock.Set(g, 0);
            if (ProgramHitPointsTemplate < g.NpcTemplates.Length && g.NpcTemplates[ProgramHitPointsTemplate] != null)
                g.NpcTemplates[ProgramHitPointsTemplate].HitPoints = g.NpcTemplates[ProgramHitPointsTemplate].MaxHitPoints = ProgramHitPoints;
            g.Screen.CloseFull();
            TitleScreen.ShowPalette(g, SpellBookScreen.NoPalette);                      // pal_load(g_palette_set), gfx_set_palette
            g.Clock.TimeOfDay = Layout.StartTimeOfDay;                                  // game_init
            yield return Request.Call(enter);                                           // level_enter
        }
    }
}
