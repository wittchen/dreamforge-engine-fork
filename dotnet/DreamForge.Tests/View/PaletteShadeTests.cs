// SPDX-License-Identifier: GPL-3.0-only
// The shade of sprites and decals by palette index (Simulation/View/PaletteShade.cs) against the way the engine drew them
// before: each picture converted with the palette darkened by the step (LevelTextureCache.Darker: colour k shows colour
// k - step), on S's own sprites (RES3) and the textures from the texture base on (RES4: decals, floors), at every step.
using System;
using System.IO;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class PaletteShadeTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        /// <summary>A palette of distinct colours, and the same darkened by <paramref name="step"/> as the old shade steps were.</summary>
        static Palette Colours()
        {
            var rgb = new byte[Palette.Colours * 3];
            var random = new Random(7);
            random.NextBytes(rgb);
            return new Palette(rgb);
        }

        static Palette Darker(Palette p, int step)
        {
            var rgb = new byte[Palette.Colours * 3];
            for (int k = 0; k < Palette.Colours; k++) Buffer.BlockCopy(p.Rgb, ((k - step) & 0xFF) * 3, rgb, k * 3, 3);
            return new Palette(rgb);
        }

        /// <summary>Every pixel at every step drawn from the packed picture as the old conversion drew it.</summary>
        static void SameAtEveryStep(Palette p, byte[] packed, Func<Palette, byte[]> old, string what)
        {
            var mine = new byte[4];
            for (int step = 0; step <= WallShade.MostSteps; step++)
            {
                byte[] expected = old(Darker(p, step));
                for (int i = 0; i < packed.Length / 2; i++)
                {
                    PaletteShade.Shade(p, packed[2 * i], packed[2 * i + 1], step, mine, 0);
                    if (mine[0] != expected[4 * i] || mine[1] != expected[4 * i + 1] || mine[2] != expected[4 * i + 2] || mine[3] != expected[4 * i + 3])
                        Assert.Fail($"{what}, step {step}, pixel {i}: ({mine[0]}, {mine[1]}, {mine[2]}, {mine[3]}) against ({expected[4 * i]}, {expected[4 * i + 1]}, {expected[4 * i + 2]}, {expected[4 * i + 3]})");
                }
            }
        }

        [Test]
        public void SpritesAndDecalsDrawAsThePictureDarkenedBeforeAtEveryStep()
        {
            var p = Colours();
            var res3 = ResFile.Open(GameData.Require(Strahd.Key, "RES3"));
            int sprites = 0, transparent = 0;
            for (int k = 0; k < res3.Entries.Count && sprites < 40; k++)
            {
                var e = res3.Entries[k];
                if (!Strahd.Textures.IsShape(e)) continue;
                var r = ResCompression.Decode(res3.ReadPayload(e), e.Compression, e.DecodedSize, out byte[] data);
                if (!r.Ok || ColumnShape.IsStub(data)) continue;
                var s = ColumnShape.Decode(data, Strahd.Sprites.CanvasHeight);
                SameAtEveryStep(p, PaletteShade.Pack(s.Indices, s.Opaque), s.ToRgba, $"RES3 entry {k}");
                sprites++;
                transparent += Array.IndexOf(s.Opaque, false) >= 0 ? 1 : 0;
            }
            Assert.That((sprites, transparent > 0), Is.EqualTo((40, true)), "40 sprites, with transparent pixels among them");

            var res4 = ResFile.Open(GameData.Require(Strahd.Key, "RES4"));
            int textureBase = Decals.TextureBase(File.ReadAllBytes(GameData.Require(Strahd.Key, "INIT")), Strahd.View.TextureBaseInitEntry);
            int pictures = 0;
            for (int k = textureBase; k < res4.Entries.Count && pictures < 20; k++)
            {
                if (Strahd.Textures.IsShape(res4.Entries[k])) continue;
                var image = WallTexture.Decode(res4, res4.Entries[k], Strahd.Textures).Image;
                SameAtEveryStep(p, PaletteShade.Pack(image.Pixels, null), image.ToRgba, $"RES4 entry {k}");
                pictures++;
            }
            Assert.That(pictures, Is.EqualTo(20));
        }
    }
}
