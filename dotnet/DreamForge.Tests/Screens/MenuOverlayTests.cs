// SPDX-License-Identifier: GPL-3.0-only
// The engine's menu over the play screen (Simulation/Screens/MenuOverlay) in the games' main loops, and Escape as the way
// back out of the originals' screens (Keyboard.Back).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Menzo;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class MenuOverlayTests
    {
        const int Enter = 0x0d;

        // A game's main loop with the player's keys and choices.
        sealed class Player
        {
            public readonly GameState G;
            readonly SequenceRunner runner;
            public Player(string game)
            {
                G = game == "strahd" ? TestWorld.QuickStart() : game == "menzo" ? MenzoSaveTests.Started() : StoneProphetSaveTests.Started();
                runner = new SequenceRunner(GameProfile.All.First(p => p.Key == game).World.Loop(G), G);
                runner.Advance(0, null);
                Frames(20);
                for (int i = 0; i < 6 && G.Screen.PageOpen; i++) Click(160, 200);       // a remark at the start
            }
            public OverlayPage Page => G.Overlay.Page;
            public void Send(params InputEvent[] input) { runner.Advance(1, input); Frames(3); }
            public void Frames(int n) { for (int i = 0; i < n; i++) runner.Advance(G.FrameTicks, null); }
            public void Key(int scan) { Send(InputEvent.KeyDown(scan)); Send(InputEvent.KeyUp(scan | 0x80)); }
            public void Escape() => Key(Keyboard.ScanEsc);
            public void Click(int col, int row, int button = Mouse.ButtonLeft)
            {
                Send(InputEvent.Pointer(0, col, row));
                Send(InputEvent.Pointer(button, col, row));
                Send(InputEvent.Pointer(0, col, row));
            }
            public void Choose(int choice, int x = 0, int y = 0) => Send(InputEvent.Overlay(choice, x, y));
        }

        /// <summary>Escape opens the menu, the clock stands, and it closes it; what was pressed meanwhile does nothing in the world. In the original's style Escape opens nothing.</summary>
        [TestCase("strahd")]
        [TestCase("menzo")]
        [TestCase("prophet")]
        public void EscapeOpensAndClosesTheMenu(string game)
        {
            var p = new Player(game);
            var g = p.G;
            p.Escape();
            Assert.That((p.Page, g.MenuOpen), Is.EqualTo((OverlayPage.Main, true)), "open");
            var before = (g.Clock.GameClock, g.PartyX, g.PartyY, g.Facing, g.Input.PointerMode);
            p.Send(InputEvent.KeyDown(Keyboard.ScanUp));
            p.Send(InputEvent.KeyUp(Keyboard.ScanUp | 0x80));
            p.Key(Keyboard.ScanSpace);
            p.Key(Keyboard.ScanP);
            p.Frames(20);
            Assert.That(g.Clock.GameClock, Is.EqualTo(before.GameClock), "the clock stands");
            p.Escape();
            Assert.That((p.Page, g.MenuOpen, g.UiScreen, g.Clock.Running), Is.EqualTo((OverlayPage.None, false, WorldClicks.ScreenView, 1)), "closed, the world goes on");
            p.Frames(5);
            Assert.That((g.PartyX, g.PartyY, g.Facing, g.Input.PointerMode), Is.EqualTo((before.PartyX, before.PartyY, before.Facing, before.PointerMode)), "no step, no captured mouse");
            Assert.That((g.PauseRequested, g.Clock.GameClock > before.GameClock), Is.EqualTo((0, true)), "no pause");

            g.UseStyle(PlayStyle.Original);
            p.Escape();
            Assert.That(g.MenuOpen, Is.False, "the original's style has its own menu only");
        }

        /// <summary>An Escape pressed while something else waits, here the pause, does not open the menu once that has ended.</summary>
        [Test]
        public void AnEscapeElsewhereIsForgotten()
        {
            var p = new Player("strahd");
            p.Key(Keyboard.ScanP);
            int clock = p.G.Clock.GameClock;
            p.Frames(5);
            Assert.That(p.G.Clock.GameClock, Is.EqualTo(clock), "paused");
            p.Escape();
            p.Key(Keyboard.ScanP);
            p.Frames(5);
            Assert.That((p.G.Clock.GameClock > clock, p.G.MenuOpen), Is.EqualTo((true, false)));
        }

        /// <summary>A mouse captured in the world is let go for the menu and captured again after it.</summary>
        [Test]
        public void ACapturedMouseIsCapturedAgain()
        {
            var p = new Player("strahd");
            p.Key(Keyboard.ScanSpace);
            Assert.That(p.G.Input.PointerMode, Is.Zero, "captured");
            p.Escape();
            Assert.That(p.G.Input.PointerMode, Is.Not.Zero, "a pointer in the menu");
            p.Escape();
            Assert.That(p.G.Input.PointerMode, Is.Zero, "captured again");
        }

        /// <summary>The page of the keys is opened from the options and leads back there; the world stands meanwhile.</summary>
        [Test]
        public void TheKeysLeadBackToTheOptions()
        {
            var p = new Player("strahd");
            p.Escape();
            p.Choose(MenuOverlay.Keys);
            Assert.That(p.Page, Is.EqualTo(OverlayPage.Main), "only from the options");
            p.Choose(GameMenu.Options);
            p.Choose(MenuOverlay.Keys);
            Assert.That((p.Page, p.G.MenuOpen), Is.EqualTo((OverlayPage.Keys, true)));
            p.Choose(MenuOverlay.Back);
            Assert.That(p.Page, Is.EqualTo(OverlayPage.Options));
            p.Choose(MenuOverlay.Keys);
            p.Escape();
            Assert.That(p.Page, Is.EqualTo(OverlayPage.Options), "Escape too");
            p.Escape();
            Assert.That(p.Page, Is.EqualTo(OverlayPage.Main));
        }

        /// <summary>The old ways lead to it too: a click on the row above the view in one game (the pointer there alone opens it only in the original's style), the boxes in the view in the others.</summary>
        [TestCase("strahd", 160, 1)]
        [TestCase("strahd", 319, 3)]
        [TestCase("menzo", 10, 10)]
        [TestCase("prophet", 160, 373)]
        public void AClickOpensTheMenu(string game, int col, int row)
        {
            var p = new Player(game);
            p.Send(InputEvent.Pointer(0, col, game == "strahd" ? 0 : row));
            Assert.That(p.G.MenuOpen, Is.False, "touched");
            p.Click(col, row);
            Assert.That(p.Page, Is.EqualTo(OverlayPage.Main));
        }

        /// <summary>The map from the menu; Escape leaves it, the menu stays closed.</summary>
        [TestCase("strahd")]
        [TestCase("menzo")]
        [TestCase("prophet")]
        public void EscapeLeavesTheMapAndNothingElse(string game)
        {
            var p = new Player(game);
            p.Escape();
            p.Choose(GameMenu.Automap);
            Assert.That((p.Page, p.G.UiScreen), Is.EqualTo((OverlayPage.None, WorldClicks.ScreenAutomap)));
            p.Escape();
            Assert.That((p.G.UiScreen, p.G.MenuOpen), Is.EqualTo((WorldClicks.ScreenView, false)));
        }

        /// <summary>Escape leaves the inventory as its own way out does; not in the original's style.</summary>
        [Test]
        public void EscapeLeavesTheInventory([Values] PlayStyle style)
        {
            var g = new Player("strahd").G;
            g.UseStyle(style);
            var runner = new SequenceRunner(InventoryScreen.Run(g), g);
            var r = runner.Advance(0, null);
            for (int i = 0; i < 5; i++) r = runner.Advance(1, null);
            Assert.That((r.Kind, g.UiScreen), Is.EqualTo((RequestKind.Frame, WorldClicks.ScreenInventory)));
            runner.Advance(1, new[] { InputEvent.KeyDown(Keyboard.ScanEsc) });
            for (int i = 0; i < 40; i++) r = runner.Advance(1, null);
            Assert.That(r.Kind == RequestKind.Done, Is.EqualTo(style == PlayStyle.Modern));
        }

        /// <summary>Resting over the menu asks the game first, as its own menu does.</summary>
        [Test]
        public void TheGameRefusesTheRest()
        {
            var p = new Player("prophet");
            p.G.PartyHeight = MenzoHeight.Floor + 1;
            var sequence = new SequenceRunner(p.G.OwnMenu(p.G), p.G);
            sequence.Advance(0, null);
            sequence.Advance(1, new[] { InputEvent.Overlay(GameMenu.Rest) });
            for (int i = 0; i < 5; i++) sequence.Advance(1, null);
            Assert.That((p.G.MessageText, p.G.MenuOpen), Is.EqualTo(("Nobody can rest in the air.", false)));
        }

        /// <summary>An option counts at once with what follows from it, here how far one sees; the file is written once, when the page is left.</summary>
        [TestCase("strahd")]
        [TestCase("menzo")]
        [TestCase("prophet")]
        public void TheOptionsAreSetAndWrittenOnLeaving(string game)
        {
            var p = new Player(game);
            var store = new OptionsScreenTests.MemoryStore();
            p.G.Options.Store = store;
            p.G.Here.Data.Header.FogRange = 30;
            p.Escape();
            p.Choose(GameMenu.Options);
            p.Choose(MenuOverlay.Option, OptionsScreen.Distancing, 0x40);
            p.Choose(MenuOverlay.Option, OptionsScreen.Floors, 0);
            Assert.That((p.G.Distancing, p.G.FogLimit, p.G.Options.Floors, store.Writes), Is.EqualTo((0x40, ViewFog.LimitFor(30, 0x40), 0, 0)));
            p.Escape();
            Assert.That((p.Page, store.Writes, store.File[OptionsScreen.Distancing]), Is.EqualTo((OverlayPage.Main, 1, (byte)0x40)), "back on the first page");
            p.Choose(GameMenu.Options);
            p.Escape();
            Assert.That(store.Writes, Is.EqualTo(1), "nothing changed, nothing written");
        }

        /// <summary>
        /// Saving writes the slot chosen and no other, and only with a name and Enter; Escape ends the name first, then the page.
        /// Loading brings the place back, also with the picture beside the save's files.
        /// </summary>
        [TestCase("strahd")]
        [TestCase("menzo")]
        [TestCase("prophet")]
        public void SavingAndLoadingInTheMenu(string game)
        {
            var p = new Player(game);
            var g = p.G;
            var store = new MemorySaveStore();
            g.SaveStore = store;
            var other = new Dictionary<string, byte[]> { ["SAVE.DAT"] = new byte[] { (byte)'o', 0 } };
            store.ReplaceSlot(2, other);
            int x = g.PartyX;
            p.Escape();
            p.Choose(GameMenu.Save);
            p.Choose(MenuOverlay.Slot, 2);
            Assert.That((g.Overlay.Name, g.Input.TextEntry), Is.EqualTo(("o", true)), "the old name to go on from");
            p.Send(InputEvent.Key(TextEntry.Escape));
            Assert.That((p.Page, g.Overlay.Naming, g.Input.TextEntry), Is.EqualTo((OverlayPage.Save, 0, false)), "only the name ended");
            p.Choose(MenuOverlay.Slot, 3);
            p.Send(InputEvent.Key(Enter));
            Assert.That((store.Exists(3), g.Overlay.Naming), Is.EqualTo((false, 3)), "no save without a name");
            p.Send(InputEvent.Key('P'));
            p.Send(InputEvent.Key(Enter));
            Assert.That((g.MenuOpen, g.Input.TextEntry, SaveGames.SlotName(store, 3)), Is.EqualTo((false, false, "P")), "saved, back in the game");
            Assert.That(Enumerable.Range(0, SaveGames.LastSlot + 1).Where(store.Exists), Is.EqualTo(new[] { 2, 3 }));
            Assert.That(store.ReadFile(2, "SAVE.DAT"), Is.EqualTo(other["SAVE.DAT"]), "the other slot as it was");

            var withPicture = store.ReadSlot(3).ToDictionary(e => e.Key, e => e.Value);
            withPicture[SaveGames.PictureFile] = new byte[] { 1 };
            store.ReplaceSlot(3, withPicture);
            g.PartyX ^= 0x2000;
            p.Escape();
            p.Choose(GameMenu.Load);
            p.Choose(MenuOverlay.Slot, 4);
            Assert.That(p.Page, Is.EqualTo(OverlayPage.Load), "an empty slot is no choice");
            p.Choose(MenuOverlay.Slot, 3);
            Assert.That((g.PartyX, g.MenuOpen), Is.EqualTo((x, false)), "loaded");
        }

        /// <summary>The menu opened after a save names no slot, or its lines take no arrows and no Enter.</summary>
        [Test]
        public void NoNameIsTypedInTheNextMenu()
        {
            var p = new Player("strahd");
            p.G.SaveStore = new MemorySaveStore();
            p.Escape();
            p.Choose(GameMenu.Save);
            p.Choose(MenuOverlay.Slot, 3);
            p.Send(InputEvent.Key('P'));
            p.Send(InputEvent.Key(Enter));
            p.Escape();
            Assert.That((p.Page, p.G.Overlay.Naming), Is.EqualTo((OverlayPage.Main, 0)));
        }

        /// <summary>A click on the way back ends the name first, as Escape does, and only then the page.</summary>
        [Test]
        public void BackEndsTheNameFirst()
        {
            var p = new Player("strahd");
            p.G.SaveStore = new MemorySaveStore();
            p.Escape();
            p.Choose(GameMenu.Save);
            p.Choose(MenuOverlay.Slot, 3);
            p.Choose(MenuOverlay.Back);
            Assert.That((p.Page, p.G.Overlay.Naming, p.G.Input.TextEntry), Is.EqualTo((OverlayPage.Save, 0, false)));
            p.Choose(MenuOverlay.Back);
            Assert.That(p.Page, Is.EqualTo(OverlayPage.Main));
        }
    }
}
