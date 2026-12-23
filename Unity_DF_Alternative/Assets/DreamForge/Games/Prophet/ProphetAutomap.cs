// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: how its automap classes a cell. The work files hold the classes (docs/formats/levels.md); the screen that
// shows them comes with its stage.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetAutomap
    {
        /// <summary>The floor of a cell that harms (map bit 0x2000), of the desert's edge, and of every other cell.</summary>
        public const byte HazardFloor = 0x2e, EdgeFloor = 0x2d, Floor = 0x2f;
        const int NothingWall = 0x3F, HazardBit = 0x2000, IllusionBit = 0x800, KnownBit = 0x200;

        static byte FloorOf(LevelState level, int x, int y)
        {
            if ((level.Data.At(x, y).Word & HazardBit) != 0) return HazardFloor;
            return level.Number == ProphetDesert.Level && (y < 0x13 || y > 0xec || x > 0xec) ? EdgeFloor : Floor;
        }

        /// <summary>
        /// The class bytes of <paramref name="level"/> for its work file, row by row: the party's cell, when the level is the
        /// party's, and every seen cell without a wall to the eye are floor; a seen wall is a wall, a door by its record and
        /// state, or an illusion not yet seen through; an unseen wall is shown as one next to a seen open cell.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000117b0, 0x00011b30")]
        [OriginalBug("DF-E500", "the class bytes of the level just left were built with the party already on its arrival cell, so the cell with the arrival's coordinates became floor in the old level's map",
                     "the party's cell is floor only in the party's level (as DF-E298 in Menzoberranzan)", "0x000117b0")]
        public static byte[] ForWork(GameState g, LevelState level)
        {
            var data = level.Data;
            int width = data.Width, height = data.Height;
            int party = level == g.Here ? width * (g.PartyY >> 16) + (g.PartyX >> 16) : -1;
            var cells = new byte[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var cell = data.At(x, y);
                    int at = width * y + x;
                    if (at == party || cell.Seen && (cell.WallType == 0 || cell.WallType == NothingWall)) cells[at] = FloorOf(level, x, y);
                    else if (cell.Seen) cells[at] = Wall(level, x, y, cell);
                    else cells[at] = cell.WallType != 0 && BesideSeenFloor(data, x, y) ? AutomapCells.Wall : MenzoAutomap.None;
                }
            return cells;
        }

        static bool BesideSeenFloor(Level data, int x, int y)
        {
            for (int row = y - 1; row <= y + 1; row++)
                for (int col = x - 1; col <= x + 1; col++)
                    if (row >= 0 && col >= 0 && row < data.Height && col < data.Width && (row != y || col != x)
                        && data.At(col, row).Seen && data.At(col, row).WallType == 0) return true;
            return false;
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
