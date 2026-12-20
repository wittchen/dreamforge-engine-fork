// SPDX-License-Identifier: GPL-3.0-only
// The shade of sprites and decals by palette index: the picture as palette indices, darkened as the original darkens a
// texel, by subtracting the shade step from its index (docs/formats/sintab.md, "Sprites and decals").
using System;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// A picture the level shader shades by palette index (sprites and decals): per pixel its palette index and its cover,
    /// and the colour drawn is the palette's colour of the index less the shade step, as a byte (the palettes are ordered
    /// in ramps). It draws exactly what the picture converted with a palette darkened by that many indices draws.
    /// </summary>
    public static class PaletteShade
    {
        /// <summary>
        /// Two bytes per pixel, top row first: the palette index (0 where the pixel is transparent) and the cover (255 drawn,
        /// 0 transparent). <paramref name="opaque"/> null: every pixel is drawn.
        /// </summary>
        public static byte[] Pack(byte[] indices, bool[] opaque)
        {
            if (indices == null) throw new ArgumentNullException(nameof(indices));
            var o = new byte[indices.Length * 2];
            for (int i = 0; i < indices.Length; i++)
            {
                if (opaque != null && !opaque[i]) continue;
                o[2 * i] = indices[i];
                o[2 * i + 1] = 255;
            }
            return o;
        }

        /// <summary>
        /// The colour drawn for a pixel of <paramref name="index"/> and <paramref name="cover"/> at shade
        /// <paramref name="step"/>, into <paramref name="rgba"/> at <paramref name="at"/>: the palette's colour of
        /// (index - step) as a byte, times the cover (black where transparent), and the cover as alpha.
        /// </summary>
        public static void Shade(Palette palette, byte index, byte cover, int step, byte[] rgba, int at)
        {
            if (palette == null) throw new ArgumentNullException(nameof(palette));
            int c = ((index - step) & 0xFF) * 3;
            bool drawn = cover != 0;
            rgba[at] = drawn ? palette.Rgb[c] : (byte)0;
            rgba[at + 1] = drawn ? palette.Rgb[c + 1] : (byte)0;
            rgba[at + 2] = drawn ? palette.Rgb[c + 2] : (byte)0;
            rgba[at + 3] = cover;
        }
    }
}
