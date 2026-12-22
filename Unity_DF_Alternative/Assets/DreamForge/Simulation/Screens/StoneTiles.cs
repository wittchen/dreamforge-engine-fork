// SPDX-License-Identifier: GPL-3.0-only
// The stone tiles (16 rows x 8 columns) a game lays behind its save screens and questions: which pictures they are and in
// which order the random numbers choose among them. S's by default; another game brings its own (SaveScreenLayout.Stones).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public sealed class StoneTiles
    {
        /// <summary>S's: the entry past the HUD base, four fill pictures that also lie under the edges, side edges of two pictures each.</summary>
        public static readonly StoneTiles Default = new StoneTiles();

        /// <summary>The RES file and the entry, counted from the HUD base when <see cref="PastHudBase"/>.</summary>
        public int Group, Entry = 0x35;
        public bool PastHudBase = true;
        /// <summary>The fill's pictures, from 0 on, and whether it lies under the edges too.</summary>
        public int Fills = 4;
        public bool FillsUnderEdges = true;
        /// <summary>The top's and the bottom's first picture and how far their second one is from it.</summary>
        public int Top = 9, Bottom = 5, Second = 1;
        /// <summary>The side edges' pictures; each has a second one <see cref="Second"/> on when <see cref="SidesVary"/>.</summary>
        public int Left = 0xc, Right = 0xe;
        public bool SidesVary = true;
        /// <summary>The corners.</summary>
        public int TopLeft = 8, TopRight = 0xb, BottomLeft = 4, BottomRight = 7;

        /// <summary>
        /// Covers the rectangle whose edge tiles lie at rows <paramref name="top"/> and <paramref name="bottom"/> and columns
        /// <paramref name="left"/> and <paramref name="right"/>: the fill, the top and bottom edges column by column from
        /// <paramref name="firstCol"/> on, the side edges row by row, the corners.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_draw_slot_screen")]
        [PortedFrom("menzo-code2", "0x00014060, 0x00018888")]
        public void Cover(IndexedCanvas page, ScreenArt art, OriginalRandom random, int top, int left, int bottom, int right, int firstCol)
        {
            int in16 = FillsUnderEdges ? 0 : 0x10, in8 = FillsUnderEdges ? 0 : 8;
            for (int row = top + in16; row <= bottom - in16; row += 0x10)
                for (int col = left + in8; col <= right - in8; col += 8) Tile(page, art, Of(random, Fills), row, col);
            for (int col = firstCol; col < right; col += 8)
            {
                Tile(page, art, Top + Of(random, 2) * Second, top, col);
                Tile(page, art, Bottom + Of(random, 2) * Second, bottom, col);
            }
            for (int row = top + 0x10; row < bottom; row += 0x10)
            {
                Tile(page, art, Left + (SidesVary ? Of(random, 2) * Second : 0), row, left);
                Tile(page, art, Right + (SidesVary ? Of(random, 2) * Second : 0), row, right);
            }
            Tile(page, art, TopLeft, top, left);
            Tile(page, art, TopRight, top, right);
            Tile(page, art, BottomLeft, bottom, left);
            Tile(page, art, BottomRight, bottom, right);
        }

        static int Of(OriginalRandom random, int pictures) => (int)((uint)random.Next() * (uint)pictures >> 15);

        public void Tile(IndexedCanvas page, ScreenArt art, int sprite, int row, int col)
        {
            if (art == null || PastHudBase && art.HudBase < 0) return;
            page.Draw(art.Sprite(Group, PastHudBase ? art.HudBase + Entry : Entry, sprite), col, row);
        }
    }

    /// <summary>The message panel's places (<see cref="MessagePanel"/>), S's by default.</summary>
    public sealed class MessagePanelLayout
    {
        public static readonly MessagePanelLayout Default = new MessagePanelLayout();

        /// <summary>The frame's row and the text's, and the font.</summary>
        public int Row = MessagePanel.Row, TextRow = MessagePanel.TextRow, Font = MessagePanel.Font;
        /// <summary>The frame of a game whose stone frame is not S's (<see cref="StoneFrame"/>): canvas, pictures, random numbers, row, column, rows, columns.</summary>
        public System.Action<IndexedCanvas, ScreenArt, OriginalRandom, int, int, int, int> Frame = StoneFrame.Draw;
    }
}
