// SPDX-License-Identifier: GPL-3.0-only
// The picture over the 3D view (GameState.ViewOverlay): the mirror's flight and the flash of a mirror that hurts, drawn
// where the view stands with the view frame's pieces over it again (revenloft-re src/game/party/move.c).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class ViewPicture
    {
        /// <summary>The RES file of the view pictures.</summary>
        public const int Group = 9;
        /// <summary>Where the picture stands: the view's top left corner.</summary>
        public const int Row = 4, Col = 0x20;

        /// <summary>
        /// Draws view picture <paramref name="picture"/> (counted from INIT's view picture base) into the view layer and
        /// the view frame's pieces over it (hud_draw_view_frame), or empties it for -1; nothing when it already stands there
        /// in the current palette set.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_mirror_flight")]
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_mirror_touch")]
        public static void Show(GameState g, int picture)
        {
            var layers = g.Screen;
            int set = System.Math.Max(0, g.PaletteSet);
            if (picture == layers.ShownViewPicture && (picture < 0 || set == layers.ShownViewSet)) return;
            layers.ShownViewPicture = picture;
            layers.ShownViewSet = set;
            layers.View.Fill(IndexedCanvas.Clear);
            var art = g.Art;
            if (picture >= 0 && art != null && art.ViewPictureBase >= 0)
            {
                layers.View.Draw(art.Sprite(Group, art.ViewPictureBase + picture, 0), Col, Row);   // gfx_draw_resource_picture(4, 0x20, base + i, 9)
                PlayScreen.DrawViewPieces(layers.View, art.Layout, set, art.Sheet);              // hud_draw_view_frame
            }
            layers.Version++;
        }
    }
}
