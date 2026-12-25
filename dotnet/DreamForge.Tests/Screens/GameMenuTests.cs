// SPDX-License-Identifier: GPL-3.0-only
// The game menu (Simulation/Screens/GameMenu, revenloft-re src/game/ui/menu.c game_menu; Thomas, 18.12.2026: the
// original's menu strip): the rest's hook runs what only it runs
// (load and save: SaveSlots/SaveEntriesTests), and the main loop opens the menu on its request.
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

        /// <summary>In the original's style the main loop runs the menu when the pointer reached the top row: the strip stands and the clock stops until the pointer leaves it.</summary>
        [Test]
        public void TheMainLoopOpensTheMenu()
        {
            var g = World(GameMenu.Rest);
            g.UseStyle(PlayStyle.Original);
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
