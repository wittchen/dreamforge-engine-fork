// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's numbers in the draw list of the view (revenloft-re src/engine/view/sprites.c): the figure
// types with pictures of their own, the flickering missiles, the glow's picture and the two-layer fixtures.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdDrawList
    {
        /// <summary>
        /// Sets the game's numbers in <paramref name="t"/>: Strahd (type 8) with frames of his own and two layers, the crow
        /// (type 0x51) whose mode picks its row, type 0x21 whose attack states take no view step, the flickering missile
        /// types 0, 3, 4 and 7, the glow's halo (missile picture 0x41) and the two-layer fixtures 0x3c to 0x43.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_monsters, view_collect_missiles, view_pick_sprite_frame, view_draw_sprites, fixture_type_is_two_layer")]
        public static DrawTables SetNumbers(DrawTables t)
        {
            t.TwoLayerFigure = 8;
            t.ModeRowFigure = 0x51;
            t.FixedAttackFigure = 0x21;
            t.FlickeringMissiles = new[] { 0, 3, 4, 7 };
            t.GlowPicture = 0x41;
            t.TwoLayerFirst = 0x3c;
            t.TwoLayerLast = 0x43;
            return t;
        }

        /// <summary>The draw list's tables from the game's INIT, sprite layout, item and missile types, with the game's numbers.</summary>
        public static DrawTables Tables(GameInit init, SpriteLayout layout, ItemTypes items, ObjectType[] missileTypes, int missileBase) =>
            SetNumbers(DrawTables.From(init, layout, items, missileTypes, missileBase));
    }
}
