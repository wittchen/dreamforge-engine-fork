// SPDX-License-Identifier: GPL-3.0-only
// The game menu (Simulation/Screens/GameMenu, revenloft-re src/game/ui/menu.c game_menu; Thomas, 18.12.2026: the
// original's menu strip): each hook runs what only it runs (the rest, the priest's and the mage's spell book screens,
// the placard, the presentation's saves), and the main loop opens the menu on its request.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class GameMenuTests
    {
        static SpellTables T => StrahdSpells.Tables;

        // The test world with the game's tables, a party of four (member 1 a mage, the others fighters) and the
        // pointer on entry `entry` in the strip.
        static GameState World(int entry)
        {
            var g = TestWorld.New();
            g.Spells = T;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var c = g.Party[k] = new Character { Name = "P" + k };
                for (int i = 0; i < 3; i++) c.ClassIds[i] = -1;
                c.ClassIds[0] = k == 1 ? ItemRules.ClassMage : ItemRules.ClassFighter;
                c.Levels[0] = 5;
                c.Ability[3] = 15;
                for (int i = 0; i < c.Items.Length; i++) c.Items[i] = -1;
            }
            (g.Input.PointerRow, g.Input.PointerCol) = (10, entry * T.Menu.EntryCols + 5);
            return g;
        }

        // Runs the menu: `step` sets the input at each wait (its number from 1, the request); returns how many waits it had.
        static int RunMenu(GameState g, System.Action<int, Request> step)
        {
            var runner = new SequenceRunner(GameMenu.Run(g), g);
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, null))
            {
                if (++waits > 2000) Assert.Fail("the menu never ends");
                step(waits, r);
            }
            return waits;
        }

        // Press at the first wait; at the second let go and leave the strip.
        static void PressThenLeave(GameState g, int wait)
        {
            if (wait == 1) g.Input.Buttons = 1;
            else { g.Input.Buttons = 0; g.Input.PointerRow = 100; }
        }

        /// <summary>Rest runs the rest (here refused: level 0x1d east of column 0x41), the clock standing; leaving the strip ends the menu.</summary>
        [Test]
        public void RestRunsTheRest()
        {
            var g = World(GameMenu.Rest);
            g.Level = 0x1d;
            g.PartyX = 0x50 << 16;
            int running = -1;
            RunMenu(g, (w, r) => { if (w == 2) running = g.Clock.Running; PressThenLeave(g, w); });
            Assert.That((g.MessageText, running), Is.EqualTo((T.RestRefused, 0)), "the rest's refusal, the clock stood");
            Assert.That((g.MenuOpen, g.MenuRequest, g.Clock.Running, g.Screen.PageOpen, g.UiScreen), Is.EqualTo((false, 0, 1, false, 0)), "the menu ended");
        }

        // Clicks the book entry `entry`, then on the screen "done", then leaves the strip; `atWait` sees the state at each wait.
        static void RunBookEntry(GameState g, System.Action<Request> atWait)
        {
            bool pressed = false;
            RunMenu(g, (w, r) =>
            {
                atWait(r);
                if (g.Screen.FullOpen)
                {
                    if (r.WaitTicks == 1) (g.Input.Buttons, g.Input.PointerRow, g.Input.PointerCol) = (g.Input.Buttons ^ 1, 5, 5 + 0x42 * 4 + 1);
                }
                else if (!pressed) { g.Input.Buttons = 1; pressed = true; }
                else { g.Input.Buttons = 0; g.Input.PointerRow = 100; }
            });
        }

        /// <summary>
        /// Memorize shows the mage's screen, pray the priest's (member 2 a cleric), in its own palette, dimmed, without the
        /// menu's strip over it, until "done"; then the view is redrawn and the level's palette fades in.
        /// </summary>
        [TestCase(GameMenu.Memorize)]
        [TestCase(GameMenu.Pray)]
        public void TheBookEntriesShowTheirScreens(int entry)
        {
            var g = World(entry);
            g.Party[2].ClassIds[0] = ItemRules.ClassCleric;
            int palette = entry == GameMenu.Pray ? T.Book.PriestPalette : T.Book.MagePalette;
            bool seen = false;
            RunBookEntry(g, r => seen |= g.Screen.FullOpen && g.ScreenPalette == palette && g.ScreenPaletteDimmed && !g.Screen.PageOpen);
            Assert.That(seen, Is.True, "the entry's screen stood");
            Assert.That((g.Screen.FullOpen, g.ScreenPalette, g.PaletteFadesIn - g.PaletteFadesOut, g.MenuOpen), Is.EqualTo((false, SpellBookScreen.NoPalette, 0, false)), "back to the play screen, faded in");
        }

        /// <summary>The menu's strip stays while the play screen fades out for the spell book screen (book.c spellbook_draw_list: pal_fade_out before the list is shown); it goes when the list is shown.</summary>
        [Test]
        public void TheStripStaysWhileThePlayScreenFadesOut()
        {
            var g = World(GameMenu.Memorize);
            bool? stripInFade = null;
            RunBookEntry(g, r =>
            {
                if (stripInFade == null && g.Screen.FullOpen && g.ScreenPalette == SpellBookScreen.NoPalette && r.WaitTicks == SpellBookScreen.FadeTicks)
                    stripInFade = g.Screen.PageOpen;
            });
            Assert.That(stripInFade, Is.True, "the strip stood during the fade out");
        }

        /// <summary>Automap shows the map; a right click leaves it to the play screen, and the menu ends with the pointer off the strip.</summary>
        [Test]
        public void SmokeAutomapShowsTheMapAndLeavesToThePlayScreen()
        {
            var g = World(GameMenu.Automap);
            g.Automap.Layout = StrahdAutomap.Layout;
            g.Automap.IsAlly = StrahdAutomap.IsAlly;
            bool shown = false;
            RunMenu(g, (w, r) =>
            {
                g.Input.Buttons = w == 1 ? 1 : 0;
                if (shown || g.UiScreen != WorldClicks.ScreenAutomap) return;
                shown = g.Screen.FullOpen;
                g.Input.PointerRow = 100;
                var s = g.Input;
                s.ClickRing[s.ClickHead] = new ClickEvent(100, 300, 2);
                s.ClickHead = (s.ClickHead + 1) % InputState.ClickRingSize;
            });
            Assert.That(shown, Is.True, "the map was shown");
            Assert.That((g.MenuOpen, g.Screen.FullOpen, g.Screen.PageOpen, g.UiScreen), Is.EqualTo((false, false, false, WorldClicks.ScreenView)));
        }

        /// <summary>Load asks the presentation for its saves and waits until it answers.</summary>
        [Test]
        public void LoadWaitsForThePresentationsSaves()
        {
            var g = World(GameMenu.Load);
            int asked = 0;
            RunMenu(g, (w, r) =>
            {
                if (w == 1) g.Input.Buttons = 1;
                else if (g.LoadRequested && ++asked == 5) { g.LoadRequested = false; g.Input.Buttons = 0; g.Input.PointerRow = 100; }
            });
            Assert.That((asked, g.MenuOpen), Is.EqualTo((5, false)));
        }

        /// <summary>The main loop runs the menu when the pointer reached the top row: the strip stands and the clock stops until the pointer leaves it.</summary>
        [Test]
        public void TheMainLoopOpensTheMenu()
        {
            var g = World(GameMenu.Rest);
            g.MenuRequest = 1;
            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            var r = runner.Advance(0, null);
            for (int frames = 0; !g.MenuOpen && frames < 10; frames++) r = runner.Advance(r.WaitTicks, null);
            Assert.That((g.MenuOpen, g.UiScreen, g.Clock.Running, g.Screen.PageOpen), Is.EqualTo((true, GameMenu.Screen, 0, true)), "the menu runs");
            g.Input.PointerRow = 100;
            for (int frames = 0; g.MenuOpen && frames < 10; frames++) r = runner.Advance(r.WaitTicks, null);
            Assert.That((g.MenuOpen, g.MenuRequest, g.Clock.Running), Is.EqualTo((false, 0, 1)), "the menu ended");
        }
    }
}
