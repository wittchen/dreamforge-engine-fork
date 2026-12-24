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
        /// The colours of every shade step for the level shader, 0 to WallShade.MostSteps row by row, 256 pixels each (RGBA):
        /// the palette's colour of (index - step), or with <paramref name="colours"/> (<see cref="ShadeTables"/>) of what that table names.
        /// </summary>
        public static byte[] Steps(Palette palette, byte[] colours)
        {
            if (palette == null) throw new ArgumentNullException(nameof(palette));
            var o = new byte[(WallShade.MostSteps + 1) * Palette.Colours * 4];
            for (int step = 0, at = 0; step <= WallShade.MostSteps; step++)
            for (int k = 0; k < Palette.Colours; k++, at += 4)
            {
                Buffer.BlockCopy(palette.Rgb, RowShade.Colour(colours, k, step) * 3, o, at, 3);
                o[at + 3] = 255;
            }
            return o;
        }

        // ==== HD pictures of walls, decals and sprites: darkened with the distance (docs/hd-textures.md, Notes) ====

        /// <summary>
        /// Gives every transparent pixel of a <see cref="Pack"/>ed picture of <paramref name="width"/> pixels a row the index
        /// of a drawn one next to it, the nearest counted in steps across and down; the cover stays. An HD picture's edge
        /// reaches a little beyond the original's, and there it takes the shade of the nearest drawn pixel.
        /// </summary>
        public static void FillUncovered(byte[] packed, int width)
        {
            if (packed == null) throw new ArgumentNullException(nameof(packed));
            int n = packed.Length / 2;
            var known = new bool[n];
            var queue = new int[n];
            int end = 0;
            for (int i = 0; i < n; i++)
                if (packed[2 * i + 1] != 0) { known[i] = true; queue[end++] = i; }
            for (int at = 0; at < end; at++)
            {
                int i = queue[at], x = i % width;
                if (x > 0) Take(i, i - 1);
                if (x < width - 1) Take(i, i + 1);
                if (i >= width) Take(i, i - width);
                if (i + width < n) Take(i, i + width);
            }

            void Take(int from, int to)
            {
                if (known[to]) return;
                known[to] = true;
                packed[2 * to] = packed[2 * from];
                queue[end++] = to;
            }
        }

        /// <summary>
        /// <see cref="Steps"/> of the palette <paramref name="shown"/> for HD pictures drawn in the palette <paramref name="own"/>
        /// (the shown one may be brighter, or that of a party that sees in the dark): the same colours, and in each one's alpha
        /// how much of the contrast around it is left (255 all, 0 none: near black, or in the fog at the end of P's tables):
        /// how far the entry and its neighbours in the palette's ramp still differ at that step, against how far they do in
        /// <paramref name="own"/>; an entry without a ramp has the mean of all. One more row at the end has the plain colours of
        /// <paramref name="own"/>. The level shader (ShadedPicture) moves a picture's pixel as the original's texels beneath it
        /// move from that row to the step's, and what it differs from them by that much.
        /// </summary>
        public static byte[] PictureSteps(Palette shown, Palette own, byte[] colours)
        {
            if (own == null) throw new ArgumentNullException(nameof(own));
            var o = Steps(shown, colours);
            int last = o.Length;
            Array.Resize(ref o, last + Palette.Colours * 4);
            for (int k = 0; k < Palette.Colours; k++)
            {
                Buffer.BlockCopy(own.Rgb, k * 3, o, last + k * 4, 3);
                o[last + k * 4 + 3] = 255;
            }
            var dark = new double[Palette.Colours];
            var plain = new double[Palette.Colours];
            for (int row = 0; row < last; row += Palette.Colours * 4)
            {
                Array.Clear(dark, 0, dark.Length);
                Array.Clear(plain, 0, plain.Length);
                double allDark = 0, allPlain = 0;
                for (int k = 1; k < Palette.Colours; k++)
                {
                    int at = 4 * k, below = at - 4;     // the ramps run from dark to light; a step can lead into the ramp before
                    if (Light(o, last + at) <= Light(o, last + below) || Light(o, row + at) < Light(o, row + below)) continue;
                    double both = 0, square = 0;
                    for (int c = 0; c < 3; c++)
                    {
                        double d = o[last + at + c] - o[last + below + c];
                        both += d * (o[row + at + c] - o[row + below + c]);
                        square += d * d;
                    }
                    dark[k] += both; dark[k - 1] += both; allDark += both;
                    plain[k] += square; plain[k - 1] += square; allPlain += square;
                }
                for (int k = 0; k < Palette.Colours; k++)
                {
                    double left = plain[k] > 0 ? dark[k] / plain[k] : allPlain > 0 ? allDark / allPlain : 1;
                    o[row + 4 * k + 3] = (byte)Math.Round(255 * Math.Max(0, Math.Min(1, left)));
                }
            }
            return o;

            static int Light(byte[] rgba, int at) => 299 * rgba[at] + 587 * rgba[at + 1] + 114 * rgba[at + 2];
        }
    }
}
