// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: how its automap classes a cell, what it remembers of a level over all games, the areas of the world, and
// the automap's layout. MenzoAutomapScreen draws and clicks.
using System;
using System.IO;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    /// <summary>What the automap keeps while the game runs.</summary>
    public sealed class MenzoMap
    {
        /// <summary>The map of the areas stands in place of the level's; stays so from one opening to the next.</summary>
        public bool AreaView;
        /// <summary>The area under the pointer, a place in <see cref="MenzoAutomapScreen"/>'s table; -1 none.</summary>
        public int Lit = -1;
        /// <summary>The areas the party has been in, one bit each (kept in the save).</summary>
        public int Areas;
    }

    public static class MenzoAutomap
    {
        /// <summary>A cell not shown, in a work file. The screen has <see cref="AutomapCells.None"/> for it.</summary>
        public const byte None = 0x80;
        /// <summary>The wall type that is no wall to the eye, and the map word's bits of an illusion and of one seen through.</summary>
        const int NothingWall = 0x3F, IllusionBit = 0x800, KnownBit = 0x200;
        /// <summary>In these two levels walls of one type each show as a closed door, the second only where it is a door without a record.</summary>
        const int WallDoorLevel = 0x21, WallDoorType = 0xf, LeafDoorLevel = 0x1e, LeafDoorType = 0xd;

        [PortedFrom("menzo-code2", "0x0006658e, 0x00010ad8, 0x00066610, 0x00066685, 0x00012bd4, 0x00013dfc")]
        public static readonly AutomapLayout Layout = new AutomapLayout
        {
            PictureBase = 112,                      // INIT entry 1
            CellPictures = 0x14, Stones = 0x0E, Key = 3, Backdrop = 0x15,
            ButtonBoxes = new[]
            {
                new AutomapButton(182, 4, 214, 13), new AutomapButton(182, 230, 213, 239), new AutomapButton(5, 110, 20, 132), new AutomapButton(378, 111, 393, 132),
                new AutomapButton(165, 246, 202, 265), new AutomapButton(165, 295, 202, 314), new AutomapButton(205, 246, 237, 279), new AutomapButton(205, 281, 237, 314),
                new AutomapButton(240, 246, 273, 279), new AutomapButton(240, 281, 273, 314), new AutomapButton(275, 263, 308, 296), new AutomapButton(310, 246, 351, 279),
                new AutomapButton(310, 281, 351, 314), new AutomapButton(354, 247, 387, 270), new AutomapButton(354, 290, 387, 313),
            },
            AddNoteButton = MenzoAutomapScreen.ButtonAddNote, DeleteNoteButton = MenzoAutomapScreen.ButtonDeleteNote,
            WallTiles = new byte[] { 6, 15, 14, 5, 12, 4, 0, 10, 13, 1, 3, 9, 2, 7, 8, 11 },
            PrintGlyphSolid = 0xDB,
            PrintGlyphs = new byte[] { 0xDF, 0xDC, 0xDD, 0xDE, 0xDF, 0xDC, 0xDD, 0xDE, 0xCD, 0xCD, 0xBA, 0xBA, 0xFA, 0xFA, 0xFA, 0xFA, 0xE9, 0xB0, 0x09, 0xB2 },
            LegendTiles = new byte[] { 6, 0x22, 0x2A, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38 },
            LegendText = 0x165,                     // from INIT entry 36 on
            LegendTree = 9,
            Font = 0,
            TitleText = 820 + 0x41,                 // INIT entry 37
            LastLevel = 0x37,
            TreeFirst = 0x5C, TreeLast = 0x5E, StarLast = 0x5E, Teleporter = -1, TrapDoor = -1,
            FileName = "AUTOMAPS\\AUTO???.MAP",
            SavedNotice = "MAP SAVED",              // the owner's decision for S, 20.12.2026
            TitleStays = true, PageInSteps = true, NoteEndsInCrLf = true,
            RememberedColours = Remembered(),
            Own = new MenzoAutomapScreen(),
        };

        [PortedFrom("menzo-code2", "0x00013dfc")]
        static byte[] Remembered()
        {
            const int ramp = 0x18;
            var map = new byte[256];
            for (int i = 0; i < map.Length; i++) map[i] = (byte)(ramp + i % ramp);
            return map;
        }

        /// <summary>The class bytes of <paramref name="level"/> for its work file: nothing of what is only remembered.</summary>
        public static byte[] ForWork(GameState g, LevelState level) => Classes(g, level, null);

        /// <summary>
        /// The class bytes of <paramref name="level"/>, row by row: the party's cell, when the level is
        /// the party's, and every seen open cell are floor; a seen wall is a wall, a door by its record and state, or an
        /// illusion not yet seen through; an unseen wall is shown as one next to a seen open cell; everything else is not shown.
        /// With <paramref name="memory"/> (1 for each cell to show as remembered) a remembered cell gets the class it would
        /// have if it were seen, with <see cref="AutomapCells.Remembered"/>, and the walls beside remembered floor show.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00011870, 0x00011554")]
        [OriginalBug("DF-E298", "the class bytes of the level just left were built with the party already on its arrival cell, so the cell with the arrival's coordinates became floor in the old level's map (as DF-E101 in the first game)",
                     "the party's cell is floor only in the party's level", "0x00011554")]
        public static byte[] Classes(GameState g, LevelState level, byte[] memory)
        {
            var data = level.Data;
            int width = data.Width, height = data.Height;
            byte floor = data.Header.Sky == AutomapCells.NoSky ? AutomapCells.FloorIndoor : AutomapCells.FloorOutdoor;
            int party = level == g.Here ? width * (g.PartyY >> 16) + (g.PartyX >> 16) : -1;
            var cells = new byte[width * height];
            bool Known(int at) => data.Cells[at].Seen || memory != null && memory[at] != 0;
            bool OpenFloor(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && Known(width * y + x) && data.Cells[width * y + x].WallType == 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int at = width * y + x, wall = data.Cells[at].WallType;
                    byte cls = None;
                    if (at == party) cls = floor;
                    else if (Known(at))
                    {
                        cls = wall == NothingWall || wall == 0 ? floor : Wall(level, x, y, data.Cells[at], floor);
                        if (!data.Cells[at].Seen) cls |= AutomapCells.Remembered;
                    }
                    else if (wall == NothingWall) cls = floor;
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

        // ==== The memory: what was ever seen of a level, in whatever game (Stone Prophet's too) ====

        const string MemoryFolder = "GSR";

        static string MemoryPath(GameState g, int level) =>
            string.IsNullOrEmpty(g.Automap.FileFolder) || g.Automap.Layout == null ? null : Path.Combine(g.Automap.FileFolder, MemoryFolder, AutomapPrint.FileName(g.Automap.Layout, level));

        /// <summary>One byte per cell of <paramref name="level"/>, 1 where it was ever seen; all 0 without a file.</summary>
        [PortedFrom("menzo-code2", "0x00013b80")]
        [PortedFrom("prophet-code2", "0x000140ec")]
        public static byte[] Memory(GameState g, LevelState level)
        {
            var seen = new byte[level.Data.Width * level.Data.Height];
            Read(MemoryPath(g, level.Number), seen);
            return seen;
        }

        // The file into `seen`; false when there is one that could not be read, which must not be written over then.
        static bool Read(string path, byte[] seen)
        {
            try
            {
                if (path != null && File.Exists(path))
                {
                    var file = File.ReadAllBytes(path);
                    Array.Copy(file, seen, Math.Min(file.Length, seen.Length));
                }
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>Adds the cells seen of <paramref name="level"/> to its memory: when the map opens, when the party leaves the level and when the game is saved.</summary>
        [PortedFrom("menzo-code2", "0x00013c80, 0x0002bd80")]
        [PortedFrom("prophet-code2", "0x000141ec, 0x00031db0")]
        [NotOriginal(NotOriginalKind.Addition, "the files lie in the game's own folder that the presentation gives, never in the folder of the original; as there, no save and no new game empties them (the owner's choice, 23.12.2026)")]
        public static void Remember(GameState g, LevelState level)
        {
            string path = level == null ? null : MemoryPath(g, level.Number);
            if (path == null) return;
            var seen = new byte[level.Data.Width * level.Data.Height];
            if (!Read(path, seen)) return;
            bool more = false;
            for (int i = 0; i < seen.Length; i++)
                if (seen[i] == 0 && level.Data.Cells[i].Seen)
                {
                    seen[i] = 1;
                    more = true;
                }
            if (!more) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, seen);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // ==== The areas ====

        /// <summary>The first and the last level of each area; a level in none of them belongs to no area.</summary>
        [PortedFrom("menzo-code2", "0x0007060f")]
        static readonly (int First, int Last)[] AreaLevels =
        {
            (0, 5), (8, 11), (13, 14), (16, 16), (18, 18), (21, 21), (24, 24), (27, 27), (30, 30), (33, 33), (35, 35), (36, 36), (38, 38), (40, 40), (42, 54),
        };

        /// <summary>The first level of area <paramref name="area"/>.</summary>
        public static int FirstLevel(int area) => AreaLevels[area].First;

        /// <summary>The party is in <paramref name="level"/>: its area shows on the map of the areas from now on.</summary>
        [PortedFrom("menzo-code2", "0x0002d4c8")]
        [OriginalBug("DF-E482", "an area reached over the world map, or while another screen stood, was not noted: it showed only once the party walked into another of its levels",
                     "every arrival notes the area (the owner's choice, 23.12.2026)", "0x0002d4c8")]
        public static void Visit(MenzoMap map, int level)
        {
            int area = Array.FindIndex(AreaLevels, a => level >= a.First && level <= a.Last);
            if (area >= 0) map.Areas |= 1 << area;
        }
    }
}
