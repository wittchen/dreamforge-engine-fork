// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: how its automap classes a cell, and the automap's layout. ProphetAutomapScreen draws; what the map
// remembers of a level over all games it shares with Menzoberranzan (MenzoAutomap.Memory, Remember).
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetAutomap
    {
        /// <summary>The floor of a cell that harms (map bit 0x2000), of the desert's edge, and of every other cell.</summary>
        public const byte HazardFloor = AutomapCells.FloorOutdoor, EdgeFloor = AutomapCells.FloorEdge, Floor = AutomapCells.FloorIndoor;
        const int NothingWall = 0x3F, HazardBit = 0x2000, IllusionBit = 0x800, KnownBit = 0x200;

        /// <summary>The original's table has two boxes more: one without a use over a part of the way out, and the window, a click on which chooses a cell for a spell.</summary>
        [PortedFrom("prophet-code2", "0x000828b6, 0x000107e0, 0x00082974, 0x00082995, 0x00082940, 0x00012f34, 0x00014378")]
        [NotOriginal(NotOriginalKind.Placeholder, "the choice of a cell on the map comes with the spell that asks for it (0x0001bba0, 0x000132a4)")]
        public static readonly AutomapLayout Layout = new AutomapLayout
        {
            PictureBase = 113,                      // INIT entry 1
            CellPictures = 0x14, Stones = 0x0E, Key = 3, Backdrop = 0x15,
            ButtonBoxes = new[]
            {
                new AutomapButton(182, 4, 214, 13), new AutomapButton(182, 230, 213, 239), new AutomapButton(5, 110, 20, 132), new AutomapButton(378, 111, 393, 132),
                new AutomapButton(165, 246, 202, 265), new AutomapButton(165, 295, 202, 314), new AutomapButton(205, 246, 237, 279), new AutomapButton(205, 281, 237, 314),
                new AutomapButton(240, 246, 273, 279), new AutomapButton(240, 281, 273, 314), new AutomapButton(275, 263, 308, 296), new AutomapButton(310, 263, 351, 296),
                new AutomapButton(310, 281, 351, 314), new AutomapButton(354, 247, 387, 270), new AutomapButton(354, 290, 387, 313),
            },
            AddNoteButton = MemoryAutomapScreen.ButtonAddNote, DeleteNoteButton = MemoryAutomapScreen.ButtonDeleteNote,
            WallTiles = new byte[] { 6, 15, 14, 5, 12, 4, 0, 10, 13, 1, 3, 9, 2, 7, 8, 11 },
            PrintGlyphSolid = 0xDB,
            PrintGlyphs = new byte[] { 0xDF, 0xDC, 0xDD, 0xDE, 0xDF, 0xDC, 0xDD, 0xDE, 0xCD, 0xCD, 0xBA, 0xBA, 0xFA, 0xFA, 0xFA, 0xFA, 0xE9, 0xB0, 0x09, 0xB2 },
            LegendTiles = new byte[] { 6, 0x22, 0x2A, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38 },
            LegendText = 0x167,                     // from INIT entry 36 on
            Font = 0,
            TitleText = 1098 + 0x41,                // INIT entry 37
            LastLevel = 0x37,
            TreeFirst = -1, TreeLast = -1, StarLast = -1, Teleporter = -1, TrapDoor = -1,
            FileName = "AUTOMAPS\\AUTO???.MAP",
            SavedNotice = "MAP SAVED",              // the owner's decision for S, 20.12.2026
            TitleStays = true, PageInSteps = true, NoteEndsInCrLf = true,
            RememberedColours = MenzoAutomap.Layout.RememberedColours,
            Own = new ProphetAutomapScreen(),
        };

        static byte FloorOf(LevelState level, int x, int y)
        {
            if ((level.Data.At(x, y).Word & HazardBit) != 0) return HazardFloor;
            return level.Number == ProphetDesert.Level && (y < 0x13 || y > 0xec || x > 0xec) ? EdgeFloor : Floor;
        }

        /// <summary>The class bytes of <paramref name="level"/> for its work file: nothing of what is only remembered.</summary>
        public static byte[] ForWork(GameState g, LevelState level) => Classes(g, level, null);

        /// <summary>
        /// The class bytes of <paramref name="level"/>, row by row: the party's cell, when the level is the
        /// party's, and every seen cell without a wall to the eye are floor; a seen wall is a wall, a door by its record and
        /// state, or an illusion not yet seen through; an unseen wall is shown as one next to a seen open cell.
        /// With <paramref name="memory"/> (1 for each cell to show as remembered) a remembered cell gets the class it would
        /// have if it were seen, with <see cref="AutomapCells.Remembered"/>, and the walls beside remembered floor show.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000117b0, 0x00011b30")]
        [OriginalBug("DF-E500", "the class bytes of the level just left were built with the party already on its arrival cell, so the cell with the arrival's coordinates became floor in the old level's map",
                     "the party's cell is floor only in the party's level (as DF-E298 in Menzoberranzan)", "0x000117b0")]
        public static byte[] Classes(GameState g, LevelState level, byte[] memory)
        {
            var data = level.Data;
            int width = data.Width, height = data.Height;
            int party = level == g.Here ? width * (g.PartyY >> 16) + (g.PartyX >> 16) : -1;
            var cells = new byte[width * height];
            bool Known(int at) => data.Cells[at].Seen || memory != null && memory[at] != 0;
            bool BesideFloor(int x, int y)
            {
                for (int row = y - 1; row <= y + 1; row++)
                    for (int col = x - 1; col <= x + 1; col++)
                        if (row >= 0 && col >= 0 && row < height && col < width && (row != y || col != x)
                            && Known(width * row + col) && data.At(col, row).WallType == 0) return true;
                return false;
            }
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var cell = data.At(x, y);
                    int at = width * y + x;
                    if (at == party) cells[at] = FloorOf(level, x, y);
                    else if (Known(at))
                    {
                        cells[at] = cell.WallType == 0 || cell.WallType == NothingWall ? FloorOf(level, x, y) : Wall(level, x, y, cell);
                        if (!cell.Seen) cells[at] |= AutomapCells.Remembered;
                    }
                    else cells[at] = cell.WallType != 0 && BesideFloor(x, y) ? AutomapCells.Wall : MenzoAutomap.None;
                }
            return cells;
        }

        [PortedFrom("prophet-code2", "0x000117b0")]
        static byte Wall(LevelState level, int x, int y, Cell cell)
        {
            if ((cell.Word & IllusionBit) != 0) return (cell.Word & KnownBit) == 0 ? AutomapCells.MarkedWall : FloorOf(level, x, y);
            if (!cell.DoorLeaf) return AutomapCells.Wall;
            if (level.Objects.Find(x, y) == null) return AutomapCells.DoorNoRecord;
            return level.Objects.DoorState(x, y) == 0x8000 ? AutomapCells.DoorClosed : AutomapCells.Door;
        }
    }
}
