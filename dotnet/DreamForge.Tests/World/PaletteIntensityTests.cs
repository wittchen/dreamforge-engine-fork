// SPDX-License-Identifier: GPL-3.0-only
// The option "Palette Intensity" (Formats/ColorsFile.cs: ApplyBrightness; Runtime/World/ScreenPalettes.cs: Brightened, ForFull), against
// revenloft-re src/engine/gfx/palette.c pal_apply_brightness, values worked out by hand from its formula: the brightest
// component b becomes (level * (63 - b) + 31) / 63 + b, every component c that isn't 0 becomes (c * that + b / 2) / b.
using System;
using DreamForge.Formats;
using DreamForge.Simulation;
using DreamForge.World;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class PaletteIntensityTests
    {
        static byte[] Six(params byte[] firstEntries)
        {
            var six = new byte[Palette.Colours * 3];
            Array.Copy(firstEntries, six, firstEntries.Length);
            return six;
        }

        static Palette Eight(byte[] six)
        {
            var rgb = new byte[six.Length];
            for (int i = 0; i < six.Length; i++) rgb[i] = ColorsFile.Scale6To8(six[i]);
            return new Palette(rgb);
        }

        /// <summary>
        /// Level 14 (the options' highest): (20, 10, 0) -> b 20, (14 * 43 + 31) / 63 + 20 = 30, then (20 * 30 + 10) / 20 = 30,
        /// (10 * 30 + 10) / 20 = 15, 0 stays; (40, 40, 40) -> (14 * 23 + 31) / 63 + 40 = 45 for all three; (63, 0, 0) stays;
        /// black stays. Level 7: (1, 2, 3) -> b 3, (7 * 60 + 31) / 63 + 3 = 10, then (1 * 10 + 1) / 3 = 3, (2 * 10 + 1) / 3 = 7,
        /// (3 * 10 + 1) / 3 = 10.
        /// </summary>
        [Test]
        public void ColoursAreRaisedAsTheOriginalRaisesThem()
        {
            var six = Six(20, 10, 0, 40, 40, 40, 63, 0, 0, 0, 0, 0);
            ColorsFile.ApplyBrightness(six, 14);
            Assert.That(six[..12], Is.EqualTo(new byte[] { 30, 15, 0, 45, 45, 45, 63, 0, 0, 0, 0, 0 }));

            six = Six(1, 2, 3);
            ColorsFile.ApplyBrightness(six, 7);
            Assert.That(six[..3], Is.EqualTo(new byte[] { 3, 7, 10 }));
        }

        /// <summary>Level 0 leaves the palette alone; a level above 63 counts as 63: (0, 0, 1) -> (63 * 62 + 31) / 63 + 1 = 63.</summary>
        [Test]
        public void LevelZeroLeavesItAndTheLevelIsClamped()
        {
            var six = Six(20, 10, 0);
            ColorsFile.ApplyBrightness(six, 0);
            Assert.That(six[..3], Is.EqualTo(new byte[] { 20, 10, 0 }));
            ColorsFile.ApplyBrightness(six, -5);
            Assert.That(six[..3], Is.EqualTo(new byte[] { 20, 10, 0 }), "below 0 counts as 0");

            six = Six(0, 0, 1);
            ColorsFile.ApplyBrightness(six, 100);
            Assert.That(six[..3], Is.EqualTo(new byte[] { 0, 0, 63 }));
        }

        /// <summary>
        /// The 8-bit palette the presentation shows: brightened on the 6-bit values, then made 8 bits again
        /// ((30, 15, 0) -> 121, 60, 0); the same palette at level 0.
        /// </summary>
        [Test]
        public void TheShownPaletteIsBrightenedOnItsSixBitValues()
        {
            var p = Eight(Six(20, 10, 0));
            Assert.That(ScreenPalettes.Brightened(p, 14).Rgb[..3], Is.EqualTo(new byte[] { 121, 60, 0 }));
            Assert.That(ScreenPalettes.Brightened(p, 0), Is.SameAs(p));
        }

        /// <summary>
        /// A spell book's screen: brightened first, then dimmed (pal_load, then pal_blend_toward): (20, 10, 0) at 14 is
        /// (30, 15, 0), at 6/8 (22, 11, 0), 8 bits (89, 44, 0). The other order gives (26, 12, 0).
        /// </summary>
        [Test]
        public void ASpellBookScreenIsBrightenedBeforeItIsDimmed()
        {
            var raw = Eight(Six(20, 10, 0));
            Func<int, Palette> get = k => raw;
            var shown = ScreenPalettes.ForFull(13, get, null, 11, dimmed: true, intensity: 14);
            Assert.That(shown.Rgb[..3], Is.EqualTo(new byte[] { ColorsFile.Scale6To8(22), ColorsFile.Scale6To8(11), 0 }));
            Assert.That(ScreenPalettes.ForFull(13, get, null, 11, dimmed: false, intensity: 14).Rgb[..3], Is.EqualTo(new byte[] { 121, 60, 0 }), "bright");
            Assert.That(SpellBookScreen.DimMul, Is.EqualTo(6), "6/8, as worked out above");
        }

        /// <summary>
        /// An HD file has the screen's colours as COLORS holds them: on a brightened screen, dimmed or not, with a palette of
        /// its own or the level's, it is taken from those to the shown ones; on one shown as it is the file stays.
        /// </summary>
        [Test]
        public void TheHdFilesOfAScreenFollowTheIntensity()
        {
            Palette own = Eight(Six(20, 10, 0)), level = Eight(Six(40, 0, 10));
            Palette Files(int screen, bool dimmed, int intensity) => ScreenPalettes.OfFiles(13, k => own, level, screen, dimmed, intensity);
            Assert.That(Files(11, false, 14), Is.SameAs(own), "a screen's own palette");
            Assert.That(Files(11, true, 14), Is.SameAs(own), "dimmed as well");
            Assert.That(Files(SpellBookScreen.NoPalette, false, 14), Is.SameAs(level), "the level's palette");
            Assert.That(Files(11, true, 0), Is.SameAs(own), "dimmed alone");
            Assert.That(Files(11, false, 0), Is.Null, "shown as it is");
        }
    }
}
