// SPDX-License-Identifier: GPL-3.0-only
// The palette a spell book screen is shown in and the palette's fades (Runtime/World/ScreenPalettes.cs, drawn by
// ScreenOverlay): the screen's own COLORS entry dimmed as the original dims it on the 6-bit values (revenloft-re
// src/game/ui/menu.c, pal_blend_toward(g_palette, 0, 0xec, 6, 3, black)); a film's own palette over all of that; the fades in eight steps, black between a fade
// out and the next fade in; and the game menu's memorize played through them ends bright again.
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.World;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class ScreenPaletteTests
    {
        // A palette from 6-bit values as COLORS holds them: entry i, component c is (i * 3 + c) * 7 mod 64.
        static byte Six(int i) => (byte)(i * 7 % 64);
        static Palette FromSix(int salt)
        {
            var rgb = new byte[Palette.Colours * 3];
            for (int i = 0; i < rgb.Length; i++) rgb[i] = ColorsFile.Scale6To8(Six(i + salt));
            return new Palette(rgb);
        }

        /// <summary>
        /// The dimmed screen: entries 0 to 0xEB at 6/8 of their 6-bit value (rounded down), made 8 bits again; the entries
        /// from 0xEC, the texts' and the pointer's, stay.
        /// </summary>
        [Test]
        public void TheScreenIsDimmedOnTheSixBitValuesBelowTheTexts()
        {
            var bright = FromSix(0);
            var dim = ScreenPalettes.Dimmed(bright);
            for (int i = 0; i < Palette.Colours * 3; i++)
            {
                byte want = i < SpellBookScreen.DimmedEntries * 3 ? ColorsFile.Scale6To8((byte)(Six(i) * 6 >> 3)) : bright.Rgb[i];
                Assert.That(dim.Rgb[i], Is.EqualTo(want), $"entry {i / 3}, component {i % 3}");
            }
            Assert.That(bright.Rgb[3 * 9 + 0], Is.EqualTo(ColorsFile.Scale6To8(Six(27))), "the bright palette stays as it was");
        }

        /// <summary>
        /// The whole-screen layer's palette: a screen's own entry, dimmed while its list stands, bright at the edge; the
        /// level's palette set without one (-1) and for an entry COLORS doesn't have.
        /// </summary>
        [Test]
        public void TheWholeScreenTakesTheScreensOwnPalette()
        {
            var set = FromSix(100);
            Func<int, Palette> get = k => FromSix(k);
            Assert.That(ScreenPalettes.ForFull(13, get, set, 11, false).Rgb, Is.EqualTo(FromSix(11).Rgb), "the mage's screen, bright");
            Assert.That(ScreenPalettes.ForFull(13, get, set, 11, true).Rgb, Is.EqualTo(ScreenPalettes.Dimmed(FromSix(11)).Rgb), "dimmed");
            Assert.That(ScreenPalettes.ForFull(13, get, set, SpellBookScreen.NoPalette, true), Is.SameAs(set), "no screen palette: the level's set");
            Assert.That(ScreenPalettes.ForFull(11, get, set, 11, false), Is.SameAs(set), "an entry COLORS doesn't have: the level's set");
        }

        /// <summary>
        /// While a film runs the whole screen shows in the film's palette, its 6-bit values made 8 bits by v * 255 / 63: over a
        /// screen's own COLORS entry, without the option "Palette Intensity" and without dimming (Thomas, 21.12.2026: "Nein,
        /// wie im Original"); the film's bytes changed in place (a fade in the film) show at the next call. Without a film's
        /// palette the screen's palette stays as before.
        /// </summary>
        [Test]
        public void AFilmsPaletteBeatsTheScreensPaletteTheIntensityAndTheDimming()
        {
            var set = FromSix(100);
            Func<int, Palette> get = k => FromSix(k);
            var six = new byte[AnmFile.PaletteBytes];
            for (int i = 0; i < six.Length; i++) six[i] = (byte)((i * 5 + 1) % 64);
            byte[] Want(byte[] s) { var w = new byte[s.Length]; for (int i = 0; i < s.Length; i++) w[i] = (byte)(s[i] * 255 / 63); return w; }

            Assert.That(ScreenPalettes.ForFull(13, get, set, 11, true, 4, six).Rgb, Is.EqualTo(Want(six)), "over the mage's screen, dimmed and brightened");
            Assert.That(ScreenPalettes.ForFull(13, get, set, SpellBookScreen.NoPalette, false, 0, six).Rgb, Is.EqualTo(Want(six)), "over the level's set");
            for (int i = 0; i < six.Length; i++) six[i] = (byte)(six[i] / 2);
            Assert.That(ScreenPalettes.ForFull(13, get, set, 11, false, 2, six).Rgb, Is.EqualTo(Want(six)), "the same bytes changed: the new values");

            Assert.That(ScreenPalettes.ForFull(13, get, set, 11, true, 4, null).Rgb,
                        Is.EqualTo(ScreenPalettes.Dimmed(ScreenPalettes.Brightened(FromSix(11), 4)).Rgb), "no film: the screen's own, brightened and dimmed");
            Assert.That(ScreenPalettes.ForFull(13, get, set, SpellBookScreen.NoPalette, false, 4, null), Is.SameAs(set), "no film: the level's set");
            Assert.Throws<ArgumentException>(() => ScreenPalettes.ForFull(13, get, set, 11, false, 0, new byte[767]));
        }

        /// <summary>A fade out darkens in eight steps (7/8 first) over the fade's ticks and stays black; a fade in brightens from 1/8.</summary>
        [Test]
        public void AFadeOutGoesBlackInEightStepsUntilTheFadeIn()
        {
            var f = new PaletteFade();
            Assert.That(f.Level(4, 4, 100), Is.EqualTo(1), "the counts as they stand: bright");
            Assert.That(new[] { f.Level(5, 4, 200), f.Level(5, 4, 203), f.Level(5, 4, 207), f.Level(5, 4, 900) },
                        Is.EqualTo(new[] { 7 / 8.0, 4 / 8.0, 0, 0 }), "out over FadeTicks, then black");
            Assert.That(new[] { f.Level(5, 5, 1000), f.Level(5, 5, 1004), f.Level(5, 5, 1007), f.Level(5, 5, 2000) },
                        Is.EqualTo(new[] { 1 / 8.0, 5 / 8.0, 1, 1 }), "in from 1/8 to bright");
        }

        /// <summary>A second fade out while black stays black (a member's switch: out, out, the list, in).</summary>
        [Test]
        public void ASecondFadeOutInTheBlackStaysBlack()
        {
            var f = new PaletteFade();
            f.Level(0, 0, 0);
            f.Level(1, 0, 10);
            Assert.That((f.Level(1, 0, 30), f.Level(2, 0, 31), f.Level(2, 0, 40)), Is.EqualTo((0.0, 0.0, 0.0)));
        }

        /// <summary>Both counts changed within one frame (a long pause): the fade in came last. A new game starts bright.</summary>
        [Test]
        public void BothInOneFrameEndWithTheFadeInAndANewGameIsBright()
        {
            var f = new PaletteFade();
            f.Level(0, 0, 0);
            Assert.That((f.Level(1, 1, 50), f.Level(1, 1, 60)), Is.EqualTo((1 / 8.0, 1.0)));
            f.Level(2, 1, 70);
            Assert.That(f.Level(2, 1, 90), Is.EqualTo(0), "black after a fade out");
            Assert.That(f.Level(0, 0, 3), Is.EqualTo(1), "a new game's counts (smaller): bright");
            f.Level(1, 0, 10);
            f.Reset();
            Assert.That(f.Level(1, 0, 20), Is.EqualTo(1), "after Reset the counts are taken as they stand");
        }

        /// <summary>
        /// The game menu's memorize as the presentation plays it: the play screen fades to black, the mage's screen shows in
        /// its own palette dimmed and fully bright through the fade in, then black again, and the play screen ends bright
        /// in the level's palette set.
        /// </summary>
        [Test]
        public void MemorizeFadesToTheMagesScreenAndBackBright()
        {
            var t = StrahdSpells.Tables;
            var g = TestWorld.New();
            g.Spells = t;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var c = g.Party[k] = new Character { Name = "P" + k };
                for (int i = 0; i < 3; i++) c.ClassIds[i] = -1;
                c.ClassIds[0] = k == 1 ? ItemRules.ClassMage : ItemRules.ClassFighter;
                c.Levels[0] = 5;
                c.Ability[3] = 15;
                for (int i = 0; i < c.Items.Length; i++) c.Items[i] = -1;
            }
            (g.Input.PointerRow, g.Input.PointerCol) = (10, GameMenu.Memorize * t.Menu.EntryCols + 5);
            var fade = new PaletteFade();
            var runner = new SequenceRunner(GameMenu.Run(g), g);
            long tick = 0;
            int seenOut = g.PaletteFadesOut, seenIn = g.PaletteFadesIn;
            bool pressed = false, blackBefore = false, bookBright = false, blackAfter = false;
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; tick += r.WaitTicks, r = runner.Advance(r.WaitTicks, null))
            {
                if (++waits > 2000) Assert.Fail("the menu never ends");
                // a frame of the presentation at the end of the wait (the counts before it), then with what the step changed
                foreach (double level in new[] { fade.Level(seenOut, seenIn, tick), fade.Level(g.PaletteFadesOut, g.PaletteFadesIn, tick) })
                {
                    blackBefore |= !bookBright && level == 0;
                    blackAfter |= bookBright && level == 0;
                    bookBright |= level == 1 && g.Screen.FullOpen && !g.Screen.FullOverPlay && g.ScreenPalette == t.Book.MagePalette && g.ScreenPaletteDimmed;
                }
                (seenOut, seenIn) = (g.PaletteFadesOut, g.PaletteFadesIn);
                if (g.Screen.FullOpen)
                {
                    if (r.WaitTicks == 1) (g.Input.Buttons, g.Input.PointerRow, g.Input.PointerCol) = (g.Input.Buttons ^ 1, 5, 5 + 0x42 * 4 + 1);   // "done"
                }
                else if (!pressed) { g.Input.Buttons = 1; pressed = true; }
                else { g.Input.Buttons = 0; g.Input.PointerRow = 100; }
            }
            Assert.That((blackBefore, bookBright, blackAfter), Is.EqualTo((true, true, true)), "black, the dimmed screen bright, black again");
            Assert.That((fade.Level(g.PaletteFadesOut, g.PaletteFadesIn, tick + SpellBookScreen.FadeTicks), g.ScreenPalette, g.Screen.FullOpen),
                        Is.EqualTo((1.0, SpellBookScreen.NoPalette, false)), "the play screen bright in the level's palette set");
        }
    }
}
