// SPDX-License-Identifier: GPL-3.0-only
// What the simulation draws over the play screen (docs/architecture.md, "Screens"): a picture over the 3D view (the
// mirror's flight), the message line under the view, a page over everything while the world stands (a member's speech bubble, a text page, a picture, a placard),
// and a whole screen of its own instead of the play screen (the inventory, a document).
// The original draws these on its back page and flips back afterwards; here the page is a layer that is cleared again.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The frame of a spell effect animation standing over the portraits (spell_play_fx): over each member of
    /// <see cref="Members"/> (a bit per member, 0 when none plays) picture <see cref="Picture"/> (counted from the play
    /// screen's pictures) in frame <see cref="Frame"/> at row <see cref="Row"/>, column <see cref="Column"/> from the
    /// member's column, and a second copy at <see cref="SecondColumn"/> unless it is <see cref="None"/>.
    /// </summary>
    public sealed class PortraitFx
    {
        public const int None = -1;
        public int Members, Picture = None, Frame, Row, Column, SecondColumn = None;
        /// <summary>The row counts from each member's part of the strip.</summary>
        public bool FromMember;
    }

    public sealed class ScreenLayers
    {
        public const int Width = 320, Height = 400;

        /// <summary>The picture over the 3D view (<see cref="ViewPicture"/>), under the message line and the page; empty without one.</summary>
        public readonly IndexedCanvas View = new IndexedCanvas(Width, Height);
        /// <summary>The view picture standing in <see cref="View"/>, -1 for none.</summary>
        public int ShownViewPicture = -1;
        /// <summary>The RES file it comes from: <see cref="ViewPicture.Group"/> or <see cref="ViewPicture.HudGroup"/>.</summary>
        public int ShownViewGroup = ViewPicture.Group;
        /// <summary>The palette set the view frame's pieces over it were drawn in.</summary>
        public int ShownViewSet = -1;

        /// <summary>The strips of the defeat's wipe: one per screen row.</summary>
        public const int WipeStrips = 400;
        /// <summary>The 4-pixel steps a strip of the wipe takes across the screen.</summary>
        public const int WipeSteps = Width / 4;

        /// <summary>
        /// Ticks the presentation plays a wipe's strips over: as long as the picture behind it stands
        /// (CombatFlow.Defeat's step).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's wipe runs at the machine's pace and takes no clock ticks; the presentation plays its strips over the 18 ticks the picture behind it stands")]
        public const int WipeTicks = CombatFlow.DefeatStepTicks;

        /// <summary>How many wipes ran on these layers (0 in a new game): the presentation plays each new one.</summary>
        public int Wipes;
        /// <summary>The passes the last wipe took.</summary>
        public int WipePasses;
        /// <summary>
        /// The last wipe's pass of each step: entry strip x <see cref="WipeSteps"/> + step is the pass (0 ..
        /// <see cref="WipePasses"/> - 1) in which strip (screen row) strip was uncovered from column step x 4 to
        /// step x 4 + 3. Only for the presentation; not in the save.
        /// </summary>
        public readonly ushort[] WipePass = new ushort[WipeStrips * WipeSteps];

        /// <summary>
        /// The defeat's wipe: 400 strips, one per row, each uncovered from the left edge to column 320 in steps of 4
        /// pixels, a strip waiting 10 to 24 passes before its first step and 0 to 4 passes after each; it ends when every
        /// strip is done. The waits are drawn from <paramref name="random"/> as the original draws them (one per strip, then
        /// one per step: 32400 in all), so the game's random numbers go on as after the original's wipe. Each step's pass
        /// is kept (<see cref="WipePass"/>) for the presentation to play.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/wipe.c", "gfx_wipe_random_rows")]
        [NotOriginal(NotOriginalKind.Placeholder, "the steps' copies from the hidden page are the presentation's: the picture behind the wipe stands at once in the view layer, " +
                                                  "and the pass of each step is kept for the presentation to play the strips")]
        public void WipeRandomRows(Core.OriginalRandom random)
        {
            var x = new int[WipeStrips];
            var delay = new int[WipeStrips];
            var done = new bool[WipeStrips];
            for (int k = 0; k < WipeStrips; k++) delay[k] = ((random.Next() * 15) >> 15) + 10;
            int finished = 0, pass = 0;
            do
            {
                for (int k = 0; k < WipeStrips; k++)
                {
                    if (done[k]) continue;
                    if (delay[k] == 0)
                    {
                        delay[k] = (random.Next() * 5) >> 15;
                        WipePass[k * WipeSteps + x[k] / 4] = (ushort)pass;
                        x[k] += 4;                                 // gfx_rect_copy(page ^ 1, k, x, k, x, 1, 4)
                        if (x[k] >= Width) { finished++; done[k] = true; }
                    }
                    else delay[k]--;
                }
                pass++;
            } while (finished != WipeStrips);
            WipePasses = pass;
            Wipes++;
            Version++;
        }

        /// <summary>The spell effect animation's picture over the portraits while it plays (spell_play_fx), drawn by <see cref="PlayScreen.Compose"/>.</summary>
        public readonly PortraitFx Fx = new PortraitFx();

        /// <summary>The message line (hud_msg_draw); stays until it is restored.</summary>
        public readonly IndexedCanvas Message = new IndexedCanvas(Width, Height);
        /// <summary>The page shown while a screen waits for a click; empty when none is open.</summary>
        public readonly IndexedCanvas Page = new IndexedCanvas(Width, Height);
        /// <summary>Counts every change of the layers, so the presentation redraws them once per change.</summary>
        public int Version;

        /// <summary>The placard's own tiles (<see cref="Placard"/>): for a film without its file the game's random generator stays as the original's would be.</summary>
        public readonly Core.OriginalRandom PlacardTiles = new Core.OriginalRandom(1);

        /// <summary>Whether a page is open.</summary>
        public bool PageOpen;

        /// <summary>
        /// A whole screen of its own, 320 x 400, instead of the play screen (the inventory, a document): the original
        /// draws it on the page it shows; empty when none is open.
        /// </summary>
        public readonly IndexedCanvas Full = new IndexedCanvas(Width, Height);
        /// <summary>Whether the whole screen is open (the play screen under it is hidden, unless <see cref="FullOverPlay"/>).</summary>
        public bool FullOpen;
        /// <summary>The whole screen lies over the standing play screen instead of hiding it: its see-through pixels show the play screen (the conversation's pages).</summary>
        public bool FullOverPlay;

        /// <summary>The original's two video pages for a screen that draws hidden and shows later (the conversation); the page shown stands in <see cref="Full"/>.</summary>
        public readonly ScreenPages Pages;

        public ScreenLayers() { Pages = new ScreenPages(this); }

        /// <summary>Opens the whole screen: empty, instead of the play screen.</summary>
        public IndexedCanvas OpenFull()
        {
            Full.Fill(IndexedCanvas.Clear);
            FullOpen = true;
            FullOverPlay = false;
            Version++;
            return Full;
        }

        /// <summary>Closes the whole screen: the play screen shows again.</summary>
        public void CloseFull()
        {
            Full.Fill(IndexedCanvas.Clear);
            FullOpen = false;
            FullOverPlay = false;
            Version++;
        }

        Picture blockPicture;
        int blockRow, blockRows;

        /// <summary>Keeps rows <paramref name="row"/> .. <paramref name="row"/> + <paramref name="rows"/> - 1 of the whole screen to be put back (gfx_get_block).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_get_block")]
        public void GetBlock(int row, int rows)
        {
            blockRow = row;
            blockRows = rows;
            var block = new short[rows * Width];
            System.Array.Copy(Full.Px, row * Width, block, 0, block.Length);
            blockPicture = BlockPicture(block, Width, rows);
        }

        /// <summary>
        /// Puts the rows kept by <see cref="GetBlock"/> back on the whole screen (gfx_put_block). Drawn as a picture of
        /// those rows, so a presentation that replays the drawing (HD) sees it too.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_put_block")]
        [NotOriginal(NotOriginalKind.Addition, "the block becomes a picture drawn over the rows (cleared first), so the replayed drawing keeps it; see-through pixels stay see-through")]
        public void PutBlock()
        {
            if (blockPicture.IsEmpty) return;
            Full.Erase(0, blockRow, Width, blockRows);
            Full.Draw(blockPicture, 0, blockRow);
        }

        /// <summary>
        /// A picture of <paramref name="rows"/> rows of <paramref name="cols"/> palette indices (row after row), as the
        /// original's grabbed sprites (gfx_grab_sprite): <see cref="IndexedCanvas.Clear"/> pixels stay see-through (a
        /// colour below 255 the block does not use becomes the see-through one; 255 in the header means none), the width
        /// is made a multiple of 8 with see-through pixels on the right.
        /// </summary>
        public static Picture BlockPicture(short[] block, int cols, int rows)
        {
            int width = (cols + 7) & ~7;
            var used = new bool[256];
            bool clear = width != cols;
            foreach (short k in block) { if (k < 0) clear = true; else used[k] = true; }
            int transparent = SpriteSheet.NoTransparency;
            if (clear) for (int k = 0; k < SpriteSheet.NoTransparency; k++) if (!used[k]) { transparent = k; break; }
            var entry = new byte[5 + SpriteSheet.HeaderSize + width * rows];
            entry[0] = (byte)'E'; entry[1] = (byte)'H'; entry[2] = SpriteSheet.Type; entry[3] = SpriteSheet.HeaderSize;
            entry[5] = 1;                                   // one sprite
            entry[7] = (byte)rows; entry[8] = (byte)(rows >> 8);
            entry[9] = (byte)(width / 8);
            entry[10] = (byte)transparent;                  // compression 0: the pixels as they are
            int o = 5 + SpriteSheet.HeaderSize;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < width; c++)
                {
                    short k = c < cols ? block[r * cols + c] : IndexedCanvas.Clear;
                    entry[o + r * width + c] = k < 0 ? (byte)transparent : (byte)k;
                }
            return Picture.Of(SpriteSheet.Decode(entry));
        }

        /// <summary>Opens the page: empty, over the play screen.</summary>
        public IndexedCanvas OpenPage()
        {
            Page.Fill(IndexedCanvas.Clear);
            PageOpen = true;
            Version++;
            return Page;
        }

        /// <summary>Closes the page: the play screen under it shows again.</summary>
        public void ClosePage()
        {
            Page.Fill(IndexedCanvas.Clear);
            PageOpen = false;
            Version++;
        }
    }
}
