// SPDX-License-Identifier: GPL-3.0-only
// The engine's menu over the play screen, the same in every game: Escape opens and closes it while the game's clock stands.
// Here is what it does; the presentation draws it from MenuOverlayState and tells by InputKind.Overlay what was chosen.
// In PlayStyle.Original the game's own menu (GameMenu, or GameState.OwnMenu's panel) is there instead.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>What the menu shows; none while it is closed and while an entry of it runs.</summary>
    public enum OverlayPage { None, Main, Options, Load, Save, Keys }

    /// <summary>A slot of the saves as the menu shows it: its name and when it was written, null for an empty one.</summary>
    public readonly struct OverlaySlot
    {
        public readonly string Name;
        public readonly DateTime? SavedAt;
        public bool Empty => SavedAt == null;
        public OverlaySlot(string name, DateTime? savedAt) { Name = name; SavedAt = savedAt; }
    }

    /// <summary>The open menu, for the presentation to draw, and what was chosen in it.</summary>
    public sealed class MenuOverlayState
    {
        public OverlayPage Page;
        /// <summary>Which entries do something now: a member who prays or memorizes, a map, a save to load. Found when the menu opens.</summary>
        public bool CanPray, CanMemorize, CanMap, CanLoad;
        /// <summary>The slots by number, 0 the quick save, 11 to 13 the saves the game made by itself; read when the page for loading or saving opens.</summary>
        public OverlaySlot[] Slots = Array.Empty<OverlaySlot>();
        /// <summary>The slot on each line of the page: for loading the quick save, the saves the game made by itself, newest first, and the player's ten; for saving the ten.</summary>
        public int[] Lines = Array.Empty<int>();
        /// <summary>The slot whose name is being typed, 0 for none, and the name so far.</summary>
        public int Naming;
        public string Name = "";
        /// <summary>What was chosen and not yet done (<see cref="InputKind.Overlay"/>).</summary>
        public readonly Queue<InputEvent> Choices = new Queue<InputEvent>();
    }

    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: one menu for the three games over the darkened world, on Escape; in PlayStyle.Original each game keeps its own")]
    public static class MenuOverlay
    {
        /// <summary>What can be chosen besides the entries of <see cref="GameMenu"/>: close the menu; back, as by Escape; an option's new value; a slot.</summary>
        public const int Resume = 8, Back = 9, Option = 10, Slot = 11;
        // The first page's keys, the quick save's and the quick load's as in the game.
        const int QuickSave = 12, QuickLoad = 13;
        /// <summary>On the page of the options: the page of the keys, which is the presentation's; back leads to the options.</summary>
        public const int Keys = 14;

        /// <summary>For the main loops, right after their frame: Escape opens the game's menu, except in <see cref="PlayStyle.Original"/>.</summary>
        public static IEnumerable<Request> OnEscape(GameState g)
        {
            if (g.OwnMenu != null && Keyboard.Back(g)) yield return Request.Call(g.OwnMenu(g));
        }

        /// <summary>
        /// The menu until it is closed: Escape goes back from a page and closes the first one, and so does every entry that was
        /// run (<see cref="GameMenu.RunEntry"/>, <paramref name="refusesRest"/> as there). The clock stands meanwhile; what was
        /// pressed in the menu does nothing in the world after it, and a captured mouse is captured again.
        /// </summary>
        public static IEnumerable<Request> Run(GameState g, Func<GameState, Out<int>, IEnumerable<Request>> refusesRest)
        {
            var o = g.Overlay;
            bool captured = g.Input.PointerMode == 0;
            if (captured) Mouse.ToggleCapture(g);
            Ticks.Push(g, 0);
            int savedScreen = g.UiScreen;
            g.UiScreen = GameMenu.Screen;
            g.MenuOpen = true;
            o.Choices.Clear();
            o.Naming = 0;                   // the slot saved or loaded last stays there
            Look(g);
            o.Page = OverlayPage.Main;
            var chosen = new Out<int>();
            yield return Request.Call(Pages(g, chosen));
            o.Page = OverlayPage.None;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);        // the click that chose it
            if (chosen.Value == GameMenu.Load) yield return Request.Call(Load(g));
            else if (chosen.Value == GameMenu.Save) yield return Request.Call(Save(g));
            else if (chosen.Value == QuickSave) yield return Request.Call(SaveScreens.QuickSave(g));
            else if (chosen.Value == QuickLoad) yield return Request.Call(SaveScreens.QuickLoad(g));
            else if (chosen.Value != Resume) yield return Request.Call(GameMenu.RunEntry(g, chosen.Value, refusesRest));
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            Keyboard.TakeSpace(g);
            Keyboard.Drain(g);
            g.PauseRequested = 0;
            g.MenuRequest = 0;
            g.Motion.IntentA = -1;          // the arrow keys moved in the menu, not the party
            WorldClicks.Flush(g);
            g.UiScreen = savedScreen;
            Ticks.Pop(g);
            g.MenuOpen = false;
            if (captured && g.Input.PointerMode != 0) Mouse.ToggleCapture(g);
        }

        // The pages until something is chosen that ends the menu: an entry to run, Load or Save with the slot in o.Naming, or Resume.
        static IEnumerable<Request> Pages(GameState g, Out<int> chosen)
        {
            var o = g.Overlay;
            NameEditor editor = null;
            var key = new Out<int>();
            bool changed = false;
            Keyboard.Take(g);           // one still held from the game is no key of the menu's
            try
            {
                for (;;)
                {
                    if (editor == null) yield return Request.Frame(1);
                    else yield return Request.WaitInput(InputMask.Key, 1, key);
                    Keyboard.Drain(g);
                    if (editor != null && key.Value != 0)
                    {
                        int done = editor.Key(key.Value);
                        key.Value = 0;
                        o.Name = editor.Text;
                        if (done == NameEditor.Entered && o.Name.Trim() != "")
                        {
                            chosen.Value = GameMenu.Save;
                            yield break;
                        }
                        if (done == NameEditor.Escaped) editor = StopNaming(g);
                    }
                    if (o.Page == OverlayPage.Main)
                    {
                        int code = Keyboard.Peek(g);
                        Keyboard.Take(g);
                        if (code == 0x53 || code == 0x52 && Keyboard.ShiftState(g, Keyboard.ShiftLeft | Keyboard.ShiftRight) != 0)
                        {
                            chosen.Value = code == 0x53 ? QuickSave : QuickLoad;
                            yield break;
                        }
                    }
                    bool back = Keyboard.TakeEscape(g);
                    while (!back && o.Choices.Count > 0)
                    {
                        var e = o.Choices.Dequeue();
                        if (e.Code == Back && editor != null) editor = StopNaming(g);
                        else if (e.Code == Back) back = true;
                        else if (e.Code == Option && o.Page == OverlayPage.Options)
                        {
                            if (OptionsScreen.ValueOf(g, e.X) == e.Y) continue;
                            OptionsScreen.Set(g, g.OptionsLayout, e.X, e.Y);
                            changed = true;
                            if (e.X == OptionsScreen.Distancing)
                            {
                                yield return Request.Call(ShowView(g));
                                back = Keyboard.TakeEscape(g);
                            }
                        }
                        else if (e.Code == Keys && o.Page == OverlayPage.Options) o.Page = OverlayPage.Keys;
                        else if (e.Code == Slot && o.Page == OverlayPage.Load && !o.Slots[e.X].Empty)
                        {
                            o.Naming = e.X;
                            chosen.Value = GameMenu.Load;
                            yield break;
                        }
                        else if (e.Code == Slot && o.Page == OverlayPage.Save && e.X >= SaveGames.FirstSlot && e.X <= SaveGames.LastSlot)
                        {
                            o.Naming = e.X;
                            o.Name = o.Slots[e.X].Name;
                            editor = Editor(g, o.Name);
                            TextEntry.Begin(g);
                        }
                        else if (o.Page != OverlayPage.Main) continue;
                        else if (e.Code == GameMenu.Options && g.OptionsLayout != null) o.Page = OverlayPage.Options;
                        else if (e.Code == GameMenu.Load && o.CanLoad) OpenSlots(g, OverlayPage.Load);
                        else if (e.Code == GameMenu.Save && g.SaveStore != null) OpenSlots(g, OverlayPage.Save);
                        else if (e.Code != GameMenu.Options && e.Code != GameMenu.Load && e.Code != GameMenu.Save && e.Code <= Resume)
                        {
                            chosen.Value = e.Code;
                            yield break;
                        }
                    }
                    if (!back) continue;
                    if (o.Page == OverlayPage.Main)
                    {
                        chosen.Value = Resume;
                        yield break;
                    }
                    if (o.Page == OverlayPage.Keys)
                    {
                        o.Choices.Clear();
                        o.Page = OverlayPage.Options;
                        continue;
                    }
                    editor = StopNaming(g);
                    if (changed) SaveOptions(g);
                    changed = false;
                    o.Choices.Clear();
                    o.Page = OverlayPage.Main;
                }
            }
            finally
            {
                TextEntry.End(g);           // on every way out, or the game's keys stay off
            }
        }

        // What can be chosen: found once, the clock stands. Resting is never refused here: the game says itself why not.
        static void Look(GameState g)
        {
            var o = g.Overlay;
            o.CanPray = o.CanMemorize = o.CanLoad = false;
            for (int m = 0; m < GameState.PartySize; m++)
            {
                if (g.Party[m] == null) continue;
                o.CanPray |= SpellBooks.CasterSlot(g, SpellBooks.Priest, m) >= 0;
                o.CanMemorize |= SpellBooks.CasterSlot(g, SpellBooks.Mage, m) >= 0;
            }
            o.CanMap = g.Automap.Layout != null;
            for (int slot = SaveGames.QuickSlot; g.SaveStore != null && slot <= SaveGames.LastAuto; slot++) o.CanLoad |= g.SaveStore.Exists(slot);
        }

        static void OpenSlots(GameState g, OverlayPage page)
        {
            var o = g.Overlay;
            o.Slots = new OverlaySlot[SaveGames.LastAuto + 1];
            for (int slot = 0; slot < o.Slots.Length; slot++) o.Slots[slot] = new OverlaySlot(SaveGames.SlotName(g.SaveStore, slot), g.SaveStore.SavedAt(slot));
            o.Lines = page == OverlayPage.Load ? LoadLines(o.Slots) : Enumerable.Range(SaveGames.FirstSlot, SaveGames.LastSlot).ToArray();
            o.Naming = 0;
            o.Page = page;
        }

        static int[] LoadLines(OverlaySlot[] slots)
        {
            var own = Enumerable.Range(SaveGames.FirstSlot, SaveGames.LastSlot);
            var autosaves = Enumerable.Range(SaveGames.FirstAuto, SaveGames.LastAuto - SaveGames.FirstAuto + 1).Where(slot => !slots[slot].Empty)
                                      .OrderByDescending(slot => slots[slot].SavedAt.Value.ToUniversalTime());
            return new[] { SaveGames.QuickSlot }.Concat(autosaves).Concat(own).ToArray();
        }

        /// <summary>
        /// The page for loading where no game runs, on the title and after a defeat: <paramref name="slot"/> gets the save chosen,
        /// -1 when the player goes back. The caller loads it.
        /// </summary>
        public static IEnumerable<Request> PickSave(GameState g, Out<int> slot)
        {
            var o = g.Overlay;
            bool menu = g.MenuOpen;
            g.MenuOpen = true;              // the pointer is free
            slot.Value = -1;
            o.Choices.Clear();
            OpenSlots(g, OverlayPage.Load);
            Keyboard.TakeEscape(g);         // pressed before the page
            for (bool back = false; !back && slot.Value < 0;)
            {
                yield return Request.Frame(1);
                Keyboard.Drain(g);
                back = Keyboard.TakeEscape(g);
                while (!back && slot.Value < 0 && o.Choices.Count > 0)
                {
                    var e = o.Choices.Dequeue();
                    if (e.Code == Back) back = true;
                    else if (e.Code == Slot && !o.Slots[e.X].Empty) slot.Value = e.X;
                }
            }
            o.Page = OverlayPage.None;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);        // the click that chose it
            Keyboard.Take(g);
            g.MenuOpen = menu;
        }

        static NameEditor Editor(GameState g, string name)
        {
            var l = g.SaveScreen;
            var font = g.Art?.Font(l.Font);
            return new NameEditor(name, l.MaxChars, l.MaxWidth, s => TextWrap.Measure(font, s));
        }

        static NameEditor StopNaming(GameState g)
        {
            TextEntry.End(g);
            g.Overlay.Naming = 0;
            return null;
        }

        static void SaveOptions(GameState g)
        {
            if (g.Options.Store != null && !OptionsFile.Save(g)) g.PostMessage(g.Phrase(g.OptionsLayout.SaveFailed));
        }

        // One frame of the view with the world standing, to show what an option changed in it.
        static IEnumerable<Request> ShowView(GameState g)
        {
            int active = g.WorldActive;
            g.WorldActive = 0;
            yield return Request.Call(ViewRedraw.Redraw(g));
            g.WorldActive = active;
            g.UiScreen = GameMenu.Screen;
        }

        static IEnumerable<Request> Load(GameState g)
        {
            var loaded = new Out<bool>();
            yield return Request.Call(SaveGames.Load(g, g.SaveStore, g.Overlay.Naming, loaded));
            if (!loaded.Value) yield return Request.Call(MessagePanel.Show(g, g.Phrase(g.SaveScreen.RestoreFailed)));
            yield return Request.Call(ViewRedraw.Redraw(g));
        }

        static IEnumerable<Request> Save(GameState g)
        {
            if (SaveGames.Save(g, g.SaveStore, g.Overlay.Naming, g.Overlay.Name)) yield break;
            yield return Request.Call(MessagePanel.Show(g, g.Phrase(g.SaveScreen.SaveFailed)));
            yield return Request.Call(ViewRedraw.Redraw(g));
        }
    }
}
