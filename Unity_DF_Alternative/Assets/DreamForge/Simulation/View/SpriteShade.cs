// SPDX-License-Identifier: GPL-3.0-only
// The original's distance shading of sprites: the shade pair of a figure, fixture, floor item or missile by its projected
// size (docs/formats/sintab.md, "Sprites and decals").
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// How dark the original draws a sprite: its projected size, plus what its figure's type adds, picks a pair of shade
    /// steps from the wall shade table (<see cref="RowShade.Walls"/>), one pair for the whole picture; the steps alternate
    /// from row to row, and the pair is swapped by screen column or by drawn picture column (<see cref="Swapped"/>).
    /// </summary>
    [NotOriginal(NotOriginalKind.Placeholder, "the steps alternate by the row's parity on the window; the original's column scalers (compiled into SINTAB) are taken to start with the low byte at the picture's first drawn row, as the engine does for walls")]
    public static class SpriteShade
    {
        /// <summary>The nearest depth view_project_point projects (16.16 cells along the view, less its 1/8 cell): nearer is not drawn.</summary>
        public const int NearestDepth = 0x5800;

        /// <summary>
        /// The projected size of a sprite at <paramref name="depth"/> (16.16 cells along the view, after view_project_point's
        /// 1/8 cell): view_param_a / (depth >> 8), 16 bits, the draw list's distance.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "view_project_point")]
        public static int Size(ViewTables t, int depth)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (depth < NearestDepth) depth = NearestDepth;
            return (t.WallScale / (depth >> 8)) & 0xFFFF;
        }

        /// <summary>
        /// The shade pair of a sprite drawn at <paramref name="size"/> (the draw list's size, smaller for the two-layer
        /// figure): entry (size rounded down to whole 8ths, halved) plus <paramref name="shadeAdd"/> (the figure type's word
        /// +0x27, 0 for the other kinds) of the wall table; beyond the table's end unshaded (0, not the last pair as for
        /// walls). Capped at 0x808 as one 16-bit number, before the odd columns swap the bytes. <paramref name="light"/>
        /// steps come off both (M, <see cref="DrawEntry.Light"/>), never below 0.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprscale.c", "view_draw_scaled_sprite")]
        [PortedFrom("menzo-code2", "0x0005160c")]
        public static int Pair(RowShade s, int size, int shadeAdd, int light = 0)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            int k = ((size & 0xFFF8) >> 1) + shadeAdd;
            int sh = k >= 0 && k < s.Walls.Length ? s.Walls[k] : 0;
            if (sh > 0x808) sh = 0x808;
            return light == 0 ? sh : Math.Max(0, (sh & 0xFF) - light) | Math.Max(0, (sh >> 8) - light) << 8;
        }

        /// <summary>
        /// Whether the pair is swapped for picture column <paramref name="column"/> drawn at window column
        /// <paramref name="screenColumn"/>. With the option Sprite Dithering on, on odd window columns. Off, after every
        /// drawn picture column: the original draws columns <paramref name="half"/> - 1 down to the picture's first
        /// (<paramref name="first"/>), then on from <paramref name="half"/> (or the first, if that lies right of it), the
        /// first drawn with the pair as it is, so a column is swapped when the columns drawn before it are odd in number.
        /// <paramref name="half"/> is the picture's width (its word +0) halved.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprscale.c", "draw_run, view_draw_scaled_sprite")]
        [NotOriginal(NotOriginalKind.Placeholder, "with Sprite Dithering off every picture column counts as drawn; the original skips the columns its scaler leaves out at small sizes and those hidden by walls, which don't swap the pair")]
        public static bool Swapped(bool dither, int screenColumn, int column, int half, int first)
        {
            if (dither) return (screenColumn & 1) != 0;
            int drawnBefore = column < half ? half - 1 - column : column - first;
            return (drawnBefore & 1) != 0;
        }
    }
}
