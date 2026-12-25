// SPDX-License-Identifier: GPL-3.0-only
// The automap's layout of the game (docs/formats/images.md, "The automap (S)"): the pictures past the HUD base, the click
// rectangles, the wall tile per neighbour mask and the printer characters (revenloft-re src/game/ui/amtables.c,
// g_automap_tables), the legend, the file name (src/game/ui/automap_data.c), the strings, the font, the last level and
// the fixture types with a symbol of their own (src/game/ui/automap.c).
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdAutomap
    {
        /// <summary>The notice that the map's file is written; the German edition's is in StrahdGerman.</summary>
        internal const string MapSaved = "MAP SAVED";

        /// <summary>The layout. Rectangles as the original keeps them: first row, first column, last row, last column.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/amtables.c", "g_automap_tables")]
        [PortedFrom("revenloft-re", "src/game/ui/automap_data.c", "g_automap_legend_tiles, g_automap_file_name")]
        public static readonly AutomapLayout Layout = new AutomapLayout
        {
            CellPictures = 0x34, Stones = 0x35, Arrows = 0x36, Rails = 0x37, Buttons = 0x38, Key = 0x39, Book = 0x3A, Quill = 0x3B,
            Arches = 0x3C, SideArches = 0x3D, Backdrop = 0x3E, Eraser = 0x3F,
            ButtonBoxes = new[]
            {
                new AutomapButton(180, 3, 218, 12), new AutomapButton(180, 231, 218, 240), new AutomapButton(6, 110, 24, 132), new AutomapButton(375, 110, 394, 132),
                new AutomapButton(168, 248, 229, 281), new AutomapButton(243, 245, 270, 286), new AutomapButton(174, 292, 187, 302), new AutomapButton(243, 292, 256, 302),
                new AutomapButton(282, 256, 306, 303), new AutomapButton(310, 256, 334, 303), new AutomapButton(338, 256, 362, 303), new AutomapButton(366, 256, 390, 303),
            },
            WallTiles = new byte[] { 6, 15, 14, 5, 12, 4, 0, 10, 13, 1, 3, 9, 2, 7, 8, 11 },
            PrintGlyphSolid = 0xDB,
            PrintGlyphs = new byte[]
            {
                0xDF, 0xDC, 0xDD, 0xDE, 0xDF, 0xDC, 0xDD, 0xDE, 0xCD, 0xCD, 0xBA, 0xBA, 0xFA, 0xFA, 0xFA, 0xFA,
                0xE9, 0xB0, 0x09, 0xB2, 0x01, 0xF3, 0x00,
            },
            // AUTOMAP_LEGEND_ICONS, AUTOMAP_LEGEND_STRING_BASE, AUTOMAP_LEGEND_INDOOR_ONLY (automap.c:471-473)
            LegendTiles = new byte[] { 6, 0x22, 0x2A, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38 },
            LegendText = 0xE2,
            LegendTree = 9,
            Font = 1,
            TitleText = 0x26D,
            LastLevel = 0x1F,
            // automap_draw_cell_objects and automap_print: trees 0x3C-0x43 (printed '*' to 0x41), the exit 0xAD, the secret door 0x54
            TreeFirst = 0x3C, TreeLast = 0x43, StarLast = 0x41, Teleporter = 0xAD, TrapDoor = 0x54,
            FileName = "AUTOMAPS\\AUTO???.MAP",
            SavedNotice = MapSaved,      // the owner's decision, 20.12.2026 (AutomapScreen.Click)
            PressedTint = 4,
        };

        /// <summary>The figure types the automap shows as allies: those the party talks to and the bystanders.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_find_ally_at")]
        public static bool IsAlly(GameState g, int type) => StrahdSprites.IsTalkTarget(g, type) || StrahdSprites.IsBystander(type);
    }
}
