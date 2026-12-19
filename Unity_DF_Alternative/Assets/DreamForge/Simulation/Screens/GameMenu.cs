// SPDX-License-Identifier: GPL-3.0-only
// The game menu (revenloft-re src/game/ui/menu.c, game_menu): a strip of eight entries along the top of the screen,
// open while the pointer stays in it, the game clock standing. The entry under the pointer is lit; a click runs it: the
// rest, the priests' and the mages' spell book screens, and for each other entry its own method (what stands in there
// for a screen not ported yet, its attributes say). The strip is drawn on the page over the play screen.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>The game menu's pictures, places and words (menu.c, menu_data.c); the game brings them (SpellTables.Menu).</summary>
    public sealed class GameMenuLayout
    {
        /// <summary>The RES0 entry past the HUD base of an entry's picture: picture 0 up, 1 under the pointer, 2 pressed.</summary>
        public int Picture;
        /// <summary>The columns of one entry (MENU_ROW_HEIGHT), the strip's rows (the menu stays while the pointer is above them), the words' row, their font.</summary>
        public int EntryCols = 1, StripRows, TextRow, Font;
        /// <summary>The entries' words, in the order of the entries (g_menu_entries).</summary>
        public string[] Entries = Array.Empty<string>();
        // ==== Stage "title, menus and character creation", areas 1 and 2 (begin) ====
        /// <summary>The quit entry's question (g_quit_prompt).</summary>
        public string QuitPrompt = "";
        /// <summary>The options entry's screen (OptionsScreen); null: the entry shows nothing.</summary>
        public OptionsLayout Options;
        // ==== Stage "title, menus and character creation", areas 1 and 2 (end) ====
    }

    public static class GameMenu
    {
        /// <summary>The entries (MENU_REST .. MENU_OPTIONS).</summary>
        public const int Rest = 0, Pray = 1, Memorize = 2, Automap = 3, Load = 4, Save = 5, Quit = 6, Options = 7;
        /// <summary>The screen on show while the menu runs (g_ui_screen = 3).</summary>
        public const int Screen = 3;
        /// <summary>An entry's pictures: up, under the pointer, pressed.</summary>
        public const int Up = 0, Lit = 1, Pressed = 2;

        /// <summary>
        /// The game menu, when the pointer is in the strip (else only the request is cleared): the clock stands, the
        /// entries are drawn with the one under the pointer lit, which follows the pointer; a click presses the entry under
        /// the pointer and runs it. Rest: the rest (<see cref="Simulation.Rest.Party"/>), then the buttons polled until let
        /// go. Pray, memorize: the held item put away, the priest or mage screen (<see cref="SpellBookScreen"/>), and when
        /// it was shown the view drawn again and the level's palette faded in. Each other entry: its own method, after
        /// which the strip is drawn again. The menu ends when the pointer leaves the strip: the strip goes, the
        /// queued clicks are dropped, the screen and the clock are as before.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "game_menu")]
        [NotOriginal(NotOriginalKind.Addition, "the strip is drawn on the page over the play screen (ScreenLayers.OpenPage) and the page closes on leaving it; " +
                                               "a question or screen that takes the page (the rest's questions, the spell book screens, what the other entries show) leaves the strip to be drawn again (after the rest, when it took it); " +
                                               "the original grabbed the screen under the strip and put it back")]
        [NotOriginal(NotOriginalKind.Addition, "the original polls without pause; each pass with no button held waits a tick, and a pray or memorize click with no caster too (the original spun while the button stayed held)")]
        [NotOriginal(NotOriginalKind.Addition, "the menu is open for the presentation (GameState.MenuOpen) while it runs")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's menu layout (SpellTables.Menu) there is no menu: only the request is cleared")]
        public static IEnumerable<Request> Run(GameState g)
        {
            var l = g.Spells.Menu;
            if (l == null || g.Input.PointerRow >= l.StripRows)
            {
                g.MenuRequest = 0;
                yield break;
            }
            Ticks.Push(g, 0);
            int savedScreen = g.UiScreen;
            g.UiScreen = Screen;
            g.MenuOpen = true;
            bool redraw = true;
            int highlighted = 0;
            while (g.Input.PointerRow < l.StripRows)
            {
                if (redraw)
                {
                    if (!g.Screen.PageOpen) g.Screen.OpenPage();
                    highlighted = EntryAt(g, l);
                    for (int entry = 0; entry < l.Entries.Length; entry++) DrawEntry(g, l, entry, highlighted == entry ? Lit : Up);
                    redraw = false;
                }
                while (Mouse.PollButtons(g) == 0 && g.Input.PointerRow < l.StripRows)
                {
                    int hover = EntryAt(g, l);
                    if (hover != highlighted)
                    {
                        int previous = highlighted;
                        highlighted = hover;
                        DrawEntry(g, l, previous, Up);
                        DrawEntry(g, l, hover, Lit);
                    }
                    yield return Request.Frame(1);
                }
                if (Mouse.PollButtons(g) == 0) continue;
                int before = highlighted;
                highlighted = EntryAt(g, l);
                DrawEntry(g, l, before, Up);
                DrawEntry(g, l, highlighted, Pressed);
                switch (EntryAt(g, l))
                {
                    case Rest:
                        yield return Request.Call(Simulation.Rest.Party(g));
                        while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                        if (!g.Screen.PageOpen) redraw = true;          // a question of the rest took the page
                        break;
                    case Pray:
                    case Memorize:
                    {
                        g.SpellBook.Bright = false;
                        int heldItem = g.HeldItem, heldFlag = g.HeldFlag;
                        g.SetHeldItem(-1, 0);
                        var shown = new Out<int>();
                        if (highlighted == Pray) yield return Request.Call(SpellBookScreen.ScreenPriest(g, shown));
                        else yield return Request.Call(SpellBookScreen.ScreenMage(g, shown));
                        if (shown.Value != 0)
                        {
                            yield return Request.Call(ViewRedraw.Redraw(g));
                            g.ScreenPalette = SpellBookScreen.NoPalette;    // pal_load(g_palette_set)
                            g.PaletteFadesIn++;
                            redraw = true;
                            yield return Request.Frame(SpellBookScreen.FadeTicks);
                        }
                        else yield return Request.Frame(1);
                        g.SetHeldItem(heldItem, heldFlag);
                        break;
                    }
                    case Load:
                        yield return Request.Call(LoadEntry(g));
                        redraw = true;
                        break;
                    case Automap:
                        yield return Request.Call(AutomapEntry(g, l));
                        redraw = true;
                        break;
                    case Save:
                        yield return Request.Call(SaveEntry(g, l));
                        redraw = true;
                        break;
                    case Quit:
                        yield return Request.Call(QuitEntry(g, l));
                        redraw = true;
                        break;
                    case Options:
                        yield return Request.Call(OptionsEntry(g, l));
                        redraw = true;
                        break;
                }
            }
            g.Screen.ClosePage();
            WorldClicks.Flush(g);                                       // ui_click_flush
            g.MenuRequest = 0;
            g.UiScreen = savedScreen;
            Ticks.Pop(g);
            g.PauseRequested = 0;
            g.MenuOpen = false;
        }

        // The automap entry: a placard with the entry's word; the view is not drawn again after it.
        [NotOriginal(NotOriginalKind.Placeholder, "a placard with the entry's word stands in for the automap (automap_screen is not ported); " +
                                                  "the original's automap draws its stone tiles from the game's random numbers (automap_screen), " +
                                                  "the placard from its own (ScreenLayers.PlacardTiles), so after it the game's random numbers run otherwise than the original's")]
        static IEnumerable<Request> AutomapEntry(GameState g, GameMenuLayout l)
        {
            yield return Request.Call(Placard.Show(g, Automap < l.Entries.Length ? l.Entries[Automap] : ""));
        }

        // The load entry: the load screen (SlotScreenEntry).
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "game_menu")]
        static IEnumerable<Request> LoadEntry(GameState g) =>
            SlotScreenEntry(g, (layout, result) => SaveScreens.Load(g, layout, g.SaveStore, result), layout => layout.RestoreFailed);

        // The save entry: the save screen (SlotScreenEntry); the level needs no storing first: every visited level lives in GameState.Levels.
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "game_menu")]
        [NotOriginal(NotOriginalKind.Addition, "the level is not written to the work folder first (level_save_work) and its saving not inhibited: the levels live in GameState.Levels and are written with the save")]
        static IEnumerable<Request> SaveEntry(GameState g, GameMenuLayout l) =>
            SlotScreenEntry(g, (layout, result) => SaveScreens.Save(g, layout, g.SaveStore, result), layout => layout.SaveFailed);

        // The load and save entries: the screen, a failure said over it on the message panel, the view drawn again; then
        // the buttons let go.
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "game_menu")]
        [NotOriginal(NotOriginalKind.Addition, "the strip goes while the screen stands (the page closes) and is drawn again after it; without the game's save layout (GameState.SaveScreen) or slots (GameState.SaveStore) the entry only waits for the buttons to be let go")]
        [OriginalBug("DF-E70", "a button still held when the screen ended (a right click, or the click that loaded a slot whose button lies in the strip's rows) ran the entry under the pointer at once after the view was drawn again (the fork's find, from the code)",
                     "the buttons are let go first, as after the rest", "src/game/ui/menu.c:491-509")]
        static IEnumerable<Request> SlotScreenEntry(GameState g, Func<SaveScreenLayout, Out<int>, IEnumerable<Request>> screen, Func<SaveScreenLayout, string> failed)
        {
            var layout = g.SaveScreen;
            if (layout != null && g.SaveStore != null)
            {
                g.Screen.ClosePage();
                var result = new Out<int>();
                yield return Request.Call(screen(layout, result));
                if (result.Value == SaveScreens.Failed) yield return Request.Call(MessagePanel.Show(g, failed(layout)));
                g.Screen.CloseFull();
                yield return Request.Call(ViewRedraw.Redraw(g));
            }
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
        }

        // The quit entry: the game's quit question (GameMenuLayout.QuitPrompt); yes ends the program (game_exit(-1)), no draws the view again.
        static IEnumerable<Request> QuitEntry(GameState g, GameMenuLayout l)
        {
            var answer = new Out<int>();
            yield return Request.Call(ConfirmDialog.Ask(g, l.QuitPrompt, answer));
            if (answer.Value != 0)
            {
                yield return Request.Call(GameExit.Run(g, -1));
                yield break;
            }
            yield return Request.Call(ViewRedraw.Redraw(g));
        }

        // The options entry: the options screen, the options written to the options file, then the view drawn again.
        [NotOriginal(NotOriginalKind.Placeholder, "when the options cannot be written, the message stands on the message line (GameState.PostMessage) instead of the timed message box at the top of the screen (ui_msgbox)")]
        [NotOriginal(NotOriginalKind.Addition, "without a place for the options file (GameOptions.Store) nothing is written and nothing said; without the game's options layout (GameMenuLayout.Options) no screen is shown")]
        static IEnumerable<Request> OptionsEntry(GameState g, GameMenuLayout l)
        {
            if (l.Options != null) yield return Request.Call(OptionsScreen.Run(g, l.Options));
            if (g.Options.Store != null && !OptionsFile.Save(g)) g.PostMessage(l.Options?.SaveFailed ?? "");
            yield return Request.Call(ViewRedraw.Redraw(g));
        }

        // The entry under the pointer.
        static int EntryAt(GameState g, GameMenuLayout l) => g.Input.PointerCol / l.EntryCols;

        // gfx_draw_res(picture, 0, entry * MENU_ROW_HEIGHT, HUD base + Picture, 0) and the entry's word centred over it.
        static void DrawEntry(GameState g, GameMenuLayout l, int entry, int picture)
        {
            if (entry < 0 || entry >= l.Entries.Length) return;
            var page = g.Screen.Page;
            var art = g.Art;
            if (art != null && art.HudBase >= 0) page.Draw(art.Sprite(0, art.HudBase + l.Picture, picture), entry * l.EntryCols, 0);
            var font = art?.Font(l.Font);
            string word = l.Entries[entry];
            if (font != null) page.Text(font, word, entry * l.EntryCols + ((l.EntryCols - TextWrap.Measure(font, word)) >> 1), l.TextRow);
            g.Screen.Version++;
        }
    }
}
