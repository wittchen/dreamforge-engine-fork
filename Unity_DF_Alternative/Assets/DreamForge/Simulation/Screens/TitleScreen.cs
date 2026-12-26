// SPDX-License-Identifier: GPL-3.0-only
// The intro and the title menu (revenloft-re src/game/ui/frontend.c): the films, the title cards and the logo's flight,
// then the title picture with its menu (the intro again, load a game, create characters, quit).
// The screens are whole screens (ScreenLayers.Full) in their own palettes; the game brings the pictures, places, palettes
// and times (TitleLayout). What the menu's choice starts (the creation, the end of the program) is the caller's.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>One entry of the title menu: where its lit picture goes and the last screen row it is picked down to (g_title_menu_items).</summary>
    public readonly struct TitleMenuItem
    {
        public readonly int Col, Row, LastRow;
        public TitleMenuItem(int col, int row, int lastRow) { Col = col; Row = row; LastRow = lastRow; }
    }

    /// <summary>
    /// The intro's and the title's pictures, places, palettes, times, films and music (frontend.c, frontend_data.c), the
    /// save a new game starts from and the time of day it starts at (game_init); the game brings them (WorldRules.Title).
    /// </summary>
    public sealed class TitleLayout
    {
        /// <summary>The RES0 entries past the HUD base: the first of the three intro cards, the title's background, the first of the four logo pieces, the first of the menu's four lit pictures.</summary>
        public int Card, Background, Logo, Highlight;
        /// <summary>Each card's top left corner, the COLORS entry loaded before it (-1: the one before stays), the ticks it stands from its drawing.</summary>
        public (int Col, int Row)[] CardAt = Array.Empty<(int, int)>();
        public int[] CardPalette = Array.Empty<int>(), CardTicks = Array.Empty<int>();
        /// <summary>The COLORS entries of the films and the load, and of the title.</summary>
        public int FilmPalette, TitlePalette;
        /// <summary>The films (cine_play): the intro and the prologue.</summary>
        public int IntroFilm, PrologueFilm;
        /// <summary>The music before the prologue and before the cards; the ticks waited before the first card; the ticks the background stands before the logo flies in.</summary>
        public int PrologueMusic = -1, CardMusic = -1, CardWait, BackgroundTicks;
        /// <summary>The logo pieces' start and end corners and the steps of their flight; the piece that is the menu's panel.</summary>
        public (int Col, int Row)[] LogoStart = Array.Empty<(int, int)>(), LogoEnd = Array.Empty<(int, int)>();
        public int LogoSteps = 1, MenuPanel;
        /// <summary>The menu's entries (intro, load, create, quit), in their order.</summary>
        public TitleMenuItem[] Items = Array.Empty<TitleMenuItem>();
        /// <summary>The version text in the title's top left corner and its font.</summary>
        public string Version = "";
        public int VersionFont;
        /// <summary>
        /// The save a new game starts from: the file of that name in the game's folders (the game copy's own, which the
        /// player cannot save over), else the save file in the save folder of that name.
        /// </summary>
        public string StartSaveFile = "", StartSaveFolder = "";
        /// <summary>The time of day (16.16 hours) game_init sets.</summary>
        public int StartTimeOfDay;
    }

    /// <summary>
    /// What the starter keeps for one start of the program between the runs of its two programs (the configuration
    /// block g_cfg); here only whether the intro has played (+0x72 intro_done).
    /// </summary>
    public sealed class ProgramConfig
    {
        public bool IntroDone;
        /// <summary>Where the game's options file (GAME.OPT) is kept; null: none. game_init reads it (options_load).</summary>
        public IOptionsStore Options;
        /// <summary>The films to show instead of the intro, by their numbers, <see cref="Credits"/> among them for the credits (the start option -film); null: the intro.</summary>
        public int[] Films;
        /// <summary>The saves of the first game of the series, from which the third takes over a party; null: none. Only read.</summary>
        public ISaveStore PartySaves;
        /// <summary>The number that stands for the credits in <see cref="Films"/>.</summary>
        public const int Credits = -1;
    }

    public static class TitleScreen
    {
        /// <summary>The menu's entries (the order of g_title_menu_items).</summary>
        public const int Intro = 0, Load = 1, Create = 2, Quit = 3;
        /// <summary>The key code of Escape, which ends the intro.</summary>
        public const int KeyEscape = 0x1b;

        /// <summary>
        /// The sound and music options kept and both switched on, with the effects and the music (SoundQueue.SetEnabled,
        /// MusicPlayer.SetEnabled), the intro, when
        /// it has not played in this start of the program (<paramref name="config"/>), then the title in its palette and
        /// the title menu (<see cref="Menu"/>): <paramref name="choice"/> gets <see cref="Load"/> when a game was loaded or
        /// <see cref="Create"/>, and the kept options come back; after a load the effects and the music follow the kept
        /// options again, for the creation they stay on; <see cref="Quit"/> leaves both on, as the original does.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/frontend.c", "front_intro_and_title")]
        [OriginalBug("DF-E83", "found in the fork's reading, not in revenloft-re's list: intro_done is set only by the copy protection's question, which nothing calls (B073), so the intro played at every title, after a defeat, the ending and the creation left",
                     "the intro plays at the first title of a start of the program (Thomas, 19.12.2026)", "src/game/ui/frontend.c:333")]
        [OriginalBug("DF-E117", "found in the fork's reading, not in revenloft-re's list: the title switched the sound and music options on for the intro and put them back after a load, " +
                                "but only in the option bytes, not in the sound modules (snd_sfx_set_enabled, snd_music_set_enabled), so with sound or music off in GAME.OPT the intro and the title stayed silent",
                     "the effects and the music are on for the intro, the title and the creation, as the creation's own program had them, and a load from the title gives them the kept options again (Thomas, 20.12.2026)",
                     "src/game/ui/frontend.c:329-332")]
        [NotOriginal(NotOriginalKind.Addition, "after create the kept sound and music options come back too: the original's creation left the program, whose next run read them from GAME.OPT again (options_load)")]
        [NotOriginal(NotOriginalKind.Addition, "the palette set at the end (gfx_set_palette) shows as a fade in when the screen is dark, since the presentation lifts its cover only with one")]
        public static IEnumerable<Request> IntroAndTitle(GameState g, TitleLayout l, ProgramConfig config, Func<GameState, Out<int>, IEnumerable<Request>> load, Out<int> choice)
        {
            int savedMusic = g.Options.Music, savedSound = g.Options.Sound;   // g_saved_opt_music, g_saved_opt_sound
            g.Options.Music = 1;
            g.Options.Sound = 1;
            SoundQueue.SetEnabled(g, true);                             // DF-E117
            MusicPlayer.SetEnabled(g, true);                            // DF-E117
            if (!config.IntroDone)
            {
                yield return Request.Call(PlayIntro(g, l));
                config.IntroDone = true;                                // DF-E83
            }
            ShowPalette(g, l.TitlePalette);                             // pal_load(12), gfx_set_palette
            yield return Request.Call(Menu(g, l, load, choice));
            if (choice.Value == Load || choice.Value == Create)
            {
                // front_title_menu, right after the load (and, for create, the next run's options_load): the options as they were before the intro
                g.Options.Music = savedMusic;
                g.Options.Sound = savedSound;
            }
            if (choice.Value == Load)
            {
                SoundQueue.SetEnabled(g, savedSound != 0);              // DF-E117; the creation keeps the effects and the music on
                MusicPlayer.SetEnabled(g, savedMusic != 0);
            }
        }

        /// <summary>
        /// The intro: the intro film, the prologue film with its music, the cards' music and a wait, the three cards each
        /// faded in and standing its ticks, the title's background, and the logo's flight; Escape in a film, a card or on
        /// the background ends it at once (the music stops, no flight): Escape in the intro film skips the prologue too.
        /// A placard standing in for a film (no film file) cannot be skipped.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/frontend.c", "front_intro_and_title")]
        [NotOriginal(NotOriginalKind.Addition, "each fade out stands SpellBookScreen.FadeTicks, as the spell book screens' fades; the original's fade took the machine's time")]
        public static IEnumerable<Request> PlayIntro(GameState g, TitleLayout l)
        {
            var page = g.Screen.OpenFull();                             // gfx_clear_both_pages
            g.ScreenPalette = l.FilmPalette;
            var film = new Out<FilmResult>();
            if (g.Story != null) yield return Request.Call(g.Story.PlayScene(l.IntroFilm, film));
            bool skipped = film.Value == FilmResult.Aborted;            // cine_play(0)'s return
            if (!skipped)
            {
                if (l.PrologueMusic >= 0)
                {
                    MusicPlayer.Stop(g);                                // snd_music_stop
                    MusicPlayer.PlayFade(g, l.PrologueMusic, MusicPlayer.LevelSong, g.Music.FadeTime);    // snd_music_play_fade(0x19, 1, 0x9c4)
                }
                if (g.Story != null) yield return Request.Call(g.Story.PlayScene(l.PrologueFilm, film));
                skipped = film.Value == FilmResult.Aborted;
            }
            if (!skipped)
            {
                if (l.CardMusic >= 0) MusicPlayer.PlayFade(g, l.CardMusic, MusicPlayer.LevelSong, g.Music.FadeTime);    // snd_music_play_fade(0x2c, 1, 0x9c4)
                Ticks.FrameMark(g);
                yield return Request.Frame(l.CardWait);                 // clock_wait_ticks(0x78, 0)
                page.Fill(IndexedCanvas.Clear);
            }
            for (int card = 0; card < l.CardAt.Length && !skipped; card++)
            {
                if (card > 0)
                {
                    yield return Request.Call(FadeOut(g));
                    page.Fill(IndexedCanvas.Clear);
                }
                if (l.CardPalette[card] >= 0) g.ScreenPalette = l.CardPalette[card];
                uint deadline = g.Clock.Ticks + (uint)l.CardTicks[card];
                Draw(g, l.Card + card, l.CardAt[card]);
                g.PaletteFadesIn++;                                     // pal_fade_in
                var esc = new Out<int>();
                yield return Request.Call(StandOrEscape(g, deadline, esc));
                skipped = esc.Value != 0;
            }
            yield return Request.Call(FadeOut(g));
            page.Fill(IndexedCanvas.Clear);
            g.ScreenPalette = l.TitlePalette;
            if (!skipped)
            {
                uint deadline = g.Clock.Ticks + (uint)l.BackgroundTicks;
                Draw(g, l.Background, (0, 0));
                g.PaletteFadesIn++;
                var esc = new Out<int>();
                yield return Request.Call(StandOrEscape(g, deadline, esc));
                skipped = esc.Value != 0;
            }
            if (!skipped) yield return Request.Call(AnimateLogo(g, l));
            else MusicPlayer.Stop(g);                                   // snd_music_stop
        }

        // The wait of a card: until the deadline, Escape peeked ends it at once (escaped gets 1).
        static IEnumerable<Request> StandOrEscape(GameState g, uint deadline, Out<int> escaped)
        {
            while ((int)(deadline - g.Clock.Ticks) > 0)
            {
                if (Keyboard.NextEvent(g, false) == KeyEscape)
                {
                    escaped.Value = 1;
                    yield break;
                }
                yield return Request.Frame(1);
            }
        }

        /// <summary>
        /// The logo's flight: in <see cref="TitleLayout.LogoSteps"/> steps each piece goes from its start corner towards its
        /// end corner, along its one axis, by (distance × step + steps / 2) / steps, over the background.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/frontend.c", "front_animate_title_logo")]
        [NotOriginal(NotOriginalKind.Addition, "each step stands one frame of the game's main loop (GameState.FrameTicks); the original flipped its pages as fast as it drew")]
        public static IEnumerable<Request> AnimateLogo(GameState g, TitleLayout l)
        {
            int steps = l.LogoSteps;
            for (int step = 1; step <= steps; step++)
            {
                g.Screen.Full.Fill(IndexedCanvas.Clear);
                Draw(g, l.Background, (0, 0));
                for (int piece = 0; piece < l.LogoStart.Length; piece++) Draw(g, l.Logo + piece, LogoAt(l, piece, step));
                yield return Request.Frame(g.FrameTicks);               // gfx_set_show_page
            }
        }

        /// <summary>Where logo piece <paramref name="piece"/> stands at step <paramref name="step"/> of its flight (g_title_logo_cur).</summary>
        public static (int Col, int Row) LogoAt(TitleLayout l, int piece, int step)
        {
            var (sc, sr) = l.LogoStart[piece];
            var (ec, er) = l.LogoEnd[piece];
            int steps = l.LogoSteps, half = steps / 2;
            int col = sc + Math.Sign(ec - sc) * ((Math.Abs(sc - ec) * step + half) / steps);
            int row = sr + Math.Sign(er - sr) * ((Math.Abs(sr - er) * step + half) / steps);
            return (col, row);
        }

        /// <summary>The finished title: the background, the four logo pieces at their end corners and the version text.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/frontend.c", "front_draw_title_screen")]
        public static void DrawTitle(GameState g, TitleLayout l)
        {
            var page = g.Screen.FullOpen ? g.Screen.Full : g.Screen.OpenFull();
            page.Fill(IndexedCanvas.Clear);
            Draw(g, l.Background, (0, 0));
            for (int piece = 0; piece < l.LogoEnd.Length; piece++) Draw(g, l.Logo + piece, l.LogoEnd[piece]);
            var font = g.Art?.Font(l.VersionFont);
            if (font != null) page.Text(font, g.Phrase(l.Version), 0, 0);
            g.Screen.Version++;
        }

        /// <summary>
        /// The title menu: the title drawn, then the entry whose rows the pointer is in is lit (picked by the row alone,
        /// <see cref="TitleLayout.Items"/>), and a press runs the entry lit: the intro film again and the title anew;
        /// a game loaded through <see cref="GameLoad.FromTitle"/> (<paramref name="choice"/> gets <see cref="Load"/>), else the title
        /// anew; the creation (<see cref="Create"/>) or the end (<see cref="Quit"/>), each after the screen faded out.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/frontend.c", "front_title_menu")]
        [OriginalBugKept("DF-E84", "found in the fork's reading, not in revenloft-re's list: the entry is picked by the screen row alone, with no column and no upper bound, so the pointer anywhere above the menu panel lights the intro and a press there plays it again " +
                                   "(Thomas, 19.12.2026: as the original, marked)", "src/game/ui/frontend.c:269-271")]
        [NotOriginal(NotOriginalKind.Addition, "create and quit return the choice to the caller, who starts the creation or ends the program (game_exit(10), game_exit(0)); the original left the program here")]
        [NotOriginal(NotOriginalKind.Addition, "the original polls the mouse without pause; each pass waits a tick")]
        [NotOriginal(NotOriginalKind.Placeholder, "the pointer's shapes are not recoloured for the title's palette (front_recolour_cursor, B550, B1101): the presentation draws the pointer in its own colours")]
        public static IEnumerable<Request> Menu(GameState g, TitleLayout l, Func<GameState, Out<int>, IEnumerable<Request>> load, Out<int> choice)
        {
            int selected = -1, lastRow = -1, lastCol = -1;
            DrawTitle(g, l);
            for (;;)
            {
                if (Mouse.PollButtons(g) != 0)
                {
                    switch (selected)
                    {
                        case Intro:
                            if (g.Story != null) yield return Request.Call(g.Story.PlayScene(l.IntroFilm));
                            g.PaletteFadesOut++;                                // the palette blacked at once (memset, gfx_set_palette)
                            g.ScreenPalette = l.TitlePalette;
                            DrawTitle(g, l);
                            selected = -1;
                            g.PaletteFadesIn++;
                            yield return Request.Frame(FadeTicks);
                            break;
                        case Load:
                        {
                            var loaded = new Out<int>();
                            yield return Request.Call(GameLoad.FromTitle(g, load, ToSaves(g, l), loaded));
                            if (loaded.Value == GameLoad.WentBack) break;
                            if (loaded.Value != 0)
                            {
                                g.Screen.CloseFull();
                                g.ScreenPalette = SpellBookScreen.NoPalette;
                                choice.Value = Load;
                                yield break;
                            }
                            yield return Request.Call(FadeOut(g));
                            g.ScreenPalette = l.TitlePalette;
                            DrawTitle(g, l);
                            g.PaletteFadesIn++;
                            yield return Request.Frame(FadeTicks);
                            break;
                        }
                        case Create:
                        case Quit:
                            yield return Request.Call(FadeOut(g));
                            if (selected == Quit) MusicPlayer.Stop(g);                          // snd_music_stop
                            choice.Value = selected;
                            yield break;
                    }
                }
                int row = g.Input.PointerRow, col = g.Input.PointerCol;
                if (row != lastRow || col != lastCol)
                {
                    lastRow = row;
                    lastCol = col;
                    int hover = ItemAt(l, row);
                    if (hover != selected)
                    {
                        var (pc, pr) = l.LogoEnd[l.MenuPanel];
                        Draw(g, l.Logo + l.MenuPanel, (pc, pr));
                        if (hover >= 0) Draw(g, l.Highlight + hover, (l.Items[hover].Col, l.Items[hover].Row));
                        g.Screen.Version++;
                        selected = hover;
                    }
                }
                yield return Request.Frame(1);
            }
        }

        /// <summary>
        /// The path of the save a new game starts from (<see cref="TitleLayout.StartSaveFile"/> in the game's folders, else
        /// <see cref="TitleLayout.StartSaveFolder"/>'s save file beside the game's INIT); null when neither is there.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "a new game starts from the game copy's own save, never from a save folder the player may have saved over (the stage's lead, 19.12.2026); the original builds it from the program's values")]
        public static string FindStartSave(string game, string overrideFolder, TitleLayout l)
        {
            string path = l.StartSaveFile.Length > 0 ? DataPaths.Resolve(game, l.StartSaveFile, overrideFolder, out _) : null;
            if (path != null || l.StartSaveFolder.Length == 0) return path;
            string init = DataPaths.Resolve(game, "INIT", overrideFolder, out _);
            if (init == null) return null;
            foreach (var dir in System.IO.Directory.GetDirectories(System.IO.Path.GetDirectoryName(init)))
                if (string.Equals(System.IO.Path.GetFileName(dir), l.StartSaveFolder, StringComparison.OrdinalIgnoreCase))
                    return DataPaths.FindFile(new[] { dir }, l.StartSaveFile.Length > 0 ? l.StartSaveFile : "SAVE.DAT");
            // a game whose installed files lie apart from its saves
            foreach (string save in DataPaths.SaveFiles(init, DataPaths.Folders(game, overrideFolder)))
                if (string.Equals(System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(save)), l.StartSaveFolder, StringComparison.OrdinalIgnoreCase)) return save;
            return null;
        }

        /// <summary>The entry a pointer in screen row <paramref name="row"/> picks: the first whose last row is not above it; -1 below the last.</summary>
        public static int ItemAt(TitleLayout l, int row)
        {
            for (int item = 0; item < l.Items.Length; item++)
                if (row <= l.Items[item].LastRow) return item;
            return -1;
        }

        /// <summary>The fades' length (<see cref="SpellBookScreen.FadeTicks"/>).</summary>
        public const int FadeTicks = SpellBookScreen.FadeTicks;

        // The title goes dark, and the saves' screen has its palette.
        static IEnumerable<Request> ToSaves(GameState g, TitleLayout l)
        {
            yield return Request.Call(FadeOut(g));
            g.Screen.Full.Fill(IndexedCanvas.Clear);         // gfx_clear_both_pages
            g.Screen.Version++;
            ShowPalette(g, l.FilmPalette);                      // pal_load(0), gfx_set_palette
        }

        // pal_fade_out: the screen goes dark over the fade's ticks.
        static IEnumerable<Request> FadeOut(GameState g)
        {
            g.PaletteFadesOut++;
            yield return Request.Frame(FadeTicks);
        }

        /// <summary>
        /// The screen's palette set at once (pal_load, gfx_set_palette): COLORS entry <paramref name="palette"/>; on a
        /// dark screen (as many fades out as in) it shows as a fade in.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the presentation's cover lifts only with a fade in, so a palette set at once on a dark screen counts as one")]
        public static void ShowPalette(GameState g, int palette)
        {
            g.ScreenPalette = palette;
            if (g.PaletteFadesOut >= g.PaletteFadesIn) g.PaletteFadesIn = g.PaletteFadesOut + 1;
        }

        // gfx_draw_resource_picture(row, col, HUD base + entry, 0) on the whole screen
        static void Draw(GameState g, int entry, (int Col, int Row) at)
        {
            var art = g.Art;
            if (art == null || art.HudBase < 0) return;
            g.Screen.Full.Draw(art.Sprite(0, art.HudBase + entry, 0), at.Col, at.Row);
            g.Screen.Version++;
        }
    }
}
