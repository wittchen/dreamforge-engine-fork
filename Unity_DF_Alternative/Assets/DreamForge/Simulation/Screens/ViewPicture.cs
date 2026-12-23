// SPDX-License-Identifier: GPL-3.0-only
// The picture over the 3D view (GameState.ViewOverlay): the mirror's flight and the flash of a mirror that hurts, drawn
// where the view stands with the view frame's pieces over it again (revenloft-re src/game/party/move.c); and the
// defeat's pictures from the play screen's pictures (src/game/combat/combat.c, game_over_sequence).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class ViewPicture
    {
        /// <summary>The RES file of the view pictures.</summary>
        public const int Group = 9;
        /// <summary>The RES file of the play screen's pictures (gd->res_base_hud).</summary>
        public const int HudGroup = 0;
        /// <summary>Where the picture stands: the view's top left corner.</summary>
        public const int Row = 4, Col = 0x20;
        /// <summary>The view's width and height.</summary>
        public const int Size = 0x100;

        /// <summary>
        /// Draws view picture <paramref name="picture"/> (counted from INIT's view picture base) into the view layer and
        /// the view frame's pieces over it (hud_draw_view_frame), or empties it for -1; nothing when it already stands there
        /// in the current picture set.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_mirror_flight")]
        [PortedFrom("revenloft-re", "src/game/party/move.c", "story_mirror_touch")]
        public static void Show(GameState g, int picture) => Draw(g, Group, picture, Row, Col);

        /// <summary>The same with the picture's top left corner at (<paramref name="row"/>, <paramref name="col"/>) of the screen: a scene's pictures that cover a part of the view.</summary>
        [PortedFrom("menzo-code2", "0x0002607c, 0x0002629c")]
        public static void Show(GameState g, int picture, int row, int col) => Draw(g, Group, picture, row, col);

        /// <summary>
        /// Draws play screen picture <paramref name="picture"/> (counted from INIT's play screen base, RES0) where the view
        /// stands and the view frame's pieces over it, as the defeat does (gfx_draw_resource_picture(4, 0x20, base + i, 0),
        /// hud_draw_view_frame); nothing when it already stands there in the current picture set.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "game_over_sequence")]
        public static void ShowHud(GameState g, int picture) => Draw(g, HudGroup, picture, Row, Col);

        /// <summary>The same with the picture's top left corner at (<paramref name="row"/>, <paramref name="col"/>) of the screen.</summary>
        [PortedFrom("menzo-code2", "0x00031d14")]
        public static void ShowHud(GameState g, int picture, int row, int col) => Draw(g, HudGroup, picture, row, col);

        // What stands in the view when it is black: no picture's number, so the next picture or -1 replaces it.
        const int BlackView = -2;

        /// <summary>The view black (colour 0) with the view frame's pieces over it, until the next picture or -1.</summary>
        [PortedFrom("menzo-code2", "0x0002687c")]
        public static void Black(GameState g)
        {
            var layers = g.Screen;
            layers.ShownViewPicture = BlackView;
            layers.View.Fill(IndexedCanvas.Clear);
            layers.View.Rect(Col, Row, Size, Size, 0);
            if (g.Art != null) PlayScreen.DrawViewPieces(layers.View, g.Art.Layout, g.PictureSet, g.Art.Sheet);
            layers.Version++;
        }

        static void Draw(GameState g, int group, int picture, int row, int col)
        {
            var layers = g.Screen;
            int set = g.PictureSet;
            if (picture == layers.ShownViewPicture && (picture < 0 || group == layers.ShownViewGroup && set == layers.ShownViewSet)) return;
            layers.ShownViewPicture = picture;
            layers.ShownViewGroup = group;
            layers.ShownViewSet = set;
            layers.View.Fill(IndexedCanvas.Clear);
            var art = g.Art;
            int pictureBase = art == null ? -1 : group == HudGroup ? art.HudBase : art.ViewPictureBase;
            if (picture >= 0 && pictureBase >= 0)
            {
                layers.View.Draw(art.Sprite(group, pictureBase + picture, 0), col, row, clip: new ScreenBox(Col, Row, Size, Size));   // gfx_draw_resource_picture(4, 0x20, base + i, group)
                PlayScreen.DrawViewPieces(layers.View, art.Layout, set, art.Sheet);       // hud_draw_view_frame
            }
            layers.Version++;
        }
    }
}
