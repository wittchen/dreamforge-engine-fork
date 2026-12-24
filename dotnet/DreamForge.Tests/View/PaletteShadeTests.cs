// SPDX-License-Identifier: GPL-3.0-only
// What the level shader darkens HD pictures with (PaletteShade.FillUncovered, PictureSteps; docs/hd-textures.md, Notes).
// The shader itself is not run here.
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class PaletteShadeTests
    {
        const int Row = Palette.Colours * 4;

        /// <summary>Two grey ramps, 16 from entry to entry, in the entries 16 to 31 and 32 to 47; the rest black.</summary>
        static Palette Ramp()
        {
            var rgb = new byte[Palette.Colours * 3];
            for (int k = 0; k < 16; k++)
                for (int c = 0; c < 3; c++) { rgb[(16 + k) * 3 + c] = (byte)(16 * k); rgb[(32 + k) * 3 + c] = (byte)(16 * k); }
            return new Palette(rgb);
        }

        [Test]
        public void TransparentPixelsTakeTheNearestDrawnIndex()
        {
            // 5 x 4: index 9 at the right end of the first row, 7 at the left end of the last
            const int width = 5, height = 4;
            var indices = new byte[width * height];
            var opaque = new bool[width * height];
            (indices[4], opaque[4]) = (9, true);
            (indices[15], opaque[15]) = (7, true);
            var packed = PaletteShade.Pack(indices, opaque);
            PaletteShade.FillUncovered(packed, width);
            int At(int x, int y) => packed[2 * (y * width + x)];
            Assert.That((At(3, 0), At(4, 1), At(4, 2)), Is.EqualTo((9, 9, 9)));
            Assert.That((At(1, 3), At(0, 2)), Is.EqualTo((7, 7)));
            Assert.That(At(0, 1), Is.EqualTo(7), "a row's left end is not next to the end of the row above");
            Assert.That(Enumerable.Range(0, width * height).Count(i => packed[2 * i + 1] != 0), Is.EqualTo(2), "the cover stays");
            var stub = new byte[2];
            PaletteShade.FillUncovered(stub, 1);
            Assert.That(stub, Is.EqualTo(new byte[2]), "nothing drawn");
        }

        [Test]
        public void AStepLeavesTheContrastOfItsRamp()
        {
            var palette = Ramp();
            var steps = PaletteShade.PictureSteps(palette, palette, null);
            var plain = PaletteShade.Steps(palette, null);
            Assert.That(Enumerable.Range(0, plain.Length).Where(i => i % 4 != 3).All(i => steps[i] == plain[i]), "the colours are those of Steps");
            Assert.That(Enumerable.Range(0, Palette.Colours).All(k => steps[4 * k + 3] == 255), "step 0 leaves everything");
            int Left(int step, int k) => steps[step * Row + 4 * k + 3];
            Assert.That((Left(4, 28), Left(4, 17)), Is.EqualTo((255, 0)), "the ramp's light end is only shifted, its dark end black");
            Assert.That((Left(4, 35), Left(4, 36)), Is.EqualTo((255, 255)), "where the step leads into the ramp before, each side counts for itself");
        }

        /// <summary>
        /// The palette shown is not the files': every entry 40 red at least, as for a party that sees in the dark. The colours
        /// are the shown ones, the files' stand in the last row, and where the shown palette makes a ramp's entries one colour,
        /// as at its dark end, no contrast of the file is left.
        /// </summary>
        [Test]
        public void AnotherPaletteShownMovesTheColours()
        {
            Palette own = Ramp(), red = new Palette(own.Rgb.Select((v, i) => i % 3 == 0 ? System.Math.Max(v, (byte)40) : v).ToArray());
            var steps = PaletteShade.PictureSteps(red, own, null);
            const int last = (WallShade.MostSteps + 1) * Row;
            Assert.That(steps, Has.Length.EqualTo(last + Row));
            (int, int, int) At(int row, int k) => (steps[row + 4 * k], steps[row + 4 * k + 1], steps[row + 4 * k + 2]);
            Assert.That((At(0, 16), At(last, 16)), Is.EqualTo(((40, 0, 0), (0, 0, 0))), "black is shown red");
            Assert.That((At(0, 28), At(last, 28)), Is.EqualTo(((192, 192, 192), (192, 192, 192))));
            Assert.That(At(4 * Row, 28), Is.EqualTo((128, 128, 128)), "4 steps darker");
            int Left(int k) => steps[4 * k + 3];
            Assert.That((Left(28), Left(16)), Is.EqualTo((255, 170)), "whole in the light; two of three channels between 0 and 16");
        }

        /// <summary>P's tables: step 0 is the palette itself, and the last step of the two fogs one colour, in which an HD picture shows nothing either.</summary>
        [Test]
        public void TheEndOfStoneProphetsFogLeavesNothing()
        {
            var p = StoneProphet.Profile;
            var tables = ShadeTables.Open(GameData.Require(p.Key, p.View.ShadeTables));     // wall set 0, whose palette is number 4
            var palette = ColorsFile.Open(GameData.Require(p.Key, "COLORS")).Get(4);
            for (int zone = 1; zone <= 2; zone++)
            {
                var steps = PaletteShade.PictureSteps(palette, palette, tables.Zone(0, zone));
                for (int k = 0; k < Palette.Colours; k++)
                {
                    Assert.That((steps[4 * k], steps[4 * k + 1], steps[4 * k + 2], steps[4 * k + 3]),
                                Is.EqualTo((palette.Rgb[3 * k], palette.Rgb[3 * k + 1], palette.Rgb[3 * k + 2], (byte)255)), $"zone {zone}, entry {k}");
                    Assert.That(steps[(ShadeTables.Steps - 1) * Row + 4 * k + 3], Is.Zero, $"zone {zone}, entry {k} at the last step");
                }
            }
        }
    }
}
