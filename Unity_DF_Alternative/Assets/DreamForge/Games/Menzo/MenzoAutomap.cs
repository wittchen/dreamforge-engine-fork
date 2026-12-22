// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: how its automap classes a cell. The work files hold the classes (docs/formats/levels.md); the screen
// that shows them comes with its stage.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoAutomap
    {
        /// <summary>A cell not shown.</summary>
        public const byte None = 0x80;
        /// <summary>The wall type that is no wall to the eye, and the map word's bits of an illusion and of one seen through.</summary>
        const int NothingWall = 0x3F, IllusionBit = 0x800, KnownBit = 0x200;
        /// <summary>In these two levels walls of one type each show as a closed door, the second only where it is a door without a record.</summary>
        const int WallDoorLevel = 0x21, WallDoorType = 0xf, LeafDoorLevel = 0x1e, LeafDoorType = 0xd;

        /// <summary>
        /// The class bytes of <paramref name="level"/> for its work file, row by row: the party's cell, when the level is
        /// the party's, and every seen open cell are floor; a seen wall is a wall, a door by its record and state, or an
        /// illusion not yet seen through; an unseen wall is shown as one next to a seen open cell; everything else is not shown.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00011870, 0x00011554")]
        [OriginalBug("DF-E298", "the class bytes of the level just left were built with the party already on its arrival cell, so the cell with the arrival's coordinates became floor in the old level's map (as DF-E101 in the first game)",
                     "the party's cell is floor only in the party's level", "0x00011554")]
        public static byte[] ForWork(GameState g, LevelState level)
        {
            var data = level.Data;
            int width = data.Width, height = data.Height;
            byte floor = data.Header.Sky == AutomapCells.NoSky ? AutomapCells.FloorIndoor : AutomapCells.FloorOutdoor;
            int party = level == g.Here ? width * (g.PartyY >> 16) + (g.PartyX >> 16) : -1;
            var cells = new byte[width * height];
            bool OpenFloor(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && data.Cells[width * y + x].Seen && data.Cells[width * y + x].WallType == 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int at = width * y + x, wall = data.Cells[at].WallType;
                    byte cls = None;
                    if (at == party || wall == NothingWall || wall == 0 && data.Cells[at].Seen) cls = floor;
                    else if (data.Cells[at].Seen) cls = Wall(level, x, y, data.Cells[at], floor);
                    else if (wall != 0)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if ((dx != 0 || dy != 0) && OpenFloor(x + dx, y + dy)) cls = AutomapCells.Wall;
                    }
                    cells[at] = cls;
                }
            return cells;
        }

        [PortedFrom("menzo-code2", "0x00011554")]
        static byte Wall(LevelState level, int x, int y, Cell cell, byte floor)
        {
            if ((cell.Word & IllusionBit) != 0) return (cell.Word & KnownBit) == 0 ? AutomapCells.MarkedWall : floor;
            if (!cell.DoorLeaf) return level.Number == WallDoorLevel && cell.WallType == WallDoorType ? AutomapCells.DoorClosed : AutomapCells.Wall;
            if (level.Objects.Find(x, y) == null) return level.Number == LeafDoorLevel && cell.WallType == LeafDoorType ? AutomapCells.DoorClosed : AutomapCells.DoorNoRecord;
            return level.Objects.DoorState(x, y) == 0x8000 ? AutomapCells.DoorClosed : AutomapCells.Door;
        }
    }
}
