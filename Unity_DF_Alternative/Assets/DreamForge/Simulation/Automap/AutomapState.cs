// SPDX-License-Identifier: GPL-3.0-only
// The automap's state while its screen runs (revenloft-re src/game/ui/automap_data.c, amtables.c: g_automap_*): the
// level shown, whether it is the live one, the scroll origin, the class byte of each cell, the title, the seeds of the
// frame's random stones and the notes switch. The notes themselves belong to each level (LevelState.Notes).
using System;

namespace DreamForge.Simulation
{
    public sealed class AutomapState
    {
        /// <summary>One class byte per map cell, 256 x 256 at most (P's largest level; S's g_automap_cells holds 128 x 128): see <see cref="AutomapCells"/>.</summary>
        public const int CellsSize = 0x10000;

        /// <summary>What the game brings (pictures, rectangles, tables, strings); null: the game has no automap.</summary>
        public AutomapLayout Layout;
        /// <summary>The game's rule for the figure types shown as allies, by state and type (mon_type_is_talk_target or mon_type_is_bystander); null: none.</summary>
        public Func<GameState, int, bool> IsAlly;

        /// <summary>The class bytes of the level shown, row after row of <see cref="Width"/> (g_automap_cells).</summary>
        public readonly byte[] Cells = new byte[CellsSize];
        /// <summary>The size of the level shown (g_automap_width, g_automap_height).</summary>
        public int Width, Height;
        /// <summary>The level shown (g_automap_level).</summary>
        public int Level;
        /// <summary>The level shown is the one the party is in (g_automap_live); else only its cells, fixtures and notes show.</summary>
        public bool Live = true;
        /// <summary>The map cell at the window's top left: <see cref="OriginX"/> the column (drawn down the window), <see cref="OriginY"/> the row (across) (g_automap_origin_col, g_automap_origin_row).</summary>
        public int OriginX, OriginY;
        /// <summary>The notes are shown (g_automap_show_notes, on at the start).</summary>
        public bool ShowNotes = true;
        /// <summary>M, P: the cells remembered from earlier games are shown too; off each time the screen opens.</summary>
        public bool ShowMemory;
        /// <summary>The scroll command (g_automap_scroll_cmd): bits 0 to 3 four cells to the left, right, up and down on the screen (<see cref="OriginY"/> - 4, + 4, <see cref="OriginX"/> - 4, + 4); bits 4 to 7 the same by a page of 40.</summary>
        public int ScrollCommand;
        /// <summary>The title drawn over the window, empty until it is read (g_automap_title).</summary>
        public string Title = "";
        /// <summary>The notice drawn in the title's place after the print or the save button wrote the map's file, empty when none (<see cref="AutomapScreen.NoticeShows"/>); the raw clock tick it was set at.</summary>
        public string Notice = "";
        public uint NoticeSince;
        /// <summary>The clock ticks the floor strip's and the stone border's random pieces were seeded from (g_automap_floor_seed, g_automap_border_seed).</summary>
        public int FloorSeed, BorderSeed;
        /// <summary>The game's own folder, which the presentation gives (a folder named by the game's key beside settings.json, as the original's game folder holds its saves, options and AUTOMAPS); the automap's text file is saved below it (<see cref="AutomapPrint.SaveFile"/>). The presentation sets it; null: nothing is written.</summary>
        public string FileFolder;
    }
}
