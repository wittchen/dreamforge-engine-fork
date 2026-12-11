// SPDX-License-Identifier: GPL-3.0-only
// The stone frame behind the speech bubble and the text page (revenloft-re src/game/ui/hud.c, ui_draw_stone_frame):
// corner, edge and fill tiles of the play screen's pictures (HUD base + 0x29 to 0x2b), each edge and fill tile one of
// its variants drawn from the random generator.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class StoneFrame
    {
        /// <summary>The pictures past the HUD base: the tiles (16 rows x 8 columns), the top and bottom ornaments, the side ornament.</summary>
        public const int Tiles = 0x29, Ornaments = 0x2a, SideOrnament = 0x2b;

        /// <summary>
        /// Draws the frame around the rectangle at (<paramref name="row"/>, <paramref name="col"/>) of
        /// <paramref name="rows"/> x <paramref name="cols"/> pixels: at least 0x40 x 0x50, rounded up to 32 rows and 16
        /// columns. The corners, the top and bottom ornaments and the side ornament first, then the edges and the fill,
        /// each tile a variant from <paramref name="random"/> (two per edge tile, four per fill tile).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "ui_draw_stone_frame")]
        public static void Draw(IndexedCanvas canvas, ScreenArt art, OriginalRandom random, int row, int col, int rows, int cols)
        {
            if (rows < 0x40) rows = 0x40;
            if (cols < 0x50) cols = 0x50;
            rows = rows + 0x1f & ~0x1f;
            cols = cols + 0xf & ~0xf;
            Tile(canvas, art, Tiles, 8, row - 0x10, col - 8);
            Tile(canvas, art, Tiles, 4, row + rows, col - 8);
            Tile(canvas, art, Tiles, 7, row + rows, col + cols);
            Tile(canvas, art, Tiles, 0xb, row - 0x10, col + cols);
            Tile(canvas, art, Ornaments, 0, row + (rows - 0x40) / 2, col - 0x20);
            Tile(canvas, art, Ornaments, 1, row + (rows - 0x40) / 2, col + cols);
            Tile(canvas, art, SideOrnament, 0, row + rows, (cols - 0x50) / 2 + col);
            for (int j = 0; j < cols; j += 8) Tile(canvas, art, Tiles, Two(random) + 9, row - 0x10, col + j);
            for (int j = 0; j < (cols - 0x50) / 2; j += 8)
            {
                Tile(canvas, art, Tiles, Two(random) + 5, row + rows, col + j);
                Tile(canvas, art, Tiles, Two(random) + 5, row + rows, col + cols - 8 - j);
            }
            for (int i = 0; i < (rows - 0x40) / 2; i += 0x10)
            {
                Tile(canvas, art, Tiles, Two(random) + 0xc, row + i, col - 8);
                Tile(canvas, art, Tiles, Two(random) + 0xc, row + rows - 0x10 - i, col - 8);
                Tile(canvas, art, Tiles, Two(random) + 0xe, row + i, col + cols);
                Tile(canvas, art, Tiles, Two(random) + 0xe, row + rows - 0x10 - i, col + cols);
            }
            for (int i = 0; i < rows; i += 0x10)
                for (int j = 0; j < cols; j += 8) Tile(canvas, art, Tiles, Four(random), row + i, col + j);
        }

        static int Two(OriginalRandom random) => (int)((uint)random.Next() * 2 >> 15);

        static int Four(OriginalRandom random) => (int)((uint)random.Next() * 4 >> 15);

        // gfx_draw_res_clip(sprite, row, col, HUD base + picture, 0): drawn clipped to the screen.
        static void Tile(IndexedCanvas canvas, ScreenArt art, int picture, int sprite, int row, int col)
        {
            if (art == null || art.HudBase < 0) return;
            canvas.Draw(art.Sprite(0, art.HudBase + picture, sprite), col, row);
        }
    }
}
