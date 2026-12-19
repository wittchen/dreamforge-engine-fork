// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's save and load screens (revenloft-re src/game/save/save.c, src/game/ui/menu_data.c): the
// pictures past the HUD base, the places of the buttons and names, the name editor's limits and the words.
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdSaves
    {
        /// <summary>The game's save and load screens.</summary>
        public static readonly SaveScreenLayout Layout = new SaveScreenLayout
        {
            Tiles = 0x35, SaveButtons = 0x41, LoadButtons = 0x64,                       // save.c:249, :390, :438
            ButtonCol = 0x14, FirstRow = 0x15, SlotRows = 0x25, ButtonRows = 0x19, ButtonCols = 0x48,   // save.c:230, :397-404
            NameCol = 0x64, NameRow = 0x1d, StripRows = 0xf, StripCols = 0xd8, Font = 1,               // save.c:229-231
            MaxChars = 0x31, MaxWidth = 0xd2, Cursor = 0x7c,                            // save.c:38, :314, :301
            Empty = "EMPTY",                                                            // menu_data.c:68
            QuickName = "QUICKSAVE",                                                    // menu_data.c:130
            RestoreFailed = "Could not restore game.",                                  // menu_data.c:58
            SaveFailed = "Game not saved ... check to make sure you have enough disk space.",   // menu_data.c:59
            QuickSaveFailed = "Could not quick save",                                   // menu_data.c:54
            QuickRestoreFailed = "Could not quick restore",                             // menu_data.c:56
        };
    }
}
