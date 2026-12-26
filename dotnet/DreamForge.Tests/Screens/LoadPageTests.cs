// SPDX-License-Identifier: GPL-3.0-only
// The menu's page for loading (MenuOverlay): its lines with the saves the game made by itself, and the page on the three titles (GameLoad.FromTitle).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Creation;
using DreamForge.Tests.Menzo;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class LoadPageTests
    {
        static GameState Started(string game) =>
            game == "strahd" ? TestWorld.QuickStart() : game == "menzo" ? MenzoSaveTests.Started() : StoneProphetSaveTests.Started();

        /// <summary>For loading the quick save, the saves made by the game, newest first, and the ten; for saving the ten alone, and no choice writes another slot.</summary>
        [Test]
        public void TheLinesOfThePages()
        {
            var g = TestWorld.QuickStart();
            var store = new MemorySaveStore();
            g.SaveStore = store;
            var runner = new SequenceRunner(MenuOverlay.Run(g, null), g);
            runner.Advance(0, null);
            void Send(InputEvent e) { runner.Advance(1, new[] { e }); for (int i = 0; i < 3; i++) runner.Advance(1, null); }
            Assert.That(g.Overlay.CanLoad, Is.False);
            Send(InputEvent.Overlay(MenuOverlay.Resume, 0, 0));
            foreach (int slot in new[] { 12, 13 }) SaveGames.Save(g, store, slot, Autosave.Name);

            runner = new SequenceRunner(MenuOverlay.Run(g, null), g);
            runner.Advance(0, null);
            var ten = Enumerable.Range(1, 10);
            Assert.That(g.Overlay.CanLoad, Is.True, "a save of the game's alone");
            Send(InputEvent.Overlay(GameMenu.Load, 0, 0));
            Assert.That(g.Overlay.Lines, Is.EqualTo(new[] { 0, 13, 12 }.Concat(ten)));
            Send(InputEvent.Overlay(MenuOverlay.Back, 0, 0));
            Send(InputEvent.Overlay(GameMenu.Save, 0, 0));
            Assert.That(g.Overlay.Lines, Is.EqualTo(ten));
            Send(InputEvent.Overlay(MenuOverlay.Slot, 12, 0));
            Assert.That(g.Overlay.Naming, Is.Zero, "no name for a save of the game's");
        }

        // The title of a game with the slots of `store`, its entry for loading clicked.
        static TitlePlayer AtLoad(string key, ISaveStore store, PlayStyle style)
        {
            var game = GameProfile.All.First(p => p.Key == key);
            byte[] Read(string name) => File.ReadAllBytes(GameData.Require(key, name));
            var config = new ProgramConfig { IntroDone = true };
            var p = new TitlePlayer(game, Read, g =>
            {
                g.SaveStore = store;
                g.UseStyle(style);
                return key == "strahd" ? StrahdMainLoop.GameInit(g, null, config) : key == "menzo" ? MenzoTitle.Run(g, null, config) : ProphetTitle.Run(g, null, config);
            });
            p.Wait(20);
            var items = p.G.TitleLayout.Items;
            Assert.That((p.G.Screen.FullOpen, p.G.ScreenPalette), Is.EqualTo((true, p.G.TitleLayout.TitlePalette)), "the title");
            p.Click(items[1].LastRow - 3, 100);
            p.Wait(40);
            return p;
        }

        /// <summary>
        /// On each title the page stands over the picture; Escape and the way back leave the title as it was, a save of the
        /// game's own loads, one that does not read says so and leads back to the title.
        /// </summary>
        [TestCase("strahd")]
        [TestCase("menzo")]
        [TestCase("prophet")]
        public void ThePageOnTheTitle(string key)
        {
            var saved = Started(key);
            saved.SetQuestFlag(0xb5);       // P: past its opening film
            saved.PartyX ^= 0x2000;
            var store = new MemorySaveStore();
            SaveGames.Save(saved, store, 12, Autosave.Name);
            store.ReplaceSlot(3, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = new byte[100] });

            var p = AtLoad(key, store, PlayStyle.Modern);
            var g = p.G;
            int title = g.TitleLayout.TitlePalette;
            foreach (bool escape in new[] { true, false })
            {
                Assert.That((g.Overlay.Page, g.ScreenPalette, g.PaletteFadesOut), Is.EqualTo((OverlayPage.Load, title, 0)), "over the title");
                if (escape) p.Escape(); else p.Wait(10, InputEvent.Overlay(MenuOverlay.Back, 0, 0));
                Assert.That((g.Overlay.Page, p.Done, g.ScreenPalette, g.Screen.FullOpen, g.MenuOpen), Is.EqualTo((OverlayPage.None, false, title, true, false)), "the title again");
                p.Click(g.TitleLayout.Items[1].LastRow - 3, 100);
                p.Wait(40);
            }
            p.Wait(40, InputEvent.Overlay(MenuOverlay.Slot, 4, 0));
            Assert.That(g.Overlay.Page, Is.EqualTo(OverlayPage.Load), "an empty slot is no choice");
            p.Wait(60, InputEvent.Overlay(MenuOverlay.Slot, 3, 0));
            Assert.That((g.Overlay.Page, g.ScreenPalette), Is.EqualTo((OverlayPage.None, g.TitleLayout.FilmPalette)), "the word that it does not read");
            p.Click(100, 100);
            p.Wait(60);
            Assert.That((p.Done, g.ScreenPalette, g.PaletteFadesIn > g.PaletteFadesOut), Is.EqualTo((false, title, true)), "the title faded in");

            p.Click(g.TitleLayout.Items[1].LastRow - 3, 100);
            p.Wait(40);
            p.Wait(300, InputEvent.Overlay(MenuOverlay.Slot, 12, 0));
            Assert.That((p.Done, g.Level, g.PartyX, g.PartyY, g.Screen.FullOpen, g.Autosaving.Area), Is.EqualTo((true, saved.Level, saved.PartyX, saved.PartyY, false, saved.Level)), "loaded");
        }

        /// <summary>In the original's style the entry leads to the game's own load screen.</summary>
        [TestCase("strahd")]
        [TestCase("menzo")]
        [TestCase("prophet")]
        public void TheOriginalsStyleKeepsItsScreen(string key)
        {
            var g = AtLoad(key, new MemorySaveStore(), PlayStyle.Original).G;
            Assert.That((g.Overlay.Page, g.ScreenPalette), Is.EqualTo((OverlayPage.None, g.TitleLayout.FilmPalette)));
        }
    }
}
