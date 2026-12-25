// SPDX-License-Identifier: GPL-3.0-only
// The game menu (revenloft-re src/game/ui/menu.c, game_menu): a strip of eight entries along the top of the screen,
// open while the pointer stays in it, the game clock standing. The entry under the pointer is lit; a click runs it: the
// rest, the priests' and the mages' spell book screens, and for each other entry its own method.
// The strip is drawn on the page over the play screen.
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
                        var shown = new Out<int>();
                        yield return Request.Call(BookEntry(g, highlighted == Pray, shown));
                        if (shown.Value != 0) redraw = true;
                        break;
                    }
                    case Load:
                        yield return Request.Call(SaveScreens.LoadEntry(g));
                        redraw = true;
                        break;
                    case Automap:
                        yield return Request.Call(AutomapEntry(g, l));
                        redraw = true;
                        break;
                    case Save:
                        yield return Request.Call(SaveScreens.SaveEntry(g));
                        redraw = true;
                        break;
                    case Quit:
                        yield return Request.Call(QuitEntry(g, g.Phrase(l.QuitPrompt)));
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

        /// <summary>A menu's pray and memorize entries: the book screen, the item on the pointer put aside meanwhile; <paramref name="shown"/> gets 0 when nobody has such a book.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "game_menu")]
        public static IEnumerable<Request> BookEntry(GameState g, bool pray, Out<int> shown)
        {
            g.SpellBook.Bright = false;
            int heldItem = g.HeldItem, heldFlag = g.HeldFlag, heldBonus = g.HeldBonus;
            g.SetHeldItem(-1, 0);
            if (pray) yield return Request.Call(SpellBookScreen.ScreenPriest(g, shown));
            else yield return Request.Call(SpellBookScreen.ScreenMage(g, shown));
            if (shown.Value != 0)
            {
                yield return Request.Call(ViewRedraw.Redraw(g));
                g.ScreenPalette = SpellBookScreen.NoPalette;    // pal_load(g_palette_set)
                g.PaletteFadesIn++;
                yield return Request.Frame(SpellBookScreen.FadeTicks);
            }
            else yield return Request.Frame(1);
            g.SetHeldItem(heldItem, heldFlag);
            g.HeldBonus = heldBonus;
        }

        /// <summary>
        /// Runs <paramref name="entry"/> as a menu's that stands apart from S's strip: the game's own refusal to rest
        /// (<paramref name="refusesRest"/>, null: none), its own options, its question before it quits.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "one way for the panel of the later games and the engine's menu over the play screen; without a map's layout the automap entry does nothing")]
        public static IEnumerable<Request> RunEntry(GameState g, int entry, Func<GameState, Out<int>, IEnumerable<Request>> refusesRest)
        {
            var l = g.Spells.Menu;
            switch (entry)
            {
                case Rest:
                    var refused = new Out<int>();
                    if (refusesRest != null) yield return Request.Call(refusesRest(g, refused));
                    if (refused.Value == 0) yield return Request.Call(Simulation.Rest.Party(g));
                    break;
                case Pray:
                case Memorize: yield return Request.Call(BookEntry(g, entry == Pray, new Out<int>())); break;
                case Automap: if (g.Automap.Layout != null) yield return Request.Call(AutomapScreen.Screen(g)); break;
                case Load: yield return Request.Call(SaveScreens.LoadEntry(g)); break;
                case Save: yield return Request.Call(SaveScreens.SaveEntry(g)); break;
                case Quit: yield return Request.Call(QuitEntry(g, l != null ? g.Phrase(l.QuitPrompt) : "Leave the game?")); break;
                case Options: if (g.OwnOptions != null) yield return Request.Call(g.OwnOptions(g)); break;
            }
        }

        // The automap entry: the automap screen, which draws the view again itself when it is left.
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "game_menu")]
        static IEnumerable<Request> AutomapEntry(GameState g, GameMenuLayout l)
        {
            yield return Request.Call(AutomapScreen.Screen(g));
        }

        /// <summary>A menu's quit entry: the game's quit question <paramref name="prompt"/>; yes ends the program (game_exit(-1)), no draws the view again.</summary>
        public static IEnumerable<Request> QuitEntry(GameState g, string prompt)
        {
            var answer = new Out<int>();
            yield return Request.Call(ConfirmDialog.Ask(g, prompt, answer, textFont: g.SaveScreen?.QuestionFont ?? ConfirmDialog.Font));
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
            if (g.Options.Store != null && !OptionsFile.Save(g)) g.PostMessage(g.Phrase(l.Options?.SaveFailed ?? ""));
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
            string word = g.Phrase(l.Entries[entry]);
            if (font != null) page.Text(font, word, entry * l.EntryCols + ((l.EntryCols - TextWrap.Measure(font, word)) >> 1), l.TextRow);
            g.Screen.Version++;
        }
    }
}
