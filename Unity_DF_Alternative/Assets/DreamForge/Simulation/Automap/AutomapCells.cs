// SPDX-License-Identifier: GPL-3.0-only
// The automap's rules (revenloft-re src/game/ui/automap.c): the class byte of each cell built from the level's map words,
// the tile of a wall-like cell chosen by its neighbours, the lookups of what stands on a cell, the scroll origin and the
// level shown. They draw nothing; AutomapScreen draws with them. Map coordinates are the engine's: x the column (the
// party's PartyX, a figure's Col), y the row; the window draws x down and y across.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class AutomapCells
    {
        /// <summary>A cell not shown (AUTOMAP_CLASS_NONE).</summary>
        public const byte None = 0xFF;
        /// <summary>The bit of a class byte for a cell only remembered from earlier, not seen in this game (M); <see cref="None"/> has it too.</summary>
        public const int Remembered = 0x40;
        /// <summary>Class bytes below this are wall-like (AUTOMAP_CLASS_WALL_LIMIT).</summary>
        public const int WallLimit = 0x20;
        /// <summary>The wall-like classes: a plain wall, a door with a cell record, a door without one, a door whose open state is 0x8000 (closed, or a record that is no door), a wall with the mark bit (an illusion).</summary>
        public const byte Wall = 1, Door = 2, DoorNoRecord = 3, DoorClosed = 4, MarkedWall = 5;
        /// <summary>Open floor under a ceiling and under the sky; also their tiles.</summary>
        public const byte FloorIndoor = (byte)'/', FloorOutdoor = (byte)'.';
        /// <summary>P: the floor at the desert's edge.</summary>
        public const byte FloorEdge = (byte)'-';
        /// <summary>A level header's sky byte for a level without a sky (the ceiling is drawn).</summary>
        public const int NoSky = 0xFF;
        /// <summary>The window: cells down (map columns) and across (map rows) (AUTOMAP_WINDOW_COLS, AUTOMAP_WINDOW_ROWS).</summary>
        public const int WindowCols = 0x30, WindowRows = 0x2F;
        /// <summary>The smallest scroll origin and the party's distance from it when centred (AUTOMAP_ORIGIN_MIN, AUTOMAP_CENTRE_OFFSET).</summary>
        public const int OriginMin = -0x28, CentreOffset = 0x18;
        /// <summary>A hostile figure in sight shows within this many cells of the party on both axes (AUTOMAP_VISIBLE_RADIUS).</summary>
        public const int VisibleRadius = 10;
        /// <summary>The map word's mark bit (bit 11, revenloft-re include/world.h `mark`; the engine's Cell.Illusion).</summary>
        const int MarkBit = 0x800;

        /// <summary>The level shown: the party's when live, else the visited level the automap shows.</summary>
        public static LevelState Shown(GameState g) => g.Automap.Live ? g.Here : g.Levels[g.Automap.Level];

        /// <summary>Puts the scroll origin so that the party's cell lies 24 cells from it on both axes, not below -40.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_centre_on_party")]
        public static void CentreOnParty(GameState g)
        {
            var a = g.Automap;
            a.OriginX = (g.PartyX >> 16) - CentreOffset;
            a.OriginY = (g.PartyY >> 16) - CentreOffset;
            if (a.OriginX < OriginMin) a.OriginX = OriginMin;
            if (a.OriginY < OriginMin) a.OriginY = OriginMin;
        }

        /// <summary>
        /// Builds the class bytes of <paramref name="level"/> (one per cell) from its map words and takes its size. The
        /// party's cell, on the live level, and every seen open cell become open floor ('/' on a level without a sky, else
        /// '.'); a seen wall becomes a wall, a marked wall or a door (by its cell record and open state), unless its wall
        /// texture is RES4's "nothing", which counts as floor, also unseen; an unseen wall becomes a wall only when one of
        /// its eight neighbours is a seen open cell; everything else is not shown.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_build_cells")]
        [OriginalBug("DF-E101", "level_save_work builds the leaving level's class bytes after party_teleport has put the party on its arrival cell, so the cell with the arrival's coordinates became floor in the old level's map (the fork's find)",
                     "the party's cell is floor only on the live level, which a level shown from memory is not", "src/game/ui/automap.c:433-434, src/game/level/load.c:126, src/game/party/move.c:359-360")]
        [NotOriginal(NotOriginalKind.Addition, "the level shown is passed (the live one or a visited level kept in GameState.Levels); the original built the live level only and read a level left from its work file's class bytes, built when it was left")]
        public static void Build(GameState g, LevelState level, bool live)
        {
            var a = g.Automap;
            a.Width = level.Data.Width;
            a.Height = level.Data.Height;
            var own = a.Layout?.Own;
            if (own != null) own.Cells(g, level).CopyTo(a.Cells, 0);
            else Classes(g, level, live, a.Cells);
        }

        /// <summary>
        /// The class bytes of <paramref name="level"/> for its work file, as level_save_work builds them before it writes
        /// them: the party's cell is floor when the level is the party's (<see cref="GameState.Here"/>). The automap shown
        /// is not touched.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_save_work")]
        [NotOriginal(NotOriginalKind.Addition, "every visited level is built when the game is saved, from the level kept in memory; the original built a level when it was left (with DF-E101) and copied its work file into the slot")]
        public static byte[] ForWork(GameState g, LevelState level)
        {
            var cells = new byte[level.Data.Width * level.Data.Height];
            Classes(g, level, level == g.Here, cells);
            return cells;
        }

        // automap_build_cells into cells (one byte per cell, row by row)
        static void Classes(GameState g, LevelState level, bool live, byte[] cells)
        {
            var data = level.Data;
            int width = data.Width, height = data.Height;
            var tex0 = data.Header.TextureTables.Length > 0 ? data.Header.TextureTables[0] : null;
            byte floor = data.Header.Sky == NoSky ? FloorIndoor : FloorOutdoor;
            int partyX = g.PartyX >> 16, partyY = g.PartyY >> 16;
            bool OpenFloor(int c) { var cell = data.Cells[c]; return cell.Seen && cell.IsOpen; }
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    int index = width * y + x;
                    byte cls = None;
                    var cell = data.Cells[index];
                    int wall = cell.WallType;
                    bool nothing = wall != 0 && tex0 != null && tex0[wall] == LevelTextures.NothingNumber;
                    if (live && y == partyY && x == partyX) cls = floor;
                    else if (cell.Seen)
                    {
                        if (wall != 0 && !nothing)
                        {
                            if ((cell.Word & MarkBit) != 0) cls = MarkedWall;
                            else if (cell.DoorLeaf)
                            {
                                if (level.Objects.Find(x, y) == null) cls = DoorNoRecord;
                                else if (level.Objects.DoorState(x, y) == 0x8000) cls = DoorClosed;
                                else cls = Door;
                            }
                            else cls = Wall;
                        }
                        else cls = floor;
                    }
                    else if (wall != 0)
                    {
                        if (nothing) cls = floor;
                        else
                        {
                            if (x > 0)
                            {
                                if (y > 0 && OpenFloor(index - 1 - width)) cls = Wall;
                                if (OpenFloor(index - 1)) cls = Wall;
                                if (y < height - 1 && OpenFloor(width + index - 1)) cls = Wall;
                            }
                            if (y > 0 && OpenFloor(index - width)) cls = Wall;
                            if (y < height - 1 && OpenFloor(width + index)) cls = Wall;
                            if (x < width - 1)
                            {
                                if (y > 0 && OpenFloor(index + 1 - width)) cls = Wall;
                                if (OpenFloor(index + 1)) cls = Wall;
                                if (y < height - 1 && OpenFloor(width + index + 1)) cls = Wall;
                            }
                        }
                    }
                    cells[index] = cls;
                }
        }

        static bool IsFloor(byte c) => (c & ~Remembered) == FloorIndoor || (c & ~Remembered) == FloorOutdoor || (c & ~Remembered) == FloorEdge;
        static bool IsWall(byte c) => (c & ~Remembered) < WallLimit;

        /// <summary>
        /// The tile of the wall-like cell (<paramref name="x"/>, <paramref name="y"/>) at class index <paramref name="index"/>:
        /// the masks of its wall-like and its open neighbours (x - 1: 1, y - 1: 2, y + 1: 4, x + 1: 8) choose the game's wall
        /// tile, the mask itself or one of the door and illusion tiles 0x20 to 0x2B and 0x33.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_pick_wall_tile")]
        public static int PickWallTile(AutomapState a, int index, int x, int y)
        {
            var cells = a.Cells;
            int wallMask = 0, openMask = 0;
            if (x != 0)
            {
                if (IsWall(cells[index - 1])) wallMask = 1;
                if (IsFloor(cells[index - 1])) openMask++;
            }
            if (x < a.Width - 1)
            {
                if (IsWall(cells[index + 1])) wallMask += 8;
                if (IsFloor(cells[index + 1])) openMask += 8;
            }
            if (y != 0)
            {
                if (IsWall(cells[index - a.Width])) wallMask += 2;
                if (IsFloor(cells[index - a.Width])) openMask += 2;
            }
            if (y < a.Height - 1)
            {
                if (IsWall(cells[index + a.Width])) wallMask += 4;
                if (IsFloor(cells[index + a.Width])) openMask += 4;
            }
            int cls = cells[index] & ~Remembered;
            if (cls == Wall) return a.Layout.WallTiles[wallMask];
            if (cls == Door)
            {
                if (wallMask == 6) wallMask = 0x29;
                return wallMask != 9 ? wallMask : 0x2B;
            }
            if (cls == DoorNoRecord)
            {
                if (openMask == 1) return 0x21;
                if (openMask == 2) return 0x23;
                if (openMask == 4) return 0x22;
                if (openMask == 8) return 0x20;
                if ((openMask & 9) != 0) return 0x20;
                if ((openMask & 6) != 0) return 0x22;
                return wallMask;
            }
            if (cls == DoorClosed)
            {
                if (wallMask == 6) wallMask = 0x28;
                return wallMask != 9 ? wallMask : 0x2A;
            }
            if (cls != MarkedWall) return wallMask;
            if ((openMask & 6) == 6) return 0x33;
            if ((openMask & 9) == 9) return 0x33;
            return a.Layout.WallTiles[wallMask];
        }

        /// <summary>The first of <paramref name="fixtures"/> on map cell (<paramref name="x"/>, <paramref name="y"/>) from index <paramref name="start"/> on, or -1: the live level's fixtures, or the shown level's.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_find_fixture_at")]
        [NotOriginal(NotOriginalKind.Addition, "the caller passes the shown level's fixtures (the live level's when live); the original chose between the live table and the copy read from the shown level's work file")]
        public static int FindFixture(System.Collections.Generic.List<PlacedObject> fixtures, int x, int y, int start)
        {
            for (int k = Math.Max(0, start); k < fixtures.Count; k++)
                if (fixtures[k].Col >> 16 == x && fixtures[k].Row >> 16 == y) return k;
            return -1;
        }

        /// <summary>The first floor item of the live level on map cell (x, y) from index <paramref name="start"/> on, or -1; always -1 for a level not live.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_find_floor_item_at")]
        public static int FindFloorItem(GameState g, int x, int y, int start)
        {
            if (!g.Automap.Live) return -1;
            var items = g.Here.FloorItems;
            for (int k = Math.Max(0, start); k < items.Count; k++)
                if (items[k].Col >> 16 == x && items[k].Row >> 16 == y) return k;
            return -1;
        }

        /// <summary>The first secret door (the game's trap door fixture) of the live level on map cell (x, y) from index <paramref name="start"/> on, or -1.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_find_secret_door_at")]
        public static int FindSecretDoor(GameState g, int x, int y, int start)
        {
            var fixtures = g.Here.Fixtures;
            for (int k = Math.Max(0, start); k < fixtures.Count; k++)
                if (fixtures[k].Type == g.Automap.Layout.TrapDoor && fixtures[k].Col >> 16 == x && fixtures[k].Row >> 16 == y) return k;
            return -1;
        }

        /// <summary>
        /// The first figure of the live level on map cell (x, y) from index <paramref name="index"/> on that the automap
        /// shows, or -1: a present hostile figure while enemies are detected; an undead one while the undead are detected;
        /// and one whose cell is in sight now within <see cref="VisibleRadius"/> cells of the party on both axes.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_find_monster_at")]
        [OriginalBug("DF-E100", "while Detect Undead runs (and Detect Enemies does not) the map shows the undead only: the hostile figures in sight and near are left out (the fork's find)",
                     "the hostile figures in sight and near show also while the undead are detected (the owner's decision, 19.12.2026)", "src/game/ui/automap.c:129-134")]
        public static int FindMonster(GameState g, int x, int y, int index)
        {
            var monsters = g.Here.Monsters;
            int partyX = g.PartyX >> 16, partyY = g.PartyY >> 16;
            for (index = Math.Max(0, index); index < monsters.Count; index++)
            {
                var m = monsters[index];
                if (m.Absent) continue;
                if (!g.TypeNumbered(m.Type).Hostile || m.Col >> 16 != x || m.Row >> 16 != y) continue;
                if (g.DetectEnemies != 0) return index;
                if (g.DetectUndead != 0 && g.TypeNumbered(m.Type).IsUndead) return index;
                if ((g.Here.Data.WordAt(m.Cell) & 0x40) != 0 && Math.Abs((m.Col >> 16) - partyX) <= VisibleRadius
                    && Math.Abs((m.Row >> 16) - partyY) <= VisibleRadius)
                    return index;
            }
            return -1;
        }

        /// <summary>The first present figure of the live level on map cell (x, y) from index <paramref name="start"/> on whose type the game counts as an ally (one to talk to or a bystander), or -1.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_find_ally_at")]
        public static int FindAlly(GameState g, int x, int y, int start)
        {
            var isAlly = g.Automap.IsAlly;
            if (isAlly == null) return -1;
            var monsters = g.Here.Monsters;
            for (int k = Math.Max(0, start); k < monsters.Count; k++)
            {
                var m = monsters[k];
                if (!m.Absent && isAlly(g, m.Type) && m.Col >> 16 == x && m.Row >> 16 == y) return k;
            }
            return -1;
        }

        /// <summary>
        /// Moves the scroll origin by the pending scroll command, the lowest bit first: four cells, not below -40, and up
        /// (right and down on the screen) only while the origin is below the level's size less 43 (rows) or 44 (columns), or
        /// below -4; a page of 40 cells, kept within -40 and the size less 47 or 48, or ten steps (<see cref="AutomapLayout.PageInSteps"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_scroll")]
        [OriginalBugKept("DF-E108", "kept, the fork's find: four-cell steps right and down stop at the size less 43 and 44 (or go on below -4), a page at the size less 47 and 48, so steps show more empty margin than pages", "src/game/ui/automap.c:1139, 1143, 1149, 1155")]
        public static void ScrollOrigin(AutomapState a)
        {
            if (a.ScrollCommand >= 0x10 && a.Layout != null && a.Layout.PageInSteps)
            {
                a.ScrollCommand >>= 4;
                for (int k = 0; k < 10; k++) ScrollOrigin(a);
                return;
            }
            int cmd = a.ScrollCommand;
            if ((cmd & 1) != 0) { if (a.OriginY > OriginMin) a.OriginY -= 4; }
            else if ((cmd & 2) != 0) { if (a.OriginY < a.Height - 0x2B || a.OriginY < -4) a.OriginY += 4; }
            else if ((cmd & 4) != 0) { if (a.OriginX > OriginMin) a.OriginX -= 4; }
            else if ((cmd & 8) != 0) { if (a.OriginX < a.Width - 0x2C || a.OriginX < -4) a.OriginX += 4; }
            else if ((cmd & 0x10) != 0) { a.OriginY -= 0x28; if (a.OriginY < OriginMin) a.OriginY = OriginMin; }
            else if ((cmd & 0x20) != 0) { a.OriginY += 0x28; if (a.OriginY > a.Height - 0x2F) a.OriginY = a.Height - 0x2F; }
            else if ((cmd & 0x40) != 0) { a.OriginX -= 0x28; if (a.OriginX < OriginMin) a.OriginX = OriginMin; }
            else if ((cmd & 0x80) != 0) { a.OriginX += 0x28; if (a.OriginX > a.Width - 0x30) a.OriginX = a.Width - 0x30; }
        }

        /// <summary>
        /// Makes level <paramref name="level"/> the one shown: its title, and its class bytes built from the live level
        /// (when it is the party's) or from the visited level kept in memory; false when the game has not visited it (the
        /// buttons for the next and the previous level go on to the next level then). Each level keeps its own notes, so
        /// nothing is copied.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_load_level")]
        [NotOriginal(NotOriginalKind.Addition, "a level left is shown from GameState.Levels, its class bytes built when shown (the owner's choice W3 A, 19.12.2026); the original read the class bytes and fixtures of its work file WORK\\LEVnnn.DAT, which exists for each level visited")]
        [NotOriginal(NotOriginalKind.Addition, "each level's notes stay in its LevelState.Notes, so showing another level copies nothing (automap_notes_stash and automap_notes_restore are not needed)")]
        public static bool Load(GameState g, int level)
        {
            var a = g.Automap;
            Array.Fill(a.Cells, None);
            if (a.Layout != null && g.Art != null) a.Title = g.Art.Text(a.Layout.TitleText + level);
            if (level == g.Level)
            {
                Build(g, g.Here, true);
                return true;
            }
            if (!g.Levels.TryGetValue(level, out var shown)) return false;
            Build(g, shown, false);
            return true;
        }
    }
}
