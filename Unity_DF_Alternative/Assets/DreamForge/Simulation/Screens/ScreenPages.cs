// SPDX-License-Identifier: GPL-3.0-only
// The original's two video pages (revenloft-re src/engine/gfx/cursor.c): a screen that draws on the hidden page and then
// shows it whole, or copies a part of it onto the shown page, or copies the shown page back to the hidden one. The
// conversation screen works this way (dialogue.c): what its timers draw stays hidden until a script shows it, and after
// the choice of the member who leaves the screen flips back to the page from before the question. The page shown is
// mirrored in the whole-screen layer (ScreenLayers.Full), so the presentation shows it as any whole screen.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public sealed class ScreenPages
    {
        readonly ScreenLayers layers;

        /// <summary>The two pages, 320 x 400 each.</summary>
        public readonly IndexedCanvas[] Page = { new IndexedCanvas(ScreenLayers.Width, ScreenLayers.Height), new IndexedCanvas(ScreenLayers.Width, ScreenLayers.Height) };
        /// <summary>The page the screens draw on (g_draw_page); a screen switches it after showing a page.</summary>
        public int DrawPage;
        /// <summary>The page shown (vid->show_page).</summary>
        public int ShowPage = 1;

        public ScreenPages(ScreenLayers layers)
        {
            this.layers = layers;
            Page[0].PruneCovered = Page[1].PruneCovered = true;     // drawn on for as long as a conversation lasts
        }

        /// <summary>The page the screens draw on.</summary>
        public IndexedCanvas Draw => Page[DrawPage];

        /// <summary>
        /// Opens the whole-screen layer for the pages: both pages empty (see-through), until a page or a part of one is
        /// shown.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's pages hold the play screen when a screen of its own begins; here they start empty (see-through) over the standing play screen (ScreenLayers.FullOverPlay)")]
        public void Open()
        {
            Page[0].Fill(IndexedCanvas.Clear);
            Page[1].Fill(IndexedCanvas.Clear);
            ShowPage = DrawPage ^ 1;
            layers.OpenFull();
            layers.FullOverPlay = true;
        }

        /// <summary>Closes the whole-screen layer: the play screen shows again.</summary>
        public void Close() => layers.CloseFull();

        /// <summary>Shows page <paramref name="page"/>; the other keeps what it held.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "gfx_page_show")]
        [NotOriginal(NotOriginalKind.Addition, "the cursor drawn on the new page and taken off the old one is the presentation's")]
        public void Show(int page)
        {
            ShowPage = page;
            layers.Full.CopyFrom(Page[page]);
            layers.Version++;
        }

        /// <summary>
        /// Shows page <paramref name="page"/> and copies it to the other page, so both hold the same picture. The item on
        /// the cursor rides on the pointer in the presentation.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "gfx_page_show_with_item")]
        [NotOriginal(NotOriginalKind.Addition, "the cursor and the item on it are the presentation's: it draws the held item on the pointer over every screen")]
        public void ShowWithItem(int page)
        {
            Show(page);
            Page[page ^ 1].CopyFrom(Page[page]);
        }

        /// <summary>
        /// Copies the part of page <paramref name="page"/> at <paramref name="row"/>, <paramref name="col"/>, of
        /// <paramref name="rows"/> x <paramref name="cols"/> pixels, onto the other page.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "gfx_page_copy_region")]
        [NotOriginal(NotOriginalKind.Addition, "the cursor over the part is the presentation's")]
        public void CopyRegion(int page, int row, int col, int rows, int cols)
        {
            int left = col & ~3;                                    // pf_video_copy_rect: whole groups of four columns
            var box = new ScreenBox(left, row, ((col & 3) + cols + 3) & ~3, rows);
            Page[page ^ 1].CopyRegion(Page[page], box);
            if ((page ^ 1) != ShowPage) return;
            layers.Full.CopyRegion(Page[page], box);
            layers.Version++;
        }

        /// <summary>Copies the page shown to the other page.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "gfx_page_show_back")]
        [NotOriginal(NotOriginalKind.Addition, "the cursor's saved background is the presentation's")]
        public void ShowBack() => Page[ShowPage ^ 1].CopyFrom(Page[ShowPage]);
    }
}
