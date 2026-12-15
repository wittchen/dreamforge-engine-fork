// SPDX-License-Identifier: GPL-3.0-only
// What the simulation draws over the play screen (docs/architecture.md, "Screens"): a picture over the 3D view (the
// mirror's flight), the message line under the view, and a page over everything while the world stands (a member's speech bubble, a text page, a picture, a placard).
// The original draws these on its back page and flips back afterwards; here the page is a layer that is cleared again.
namespace DreamForge.Simulation
{
    public sealed class ScreenLayers
    {
        public const int Width = 320, Height = 400;

        /// <summary>The picture over the 3D view (<see cref="ViewPicture"/>), under the message line and the page; empty without one.</summary>
        public readonly IndexedCanvas View = new IndexedCanvas(Width, Height);
        /// <summary>The view picture standing in <see cref="View"/>, -1 for none.</summary>
        public int ShownViewPicture = -1;
        /// <summary>The palette set the view frame's pieces over it were drawn in.</summary>
        public int ShownViewSet = -1;
        /// <summary>The message line (hud_msg_draw); stays until it is restored.</summary>
        public readonly IndexedCanvas Message = new IndexedCanvas(Width, Height);
        /// <summary>The page shown while a screen waits for a click; empty when none is open.</summary>
        public readonly IndexedCanvas Page = new IndexedCanvas(Width, Height);
        /// <summary>Counts every change of the layers, so the presentation redraws them once per change.</summary>
        public int Version;

        /// <summary>The placards' own tiles (<see cref="Placard"/>): the game's random generator stays as the original's would be.</summary>
        public readonly Core.OriginalRandom PlacardTiles = new Core.OriginalRandom(1);

        /// <summary>Whether a page is open.</summary>
        public bool PageOpen;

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
